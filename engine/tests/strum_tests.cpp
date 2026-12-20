// Lot 28: strummed chords, muted strums and the rhythm-only mode (strings muted by the left hand),
// on synthetic audio made here (plucked strings and muted clicks), and the strum direction study.
#include "audio_callback.h"
#include "evaluator.h"
#include "strum_direction.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>

#include <cmath>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <random>
#include <sstream>
#include <string>
#include <vector>

namespace
{
constexpr double rate = 48000.0;
constexpr double pi = 3.14159265358979323846;
constexpr int down = gt::Evaluator::downStroke, up = gt::Evaluator::upStroke, muted = gt::Evaluator::mutedStrum;

struct Collector final : gt::EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& e) noexcept override { events.push_back (e); }
};

// A plucked string: partials with pick-position weights and per-partial decay, plus pick noise.
void pluck (std::vector<float>& out, double start, int midi, double gain, std::mt19937& rng, double length = 1.5)
{
    const double f0 = 440.0 * std::pow (2.0, (midi - 69) / 12.0);
    std::normal_distribution<double> noise (0.0, 1.0);
    std::uniform_real_distribution<double> phase (0.0, 2.0 * pi);
    double phases[30];
    for (double& p : phases)
        p = phase (rng);
    const size_t at = (size_t) (start * rate);
    for (size_t i = 0; i < (size_t) (length * rate) && at + i < out.size(); ++i)
    {
        const double t = (double) i / rate;
        double s = 0.0, norm = 0.0;
        for (int k = 1; k < 30 && k * f0 < 0.45 * rate; ++k)
        {
            const double amp = std::abs (std::sin (pi * k * 0.18)) / k;
            s += amp * std::exp (-(1.2 + 0.6 * k + f0 / 400.0) * t) * std::sin (2.0 * pi * k * f0 * t + phases[k]);
            norm += amp;
        }
        double sample = gain * std::min (1.0, t / 0.002) * s / norm;
        if (t < 0.006)
            sample += gain * 0.25 * (1.0 - t / 0.006) * noise (rng);
        out[at + i] += (float) sample;
    }
}

// A strummed chord: strings `perString` seconds apart, low to high (down) or high to low (up).
void strum (std::vector<float>& out, double start, std::vector<int> midi, bool upStroke, double perString, std::mt19937& rng)
{
    std::sort (midi.begin(), midi.end());
    if (upStroke)
        std::reverse (midi.begin(), midi.end());
    for (size_t k = 0; k < midi.size(); ++k)
        pluck (out, start + perString * (double) k, midi[k], 0.22, rng);
}

// A muted strum: the left hand rests on the strings, a click of pick noise over a dull thud.
void mutedStrum (std::vector<float>& out, double start, std::mt19937& rng)
{
    std::normal_distribution<double> noise (0.0, 1.0);
    const size_t at = (size_t) (start * rate);
    double low = 0.0;
    for (size_t i = 0; i < (size_t) (0.06 * rate) && at + i < out.size(); ++i)
    {
        const double t = (double) i / rate;
        low += 0.2 * (noise (rng) - low); // darker noise: the thud
        const double click = noise (rng) * std::exp (-t / 0.004);
        const double thud = low * std::exp (-t / 0.015)
                          + 0.5 * std::sin (2.0 * pi * 110.0 * t) * std::exp (-t / 0.02)
                          + 0.4 * std::sin (2.0 * pi * 147.0 * t) * std::exp (-t / 0.02);
        out[at + i] += (float) (0.35 * click + 0.3 * thud);
    }
}

void addNoiseFloor (std::vector<float>& out, std::mt19937& rng)
{
    std::normal_distribution<double> noise (0.0, std::pow (10.0, -72.0 / 20.0));
    for (auto& s : out)
        s += (float) noise (rng);
}

GtExpectedEvent expected (int id, double time, std::vector<int> midi, int techniques)
{
    GtExpectedEvent e {};
    e.id = id;
    e.time_s = time;
    e.duration_s = 0.4;
    e.techniques = techniques;
    for (int m : midi)
        e.midi[e.note_count++] = m;
    return e;
}

// Plays the audio through the engine's callback with these expected events; returns the evaluations.
std::vector<GtEvent> play (const std::vector<float>& audio, const std::vector<GtExpectedEvent>& events, bool rhythmOnly = false)
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (rate);
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : events)
        list.push_back ({ e });
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getEvaluator().setRhythmOnly (rhythmOnly);
    callback.getTransport().send (gt::Transport::Command::Play);

    std::vector<float> out (256);
    std::vector<GtEvent> batch (4096), evaluations;
    for (size_t at = 0; at + 256 <= audio.size(); at += 256)
    {
        const float* in[] { audio.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                evaluations.push_back (batch[(size_t) i]);
    }
    return evaluations;
}

const GtEvent* resultFor (const std::vector<GtEvent>& evaluations, int id)
{
    for (const auto& e : evaluations)
        if (e.expected_id == id)
            return &e;
    return nullptr;
}

int extras (const std::vector<GtEvent>& evaluations)
{
    int n = 0;
    for (const auto& e : evaluations)
        n += e.result == GT_RESULT_EXTRA ? 1 : 0;
    return n;
}

const std::vector<int> chordG { 43, 47, 50, 55, 59, 67 }, chordC { 48, 52, 55, 60, 64 }, chordD { 50, 57, 62, 66 },
                       chordEm { 40, 47, 52, 55, 59, 64 }, chordA { 45, 52, 57, 61, 64 };
} // namespace

TEST_CASE("Strokes down and up, and a strum missing one string, are right chords", "[strum][wav]")
{
    std::mt19937 rng (28);
    std::vector<float> audio ((size_t) (14.0 * rate), 0.0f);
    std::vector<GtExpectedEvent> events;
    // 0: G down, 1: G up, 2: C down, 3: Em up without its B string, 4: A down without its C#,
    // 5: the same A without C#, written without a stroke (a plucked chord stays strict).
    strum (audio, 1.0, chordG, false, 0.010, rng);
    events.push_back (expected (0, 1.0, chordG, down));
    strum (audio, 3.0, chordG, true, 0.010, rng);
    events.push_back (expected (1, 3.0, chordG, up));
    strum (audio, 5.0, chordC, false, 0.012, rng);
    events.push_back (expected (2, 5.0, chordC, down));
    strum (audio, 7.0, { 40, 47, 52, 55, 64 }, true, 0.010, rng);
    events.push_back (expected (3, 7.0, chordEm, up));
    strum (audio, 9.0, { 45, 52, 57, 64 }, false, 0.010, rng);
    events.push_back (expected (4, 9.0, chordA, down));
    strum (audio, 11.0, { 45, 52, 57, 64 }, false, 0.010, rng);
    events.push_back (expected (5, 11.0, chordA, 0));
    addNoiseFloor (audio, rng);

    const auto evaluations = play (audio, events);
    for (int id = 0; id < 5; ++id)
    {
        const auto* r = resultFor (evaluations, id);
        INFO("stroke " << id);
        REQUIRE(r != nullptr);
        CHECK(r->result == GT_RESULT_CORRECT);
    }
    const auto* plucked = resultFor (evaluations, 5);
    REQUIRE(plucked != nullptr);
    CHECK(plucked->result == GT_RESULT_INCOMPLETE);
    CHECK(extras (evaluations) == 0);
}

TEST_CASE("A strum with most strings missing, or another chord, is not right", "[strum][wav]")
{
    // 0: Em written, D played (another chord). 1: G written, only its two highest strings played
    // (the two lowest alone would not do: G3 and G4 are partials of the G2, B3 of the B2, so the
    // analyser cannot check them apart).
    std::mt19937 rng (29);
    std::vector<float> audio ((size_t) (6.0 * rate), 0.0f);
    strum (audio, 1.0, chordD, false, 0.010, rng);
    strum (audio, 3.0, { 59, 67 }, false, 0.010, rng);
    addNoiseFloor (audio, rng);

    const auto evaluations = play (audio, { expected (0, 1.0, chordEm, down), expected (1, 3.0, chordG, down) });
    const auto* other = resultFor (evaluations, 0);
    const auto* thin = resultFor (evaluations, 1);
    REQUIRE(other != nullptr);
    REQUIRE(thin != nullptr);
    CHECK(other->result == GT_RESULT_WRONG_NOTE);
    CHECK(thin->result != GT_RESULT_CORRECT);
}

TEST_CASE("Muted strums are judged on their attack: on time, late, missed", "[strum][wav]")
{
    std::mt19937 rng (30);
    std::vector<float> audio ((size_t) (7.0 * rate), 0.0f);
    std::vector<GtExpectedEvent> events;
    mutedStrum (audio, 1.0, rng);
    events.push_back (expected (0, 1.0, {}, muted | down));
    mutedStrum (audio, 2.0, rng);
    events.push_back (expected (1, 2.0, {}, muted | up));
    mutedStrum (audio, 3.15, rng); // 150 ms late
    events.push_back (expected (2, 3.0, {}, muted | down));
    events.push_back (expected (3, 4.0, {}, muted | down)); // not played
    strum (audio, 5.0, chordD, false, 0.010, rng);
    events.push_back (expected (4, 5.0, chordD, down)); // a pitched strum after them
    addNoiseFloor (audio, rng);

    const auto evaluations = play (audio, events);
    const int wanted[] { GT_RESULT_CORRECT, GT_RESULT_CORRECT, GT_RESULT_TIMING, GT_RESULT_MISSED, GT_RESULT_CORRECT };
    for (int id = 0; id < 5; ++id)
    {
        const auto* r = resultFor (evaluations, id);
        INFO("event " << id);
        REQUIRE(r != nullptr);
        CHECK(r->result == wanted[id]);
    }
    CHECK(resultFor (evaluations, 2)->offset_ms > 100.0f);
    CHECK(extras (evaluations) == 0);
}

TEST_CASE("Rhythm only: muted strokes on a pitched pattern are right, an extra stroke is told", "[strum][wav]")
{
    std::mt19937 rng (31);
    std::vector<float> audio ((size_t) (6.0 * rate), 0.0f);
    std::vector<GtExpectedEvent> events;
    // The pattern of a G chord, down down up down up, played muted; one stroke where none is written.
    const double times[] { 1.0, 1.5, 1.75, 2.25, 2.5 };
    const int strokes[] { down, down, up, down, up };
    for (int k = 0; k < 5; ++k)
    {
        mutedStrum (audio, times[k], rng);
        events.push_back (expected (k, times[k], chordG, strokes[k]));
    }
    mutedStrum (audio, 3.6, rng); // extra
    addNoiseFloor (audio, rng);

    const auto evaluations = play (audio, events, true);
    for (int id = 0; id < 5; ++id)
    {
        const auto* r = resultFor (evaluations, id);
        INFO("stroke " << id);
        REQUIRE(r != nullptr);
        CHECK(r->result == GT_RESULT_CORRECT);
    }
    CHECK(extras (evaluations) == 1);
}

TEST_CASE("Rhythm only, unit: the stroke near an onset, the strings of one strum counted once", "[strum]")
{
    std::vector<gt::Evaluator::Expected> list { { expected (0, 1.0, chordG, down) }, { expected (1, 1.25, chordG, up) } };
    gt::Evaluator evaluator;
    evaluator.setExpected (list.data(), (int) list.size());
    evaluator.setRhythmOnly (true);
    evaluator.restartFrom (0.0, 1.0);
    Collector sink;
    auto onset = [] (double time, double position)
    {
        GtEvent e {};
        e.type = GT_EVENT_ONSET;
        e.time_s = time;
        e.position_s = position;
        e.tempo_ratio = 1.0f;
        return e;
    };
    evaluator.onOnset (onset (1.01, 1.01), sink);
    evaluator.onOnset (onset (1.04, 1.04), sink); // the same strum's later strings
    GtEvent note {};
    note.type = GT_EVENT_NOTE_ON;
    note.midi = 30; // a muted strum read as some pitch: not judged
    note.position_s = 1.1;
    note.tempo_ratio = 1.0f;
    evaluator.onNoteOn (note, sink);
    evaluator.onOnset (onset (1.38, 1.38), sink); // 130 ms late
    REQUIRE(sink.events.size() == 2);
    CHECK(sink.events[0].expected_id == 0);
    CHECK(sink.events[0].result == GT_RESULT_CORRECT);
    CHECK(sink.events[1].expected_id == 1);
    CHECK(sink.events[1].result == GT_RESULT_TIMING);
}

TEST_CASE("Strum direction study: synthetic strums", "[strum][direction]")
{
    // Strings 5 to 25 ms apart (a quick strum to a slow one), down and up, on five chords.
    const std::vector<int>* chords[] { &chordG, &chordC, &chordD, &chordEm, &chordA };
    int right = 0, wrong = 0, unsure = 0;
    std::mt19937 rng (32);
    for (const auto* chord : chords)
        for (double spread : { 0.005, 0.008, 0.012, 0.018, 0.025 })
            for (bool upStroke : { false, true })
            {
                std::vector<float> audio ((size_t) (0.2 * rate), 0.0f);
                strum (audio, 0.01, *chord, upStroke, spread, rng);
                addNoiseFloor (audio, rng);
                const auto found = gt::estimateStrumDirection (audio.data(), (int) audio.size(), rate, chord->data(), (int) chord->size());
                const int wanted = upStroke ? -1 : 1;
                (found.direction == wanted ? right : found.direction == 0 ? unsure : wrong)++;
            }
    std::printf ("strum direction, synthetic: %d right, %d unsure, %d wrong (of 50)\n", right, unsure, wrong);
    // Measured: 36 right, 14 unsure, none wrong; on the real D strums, 7 down, 12 unsure, none up.
    CHECK(wrong == 0);
    CHECK(right >= 30);
}

TEST_CASE("Strum direction study: the real strums of assets/test-audio/real", "[strum][direction][wav]")
{
    // Diagnostic only (the direction is shown, not judged, see LOT-28): the user's D chord strummed
    // 19 times. What the estimate says is printed; nothing is asserted on the real direction.
    const auto folder = std::filesystem::path (GT_TEST_AUDIO_DIR) / "real";
    const auto audio = gt::wav::read (folder / "accord-re-repete.wav");
    REQUIRE(! audio.samples.empty());
    std::ifstream csv (folder / "accord-re-repete.attacks.csv");
    std::string line;
    std::getline (csv, line);
    const int32_t chord[] { 50, 57, 62, 66 };
    int downs = 0, ups = 0, unsure = 0;
    while (std::getline (csv, line))
    {
        const double onset = std::stod (line.substr (0, line.find (',')));
        const auto start = (size_t) std::max (0.0, (onset - 0.015) * audio.sampleRate);
        const auto length = (size_t) (0.12 * audio.sampleRate);
        if (start + length > audio.samples.size())
            break;
        const auto found = gt::estimateStrumDirection (audio.samples.data() + start, (int) length, audio.sampleRate, chord, 4);
        (found.direction > 0 ? downs : found.direction < 0 ? ups : unsure)++;
        std::printf ("  %.2f s: r = %+.2f, spread %.1f ms -> %s\n", onset, found.correlation, found.spreadMs,
                     found.direction > 0 ? "down" : found.direction < 0 ? "up" : "unsure");
    }
    std::printf ("strum direction, real D chord: %d down, %d up, %d unsure\n", downs, ups, unsure);
    CHECK(downs + ups + unsure > 0);
}
