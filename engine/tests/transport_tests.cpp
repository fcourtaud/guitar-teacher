#include "audio_callback.h"
#include "transport.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <cmath>
#include <vector>

using Catch::Approx;
using Command = gt::Transport::Command;

TEST_CASE("The transport only moves while playing, at the tempo ratio", "[transport]")
{
    gt::Transport t;
    t.advance (1.0);
    CHECK(t.position() == 0.0);

    t.send (Command::Play);
    CHECK(t.advance (1.0)); // a command was applied
    CHECK(t.position() == Approx (1.0));

    t.send (Command::Tempo, 0.5);
    t.advance (2.0);
    CHECK(t.position() == Approx (2.0)); // 2 s of real time at half speed

    t.send (Command::Pause);
    t.advance (5.0);
    CHECK(t.position() == Approx (2.0));
    CHECK_FALSE(t.isPlaying());
}

TEST_CASE("Seek jumps, the A-B loop wraps", "[transport]")
{
    gt::Transport t;
    t.send (Command::Seek, 10.0);
    t.send (Command::Loop, 10.0, 12.0);
    t.send (Command::Play);
    t.advance (1.5);
    CHECK(t.position() == Approx (11.5));
    CHECK_FALSE(t.advance (0.25));

    CHECK(t.advance (0.5)); // 12.25 -> wrapped, reported as a change
    CHECK(t.position() == Approx (10.25));

    t.send (Command::Loop, 0.0, 0.0); // off
    t.advance (5.0);
    CHECK(t.position() == Approx (15.25));
}

TEST_CASE("Wait mode holds on the waited note, even when a loop wrap lands just past it", "[transport]")
{
    gt::Transport t;
    t.send (Command::Seek, 2.0);
    t.send (Command::Loop, 2.0, 4.0);
    t.send (Command::Play);
    t.setBarrier (1e300);
    t.advance (1.9); // 3.9
    t.advance (0.1037); // wraps to 2.0037: a few samples past the note at the loop start
    CHECK(t.wrappedInLastBlock());
    CHECK(t.position() == Approx (2.0037));

    t.setBarrier (2.0); // the first note of the loop is waited on again
    t.advance (0.01);
    CHECK(t.isHeld());
    CHECK(t.position() == Approx (2.0037));
    t.advance (1.0);
    CHECK(t.position() == Approx (2.0037));

    t.setBarrier (2.5); // released: moves on up to the next note
    t.advance (1.0);
    CHECK(t.position() == Approx (2.5));
    CHECK(t.isHeld());
}

TEST_CASE("Positions in the past are taken back along the tempo", "[transport]")
{
    gt::Transport t;
    t.send (Command::Seek, 4.0);
    t.send (Command::Tempo, 0.5);
    t.send (Command::Play);
    t.advance (2.0); // position 5.0
    CHECK(t.positionSecondsAgo (0.0) == Approx (5.0));
    CHECK(t.positionSecondsAgo (1.0) == Approx (4.5));
}

TEST_CASE("Engine events carry the song position at their own time", "[transport][callback]")
{
    gt::EngineEventQueue events;
    gt::AudioCallback callback (events);
    callback.prepare (48000.0);
    callback.getTransport().send (Command::Seek, 20.0);
    callback.getTransport().send (Command::Play);

    // One second of silence, then an A3 note (attack at engine time 1.0 s).
    std::vector<float> input (48000 * 2, 0.0f), output (input.size());
    for (size_t i = 48000; i < input.size(); ++i)
    {
        const double t = (double) (i - 48000) / 48000.0;
        input[i] = (float) (0.4 * std::exp (-2.0 * t) * std::sin (2 * 3.14159265358979 * 220.0 * t));
    }
    for (size_t at = 0; at < input.size(); at += 256)
    {
        const float* in[] { input.data() + at };
        float* out[] { output.data() + at };
        callback.audioDeviceIOCallbackWithContext (in, 1, out, 1, 256, {});
    }

    std::vector<GtEvent> all (4096);
    all.resize ((size_t) events.pop (all.data(), (int) all.size()));
    bool sawPosition = false, sawNote = false;
    for (const auto& e : all)
    {
        if (e.type == GT_EVENT_POSITION)
        {
            sawPosition = true;
            CHECK(e.midi == 1);
            CHECK(e.position_s == Approx (20.0 + e.time_s).margin (0.006));
        }
        if (e.type == GT_EVENT_NOTE_ON)
        {
            sawNote = true;
            CHECK(e.midi == 57);
            CHECK(e.position_s == Approx (21.0).margin (0.01)); // the attack, not the detection time
            CHECK(e.tempo_ratio == 1.0f);
        }
    }
    CHECK(sawPosition);
    CHECK(sawNote);
}
