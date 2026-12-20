// Lot 26: "the first note is counted as played before anything was played".
#include "audio_callback.h"
#include "evaluator.h"
#include "guide.h"
#include "wav_io.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <cmath>
#include <filesystem>
#include <initializer_list>
#include <vector>

using Catch::Approx;

namespace
{
constexpr double rate = 48000.0;
constexpr int block = 128;

GtExpectedEvent event (int id, double time, std::initializer_list<int> midi)
{
    GtExpectedEvent e {};
    e.id = id;
    e.time_s = time;
    e.duration_s = 0.5;
    for (int m : midi)
        e.midi[e.note_count++] = m;
    return e;
}

struct Run
{
    std::vector<GtEvent> evaluations, notes;
};

// The input plays; at `playAt` seconds the song starts with a count-in (Seek + Play in one go,
// like the app), at `tempo`, without wait mode unless asked.
Run play (const std::vector<float>& input, double playAt, const std::vector<GtExpectedEvent>& song, double countIn,
          double tempo, bool wait, float timingMs = 120.0f, float cents = 45.0f)
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (rate);
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : song)
        list.push_back ({ e });
    callback.getEvaluator().setTolerances (timingMs, cents);
    callback.getEvaluator().setWaitMode (wait);
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getTransport().send (gt::Transport::Command::Tempo, tempo);
    Run run;
    std::vector<float> out (block);
    std::vector<GtEvent> batch (4096);
    bool started = false;
    for (size_t at = 0; at + block <= input.size(); at += block)
    {
        if (! started && (double) at / rate >= playAt)
        {
            started = true;
            callback.getTransport().send (gt::Transport::Command::Seek, -countIn);
            callback.getTransport().send (gt::Transport::Command::Play);
        }
        const float* in[] { input.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, block, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
        {
            if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                run.evaluations.push_back (batch[(size_t) i]);
            if (batch[(size_t) i].type == GT_EVENT_NOTE_ON)
                run.notes.push_back (batch[(size_t) i]);
        }
    }
    return run;
}
} // namespace

namespace
{
struct Rig
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback { queue };
    std::vector<gt::Evaluator::Expected> list;
    std::vector<gt::Guide::Note> guideNotes;
    std::vector<GtEvent> evaluations;
    float loudest = 0.0f; // output peak since the last reset

    explicit Rig (const std::vector<GtExpectedEvent>& song)
    {
        callback.prepare (rate);
        callback.getEvaluator().setWaitMode (true);
        callback.getGuide().setEnabled (true);
        callback.getGuide().setGain (1.0f);
        callback.setMonitoring (false);
        load (song);
    }

    // Like gt_load_expected: a new list for the evaluator and the guide, the transport untouched.
    void load (const std::vector<GtExpectedEvent>& song)
    {
        list.clear();
        guideNotes.clear();
        for (const auto& e : song)
        {
            list.push_back ({ e });
            guideNotes.push_back ({ e.time_s, e.duration_s, e.midi[0] });
        }
        callback.getEvaluator().setExpected (list.data(), (int) list.size());
        callback.getGuide().setNotes (guideNotes.data(), (int) guideNotes.size());
    }

    void run (double seconds)
    {
        std::vector<float> silence (block, 0.0f), out (block);
        std::vector<GtEvent> batch (1024);
        for (double t = 0.0; t < seconds; t += block / rate)
        {
            const float* in[] { silence.data() };
            float* outs[] { out.data() };
            callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, block, {});
            for (float v : out)
                loudest = std::max (loudest, std::abs (v));
            const int n = queue.pop (batch.data(), (int) batch.size());
            for (int i = 0; i < n; ++i)
                if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                    evaluations.push_back (batch[(size_t) i]);
        }
    }

    gt::Transport& transport() { return callback.getTransport(); }
};
} // namespace

TEST_CASE("Wait mode: a new song played from where the transport stands waits on its first note", "[evaluator][first-note]")
{
    // The song opens with the transport already at 0 (the seek to 0 changes nothing), then Play
    // without count-in. Before: the evaluator only took the new list after the first block, from
    // the position that block had reached: the note at 0 was behind it, skipped, and the guide played it.
    Rig rig ({ event (0, 0.0, { 57 }), event (1, 1.0, { 59 }) });
    rig.transport().send (gt::Transport::Command::Seek, 0.0);
    rig.transport().send (gt::Transport::Command::Play);
    rig.run (1.0);

    CHECK(rig.transport().position() == 0.0);
    CHECK(rig.transport().isHeld());
    CHECK(rig.evaluations.empty());
    CHECK(rig.callback.getEvaluator().barrier() == 0.0);
    CHECK(rig.loudest == 0.0f); // the guide did not play the note nobody played
}

TEST_CASE("Wait mode: Seek and Play in the same block wait on the note at the new position", "[evaluator][first-note]")
{
    // The app sends Seek then Play at once: the barrier must be the new position's, not the old one's.
    Rig rig ({ event (0, 0.0, { 57 }), event (1, 1.0, { 59 }), event (2, 5.5, { 60 }) });
    rig.transport().send (gt::Transport::Command::Seek, 5.0);
    rig.run (0.1);
    rig.transport().send (gt::Transport::Command::Seek, 0.0);
    rig.transport().send (gt::Transport::Command::Play);
    rig.run (1.0);

    CHECK(rig.transport().position() == 0.0);
    CHECK(rig.transport().isHeld());
    CHECK(rig.evaluations.empty());
    CHECK(rig.loudest == 0.0f);
}

TEST_CASE("Wait mode: with a count-in the song stops on the first note until it is played", "[evaluator][first-note]")
{
    Rig rig ({ event (0, 0.0, { 57 }), event (1, 1.0, { 59 }) });
    rig.transport().send (gt::Transport::Command::Seek, -2.0);
    rig.transport().send (gt::Transport::Command::Play);
    rig.run (4.0);

    CHECK(rig.transport().position() == 0.0);
    CHECK(rig.evaluations.empty());
    CHECK(rig.loudest == 0.0f);
}

TEST_CASE("Wait mode: a loop wrap lands on the loop start, where its first note is waited on", "[evaluator][first-note]")
{
    // Before: the wrap landed a fraction of a block past the loop start; the guide played the
    // loop's first note there, before the player.
    Rig rig ({ event (0, 0.0, { 57 }), event (1, 1.0, { 59 }) });
    rig.transport().send (gt::Transport::Command::Loop, 0.0, 2.0);
    rig.transport().send (gt::Transport::Command::Seek, 0.0);
    rig.transport().send (gt::Transport::Command::Play);
    rig.run (0.2);
    struct Ignore final : gt::EventSink
    {
        void emit (const GtEvent&) noexcept override {}
    } ignore;
    GtEvent played {};
    played.type = GT_EVENT_NOTE_ON;
    played.tempo_ratio = 1.0f;
    played.midi = 57;
    rig.callback.getEvaluator().onNoteOn (played, ignore);
    rig.run (1.2); // held on the second note
    CHECK(rig.transport().position() == 1.0);
    played.midi = 59;
    played.position_s = 1.0;
    rig.callback.getEvaluator().onNoteOn (played, ignore);
    rig.run (1.5); // to the loop end, wrapped

    CHECK(rig.transport().position() == 0.0);
    CHECK(rig.transport().isHeld());
    CHECK(rig.callback.getEvaluator().barrier() == 0.0);
}

TEST_CASE("Wait mode: a chord still ringing when Play is pressed does not play the first note", "[evaluator][first-note][real]")
{
    // A G chord strummed before Play (like the strings of the tuning check) rings through the count-in.
    // Its partials beat; before, the spectrum checks took the beating for a D4 (G2's 3rd partial) or
    // a D5 picked again, and the first note was right before anything was played.
    const auto audio = gt::wav::read (std::filesystem::path (GT_TEST_AUDIO_DIR) / "real" / "accord-sol-qui-resonne.wav");
    for (int first : { 62, 74, 50, 55, 67 })
        for (bool wait : { true, false })
        {
            const auto run = play (audio.samples, 1.5, { event (0, 0.0, { first }), event (1, 1.0, { 64 }) }, 3.0, 0.5, wait);
            for (const auto& e : run.evaluations)
            {
                INFO("first note " << first << ", wait mode " << wait);
                CHECK(e.result == GT_RESULT_MISSED); // nothing played: only missed notes, outside wait mode
            }
        }
}
