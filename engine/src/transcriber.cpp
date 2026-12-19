#include "transcriber.h"

#include "note_detector.h"

#include <juce_dsp/juce_dsp.h>

#include <algorithm>
#include <cmath>

namespace gt
{
namespace
{
double midiToHz (int midi) { return 440.0 * std::pow (2.0, (midi - 69) / 12.0); }

constexpr int lowestMidi = 40;  // low E string
constexpr int highestMidi = 88; // 24th fret of the high E string
constexpr int maxNotes = 6;
constexpr double tolerance = 0.025; // a partial is looked for within 2.5 % of its frequency

// Magnitude spectrum of a Hann window, and a working copy where picked notes are taken out.
struct Spectrum
{
    // A Hann window of `seconds` (shorter before a next attack), zero-padded to the FFT size of
    // `maxSeconds`: the frequency grid stays fine, only the resolution drops for short notes.
    Spectrum (const float* samples, size_t count, double rate, double start, double seconds, double maxSeconds)
    {
        const int order = juce::jlimit (10, 16, (int) std::ceil (std::log2 (maxSeconds * rate)));
        const int n = 1 << order;
        const int used = juce::jlimit (16, n, (int) std::lround (seconds * rate));
        juce::dsp::FFT fft (order);
        std::vector<float> data ((size_t) n * 2, 0.0f);
        const auto first = (int64_t) std::llround (start * rate);
        for (int i = 0; i < used; ++i)
        {
            const int64_t at = first + i;
            const float v = at >= 0 && at < (int64_t) count ? samples[at] : 0.0f;
            data[(size_t) i] = v * (float) (0.5 - 0.5 * std::cos (2.0 * juce::MathConstants<double>::pi * i / (used - 1)));
        }
        fft.performFrequencyOnlyForwardTransform (data.data());
        // Amplitudes, whatever the window length: two windows can be compared bin by bin.
        const float gain = 2.0f / (float) used;
        original.resize ((size_t) n / 2);
        for (int b = 0; b < n / 2; ++b)
            original[(size_t) b] = data[(size_t) b] * gain;
        residual = original;
        binHz = rate / n;
        for (float v : original)
            strongest = std::max (strongest, v);
    }

    // Keeps only what rose across the attack: strings still ringing from before are not struck now.
    void subtract (const Spectrum& before)
    {
        strongest = 0.0f;
        for (size_t b = 0; b < original.size() && b < before.original.size(); ++b)
        {
            original[b] = std::max (0.0f, original[b] - before.original[b]);
            strongest = std::max (strongest, original[b]);
        }
        residual = original;
    }

    float peak (const std::vector<float>& from, double frequency) const
    {
        const int lo = std::max (1, (int) std::floor (frequency * (1.0 - tolerance) / binHz));
        const int hi = std::min ((int) from.size() - 1, (int) std::ceil (frequency * (1.0 + tolerance) / binHz));
        float best = 0.0f;
        for (int b = lo; b <= hi; ++b)
            best = std::max (best, from[(size_t) b]);
        return best;
    }

    // Harmonic salience (Klapuri's weighting: low partials count more, high notes are not favoured).
    double salience (int midi, int harmonics) const
    {
        const double f = midiToHz (midi);
        double sum = 0.0;
        for (int h = 1; h <= harmonics && h * f < binHz * (double) residual.size(); ++h)
            sum += (f + 20.0) / (h * f + 320.0) * peak (residual, h * f);
        return sum;
    }

    // Takes a picked note out: each partial down to what exceeds a smooth envelope (the excess
    // belongs to another note sharing that partial).
    void remove (int midi, int harmonics)
    {
        const double f = midiToHz (midi);
        std::vector<float> amp ((size_t) harmonics + 2, 0.0f);
        for (int h = 1; h <= harmonics; ++h)
            amp[(size_t) h] = peak (residual, h * f);
        for (int h = 1; h <= harmonics; ++h)
        {
            const float a = amp[(size_t) h];
            if (a <= 0.0f)
                continue;
            const float neighbours = h == 1 ? (a + amp[2]) / 2.0f : (amp[(size_t) h - 1] + a + amp[(size_t) h + 1]) / 3.0f;
            const float keep = 1.0f - std::min (a, neighbours) / a;
            const double fh = h * f;
            const int lo = std::max (1, (int) std::floor (fh * (1.0 - tolerance) / binHz));
            const int hi = std::min ((int) residual.size() - 1, (int) std::ceil (fh * (1.0 + tolerance) / binHz));
            for (int b = lo; b <= hi; ++b)
                residual[(size_t) b] *= keep;
        }
    }

    std::vector<float> original, residual;
    double binHz = 1.0;
    float strongest = 0.0f;
};

struct Sink final : EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& e) noexcept override { events.push_back (e); }
};
} // namespace

std::vector<int> Transcriber::notesAt (const float* samples, size_t count, double sampleRate, double start, int yinMidi,
                                       const Settings& settings, double next, double previous)
{
    // Never past the next attack: a fast run would mix two notes into a "chord".
    const double room = next - start;
    const double offset = std::min (settings.windowStart, 0.25 * room);
    const double length = std::clamp (room - offset - 0.005, 0.03, settings.windowSeconds);
    Spectrum spectrum (samples, count, sampleRate, start + offset, length, settings.windowSeconds);
    // What already sounded just before the attack (strings left ringing) is not part of it.
    const double beforeEnd = start - 0.005;
    const double beforeStart = std::max ({ beforeEnd - length, previous + 0.03, 0.0 });
    if (beforeEnd - beforeStart >= 0.02)
        spectrum.subtract (Spectrum (samples, count, sampleRate, beforeStart, beforeEnd - beforeStart, settings.windowSeconds));
    if (spectrum.strongest <= 0.0f)
        return {};
    const float fundamentalFloor = spectrum.strongest * std::pow (10.0f, settings.ownFundamentalDb / 20.0f);
    const auto ownFundamental = [&] (int midi) { return spectrum.peak (spectrum.residual, midiToHz (midi)); };

    std::vector<int> notes;
    // The single-note tracker is right about single notes (tested against octave errors), but in a
    // chord it can hear a root an octave low that is not played: it is trusted only when its own
    // fundamental sounds.
    double firstSalience = 0.0;
    std::vector<double> saliences; // of each picked note, when it was picked
    std::vector<int> excluded;     // taken out as leftovers, not notes
    if (yinMidi >= 0 && ownFundamental (yinMidi) >= fundamentalFloor)
    {
        firstSalience = spectrum.salience (yinMidi, settings.harmonics);
        notes.push_back (yinMidi);
        saliences.push_back (firstSalience);
        spectrum.remove (yinMidi, settings.harmonics);
    }

    while ((int) notes.size() < maxNotes)
    {
        int best = -1;
        double bestSalience = 0.0;
        for (int m = lowestMidi; m <= highestMidi; ++m)
        {
            if (std::find (notes.begin(), notes.end(), m) != notes.end()
                || std::find (excluded.begin(), excluded.end(), m) != excluded.end())
                continue;
            const double s = spectrum.salience (m, settings.harmonics);
            if (s > bestSalience)
            {
                bestSalience = s;
                best = m;
            }
        }
        if (best < 0)
            break;
        if (notes.empty())
            firstSalience = bestSalience;
        else if (bestSalience < settings.nextNoteRatio * firstSalience || ownFundamental (best) < fundamentalFloor)
            break;
        // A semitone from a note already heard: what is left of that note's partials (open chords
        // almost never hold two neighbouring semitones), unless clearly as strong.
        bool neighbour = false;
        for (size_t i = 0; i < notes.size(); ++i)
            if (std::abs (notes[i] - best) == 1 && bestSalience < 0.6 * saliences[i])
                neighbour = true;
        if (neighbour)
        {
            spectrum.remove (best, settings.harmonics);
            excluded.push_back (best);
            continue;
        }
        notes.push_back (best);
        saliences.push_back (bestSalience);
        spectrum.remove (best, settings.harmonics);
    }

    // Two neighbouring semitones left (the tracker can land a semitone off when strings ring): the
    // stronger one.
    for (size_t i = 0; i < notes.size(); ++i)
        for (size_t j = 0; j < notes.size(); ++j)
            if (i != j && std::abs (notes[i] - notes[j]) == 1 && saliences[i] < saliences[j])
            {
                notes.erase (notes.begin() + (std::ptrdiff_t) i);
                saliences.erase (saliences.begin() + (std::ptrdiff_t) i);
                i = (size_t) -1; // start over
                break;
            }

    // Two notes only (a power chord, a double stop): the second must be clearly there, or it is a
    // partial of the first that rang louder than its neighbours.
    if (notes.size() == 2 && saliences.size() == 2 && saliences[1] < 0.5 * saliences[0])
        notes.pop_back();
    // A single note whose partials ring strongly enough to look like other notes (its octave, its
    // twelfth...): when everything else is a harmonic of the tracker's note, it is that note alone.
    if (yinMidi >= 0 && std::find (notes.begin(), notes.end(), yinMidi) != notes.end())
    {
        const auto isHarmonicOfYin = [yinMidi] (int m)
        {
            const int up = m - yinMidi;
            return up == 12 || up == 19 || up == 24 || up == 28 || up == 31 || up == 36;
        };
        if (std::all_of (notes.begin(), notes.end(), [&] (int m) { return m == yinMidi || isHarmonicOfYin (m); }))
            return { yinMidi };
    }
    std::sort (notes.begin(), notes.end());
    return notes;
}

std::vector<Transcriber::Note> Transcriber::transcribe (const float* samples, size_t count, double sampleRate,
                                                        const Settings& settings)
{
    // 1. The live detector over the whole recording: attacks, single notes and their ends.
    NoteDetector detector;
    detector.prepare (sampleRate);
    Sink sink;
    constexpr int block = 256;
    for (size_t at = 0; at < count; at += block)
        detector.process (samples + at, (int) std::min<size_t> (block, count - at), sink);

    std::vector<GtEvent> onsets, noteOns, noteOffs;
    for (const auto& e : sink.events)
    {
        if (e.type == GT_EVENT_ONSET)
            onsets.push_back (e);
        else if (e.type == GT_EVENT_NOTE_ON)
            noteOns.push_back (e);
        else if (e.type == GT_EVENT_NOTE_OFF)
            noteOffs.push_back (e);
    }
    const double total = (double) count / sampleRate;

    // Next attack or note after t (a note lasts at most until then).
    const auto nextStart = [&] (double t)
    {
        double next = total;
        for (const auto& e : onsets)
            if (e.time_s > t + 1e-3)
            {
                next = std::min (next, e.time_s);
                break;
            }
        for (const auto& e : noteOns)
            if (e.time_s > t + 1e-3)
            {
                next = std::min (next, e.time_s);
                break;
            }
        return next;
    };
    const auto offAfter = [&] (double t)
    {
        for (const auto& e : noteOffs)
            if (e.time_s > t + 1e-3)
                return e.time_s;
        return total;
    };

    // 2. Each attack: a chord if several notes sound, else the tracker's single note.
    std::vector<Note> notes;
    std::vector<bool> used (noteOns.size(), false);
    std::vector<int> lastChord;
    double lastChordTime = -1.0e9;
    for (const auto& onset : onsets)
    {
        int yin = -1;
        for (size_t i = 0; i < noteOns.size(); ++i)
            if (! used[i] && noteOns[i].time_s >= onset.time_s - 0.03 && noteOns[i].time_s <= onset.time_s + 0.15)
            {
                yin = noteOns[i].midi;
                used[i] = true;
                break;
            }
        const double next = nextStart (onset.time_s);
        double previous = -1.0e9;
        for (const auto& e : onsets)
            if (e.time_s < onset.time_s - 1e-3)
                previous = e.time_s;
        // The spectrum stops at the next attack, not at the tracker settling on this one.
        double nextAttack = total;
        for (const auto& e : onsets)
            if (e.time_s > onset.time_s + 1e-3)
            {
                nextAttack = e.time_s;
                break;
            }
        for (const auto& e : noteOns)
            if (e.time_s > onset.time_s + 0.15)
            {
                nextAttack = std::min (nextAttack, e.time_s);
                break;
            }
        auto heard = notesAt (samples, count, sampleRate, onset.time_s, yin, settings, nextAttack, previous);
        // Strumming: a chord struck again while it rings, the stroke catching only some of its
        // strings (an upstroke, a light touch), is the same chord again.
        if (! heard.empty() && lastChord.size() >= 2 && onset.time_s - lastChordTime < 2.0
            && std::all_of (heard.begin(), heard.end(), [&] (int m) { return std::find (lastChord.begin(), lastChord.end(), m) != lastChord.end(); }))
            heard = lastChord;
        if (heard.size() >= 2)
        {
            lastChord = heard;
            lastChordTime = onset.time_s;
        }
        else if (! heard.empty())
            lastChord.clear();
        const double end = std::min (next, offAfter (onset.time_s));
        if (heard.size() >= 2)
        {
            for (int m : heard)
                notes.push_back ({ onset.time_s, end - onset.time_s, m, onset.level });
            // The tracker settles on a chord late, often on a root an octave low: not a new note.
            for (size_t i = 0; i < noteOns.size(); ++i)
                if (noteOns[i].time_s >= onset.time_s && noteOns[i].time_s < std::min (onset.time_s + 0.25, next - 0.03))
                    used[i] = true;
        }
        // One note: the spectrum's when the tracker was misled by strings still ringing (its note
        // did not rise at the attack), else the tracker's.
        else if (heard.size() == 1)
            notes.push_back ({ onset.time_s, end - onset.time_s, heard[0], onset.level });
        else if (yin >= 0)
            notes.push_back ({ onset.time_s, end - onset.time_s, yin, onset.level });
    }
    // Notes without an attack of their own (hammer-on, pull-off, slide).
    for (size_t i = 0; i < noteOns.size(); ++i)
        if (! used[i])
        {
            const double t = noteOns[i].time_s;
            const double end = std::min (nextStart (t), offAfter (t));
            notes.push_back ({ t, end - t, noteOns[i].midi, noteOns[i].level });
        }

    std::stable_sort (notes.begin(), notes.end(), [] (const Note& a, const Note& b) { return a.time < b.time; });
    return notes;
}
} // namespace gt
