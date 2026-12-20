#include "guide.h"

#include <algorithm>
#include <cmath>

namespace gt
{
namespace
{
constexpr float releaseLoss = 0.75f;    // per trip once the note ends: damped within tens of milliseconds
constexpr float silence = 1.0e-4f;
} // namespace

void Guide::prepare (double rate)
{
    sampleRate = rate;
    toneCoefficient = (float) (1.0 - std::exp (-2.0 * 3.14159265358979 * 5000.0 / rate)); // pickup roll-off
    // Longest delay line: a string down to 50 Hz (below a low B), plus the filters' margin.
    const auto maxLength = (size_t) (rate / 50.0) + 4;
    for (auto& v : voices)
    {
        v.line.assign (maxLength, 0.0f);
        v.active = false;
    }
    nextNote = 0;
    lastPosition = -1e9;
    seenNotes = nullptr;
    wasPlaying = false;
    sampleRelease = (float) std::exp (-1.0 / (0.06 * rate));
    midiEvents.ensureSize (8192);
    heldCount = 0;
}

void Guide::observeAttack (float rms) noexcept
{
    if (! (rms > 1.0e-4f) || rms > 2.0f)
        return; // below -80 dBFS: not a note anyone heard
    if (! heardAttack)
    {
        reference = rms;
        heardAttack = true;
        return;
    }
    // Smoothed in dB: one loud or soft note moves it a little, a session's playing sets it.
    const float db = 20.0f * std::log10 (reference) + 0.1f * (20.0f * std::log10 (rms) - 20.0f * std::log10 (reference));
    reference = std::pow (10.0f, db / 20.0f);
}

float Guide::attackRms (const float* data, int length, double sampleRate) noexcept
{
    const int window = std::max (1, (int) (0.016 * sampleRate));
    const int span = std::min (length, (int) (0.1 * sampleRate) + window);
    double power = 0.0, best = 0.0;
    for (int i = 0; i < span; ++i)
    {
        power += (double) data[i] * data[i];
        if (i >= window)
            power -= (double) data[i - window] * data[i - window];
        if (i >= window - 1)
            best = std::max (best, power / window);
    }
    if (span < window)
        best = power / std::max (1, span);
    return (float) std::sqrt (std::max (best, 0.0));
}

void Guide::setSamples (const Sample* newSamples, int count) noexcept
{
    samples.store (nullptr, std::memory_order_release);
    sampleCount.store (newSamples != nullptr ? count : 0, std::memory_order_release);
    samples.store (newSamples, std::memory_order_release);
}

bool Guide::startSample (Voice& voice, const Note& note) noexcept
{
    const Sample* bank = samples.load (std::memory_order_acquire);
    const int count = sampleCount.load (std::memory_order_acquire);
    const Sample* best = nullptr;
    for (int i = 0; bank != nullptr && i < count; ++i)
    {
        // The nearest recorded note; at equal distance the lower one (read faster, it keeps its attack).
        const int distance = std::abs (bank[i].midi - note.midi);
        if (bank[i].data.size() > 2 && distance <= maxTranspose
            && (best == nullptr || distance < std::abs (best->midi - note.midi)
                || (distance == std::abs (best->midi - note.midi) && bank[i].midi < best->midi)))
            best = &bank[i];
    }
    if (best == nullptr)
        return false;
    voice.sample = best;
    voice.readPosition = 0.0;
    voice.step = best->rate / sampleRate * std::pow (2.0, (note.midi - best->midi) / 12.0);
    voice.envelope = 1.0f;
    voice.velocity = note.weight * (0.85f + 0.15f * (0.5f + 0.5f * noise()));
    return true;
}

void Guide::strum (std::vector<Note>& notes, double perString)
{
    const auto byTime = [] (const Note& a, const Note& b) { return a.time < b.time; };
    std::stable_sort (notes.begin(), notes.end(), byTime);
    for (size_t first = 0; first < notes.size();)
    {
        size_t end = first + 1;
        while (end < notes.size() && notes[end].time - notes[first].time < 1.0e-4)
            ++end;
        for (size_t k = first; k < end; ++k)
            notes[k].weight = 1.0f / std::sqrt ((float) (end - first));
        if (end - first > 1)
        {
            const bool up = notes[first].up;
            std::sort (notes.begin() + (std::ptrdiff_t) first, notes.begin() + (std::ptrdiff_t) end,
                       [up] (const Note& a, const Note& b) { return up ? a.midi > b.midi : a.midi < b.midi; });
            for (size_t k = 1; k < end - first; ++k)
            {
                auto& n = notes[first + k];
                n.time += (double) k * perString;
                n.duration = std::max (0.02, n.duration - (double) k * perString);
            }
        }
        first = end;
    }
    std::stable_sort (notes.begin(), notes.end(), byTime);
}

void Guide::setNotes (const Note* newNotes, int count) noexcept
{
    notes.store (nullptr, std::memory_order_release);
    noteCount.store (newNotes != nullptr ? count : 0, std::memory_order_release);
    notes.store (newNotes, std::memory_order_release);
}

int Guide::firstNoteAtOrAfter (double time) const noexcept
{
    const Note* list = notes.load (std::memory_order_acquire);
    const int count = noteCount.load (std::memory_order_acquire);
    if (list == nullptr)
        return 0;
    return (int) (std::lower_bound (list, list + count, time, [] (const Note& n, double t) { return n.time < t; }) - list);
}

float Guide::noise() noexcept
{
    seed = seed * 1664525u + 1013904223u;
    return (float) (seed >> 8) / (float) (1u << 24) * 2.0f - 1.0f;
}

void Guide::start (const Note& note, int offset, double tempoRatio) noexcept
{
    if (! enabled.load (std::memory_order_relaxed) || voices[0].line.empty())
        return;
    if (wasMidi)
    {
        if (! note.muted) // an instrument has no muted string: the click is left out
            startMidi (note, offset, tempoRatio);
        return;
    }

    // A free voice, else the oldest one.
    Voice* voice = &voices[0];
    for (auto& v : voices)
    {
        if (! v.active)
        {
            voice = &v;
            break;
        }
        if (v.startedAt < voice->startedAt)
            voice = &v;
    }

    voice->sample = nullptr;
    if (! note.muted && startSample (*voice, note))
    {
        voice->samplesLeft = std::max ((int64_t) (0.05 * sampleRate), (int64_t) (note.duration / tempoRatio * sampleRate));
        voice->delay = offset;
        voice->level = 1.0f;
        voice->active = true;
        voice->startedAt = ++starts;
        return;
    }

    // Low strings ring brighter and longer than high ones (which go round the loop more often).
    const double frequency = 440.0 * std::pow (2.0, (note.midi - 69) / 12.0);
    const double period = sampleRate / frequency;
    const float brightness = (float) std::clamp (0.3 + 0.2 * (note.midi - 40) / 48.0, 0.3, 0.5);
    // A muted string (lot 28): the left hand stops it at once, a click of pick noise and a thud.
    const double ringSeconds = note.muted ? 0.05 : std::clamp (6.0 * std::sqrt (82.4 / frequency), 1.5, 8.0); // to -60 dB

    // Loop delay = line length + brightness (the loop filter's delay) + allpass fraction.
    const int length = std::clamp ((int) std::floor (period - brightness - 0.1), 2, (int) voice->line.size());
    const double fraction = std::clamp (period - brightness - length, 0.05, 1.0);

    voice->length = length;
    voice->index = 0;
    voice->brightness = brightness;
    voice->loss = (float) std::pow (10.0, -3.0 / (ringSeconds * frequency));
    voice->pickupTap = std::clamp ((int) std::lround (0.22 * length), 1, length - 1);
    voice->allpassCoefficient = (float) ((1.0 - fraction) / (1.0 + fraction));
    voice->allpassIn = voice->allpassOut = voice->previous = 0.0f;
    voice->toneState = voice->dcIn = voice->dcOut = 0.0f;

    // The pluck: a burst of softened noise fills the string, then the pick position (near the
    // bridge) removes the harmonics that have a node there. A little variation from one note to
    // the next, like a hand.
    float* line = voice->line.data();
    float last = 0.0f;
    for (int i = 0; i < length; ++i)
    {
        last += 0.55f * (noise() - last);
        line[i] = last;
    }
    const int pick = std::max (1, (int) std::lround (0.13 * length));
    for (int i = length - 1; i >= pick; --i)
        line[i] -= line[i - pick];
    float peak = 1.0e-6f;
    for (int i = 0; i < length; ++i)
        peak = std::max (peak, std::abs (line[i]));
    const float velocity = 0.85f + 0.15f * (0.5f + 0.5f * noise());
    for (int i = 0; i < length; ++i)
        line[i] *= 0.7f * note.weight * velocity / peak;
    voice->samplesLeft = note.muted ? (int64_t) (0.03 * sampleRate)
                                    : std::max ((int64_t) (0.05 * sampleRate), (int64_t) (note.duration / tempoRatio * sampleRate));
    voice->delay = offset;
    voice->level = 1.0f;
    voice->active = true;
    voice->startedAt = ++starts;
}

void Guide::startNotesBetween (double from, double to, double positionAtSampleZero, double tempoRatio, int sampleShift,
                               int numSamples) noexcept
{
    const Note* list = notes.load (std::memory_order_acquire);
    const int count = noteCount.load (std::memory_order_acquire);
    while (list != nullptr && nextNote < count && list[nextNote].time < to)
    {
        const auto& note = list[nextNote++];
        if (note.time < from)
            continue;
        const int offset = std::clamp (sampleShift + (int) std::lround ((note.time - positionAtSampleZero) / tempoRatio * sampleRate),
                                       0, numSamples - 1);
        start (note, offset, tempoRatio);
    }
}

void Guide::releaseAll() noexcept
{
    for (auto& v : voices)
        v.samplesLeft = 0;
    while (heldCount > 0)
        noteOff (heldCount - 1, 0);
}

void Guide::noteOff (int index, int offset) noexcept
{
    midiEvents.addEvent (juce::MidiMessage::noteOff (1, held[(size_t) index].midi), offset);
    held[(size_t) index] = held[(size_t) --heldCount];
}

void Guide::startMidi (const Note& note, int offset, double tempoRatio) noexcept
{
    int pitch = note.midi;
    while (pitch < instrumentLowest.load (std::memory_order_relaxed))
        pitch += 12;
    pitch = std::clamp (pitch, 0, 127);
    // The same note still held (played again): released first. No room left: the oldest goes.
    for (int i = heldCount - 1; i >= 0; --i)
        if (held[(size_t) i].midi == pitch)
            noteOff (i, offset);
    if (heldCount == maxHeld)
        noteOff (0, offset);
    midiEvents.addEvent (juce::MidiMessage::noteOn (1, pitch, (juce::uint8) 100), offset);
    held[(size_t) heldCount++] = { pitch, offset + std::max ((int64_t) 1, (int64_t) (note.duration / tempoRatio * sampleRate)) };
}

int Guide::activeVoices() const noexcept
{
    return (int) std::count_if (voices.begin(), voices.end(), [] (const Voice& v) { return v.active; });
}

void Guide::process (float* const* outputs, int numOutputs, int numSamples, double positionStart, double positionEnd,
                     double tempoRatio, bool playing, bool wrapped, double loopStart, double loopEnd) noexcept
{
    // MIDI to an instrument: this block's events. Switched off: what it held is released.
    midiEvents.clear();
    const bool toInstrument = midiOutput.load (std::memory_order_relaxed);
    if (wasMidi && ! toInstrument)
        while (heldCount > 0)
            noteOff (heldCount - 1, 0);
    wasMidi = toInstrument;

    // New recorded notes: the voices reading the old ones stop (the old buffers are about to go).
    if (const Sample* bank = samples.load (std::memory_order_acquire); bank != seenSamples)
    {
        for (auto& v : voices)
            if (v.sample != nullptr)
            {
                v.active = false;
                v.sample = nullptr;
            }
        seenSamples = bank;
    }

    const Note* list = notes.load (std::memory_order_acquire);
    if (list != seenNotes || std::abs (positionStart - lastPosition) > 1e-6)
    {
        // New song, seek: find the next note again; what was ringing stops.
        if (lastPosition > -1e8)
            releaseAll();
        seenNotes = list;
        nextNote = firstNoteAtOrAfter (positionStart);
    }
    if ((wasPlaying && ! playing) || ! enabled.load (std::memory_order_relaxed))
        releaseAll(); // stopped, or switched off: what rings is damped within tens of milliseconds
    wasPlaying = playing;

    if (playing && tempoRatio > 0.0)
    {
        if (! wrapped)
        {
            startNotesBetween (positionStart, positionEnd, positionStart, tempoRatio, 0, numSamples);
        }
        else
        {
            const int wrapSample = (int) std::lround ((loopEnd - positionStart) / tempoRatio * sampleRate);
            startNotesBetween (positionStart, loopEnd, positionStart, tempoRatio, 0, numSamples);
            nextNote = firstNoteAtOrAfter (loopStart);
            startNotesBetween (loopStart, positionEnd, loopStart, tempoRatio, wrapSample, numSamples);
        }
    }
    lastPosition = positionEnd;

    // Notes sent to the instrument: their note-off when they end in this block.
    for (int i = heldCount - 1; i >= 0; --i)
    {
        auto& h = held[(size_t) i];
        if (h.samplesLeft < numSamples)
            noteOff (i, (int) std::max ((int64_t) 0, h.samplesLeft));
        else
            h.samplesLeft -= numSamples;
    }

    // The strings: each one is a delay line fed back through a low-pass (the string's loss of
    // high frequencies) and an allpass (exact tuning). Heard through a pickup: the difference of
    // two points of the loop, then the pickup's own roll-off and a DC blocker.
    // Relative to the player's guitar (lot 26): a gain of 1 gives the guide's notes the attack level of
    // the notes the player picks. Recorded notes come at an attack level of 1, the strings at synthAttackRms.
    const float target = gain.load (std::memory_order_relaxed) * reference;
    const float sampleGain = target;
    const float g = target / synthAttackRms;
    // Switched off (0 %): what rings fades out within 10 ms, then the voices stop (a real silence).
    const float fadeFrom = fade;
    const float fadeTo = enabled.load (std::memory_order_relaxed) ? 1.0f
                         : std::max (0.0f, fade - (float) (numSamples / (0.01 * sampleRate)));
    const float fadeStep = (fadeTo - fadeFrom) / (float) std::max (1, numSamples);
    for (auto& v : voices)
    {
        if (! v.active)
            continue;
        if (v.sample != nullptr)
        {
            // A recorded note, read at the speed that gives the wanted pitch (linear interpolation:
            // the guitar's spectrum is well under the Nyquist limit of the shifts used).
            const float* data = v.sample->data.data();
            const auto length = (double) v.sample->data.size() - 1.0;
            float peak = 0.0f;
            for (int i = v.delay; i < numSamples; ++i)
            {
                if (v.readPosition >= length)
                {
                    v.envelope = 0.0f;
                    break;
                }
                const auto at = (size_t) v.readPosition;
                const float fraction = (float) (v.readPosition - (double) at);
                const float out = data[at] + fraction * (data[at + 1] - data[at]);
                v.readPosition += v.step;
                if (v.samplesLeft > 0)
                    --v.samplesLeft;
                else
                    v.envelope *= sampleRelease;
                const float sample = sampleGain * v.velocity * v.envelope * out * (fadeFrom + fadeStep * (float) i);
                for (int ch = 0; ch < numOutputs; ++ch)
                    if (outputs[ch] != nullptr)
                        outputs[ch][i] += sample;
                peak = std::max (peak, std::abs (v.envelope * out));
            }
            v.delay = 0;
            v.level = peak;
            if (v.envelope < 1.0e-3f || v.readPosition >= length)
            {
                v.active = false;
                v.sample = nullptr;
            }
            continue;
        }
        float peak = 0.0f;
        for (int i = v.delay; i < numSamples; ++i)
        {
            const float out = v.line[(size_t) v.index];
            int tapIndex = v.index + v.pickupTap;
            if (tapIndex >= v.length)
                tapIndex -= v.length;
            const float picked = out - v.line[(size_t) tapIndex];

            const float filtered = (1.0f - v.brightness) * out + v.brightness * v.previous;
            v.previous = out;
            const float tuned = v.allpassCoefficient * filtered + v.allpassIn - v.allpassCoefficient * v.allpassOut;
            v.allpassIn = filtered;
            v.allpassOut = tuned;
            v.line[(size_t) v.index] = (v.samplesLeft > 0 ? v.loss : releaseLoss) * tuned;
            if (++v.index >= v.length)
                v.index = 0;
            if (v.samplesLeft > 0)
                --v.samplesLeft;

            v.toneState += toneCoefficient * (picked - v.toneState);
            const float blocked = v.toneState - v.dcIn + 0.995f * v.dcOut;
            v.dcIn = v.toneState;
            v.dcOut = blocked;
            const float sample = g * blocked * (fadeFrom + fadeStep * (float) i);
            for (int ch = 0; ch < numOutputs; ++ch)
                if (outputs[ch] != nullptr)
                    outputs[ch][i] += sample;
            peak = std::max (peak, std::abs (out));
        }
        v.delay = 0;
        v.level = peak;
        if (peak < silence)
            v.active = false;
    }
    fade = fadeTo;
    if (fade <= 0.0f)
        for (auto& v : voices)
        {
            v.active = false;
            v.sample = nullptr;
        }
}
} // namespace gt
