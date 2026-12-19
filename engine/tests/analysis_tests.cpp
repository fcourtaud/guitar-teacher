// Analysis of a real recording (hidden test, run by hand): which attacks the detector finds, and
// the energy envelope around them. GT_ANALYSE_WAV = the WAV; GT_ANALYSE_MIDI = expected chord
// notes ("50,57,62,66") to also judge each attack with the chord analyzer.
//   gt_engine_tests "[.analysis]"
#include "chord_analyzer.h"
#include "note_detector.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <cmath>
#include <filesystem>
#include <fstream>
#include <cstdio>
#include <cstdlib>
#include <sstream>
#include <string>
#include <vector>

namespace
{
struct Printer final : gt::EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& e) noexcept override { events.push_back (e); }
};
} // namespace

TEST_CASE ("Analyse a recording", "[.analysis]")
{
    const char* path = std::getenv ("GT_ANALYSE_WAV");
    if (path == nullptr)
        return;
    const auto audio = gt::wav::read (path);
    std::printf ("%s: %.1f s at %.0f Hz\n", path, audio.samples.size() / audio.sampleRate, audio.sampleRate);

    // Envelope: 10 ms RMS in dB, and the local maxima that rise by 6 dB or more over 60 ms.
    const int hop = audio.sampleRate / 100;
    std::vector<double> db;
    for (size_t at = 0; at + (size_t) hop <= audio.samples.size(); at += (size_t) hop)
    {
        double sum = 0.0;
        for (int i = 0; i < hop; ++i)
            sum += audio.samples[at + (size_t) i] * audio.samples[at + (size_t) i];
        db.push_back (10.0 * std::log10 (sum / hop + 1e-12));
    }
    std::printf ("Envelope rises >= 4 dB over 50 ms (candidate attacks):\n");
    double lastPrinted = -1.0;
    for (size_t i = 5; i < db.size(); ++i)
    {
        double before = 1e9;
        for (size_t k = i - 5; k < i; ++k)
            before = std::min (before, db[k]);
        if (db[i] - before >= 4.0 && db[i] > -50.0 && i * 0.01 - lastPrinted > 0.15)
        {
            std::printf ("  %6.2f s  level %6.1f dB  rise %5.1f dB\n", i * 0.01, db[i], db[i] - before);
            lastPrinted = i * 0.01;
        }
    }

    gt::NoteDetector detector;
    gt::DetectorSettings settings;
    if (const char* rise = std::getenv ("GT_ANALYSE_RISE"))
        settings.onsetRiseDb = std::stof (rise);
    detector.prepare (audio.sampleRate, settings);
    std::printf ("onsetRiseDb = %.1f\n", settings.onsetRiseDb);
    Printer sink;
    for (size_t at = 0; at + 256 <= audio.samples.size(); at += 256)
        detector.process (audio.samples.data() + at, 256, sink);
    std::printf ("Detector events:\n");
    for (const auto& e : sink.events)
        if (e.type == GT_EVENT_ONSET)
            std::printf ("  ONSET   %6.2f s  level %.3f\n", e.time_s, e.level);
        else if (e.type == GT_EVENT_NOTE_ON)
            std::printf ("  NOTE ON %6.2f s  midi %d\n", e.time_s, e.midi);

    if (const char* midiList = std::getenv ("GT_ANALYSE_MIDI"))
    {
        std::vector<int32_t> midi;
        std::stringstream m (midiList);
        for (std::string part; std::getline (m, part, ',');)
            midi.push_back (std::stoi (part));
        // The chord analyzer on 4096 samples at 24 kHz, 30 ms after each detected onset.
        gt::ChordAnalyzer analyzer;
        analyzer.prepare (24000.0);
        std::vector<float> window (gt::ChordAnalyzer::windowLength);
        const double step = audio.sampleRate / 24000.0;
        std::printf ("Chord analysis after each onset (missing bits per expected note):\n");
        for (const auto& e : sink.events)
        {
            if (e.type != GT_EVENT_ONSET)
                continue;
            const double start = (e.time_s + 0.03) * audio.sampleRate;
            for (int i = 0; i < gt::ChordAnalyzer::windowLength; ++i)
            {
                const auto at = (size_t) (start + i * step);
                window[(size_t) i] = at < audio.samples.size() ? audio.samples[at] : 0.0f;
            }
            const auto r = analyzer.analyse (window.data(), midi.data(), (int) midi.size());
            std::printf ("  %6.2f s  missing 0x%x  verifiable 0x%x  |", e.time_s, r.missingMask, r.verifiableMask);
            // Level of a few fundamentals (Goertzel on 200 ms, 50 ms after the attack), in dB.
            for (int note : { 38, 40, 45, 50, 57, 62, 66 })
            {
                const double f = 440.0 * std::pow (2.0, (note - 69) / 12.0);
                const auto from = (size_t) ((e.time_s + 0.05) * audio.sampleRate);
                const auto n = (size_t) (0.2 * audio.sampleRate);
                double s1 = 0, s2 = 0;
                const double c = 2 * std::cos (2 * 3.14159265358979 * f / audio.sampleRate);
                for (size_t i = from; i < from + n && i < audio.samples.size(); ++i)
                {
                    const double v = audio.samples[i] + c * s1 - s2;
                    s2 = s1;
                    s1 = v;
                }
                const double power = s1 * s1 + s2 * s2 - c * s1 * s2;
                std::printf (" %d:%5.1f", note, 10 * std::log10 (power / (double) (n * n) + 1e-20));
            }
            std::printf ("\n");
        }
    }
}

// Real recording of 29/11 (Rocksmith cable, ASIO, 48 kHz): an open D chord strummed 10 times
// slowly, then about 10 times at song tempo while it still rings. The attacks were missed in the
// second series with a 9 dB rise threshold; strings of one strum must also not count twice.
TEST_CASE ("Real recording: a chord strummed again while ringing is a new attack", "[detector][real]")
{
    const auto folder = std::filesystem::path (GT_TEST_AUDIO_DIR) / "real";
    const auto audio = gt::wav::read (folder / "accord-re-repete.wav");
    std::vector<double> expected;
    {
        std::ifstream csv (folder / "accord-re-repete.attacks.csv");
        std::string line;
        std::getline (csv, line);
        while (std::getline (csv, line))
            if (! line.empty())
                expected.push_back (std::stod (line));
    }

    gt::NoteDetector detector;
    detector.prepare (audio.sampleRate);
    Printer sink;
    for (size_t at = 0; at + 256 <= audio.samples.size(); at += 256)
        detector.process (audio.samples.data() + at, 256, sink);
    std::vector<double> onsets;
    for (const auto& e : sink.events)
        if (e.type == GT_EVENT_ONSET)
            onsets.push_back (e.time_s);

    int found = 0;
    for (double t : expected)
        if (std::any_of (onsets.begin(), onsets.end(), [t] (double o) { return std::abs (o - t) < 0.03; }))
            ++found;
    CHECK (found == (int) expected.size());
    CHECK (onsets.size() == expected.size()); // no attack counted twice, none invented
}
