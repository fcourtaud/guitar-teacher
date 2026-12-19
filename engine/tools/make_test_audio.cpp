// Generates the synthetic test audio set in assets/test-audio/synth/:
// guitar-like plucked notes (additive synthesis with inharmonicity, pluck position,
// per-harmonic decay and an attack noise burst) plus a CSV of the expected notes.
// Deterministic (fixed seed): re-running gives the same files.
//
// Usage: make_test_audio <output folder>
#include "wav_io.h"

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <random>
#include <string>
#include <vector>

namespace
{
constexpr double sampleRate = 48000.0;
constexpr double pi = 3.14159265358979323846;

struct Note
{
    double onset;       // seconds
    double duration;    // seconds
    int midi;
    double gain = 0.5;  // linear peak target
    double detuneCents = 0.0;
    double fundamentalGain = 1.0; // < 1: weak fundamental (low strings through a thin pickup)
    bool attack = true; // false: legato (hammer-on), no pluck noise, no amplitude restart
    std::string kind = "pluck";
};

struct Take
{
    std::string name;
    double length;
    std::vector<Note> notes;
    double noiseDb = -72.0;
};

double midiToHz (double midi) { return 440.0 * std::pow (2.0, (midi - 69.0) / 12.0); }

void render (const Note& note, std::vector<float>& out, std::mt19937& rng, double& legatoPhaseLevel)
{
    const double f0 = midiToHz (note.midi + note.detuneCents / 100.0);
    const double inharmonicity = 1.0e-4;
    const double pluckPosition = 0.18;
    std::uniform_real_distribution<double> phase (0.0, 2.0 * pi);

    struct Partial { double freq, amp, decay, phase; };
    std::vector<Partial> partials;
    for (int k = 1; k < 40; ++k)
    {
        const double fk = k * f0 * std::sqrt (1.0 + inharmonicity * k * k);
        if (fk > 0.45 * sampleRate)
            break;
        double amp = std::abs (std::sin (pi * k * pluckPosition)) / k;
        if (k == 1)
            amp *= note.fundamentalGain;
        const double decay = 1.2 + 0.6 * k + f0 / 400.0; // higher partials and notes die faster
        partials.push_back ({ fk, amp, decay, phase (rng) });
    }
    double norm = 0.0;
    for (auto& p : partials)
        norm += p.amp;

    const size_t start = (size_t) (note.onset * sampleRate);
    const size_t length = (size_t) (note.duration * sampleRate);
    const size_t release = (size_t) (0.02 * sampleRate);
    std::normal_distribution<double> noise (0.0, 1.0);
    const double startLevel = note.attack ? 1.0 : legatoPhaseLevel;

    for (size_t i = 0; i < length + release && start + i < out.size(); ++i)
    {
        const double t = (double) i / sampleRate;
        double s = 0.0;
        for (const auto& p : partials)
            s += p.amp * std::exp (-p.decay * t) * std::sin (2.0 * pi * p.freq * t + p.phase);
        s /= norm;

        const double rise = note.attack ? std::min (1.0, t / 0.002) : 1.0;
        const double fall = i < length ? 1.0 : 1.0 - (double) (i - length) / (double) release;
        double sample = note.gain * startLevel * rise * fall * s;
        if (note.attack && t < 0.006) // pick noise
            sample += note.gain * 0.25 * (1.0 - t / 0.006) * noise (rng);
        out[start + i] += (float) sample;
    }
    legatoPhaseLevel = std::exp (-(1.2 + 0.6 + f0 / 400.0) * note.duration);
}

std::vector<Take> takes()
{
    std::vector<Take> list;

    // 1. Every note from E2 to E6, isolated, varied levels and small detunes.
    {
        Take take { "chromatic_e2_e6", 0.0, {} };
        double t = 0.3;
        for (int midi = 40; midi <= 88; ++midi)
        {
            const double gain = 0.25 + 0.35 * ((midi * 7) % 10) / 10.0;
            const double detune = ((midi * 13) % 21) - 10.0; // -10..+10 cents
            take.notes.push_back ({ t, 0.55, midi, gain, detune });
            t += 0.7;
        }
        take.length = t + 0.5;
        list.push_back (take);
    }

    // 2. Low strings with a weak fundamental: the classic octave-error trap.
    {
        Take take { "low_strings_weak_fundamental", 0.0, {} };
        double t = 0.3;
        for (int round = 0; round < 2; ++round)
            for (int midi : { 40, 41, 43, 45, 47, 48, 50, 52 })
            {
                take.notes.push_back ({ t, 0.8, midi, 0.5, 0.0, round == 0 ? 0.3 : 0.15 });
                t += 1.0;
            }
        take.length = t + 0.5;
        list.push_back (take);
    }

    // 3. The same note plucked again while it still rings (eighth notes at 120 bpm).
    {
        Take take { "repeated_same_note", 0.0, {} };
        double t = 0.3;
        for (int midi : { 45, 57, 64 })
            for (int i = 0; i < 8; ++i)
            {
                take.notes.push_back ({ t, 0.25, midi, 0.45 });
                t += 0.25;
            }
        take.length = t + 0.5;
        list.push_back (take);
    }

    // 4. Fast scale: sixteenth notes at 100 bpm (150 ms), up and down two octaves of G major.
    {
        Take take { "fast_scale", 0.0, {} };
        const int scale[] { 43, 45, 47, 48, 50, 52, 54, 55, 57, 59, 60, 62, 64, 66, 67 };
        double t = 0.3;
        for (int midi : scale) { take.notes.push_back ({ t, 0.15, midi, 0.45 }); t += 0.15; }
        for (int i = (int) std::size (scale) - 2; i >= 0; --i) { take.notes.push_back ({ t, 0.15, scale[i], 0.45 }); t += 0.15; }
        take.length = t + 0.5;
        list.push_back (take);
    }

    // 5. Legato: hammer-ons and pull-offs, the second note has no new attack.
    {
        Take take { "legato", 0.0, {} };
        double t = 0.3;
        const int pairs[][2] { { 52, 54 }, { 57, 59 }, { 62, 64 }, { 67, 69 }, { 69, 67 }, { 64, 62 } };
        for (const auto& pair : pairs)
        {
            take.notes.push_back ({ t, 0.3, pair[0], 0.5 });
            Note second { t + 0.3, 0.4, pair[1], 0.5 };
            second.attack = false;
            second.kind = "legato";
            take.notes.push_back (second);
            t += 1.0;
        }
        take.length = t + 0.5;
        list.push_back (take);
    }

    // 6. Strokes for the calibration run (lot 5): one A3 45 ms after each of its 20 clicks
    //    (clicks at 0.5 s + 0.6 s * k), as a round trip of 45 ms would deliver them.
    {
        Take take { "calibration_strokes", 0.0, {} };
        for (int k = 0; k < 20; ++k)
            take.notes.push_back ({ 0.545 + 0.6 * k, 0.3, 57, 0.5 });
        take.length = 0.545 + 0.6 * 20 + 0.5;
        list.push_back (take);
    }

    // 7. Lot 6 scenario: assets/tabs/scenario-fautes.tex (120 bpm) played with one of each fault.
    //    The WAV starts with a bar of count-in (2 s): a note at song time t sounds at t + 2.
    {
        Take take { "scenario_faults", 0.0, {} };
        const double countIn = 2.0;
        const std::pair<double, int> played[] {
            { 0.00, 60 }, { 0.50, 62 },
            { 1.00, 65 },               // expected E4: wrong note (F4)
            { 1.65, 65 },               // expected F4 at 1.50: 150 ms late
            { 2.00, 67 },
            { 2.37, 69 },               // expected A4 at 2.50: 130 ms early
                                        // expected B4 at 3.00: missed
            { 3.50, 72 }, { 4.00, 72 },
            { 5.00, 62 },               // no expected note near: extra
            { 5.50, 69 },               // expected A3: exact octave, counted correct (detection rule)
            { 6.00, 55 }, { 6.50, 57 }, { 7.00, 64 },
        };
        for (const auto& [time, midi] : played)
            take.notes.push_back ({ countIn + time, 0.45, midi, 0.45 });
        take.length = countIn + 8.0;
        list.push_back (take);
    }

    // 8. Noise only: no note must be detected.
    list.push_back ({ "noise_only", 5.0, {}, -50.0 });

    return list;
}
} // namespace

int main (int argc, char** argv)
{
    if (argc < 2)
    {
        std::fprintf (stderr, "Usage: make_test_audio <output folder>\n");
        return 2;
    }
    const std::filesystem::path folder (argv[1]);
    std::filesystem::create_directories (folder);

    std::mt19937 rng (20261128);
    for (const auto& take : takes())
    {
        gt::wav::Audio audio;
        audio.sampleRate = sampleRate;
        audio.samples.assign ((size_t) (take.length * sampleRate), 0.0f);

        double legatoLevel = 1.0;
        for (const auto& note : take.notes)
            render (note, audio.samples, rng, legatoLevel);

        std::normal_distribution<double> noise (0.0, std::pow (10.0, take.noiseDb / 20.0));
        for (auto& s : audio.samples)
            s += (float) noise (rng);

        gt::wav::write ((folder / (take.name + ".wav")).string(), audio);

        std::ofstream csv (folder / (take.name + ".csv"));
        csv << "onset_s,midi,kind,cents\n";
        for (const auto& note : take.notes)
            csv << note.onset << ',' << note.midi << ',' << note.kind << ',' << note.detuneCents << '\n';

        std::printf ("%s: %zu notes, %.1f s\n", take.name.c_str(), take.notes.size(), take.length);
    }

    // Lot 7: common open chords, strummed low to high (12 ms per string), 2 s apart; then the same
    // chords with one string left out (a note with partials of its own, so it can be checked).
    // The .chords.csv files (not .csv: the detection test skips them) list the expected chords.
    {
        struct Chord { const char* name; int frets[6]; int dropString; }; // frets: strings 6 to 1, -1 muted
        const Chord chords[] {
            { "E", { 0, 2, 2, 1, 0, 0 }, 3 },   { "Em", { 0, 2, 2, 0, 0, 0 }, 5 },
            { "A", { -1, 0, 2, 2, 2, 0 }, 2 },  { "Am", { -1, 0, 2, 2, 1, 0 }, 2 },
            { "D", { -1, -1, 0, 2, 3, 2 }, 1 }, { "Dm", { -1, -1, 0, 2, 3, 1 }, 1 },
            { "G", { 3, 2, 0, 0, 0, 3 }, 5 },   { "C", { -1, 3, 2, 0, 1, 0 }, 5 },
            { "E7", { 0, 2, 0, 1, 0, 0 }, 4 },  { "A7", { -1, 0, 2, 0, 2, 0 }, 2 },
            { "D7", { -1, -1, 0, 2, 1, 2 }, 2 }, { "B7", { -1, 2, 1, 2, 0, 2 }, 4 },
        };
        const int open[6] { 40, 45, 50, 55, 59, 64 }; // strings 6 to 1

        for (bool drop : { false, true })
        {
            const std::string name = drop ? "open_chords_missing_string" : "open_chords";
            gt::wav::Audio audio;
            audio.sampleRate = sampleRate;
            // Aligned with assets/tabs/accords.tex (60 bpm, a half note per chord) after its count-in bar (4 s).
            const double spacing = 2.0, firstChord = 4.0;
            audio.samples.assign ((size_t) ((firstChord + spacing * std::size (chords) + 1.0) * sampleRate), 0.0f);
            std::ofstream csv (folder / (name + ".chords.csv"));
            csv << "id,name,time_s,midis,missing_midi\n";
            double legato = 1.0;
            for (size_t c = 0; c < std::size (chords); ++c)
            {
                const double start = firstChord + spacing * (double) c;
                std::vector<int> expected;
                int missing = -1, strum = 0;
                for (int s = 0; s < 6; ++s) // index 0 = string 6
                {
                    if (chords[c].frets[s] < 0)
                        continue;
                    const int midi = open[s] + chords[c].frets[s];
                    expected.push_back (midi);
                    const int guitarString = 6 - s;
                    if (drop && guitarString == chords[c].dropString)
                    {
                        missing = midi;
                        ++strum;
                        continue;
                    }
                    Note note { start + 0.012 * strum++, 1.8, midi, 0.22 };
                    render (note, audio.samples, rng, legato);
                }
                std::sort (expected.begin(), expected.end());
                csv << c << ',' << chords[c].name << ',' << start << ',';
                for (size_t i = 0; i < expected.size(); ++i)
                    csv << (i ? " " : "") << expected[i];
                csv << ',' << missing << '\n';
            }
            std::normal_distribution<double> noise (0.0, std::pow (10.0, -72.0 / 20.0));
            for (auto& s : audio.samples)
                s += (float) noise (rng);
            gt::wav::write (folder / (name + ".wav"), audio);
            std::printf ("%s: %zu chords\n", name.c_str(), std::size (chords));
        }
    }

    // Lot 6: what the evaluator must find on scenario_faults (song times; ids of scenario-fautes.tex).
    {
        std::ofstream expected (folder / "scenario_faults.expected.csv");
        expected << "id,time_s,midi\n";
        const std::pair<double, int> notes[] { { 0.0, 60 }, { 0.5, 62 }, { 1.0, 64 }, { 1.5, 65 }, { 2.0, 67 }, { 2.5, 69 },
                                               { 3.0, 71 }, { 3.5, 72 }, { 4.0, 72 }, { 5.5, 57 }, { 6.0, 55 }, { 6.5, 57 }, { 7.0, 64 } };
        int id = 0;
        for (const auto& [time, midi] : notes)
            expected << id++ << ',' << time << ',' << midi << '\n';

        std::ofstream results (folder / "scenario_faults.results.csv");
        results << "id,result,offset_ms\n"; // result: correct, wrong, timing, missed, extra (id -1)
        results << "0,correct,0\n1,correct,0\n2,wrong,0\n3,timing,150\n4,correct,0\n5,timing,-130\n6,missed,0\n"
                   "7,correct,0\n8,correct,0\n-1,extra,0\n9,correct,0\n10,correct,0\n11,correct,0\n12,correct,0\n";
    }
    return 0;
}
