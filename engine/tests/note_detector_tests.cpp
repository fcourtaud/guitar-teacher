// Note detection tests: pure tones for accuracy, then the WAV sets of assets/test-audio
// (synthetic now, real recordings later) against their CSV of expected notes.
#include "note_detector.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>
#include <catch2/generators/catch_generators.hpp>
#include <catch2/generators/catch_generators_range.hpp>

#include <chrono>
#include <cmath>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

namespace
{
constexpr double pi = 3.14159265358979323846;

struct Collector final : gt::EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& event) noexcept override { events.push_back (event); }

    std::vector<GtEvent> of (int type) const
    {
        std::vector<GtEvent> out;
        for (const auto& e : events)
            if (e.type == type)
                out.push_back (e);
        return out;
    }
};

std::vector<GtEvent> run (const std::vector<float>& samples, double sampleRate, Collector& sink, int block = 256)
{
    gt::NoteDetector detector;
    detector.prepare (sampleRate);
    for (size_t at = 0; at < samples.size(); at += (size_t) block)
        detector.process (samples.data() + at, (int) std::min<size_t> ((size_t) block, samples.size() - at), sink);
    return sink.of (GT_EVENT_NOTE_ON);
}

double midiToHz (double midi) { return 440.0 * std::pow (2.0, (midi - 69.0) / 12.0); }

struct Expected
{
    double onset;
    int midi;
    std::string kind;
    double cents = 0.0; // tuning offset of the played note (optional CSV column)
};

std::vector<Expected> readCsv (const std::filesystem::path& path)
{
    std::vector<Expected> notes;
    std::ifstream in (path);
    std::string line;
    std::getline (in, line); // header
    while (std::getline (in, line))
    {
        std::stringstream fields (line);
        std::string onset, midi, kind, cents;
        std::getline (fields, onset, ',');
        std::getline (fields, midi, ',');
        std::getline (fields, kind, ',');
        std::getline (fields, cents, ',');
        if (! midi.empty())
            notes.push_back ({ std::stod (onset), std::stoi (midi), kind, cents.empty() ? 0.0 : std::stod (cents) });
    }
    return notes;
}

struct Score
{
    int expected = 0, found = 0, octaveErrors = 0, wrongNotes = 0, extra = 0, tuned = 0;
    double worstTimingMs = 0.0, totalCentsError = 0.0, worstCentsError = 0.0;
    std::string details;
};

// Each expected note must be matched by one NoteOn of the same pitch whose time lies within
// the tolerance (attacks: 30 ms; legato notes have no attack to lock onto: 60 ms).
Score score (const std::vector<Expected>& expected, const std::vector<GtEvent>& detected)
{
    Score s;
    s.expected = (int) expected.size();
    std::vector<bool> used (detected.size(), false);
    for (const auto& note : expected)
    {
        const double tolerance = note.kind == "legato" ? 0.06 : 0.03;
        int match = -1, near = -1;
        for (size_t i = 0; i < detected.size(); ++i)
        {
            if (used[i] || std::abs (detected[i].time_s - note.onset) > tolerance)
                continue;
            if (detected[i].midi == note.midi) { match = (int) i; break; }
            if (near < 0) near = (int) i;
        }
        if (match >= 0)
        {
            used[(size_t) match] = true;
            ++s.found;
            s.worstTimingMs = std::max (s.worstTimingMs, 1000.0 * std::abs (detected[(size_t) match].time_s - note.onset));
            // Legato NoteOns, and notes attacked while the previous one still sounds, are measured
            // on windows holding both notes: flagged approximate, their cents are not judged.
            if (note.kind != "legato" && (detected[(size_t) match].flags & GT_NOTE_PITCH_APPROXIMATE) == 0)
            {
                const double centsError = std::abs (detected[(size_t) match].cents - note.cents);
                s.totalCentsError += centsError;
                s.worstCentsError = std::max (s.worstCentsError, centsError);
                ++s.tuned;
            }
        }
        else if (near >= 0)
        {
            used[(size_t) near] = true;
            const int diff = detected[(size_t) near].midi - note.midi;
            (std::abs (diff) % 12 == 0 ? s.octaveErrors : s.wrongNotes)++;
            s.details += "  " + std::to_string (note.onset) + "s expected " + std::to_string (note.midi)
                       + " got " + std::to_string (detected[(size_t) near].midi) + "\n";
        }
        else
        {
            s.details += "  " + std::to_string (note.onset) + "s expected " + std::to_string (note.midi) + " missed\n";
        }
    }
    for (size_t i = 0; i < detected.size(); ++i)
        if (! used[i])
        {
            ++s.extra;
            s.details += "  extra " + std::to_string (detected[i].midi) + " at " + std::to_string (detected[i].time_s) + "s\n";
        }
    return s;
}
} // namespace

TEST_CASE("YIN finds the pitch of harmonic tones within 3 cents up to E5 and 5 cents up to E6", "[detector]")
{
    const int midi = GENERATE (range (40, 89, 4));
    const double sampleRate = GENERATE (44100.0, 48000.0);

    gt::NoteDetector detector;
    detector.prepare (sampleRate);
    const double fs = detector.analysisSampleRate();
    std::vector<float> window ((size_t) detector.analysisWindowLength());
    const double f0 = midiToHz (midi);
    for (size_t i = 0; i < window.size(); ++i)
    {
        const double t = i / fs;
        window[i] = (float) (0.3 * std::sin (2 * pi * f0 * t) + 0.5 * std::sin (2 * pi * 2 * f0 * t + 1.0)
                             + 0.2 * std::sin (2 * pi * 3 * f0 * t + 2.0));
    }

    const auto frame = detector.estimatePitch (window.data());
    INFO("midi " << midi << " at " << sampleRate);
    REQUIRE(frame.voiced);
    CHECK(std::abs (1200.0 * std::log2 (frame.frequency / f0)) < (midi <= 76 ? 3.0 : 5.0));
}

TEST_CASE("A held note gives one NoteOn at its attack and a NoteOff at its end", "[detector]")
{
    const double sampleRate = 48000.0;
    std::vector<float> samples ((size_t) (1.5 * sampleRate), 0.0f);
    const double f0 = midiToHz (57); // A3
    for (size_t i = (size_t) (0.5 * sampleRate); i < (size_t) (1.2 * sampleRate); ++i)
    {
        const double t = i / sampleRate - 0.5;
        samples[i] = (float) (0.4 * std::exp (-2.0 * t) * (std::sin (2 * pi * f0 * t) + 0.5 * std::sin (4 * pi * f0 * t)));
    }

    Collector sink;
    const auto notes = run (samples, sampleRate, sink);
    REQUIRE(notes.size() == 1);
    CHECK(notes[0].midi == 57);
    CHECK(std::abs (notes[0].time_s - 0.5) < 0.01);
    CHECK(std::abs (notes[0].cents) < 5.0f);

    const auto offs = sink.of (GT_EVENT_NOTE_OFF);
    REQUIRE(offs.size() == 1);
    CHECK(offs[0].time_s > 1.15);
    CHECK(offs[0].time_s < 1.3);
    CHECK_FALSE(sink.of (GT_EVENT_PITCH).empty());
}

TEST_CASE("Below drop D, the lowest string is found once the detector searches lower", "[detector]")
{
    // C2 (65.4 Hz, drop C): under the default 70 Hz the period is out of reach.
    const double sampleRate = 48000.0;
    std::vector<float> samples ((size_t) (1.5 * sampleRate), 0.0f);
    const double f0 = midiToHz (36);
    for (size_t i = (size_t) (0.5 * sampleRate); i < (size_t) (1.4 * sampleRate); ++i)
    {
        const double t = i / sampleRate - 0.5;
        samples[i] = (float) (0.4 * std::exp (-1.5 * t)
                              * (std::sin (2 * pi * f0 * t) + 0.6 * std::sin (4 * pi * f0 * t) + 0.3 * std::sin (6 * pi * f0 * t)));
    }

    // Asked before the device starts (the tuner opens first): kept through prepare().
    gt::NoteDetector detector;
    detector.setLowestFrequency (61.7f); // a semitone under C2
    detector.prepare (sampleRate);
    Collector sink;
    for (size_t at = 0; at + 256 <= samples.size(); at += 256)
        detector.process (samples.data() + at, 256, sink);
    const auto notes = sink.of (GT_EVENT_NOTE_ON);
    REQUIRE(notes.size() == 1);
    CHECK(notes[0].midi == 36);
    CHECK(std::abs (notes[0].cents) < 5.0f);
}

TEST_CASE("Silence and low noise produce no event at all", "[detector]")
{
    std::vector<float> samples (48000 * 2);
    uint32_t seed = 1;
    for (auto& s : samples)
    {
        seed = seed * 1664525u + 1013904223u;
        s = ((float) (seed >> 8) / 16777216.0f - 0.5f) * 0.004f; // about -60 dBFS
    }
    Collector sink;
    run (samples, 48000.0, sink);
    CHECK(sink.events.empty());
}

TEST_CASE("Detector CPU cost per second of audio", "[detector][perf]")
{
    std::vector<float> samples (48000 * 10);
    for (size_t i = 0; i < samples.size(); ++i)
        samples[i] = (float) (0.3 * std::sin (2 * pi * 110.0 * i / 48000.0));
    Collector sink;
    const auto start = std::chrono::steady_clock::now();
    run (samples, 48000.0, sink);
    const double seconds = std::chrono::duration<double> (std::chrono::steady_clock::now() - start).count();
    std::printf ("Detector: %.1f ms of CPU per second of audio (%.1f %% of one core)\n", seconds * 100.0, seconds * 10.0);
#ifdef NDEBUG
    CHECK(seconds / 10.0 < 0.10); // Release: well under 10 % of one core
#endif
}

// Diagnostic, not run by default: gt_engine_tests "[.trace]" with GT_TRACE_FILE, GT_TRACE_FROM, GT_TRACE_TO.
TEST_CASE("Trace detector events of one file", "[.trace]")
{
    const char* file = std::getenv ("GT_TRACE_FILE");
    REQUIRE(file != nullptr);
    const double from = std::atof (std::getenv ("GT_TRACE_FROM") ? std::getenv ("GT_TRACE_FROM") : "0");
    const double to = std::atof (std::getenv ("GT_TRACE_TO") ? std::getenv ("GT_TRACE_TO") : "1e9");
    const auto audio = gt::wav::read (file);
    Collector sink;
    run (audio.samples, audio.sampleRate, sink);
    for (const auto& e : sink.events)
        if (e.time_s >= from && e.time_s <= to)
            std::printf ("%.3f %s midi=%d f=%.1f cents=%.1f level=%.3f\n", e.time_s,
                         e.type == GT_EVENT_NOTE_ON ? "ON " : e.type == GT_EVENT_NOTE_OFF ? "OFF" : "pitch",
                         e.midi, e.frequency_hz, e.cents, e.level);
}

TEST_CASE("Detection on the WAV sets of assets/test-audio meets the lot 2 criteria", "[detector][wav]")
{
    const std::filesystem::path root (GT_TEST_AUDIO_DIR);
    std::vector<std::filesystem::path> files;
    for (const auto& entry : std::filesystem::recursive_directory_iterator (root))
        if (entry.path().extension() == ".wav" && std::filesystem::exists (std::filesystem::path (entry.path()).replace_extension (".csv")))
            files.push_back (entry.path());
    std::sort (files.begin(), files.end());
    REQUIRE_FALSE(files.empty());

    // As recorded with 256-sample blocks, then 14 dB quieter with 1024-sample blocks.
    const auto variant = GENERATE (std::pair { 1.0f, 256 }, std::pair { 0.2f, 1024 });
    std::printf ("--- gain %.2f, blocks of %d\n", variant.first, variant.second);

    Score total;
    for (const auto& file : files)
    {
        auto audio = gt::wav::read (file.string());
        for (auto& s : audio.samples)
            s *= variant.first;
        const auto expected = readCsv (std::filesystem::path (file).replace_extension (".csv"));
        Collector sink;
        const auto detected = run (audio.samples, audio.sampleRate, sink, variant.second);
        const auto s = score (expected, detected);

        std::printf ("%-36s %3d/%3d found, %d octave, %d wrong, %d extra, worst timing %.1f ms, cents error mean %.1f max %.1f\n",
                     file.filename().string().c_str(), s.found, s.expected, s.octaveErrors, s.wrongNotes, s.extra, s.worstTimingMs,
                     s.totalCentsError / std::max (1, s.tuned), s.worstCentsError);
        if (! s.details.empty())
            std::printf ("%s", s.details.c_str());

        INFO(file.filename().string());
        const bool lowStrings = file.filename().string().find ("low_strings") != std::string::npos;
        if (lowStrings)
            CHECK(s.octaveErrors == 0);
        if (s.expected == 0)
            CHECK(detected.empty());
        if (s.tuned > 0) // tuner accuracy on attacked notes: the NoteOn cents follow the played tuning
        {
            CHECK(s.totalCentsError / s.tuned < 2.0);
            CHECK(s.worstCentsError < 6.0);
        }

        total.expected += s.expected;
        total.found += s.found;
        total.extra += s.extra;
        total.octaveErrors += s.octaveErrors;
    }

    std::printf ("TOTAL %d/%d found (%.1f %%), %d extra\n", total.found, total.expected,
                 100.0 * total.found / std::max (1, total.expected), total.extra);
    CHECK(total.found >= 0.95 * total.expected);
    CHECK(total.extra <= 0.05 * total.expected);
}
