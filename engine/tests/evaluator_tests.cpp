#include "audio_callback.h"
#include "evaluator.h"
#include "wav_io.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <filesystem>
#include <fstream>
#include <map>
#include <sstream>
#include <string>
#include <vector>

using Catch::Approx;

namespace
{
struct Collector final : gt::EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& e) noexcept override { events.push_back (e); }
};

GtExpectedEvent expected (int id, double time, std::initializer_list<int> midi)
{
    GtExpectedEvent e {};
    e.id = id;
    e.time_s = time;
    e.duration_s = 0.5;
    for (int m : midi)
        e.midi[e.note_count++] = m;
    return e;
}

GtEvent noteOn (double position, int midi, float cents = 0.0f, float tempo = 1.0f)
{
    GtEvent e {};
    e.type = GT_EVENT_NOTE_ON;
    e.midi = midi;
    e.cents = cents;
    e.position_s = position;
    e.tempo_ratio = tempo;
    return e;
}

struct EvaluatorRig
{
    std::vector<gt::Evaluator::Expected> list;
    gt::Evaluator evaluator;
    Collector sink;

    explicit EvaluatorRig (std::vector<GtExpectedEvent> events)
    {
        for (const auto& e : events)
            list.push_back ({ e });
        evaluator.setExpected (list.data(), (int) list.size());
        evaluator.restartFrom (-1.0, 1.0);
    }

    const GtEvent& last() const { return sink.events.back(); }
};
} // namespace

TEST_CASE("Right note in time is correct; right note 80 to 250 ms off is a timing fault", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 2.0, { 62 }), expected (2, 3.0, { 64 }) });

    rig.evaluator.onNoteOn (noteOn (1.03, 60, 12.0f), rig.sink);
    CHECK(rig.last().result == GT_RESULT_CORRECT);
    CHECK(rig.last().expected_id == 0);
    CHECK(rig.last().offset_ms == Approx (30.0f).margin (0.1));

    rig.evaluator.onNoteOn (noteOn (2.15, 62), rig.sink);
    CHECK(rig.last().result == GT_RESULT_TIMING);
    CHECK(rig.last().offset_ms == Approx (150.0f).margin (0.1)); // late

    rig.evaluator.onNoteOn (noteOn (2.88, 64), rig.sink);
    CHECK(rig.last().result == GT_RESULT_TIMING);
    CHECK(rig.last().offset_ms == Approx (-120.0f).margin (0.1)); // early
}

TEST_CASE("Wrong pitch in time is a wrong note; out of tune beyond the tolerance too", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 2.0, { 62 }) });

    rig.evaluator.onNoteOn (noteOn (1.0, 61), rig.sink);
    CHECK(rig.last().result == GT_RESULT_WRONG_NOTE);
    CHECK(rig.last().midi == 61);

    rig.evaluator.onNoteOn (noteOn (2.0, 62, 40.0f), rig.sink); // 40 cents sharp > 30
    CHECK(rig.last().result == GT_RESULT_WRONG_NOTE);
}

TEST_CASE("Missed notes expire after the widened window; isolated attacks are extra notes", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 3.0, { 62 }) });

    rig.evaluator.expire (1.3, 1.0, rig.sink); // too early to call it missed (arrival margin)
    CHECK(rig.sink.events.empty());
    rig.evaluator.expire (1.45, 1.0, rig.sink);
    REQUIRE(rig.sink.events.size() == 1);
    CHECK(rig.last().result == GT_RESULT_MISSED);
    CHECK(rig.last().expected_id == 0);
    CHECK(rig.last().position_s == 1.0);

    rig.evaluator.onNoteOn (noteOn (2.0, 70), rig.sink);
    CHECK(rig.last().result == GT_RESULT_EXTRA);
    CHECK(rig.last().expected_id == -1);
}

TEST_CASE("Octave rule on single notes; chords are not judged on a single pitch", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 57 }), expected (1, 2.0, { 52, 59 }) });

    rig.evaluator.onNoteOn (noteOn (1.0, 69), rig.sink); // A4 for A3 on a single note
    CHECK(rig.last().result == GT_RESULT_CORRECT);

    // A chord is judged on its attack and spectrum (lot 7): a single pitch near it gives no result.
    const auto before = rig.sink.events.size();
    rig.evaluator.onNoteOn (noteOn (2.0, 71), rig.sink);
    CHECK(rig.sink.events.size() == before);
}

TEST_CASE("Windows are in real time: at half tempo they are half as long in song time", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 2.0, { 62 }) });

    rig.evaluator.onNoteOn (noteOn (1.05, 60, 0.0f, 0.5f), rig.sink); // 50 ms song = 100 ms real
    CHECK(rig.last().result == GT_RESULT_TIMING);
    CHECK(rig.last().offset_ms == Approx (100.0f).margin (0.1));

    rig.evaluator.onNoteOn (noteOn (2.03, 62, 0.0f, 0.5f), rig.sink); // 60 ms real: correct
    CHECK(rig.last().result == GT_RESULT_CORRECT);
}

TEST_CASE("Wait mode: a barrier on the next note, released by the right pitch only", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 2.0, { 62 }) });
    rig.evaluator.setWaitMode (true);

    CHECK(rig.evaluator.barrier() == 1.0);
    rig.evaluator.expire (10.0, 1.0, rig.sink);
    CHECK(rig.sink.events.empty()); // nothing is missed while waiting

    rig.evaluator.onNoteOn (noteOn (1.0, 64), rig.sink);
    CHECK(rig.last().result == GT_RESULT_WRONG_NOTE);
    CHECK(rig.evaluator.barrier() == 1.0);

    rig.evaluator.onNoteOn (noteOn (1.0, 60), rig.sink);
    CHECK(rig.last().result == GT_RESULT_CORRECT);
    CHECK(rig.evaluator.barrier() == 2.0);
}

TEST_CASE("Wait mode after a loop wrap waits on the loop's first note, not on one just before", "[evaluator]")
{
    // A note 100 ms before the loop start (within the 250 ms window of the normal mode).
    EvaluatorRig rig ({ expected (0, 1.9, { 60 }), expected (1, 2.0, { 62 }), expected (2, 2.5, { 64 }) });
    rig.evaluator.setWaitMode (true);
    rig.evaluator.restartFrom (2.0, 1.0); // loop 2.0 - 4.0 wrapped
    CHECK(rig.evaluator.barrier() == 2.0);

    rig.evaluator.setWaitMode (false);
    rig.evaluator.restartFrom (2.0, 1.0);
    CHECK(rig.evaluator.barrier() == std::numeric_limits<double>::infinity()); // no barrier outside wait mode
}

TEST_CASE("Wait mode: the same wrong note heard again is counted once", "[evaluator]")
{
    EvaluatorRig rig ({ expected (0, 1.0, { 60 }), expected (1, 2.0, { 62 }) });
    rig.evaluator.setWaitMode (true);

    // A wrong string keeps ringing: the detector reports it several times.
    rig.evaluator.onNoteOn (noteOn (1.0, 64), rig.sink);
    rig.evaluator.onNoteOn (noteOn (1.0, 64), rig.sink);
    rig.evaluator.onNoteOn (noteOn (1.0, 64), rig.sink);
    CHECK(rig.sink.events.size() == 1);
    rig.evaluator.onNoteOn (noteOn (1.0, 65), rig.sink); // another wrong note counts
    CHECK(rig.sink.events.size() == 2);

    rig.evaluator.onNoteOn (noteOn (1.0, 60), rig.sink);
    CHECK(rig.last().result == GT_RESULT_CORRECT);
    // On the next waited note, the same wrong pitch counts again.
    rig.evaluator.onNoteOn (noteOn (2.0, 64), rig.sink);
    CHECK(rig.last().result == GT_RESULT_WRONG_NOTE);
    CHECK(rig.last().expected_id == 1);
}

TEST_CASE("Wait mode holds the transport on the note until it is played", "[evaluator][transport]")
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    std::vector<GtExpectedEvent> events { expected (0, 0.5, { 57 }) };
    std::vector<gt::Evaluator::Expected> list { { events[0] } };
    callback.getEvaluator().setExpected (list.data(), 1);
    callback.getEvaluator().setWaitMode (true);
    callback.getTransport().send (gt::Transport::Command::Play);

    std::vector<float> silence (48000 * 2, 0.0f), out (256);
    for (size_t at = 0; at + 256 <= silence.size(); at += 256)
    {
        const float* in[] { silence.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
    }
    CHECK(callback.getTransport().position() == Approx (0.5));
    CHECK(callback.getTransport().isHeld());
}

TEST_CASE("Scenario WAV: the five fault types are found where they were played", "[evaluator][wav]")
{
    const std::filesystem::path folder = std::filesystem::path (GT_TEST_AUDIO_DIR) / "synth";
    std::vector<GtExpectedEvent> events;
    {
        std::ifstream csv (folder / "scenario_faults.expected.csv");
        std::string line;
        std::getline (csv, line);
        while (std::getline (csv, line))
        {
            std::stringstream f (line);
            std::string id, time, midi;
            std::getline (f, id, ',');
            std::getline (f, time, ',');
            std::getline (f, midi, ',');
            events.push_back (expected (std::stoi (id), std::stod (time), { std::stoi (midi) }));
        }
    }
    REQUIRE(events.size() == 13);

    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : events)
        list.push_back ({ e });
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getTransport().send (gt::Transport::Command::Seek, -2.0); // the WAV's count-in bar
    callback.getTransport().send (gt::Transport::Command::Play);

    const auto audio = gt::wav::read (folder / "scenario_faults.wav");
    std::vector<float> out (256);
    std::vector<GtEvent> batch (4096), evaluations;
    for (size_t at = 0; at + 256 <= audio.samples.size(); at += 256)
    {
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                evaluations.push_back (batch[(size_t) i]);
    }

    const std::map<std::string, int> codes { { "correct", GT_RESULT_CORRECT }, { "wrong", GT_RESULT_WRONG_NOTE },
                                             { "timing", GT_RESULT_TIMING }, { "missed", GT_RESULT_MISSED },
                                             { "extra", GT_RESULT_EXTRA } };
    std::ifstream csv (folder / "scenario_faults.results.csv");
    std::string line;
    std::getline (csv, line);
    int checked = 0;
    while (std::getline (csv, line))
    {
        std::stringstream f (line);
        std::string id, result, offset;
        std::getline (f, id, ',');
        std::getline (f, result, ',');
        std::getline (f, offset, ',');
        const int expectedId = std::stoi (id);
        INFO("expected event " << expectedId << " -> " << result);
        auto found = std::find_if (evaluations.begin(), evaluations.end(),
                                   [&] (const GtEvent& e) { return e.expected_id == expectedId; });
        REQUIRE(found != evaluations.end());
        CHECK(found->result == codes.at (result));
        if (result == "timing")
            CHECK(found->offset_ms == Approx (std::stof (offset)).margin (20.0));
        else if (result == "correct")
            CHECK(std::abs (found->offset_ms) < 20.0f);
        ++checked;
    }
    CHECK(checked == 14);
    CHECK(evaluations.size() == 14); // one result per expected event, plus the extra note
}
