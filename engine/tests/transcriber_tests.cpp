// Lot 11: free transcription of a recording (tablature draft). Single notes must stay single (no
// octave or twelfth ghosts), chords should give their notes.
#include "transcriber.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <set>
#include <sstream>
#include <string>
#include <vector>

namespace
{
const auto audioDir = std::filesystem::path (GT_TEST_AUDIO_DIR);

struct Expected
{
    double time;
    std::vector<int> midi;
};

// Single-note CSV (onset_s,midi,kind,...) or chord CSV (id,name,time_s,midis,missing_midi).
std::vector<Expected> readCsv (const std::filesystem::path& path, bool chords)
{
    std::vector<Expected> list;
    std::ifstream csv (path);
    std::string line;
    std::getline (csv, line);
    while (std::getline (csv, line))
    {
        if (line.empty())
            continue;
        std::vector<std::string> cells;
        std::stringstream s (line);
        for (std::string cell; std::getline (s, cell, ',');)
            cells.push_back (cell);
        Expected e;
        if (chords)
        {
            e.time = std::stod (cells[2]);
            std::stringstream m (cells[3]);
            for (int v; m >> v;)
                e.midi.push_back (v);
            const int missing = std::stoi (cells[4]);
            e.midi.erase (std::remove (e.midi.begin(), e.midi.end(), missing), e.midi.end());
        }
        else
        {
            e.time = std::stod (cells[0]);
            e.midi.push_back (std::stoi (cells[1]));
        }
        list.push_back (e);
    }
    return list;
}

std::vector<gt::Transcriber::Note> transcribe (const std::filesystem::path& wav)
{
    const auto audio = gt::wav::read (wav);
    return gt::Transcriber::transcribe (audio.samples.data(), audio.samples.size(), audio.sampleRate);
}

std::set<int> notesNear (const std::vector<gt::Transcriber::Note>& notes, double time, double margin)
{
    std::set<int> found;
    for (const auto& n : notes)
        if (std::abs (n.time - time) <= margin)
            found.insert (n.midi);
    return found;
}

void print (const char* name, const std::vector<gt::Transcriber::Note>& notes)
{
    std::printf ("%s: %d notes\n", name, (int) notes.size());
    for (const auto& n : notes)
        std::printf ("  %7.3f s  %5.2f s  midi %d\n", n.time, n.duration, n.midi);
}
} // namespace

TEST_CASE ("Transcription diagnostic", "[.transcription]")
{
    for (const char* name : { "chromatic_e2_e6", "fast_scale", "legato", "repeated_same_note", "low_strings_weak_fundamental",
                              "open_chords", "open_chords_missing_string" })
        print (name, transcribe (audioDir / "synth" / (std::string (name) + ".wav")));
    print ("accord-re-repete", transcribe (audioDir / "real" / "accord-re-repete.wav"));
    if (const char* extra = std::getenv ("GT_TRANSCRIBE_WAV")) // any take, by hand
        print (extra, transcribe (std::filesystem::path (extra)));
}

TEST_CASE ("Transcription: single notes stay single notes", "[transcription][wav]")
{
    for (const char* name : { "chromatic_e2_e6", "fast_scale", "legato", "repeated_same_note", "low_strings_weak_fundamental" })
    {
        INFO (name);
        const auto expected = readCsv (audioDir / "synth" / (std::string (name) + ".csv"), false);
        const auto notes = transcribe (audioDir / "synth" / (std::string (name) + ".wav"));
        int found = 0;
        for (const auto& e : expected)
        {
            const auto near = notesNear (notes, e.time, 0.05);
            if (near.count (e.midi[0]) == 1)
                ++found;
        }
        CHECK (found == (int) expected.size());
        CHECK (notes.size() == expected.size()); // nothing added: no ghost note, no attack counted twice
    }
}

TEST_CASE ("Transcription: nothing in noise", "[transcription][wav]")
{
    CHECK (transcribe (audioDir / "synth" / "noise_only.wav").empty());
}

TEST_CASE ("Transcription: open chords give their notes", "[transcription][wav]")
{
    for (const char* name : { "open_chords", "open_chords_missing_string" })
    {
        INFO (name);
        const auto expected = readCsv (audioDir / "synth" / (std::string (name) + ".chords.csv"), true);
        const auto notes = transcribe (audioDir / "synth" / (std::string (name) + ".wav"));
        int expectedNotes = 0, foundNotes = 0, extra = 0;
        for (const auto& e : expected)
        {
            const auto near = notesNear (notes, e.time, 0.05);
            expectedNotes += (int) e.midi.size();
            for (int m : e.midi)
                foundNotes += (int) near.count (m);
            for (int m : near)
                extra += std::find (e.midi.begin(), e.midi.end(), m) == e.midi.end() ? 1 : 0;
        }
        std::printf ("%s: %d of %d chord notes found, %d extra\n", name, foundNotes, expectedNotes, extra);
        CHECK (foundNotes >= expectedNotes * 7 / 10);
        CHECK (extra <= expectedNotes / 10);
    }
}

TEST_CASE ("Transcription: the real open D chord", "[transcription][real]")
{
    // The take of 29/11: A3, D4, F#4 sound (the open D string does not).
    const auto folder = audioDir / "real";
    std::vector<double> attacks;
    {
        std::ifstream csv (folder / "accord-re-repete.attacks.csv");
        std::string line;
        std::getline (csv, line);
        while (std::getline (csv, line))
            if (! line.empty())
                attacks.push_back (std::stod (line));
    }
    const auto notes = transcribe (folder / "accord-re-repete.wav");
    int complete = 0;
    for (double t : attacks)
    {
        const auto near = notesNear (notes, t, 0.05);
        if (near.count (57) && near.count (62) && near.count (66))
            ++complete;
    }
    std::printf ("accord-re-repete: %d of %d attacks give A3 D4 F#4\n", complete, (int) attacks.size());
    CHECK (complete >= (int) attacks.size() * 8 / 10);
}

#include "audio_callback.h"

// The recording is placed on the song by one pair (recorded sample, song position), taken from
// the first block recorded while the song plays: the count-in starts at -1 bar.
TEST_CASE ("Recording anchor: recorded samples map onto song positions", "[transcription]")
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    std::vector<float> record (48000 * 4, 0.0f), input (256, 0.0f), out (256);
    callback.setRecordBuffer (record.data(), (int64_t) record.size());
    const float* in[] { input.data() };
    float* outs[] { out.data() };
    const auto run = [&] (int blocks)
    {
        for (int b = 0; b < blocks; ++b)
            callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
    };

    gt::AudioCallback::RecordAnchor anchor;
    run (10); // recording before the song starts
    CHECK_FALSE (callback.recordAnchor (anchor));

    callback.getTransport().send (gt::Transport::Command::Tempo, 0.5);
    callback.getTransport().send (gt::Transport::Command::Seek, -2.0);
    callback.getTransport().send (gt::Transport::Command::Play);
    run (100);
    REQUIRE (callback.recordAnchor (anchor));
    CHECK (anchor.sample == 10 * 256);
    CHECK (std::abs (anchor.position - (-2.0)) < 1e-9);
    CHECK (anchor.tempoRatio == 0.5);

    // The last recorded sample, mapped through the anchor, is where the transport is now.
    const auto recorded = callback.recordedSamples();
    const double mapped = anchor.position + (double) (recorded - anchor.sample) / 48000.0 * anchor.tempoRatio;
    CHECK (std::abs (mapped - callback.getTransport().position()) < 1e-6);

    // A new recording forgets the previous place.
    callback.setRecordBuffer (record.data(), (int64_t) record.size());
    CHECK_FALSE (callback.recordAnchor (anchor));
}

TEST_CASE ("gt_transcribe_wav: counts first, then fills the notes", "[transcription][api]")
{
    const auto path = (audioDir / "synth" / "legato.wav").string();
    const int count = gt_transcribe_wav (path.c_str(), nullptr, 0);
    REQUIRE (count == 12);
    std::vector<GtHeardNote> notes ((size_t) count);
    CHECK (gt_transcribe_wav (path.c_str(), notes.data(), count) == count);
    CHECK (notes[0].midi == 52);
    CHECK (std::abs (notes[0].time_s - 0.3) < 0.03);
    CHECK (gt_transcribe_wav ("missing.wav", notes.data(), count) == GT_ERR_INVALID_ARGUMENT);
}

namespace
{
// A plucked string: harmonics shaped by the pick position, each decaying faster than the last.
void pluck (std::vector<float>& out, double rate, double start, double seconds, int midi, double gain)
{
    const double f0 = 440.0 * std::pow (2.0, (midi - 69) / 12.0);
    const auto first = (size_t) (start * rate);
    for (int k = 1; k <= 12 && k * f0 < 0.45 * rate; ++k)
    {
        const double amp = gain * std::abs (std::sin (3.14159265358979 * k * 0.18)) / k;
        const double decay = 1.0 + 0.5 * k;
        for (size_t i = 0; i < (size_t) (seconds * rate) && first + i < out.size(); ++i)
        {
            const double t = (double) i / rate;
            out[first + i] += (float) (amp * std::exp (-decay * t) * std::sin (2 * 3.14159265358979 * k * f0 * t));
        }
    }
}
} // namespace

TEST_CASE ("Transcription: an arpeggio left ringing stays single notes", "[transcription]")
{
    // A minor arpeggio, let ring: each string still sounds when the next one is struck.
    constexpr double rate = 48000.0;
    const int notes[] { 45, 52, 57, 60, 64, 60, 57, 52 };
    std::vector<float> audio ((size_t) (rate * 6.5), 0.0f);
    for (int i = 0; i < 8; ++i)
        pluck (audio, rate, 0.5 + 0.5 * i, 2.5, notes[i], 0.25);
    const auto heard = gt::Transcriber::transcribe (audio.data(), audio.size(), rate);
    print ("arpeggio", heard);
    for (int i = 0; i < 8; ++i)
    {
        INFO ("attack " << i);
        const auto near = notesNear (heard, 0.5 + 0.5 * i, 0.05);
        CHECK (near == std::set<int> { notes[i] });
    }
}
