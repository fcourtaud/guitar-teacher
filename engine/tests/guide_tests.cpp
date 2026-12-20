#include "guide.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <cmath>
#include <vector>

using Catch::Approx;

namespace
{
constexpr double rate = 48000.0;

// Plays the guide from position 0 for the given seconds of audio, in blocks, and returns the output.
std::vector<float> render (gt::Guide& guide, double seconds, double tempo = 1.0, int block = 256,
                           double stopAfter = 1e9)
{
    std::vector<float> all;
    std::vector<float> out ((size_t) block);
    double position = 0.0;
    for (double t = 0.0; t < seconds; t += block / rate)
    {
        std::fill (out.begin(), out.end(), 0.0f);
        float* outs[] { out.data() };
        const bool playing = t < stopAfter;
        const double end = playing ? position + block / rate * tempo : position;
        guide.process (outs, 1, block, position, end, tempo, playing, false, 0.0, 0.0);
        position = end;
        all.insert (all.end(), out.begin(), out.end());
    }
    return all;
}

int firstSound (const std::vector<float>& samples)
{
    for (size_t i = 0; i < samples.size(); ++i)
        if (std::abs (samples[i]) > 1e-6f)
            return (int) i;
    return -1;
}

// Strongest period between 2 ms and 20 ms (autocorrelation), in samples.
double period (const std::vector<float>& s, int from, int length)
{
    int best = 0;
    double bestScore = -1.0;
    for (int lag = (int) (0.002 * rate); lag < (int) (0.02 * rate); ++lag)
    {
        double score = 0.0;
        for (int i = from; i < from + length; ++i)
            score += s[(size_t) i] * s[(size_t) (i + lag)];
        if (score > bestScore)
        {
            bestScore = score;
            best = lag;
        }
    }
    return best;
}
} // namespace

TEST_CASE ("Guide: a note starts at its exact sample and follows the tempo", "[guide]")
{
    const gt::Guide::Note notes[] { { 0.5, 0.5, 57 } };
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (notes, 1);
    guide.setEnabled (true);

    auto normal = render (guide, 1.0);
    CHECK (firstSound (normal) == Approx (0.5 * rate).margin (1));

    gt::Guide slow;
    slow.prepare (rate);
    slow.setNotes (notes, 1);
    slow.setEnabled (true);
    auto half = render (slow, 1.5, 0.5);
    CHECK (firstSound (half) == Approx (1.0 * rate).margin (1)); // half speed: one second of audio
}

TEST_CASE ("Guide: the string is in tune", "[guide]")
{
    const gt::Guide::Note notes[] { { 0.0, 2.0, 57 } }; // A3, 220 Hz
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (notes, 1);
    guide.setEnabled (true);
    auto out = render (guide, 0.6);

    const double hz = rate / period (out, (int) (0.1 * rate), 4096);
    CHECK (hz == Approx (220.0).epsilon (0.01));
}

TEST_CASE ("Guide: silent when off, and notes already passed are not replayed", "[guide]")
{
    const gt::Guide::Note notes[] { { 0.1, 0.2, 64 }, { 0.6, 0.2, 64 } };
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (notes, 2);

    auto first = render (guide, 0.3);
    CHECK (firstSound (first) == -1);
}

TEST_CASE ("Guide: a chord is strummed down, lowest string first", "[guide]")
{
    std::vector<gt::Guide::Note> notes { { 1.0, 0.5, 66 }, { 1.0, 0.5, 50 }, { 1.0, 0.5, 57 }, { 1.005, 0.2, 40 } };
    gt::Guide::strum (notes, 0.01);
    REQUIRE (notes.size() == 4);
    // The chord at 1.0: D3, A3, F#4, 10 ms apart; the single note just after stays where it is.
    CHECK (notes[0].midi == 50);
    CHECK (notes[0].time == Approx (1.0));
    CHECK (notes[1].midi == 40);
    CHECK (notes[1].time == Approx (1.005));
    CHECK (notes[2].midi == 57);
    CHECK (notes[2].time == Approx (1.01));
    CHECK (notes[3].midi == 66);
    CHECK (notes[3].time == Approx (1.02));
    CHECK (notes[3].duration == Approx (0.48));
}

TEST_CASE ("Guide: stopping the song damps the strings", "[guide]")
{
    const gt::Guide::Note notes[] { { 0.0, 4.0, 45 } };
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (notes, 1);
    guide.setEnabled (true);
    auto out = render (guide, 1.5, 1.0, 256, 0.5);

    float tail = 0.0f;
    for (size_t i = (size_t) (1.3 * rate); i < out.size(); ++i)
        tail = std::max (tail, std::abs (out[i]));
    CHECK (tail < 1e-4f);
    CHECK (guide.activeVoices() == 0);
}

TEST_CASE ("Guide: a recorded note plays at its pitch and is shifted for the notes near it", "[guide]")
{
    // A "recording" of A2 (110 Hz) at 44.1 kHz: the guide reads it at the device rate.
    gt::Guide::Sample a2;
    a2.midi = 45;
    a2.rate = 44100.0;
    for (int i = 0; i < (int) (2.0 * a2.rate); ++i)
        a2.data.push_back ((float) (std::exp (-1.0 * i / a2.rate) * std::sin (2.0 * 3.14159265358979 * 110.0 * i / a2.rate)));

    const auto periodOf = [&] (int midi, bool withSample)
    {
        const gt::Guide::Note notes[] { { 0.0, 1.0, midi } };
        gt::Guide guide;
        guide.prepare (rate);
        guide.setNotes (notes, 1);
        if (withSample)
            guide.setSamples (&a2, 1);
        guide.setEnabled (true);
        const auto out = render (guide, 0.6);
        return period (out, (int) (0.1 * rate), (int) (0.2 * rate));
    };

    CHECK (periodOf (45, true) == Approx (rate / 110.0).margin (1.0));
    CHECK (periodOf (47, true) == Approx (rate / 123.47).margin (1.0)); // B2: read faster
    // A sine has no upper partials: a synthesized string sounds different, but at the same pitch.
    CHECK (periodOf (45, false) == Approx (rate / 110.0).margin (1.0));

    // Too far from A2 (an octave up): the synthesized string, at its own pitch.
    const gt::Guide::Note far[] { { 0.0, 1.0, 57 } };
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (far, 1);
    guide.setSamples (&a2, 1);
    guide.setEnabled (true);
    const auto out = render (guide, 0.6);
    CHECK (period (out, (int) (0.1 * rate), (int) (0.2 * rate)) == Approx (rate / 220.0).margin (1.0));
}

TEST_CASE ("Guide: replacing the recorded notes stops the voices reading the old ones", "[guide]")
{
    gt::Guide::Sample a2;
    a2.midi = 45;
    a2.data.assign ((size_t) rate, 0.5f);
    const gt::Guide::Note notes[] { { 0.0, 1.0, 45 } };
    gt::Guide guide;
    guide.prepare (rate);
    guide.setNotes (notes, 1);
    guide.setSamples (&a2, 1);
    guide.setEnabled (true);
    std::vector<float> out (256);
    float* outs[] { out.data() };
    guide.process (outs, 1, 256, 0.0, 256 / rate, 1.0, true, false, 0.0, 0.0);
    CHECK (guide.activeVoices() == 1);

    guide.setSamples (nullptr, 0);
    guide.process (outs, 1, 256, 256 / rate, 512 / rate, 1.0, true, false, 0.0, 0.0);
    CHECK (guide.activeVoices() == 0);
}

namespace
{
struct MidiEvent
{
    int64_t sample;
    bool on;
    int midi;
};

// Plays the guide with an instrument (MIDI output) and collects its MIDI, in song samples.
std::vector<MidiEvent> renderMidi (gt::Guide& guide, double seconds, double stopAfter = 1e9, int block = 256)
{
    std::vector<MidiEvent> events;
    std::vector<float> out ((size_t) block);
    double position = 0.0;
    int64_t at = 0;
    for (double t = 0.0; t < seconds; t += block / rate, at += block)
    {
        float* outs[] { out.data() };
        const bool playing = t < stopAfter;
        const double end = playing ? position + block / rate : position;
        guide.process (outs, 1, block, position, end, 1.0, playing, false, 0.0, 0.0);
        position = end;
        for (const auto metadata : guide.midiBlock())
        {
            const auto m = metadata.getMessage();
            if (m.isNoteOnOrOff())
                events.push_back ({ at + metadata.samplePosition, m.isNoteOn(), m.getNoteNumber() });
        }
        CHECK(std::all_of (out.begin(), out.end(), [] (float s) { return s == 0.0f; })); // no voice of its own
    }
    return events;
}
} // namespace

TEST_CASE("Guide with an instrument: each note is a MIDI note-on at its sample and a note-off at its end", "[guide]")
{
    gt::Guide guide;
    guide.prepare (rate);
    guide.setEnabled (true);
    guide.setMidiOutput (true);
    // G#2, then C#2 (below the instrument's E2: played an octave up), then G#2 again while held.
    std::vector<gt::Guide::Note> notes { { 0.1, 0.5, 44 }, { 0.3, 0.2, 37 }, { 0.4, 0.3, 44 } };
    guide.setNotes (notes.data(), (int) notes.size());

    const auto events = renderMidi (guide, 1.0);

    const std::vector<MidiEvent> expected {
        { 4800, true, 44 },  // 0.1 s
        { 14400, true, 49 }, // 0.3 s: C#3
        { 19200, false, 44 }, { 19200, true, 44 }, // 0.4 s: released, then struck again
        { 24000, false, 49 }, // 0.5 s
        { 33600, false, 44 }, // 0.7 s
    };
    REQUIRE(events.size() == expected.size());
    for (size_t i = 0; i < events.size(); ++i)
    {
        CHECK(std::abs (events[i].sample - expected[i].sample) <= 1); // the song position is a double
        CHECK(events[i].on == expected[i].on);
        CHECK(events[i].midi == expected[i].midi);
    }
}

TEST_CASE("Guide with an instrument: stopping the song releases the held notes", "[guide]")
{
    gt::Guide guide;
    guide.prepare (rate);
    guide.setEnabled (true);
    guide.setMidiOutput (true);
    std::vector<gt::Guide::Note> notes { { 0.05, 2.0, 52 } };
    guide.setNotes (notes.data(), (int) notes.size());

    const auto events = renderMidi (guide, 0.5, 0.2);

    REQUIRE(events.size() == 2);
    CHECK(events[0].on);
    CHECK_FALSE(events[1].on);
    CHECK(events[1].midi == 52);
    CHECK(std::abs (events[1].sample - (int64_t) (0.2 * rate)) <= 256); // the first block after the stop
}

TEST_CASE("Guide without an instrument sends no MIDI", "[guide]")
{
    gt::Guide guide;
    guide.prepare (rate);
    guide.setEnabled (true);
    std::vector<gt::Guide::Note> notes { { 0.05, 0.2, 52 } };
    guide.setNotes (notes.data(), (int) notes.size());
    std::vector<float> out (256);
    float* outs[] { out.data() };
    bool sound = false, midi = false;
    double position = 0.0;
    for (int b = 0; b < 40; ++b, position += 256 / rate)
    {
        std::fill (out.begin(), out.end(), 0.0f);
        guide.process (outs, 1, 256, position, position + 256 / rate, 1.0, true, false, 0.0, 0.0);
        sound = sound || std::any_of (out.begin(), out.end(), [] (float s) { return s != 0.0f; });
        midi = midi || ! guide.midiBlock().isEmpty();
    }
    CHECK(sound);
    CHECK_FALSE(midi);
}


namespace
{
// Largest RMS over 16 ms in the first 100 ms: what the detector calls a note's attack level.
double attackLevel (const std::vector<float>& s, int from = 0)
{
    return gt::Guide::attackRms (s.data() + from, (int) s.size() - from, rate);
}

double db (double x) { return 20.0 * std::log10 (x); }
} // namespace

TEST_CASE ("Guide: at a gain of 1 its notes have the attack level of the player's, 0 is silent", "[guide][level]")
{
    // Lot 26: 100 % means as loud as the guitar the player picks, on the whole range of the guitar.
    for (float played : { 0.02f, 0.1f })
        for (int midi = 28; midi <= 96; midi += 4)
        {
            gt::Guide guide;
            guide.prepare (rate);
            guide.observeAttack (played);
            const gt::Guide::Note note { 0.0, 1.0, midi };
            guide.setNotes (&note, 1);
            guide.setEnabled (true);
            guide.setGain (1.0f);
            INFO("note " << midi << ", played at " << played);
            CHECK(std::abs (db (attackLevel (render (guide, 0.2))) - db (played)) < 3.5);

            gt::Guide half;
            half.prepare (rate);
            half.observeAttack (played);
            half.setNotes (&note, 1);
            half.setEnabled (true);
            half.setGain (0.5f);
            CHECK(std::abs (db (attackLevel (render (half, 0.2))) - db (played * 0.5)) < 3.5);
        }

    gt::Guide off;
    off.prepare (rate);
    const gt::Guide::Note note { 0.0, 1.0, 52 };
    off.setNotes (&note, 1);
    off.setEnabled (true);
    off.setGain (0.0f);
    CHECK(firstSound (render (off, 0.3)) < 0);
}

TEST_CASE ("Guide: the reference follows the player's attacks, smoothed in dB", "[guide][level]")
{
    gt::Guide guide;
    guide.prepare (rate);
    CHECK(guide.referenceLevel() == Approx (gt::Guide::defaultReference));
    guide.observeAttack (0.05f); // the first note sets it
    CHECK(guide.referenceLevel() == Approx (0.05f));
    guide.observeAttack (0.5f); // one note 20 dB louder moves it by 2 dB only
    CHECK(db (guide.referenceLevel()) == Approx (db (0.05) + 2.0).margin (0.01));
    for (int i = 0; i < 100; ++i)
        guide.observeAttack (0.2f);
    CHECK(guide.referenceLevel() == Approx (0.2f).epsilon (0.01));
    guide.observeAttack (0.0f); // silence is not an attack
    CHECK(guide.referenceLevel() == Approx (0.2f).epsilon (0.01));
}

TEST_CASE ("Guide: a recorded note brought to an attack level of 1 plays at the player's level", "[guide][level]")
{
    // A decaying 220 Hz note, recorded loud: brought to 1 like the engine does, then played.
    std::vector<float> recorded ((size_t) rate);
    for (size_t i = 0; i < recorded.size(); ++i)
        recorded[i] = 0.8f * (float) (std::exp (-3.0 * (double) i / rate) * std::sin (2.0 * 3.14159265358979 * 220.0 * (double) i / rate));
    const float level = gt::Guide::attackRms (recorded.data(), (int) recorded.size(), rate);
    gt::Guide::Sample sample;
    sample.midi = 57;
    sample.rate = rate;
    for (float v : recorded)
        sample.data.push_back (v / level);

    gt::Guide guide;
    guide.prepare (rate);
    guide.setSamples (&sample, 1);
    guide.observeAttack (0.03f);
    const gt::Guide::Note note { 0.0, 1.0, 57 };
    guide.setNotes (&note, 1);
    guide.setEnabled (true);
    guide.setGain (1.0f);
    CHECK(std::abs (db (attackLevel (render (guide, 0.3))) - db (0.03)) < 2.0); // the hand's velocity: 0 to -1.4 dB
}

TEST_CASE ("Guide: switched off, what rings is silent within 50 ms", "[guide][level]")
{
    gt::Guide guide;
    guide.prepare (rate);
    const gt::Guide::Note note { 0.0, 4.0, 45 };
    guide.setNotes (&note, 1);
    guide.setEnabled (true);
    guide.setGain (1.0f);
    const auto before = render (guide, 0.2); // continues from where render() stopped
    REQUIRE(firstSound (before) >= 0);
    double position = (double) before.size() / rate;
    guide.setEnabled (false);
    std::vector<float> out (256);
    float last = 0.0f;
    for (double t = 0.0; t < 0.1; t += 256 / rate)
    {
        std::fill (out.begin(), out.end(), 0.0f);
        float* outs[] { out.data() };
        guide.process (outs, 1, 256, position, position + 256 / rate, 1.0, true, false, 0.0, 0.0);
        position += 256 / rate;
        if (t > 0.05)
            for (float v : out)
                last = std::max (last, std::abs (v));
    }
    CHECK(last < 1.0e-3f);
}
