#include "audio_callback.h"
#include "metronome.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <cmath>
#include <vector>

using Catch::Approx;
using Command = gt::Transport::Command;

namespace
{
struct Collector final : gt::EventSink
{
    std::vector<GtEvent> events;
    void emit (const GtEvent& e) noexcept override { events.push_back (e); }
};

// Drives an AudioCallback block by block, with an optional input signal.
struct Rig
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback { queue };
    std::vector<GtEvent> events;
    std::vector<float> output;

    Rig() { callback.prepare (48000.0); }

    void run (const std::vector<float>& input, int block = 256)
    {
        std::vector<float> out ((size_t) block);
        std::vector<GtEvent> batch (4096);
        for (size_t at = 0; at + (size_t) block <= input.size(); at += (size_t) block)
        {
            const float* in[] { input.data() + at };
            float* outs[] { out.data() };
            callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, block, {});
            output.insert (output.end(), out.begin(), out.end());
            const int n = queue.pop (batch.data(), (int) batch.size());
            events.insert (events.end(), batch.begin(), batch.begin() + n);
        }
    }

    std::vector<GtEvent> of (int type) const
    {
        std::vector<GtEvent> out;
        std::copy_if (events.begin(), events.end(), std::back_inserter (out), [&] (const GtEvent& e) { return e.type == type; });
        return out;
    }
};
} // namespace

TEST_CASE("Clicks fall on the beats at the exact sample, with a count-in before zero", "[metronome]")
{
    Rig rig;
    std::vector<gt::Metronome::Beat> beats { { -1.0, true }, { -0.5, false }, { 0.0, true }, { 0.5, false }, { 1.0, true } };
    rig.callback.getMetronome().setBeats (beats.data(), (int) beats.size());
    rig.callback.getMetronome().setEnabled (true);
    rig.callback.getTransport().send (Command::Seek, -1.0); // one bar of count-in
    rig.callback.getTransport().send (Command::Play);

    rig.run (std::vector<float> (48000 * 2 + 4800, 0.0f));

    const auto clicks = rig.of (GT_EVENT_CLICK);
    REQUIRE(clicks.size() == 5);
    for (size_t i = 0; i < clicks.size(); ++i)
    {
        CHECK(clicks[i].time_s == Approx (0.5 * (double) i).margin (1.0 / 48000));
        CHECK(clicks[i].position_s == Approx (beats[i].time).margin (0.001));
        CHECK(clicks[i].midi == (beats[i].accent ? 1 : 0));
    }

    // The click is heard where it is announced.
    const auto sample = (size_t) std::lround (clicks[1].time_s * 48000);
    const float before = *std::max_element (rig.output.begin() + (long long) sample - 100, rig.output.begin() + (long long) sample);
    const float after = *std::max_element (rig.output.begin() + (long long) sample, rig.output.begin() + (long long) sample + 100);
    CHECK(before == 0.0f);
    CHECK(after > 0.1f);
}

TEST_CASE("Clicks follow the tempo ratio and the A-B loop", "[metronome]")
{
    Rig rig;
    std::vector<gt::Metronome::Beat> beats;
    for (int i = 0; i < 8; ++i)
        beats.push_back ({ 0.5 * i, i % 4 == 0 });
    rig.callback.getMetronome().setBeats (beats.data(), (int) beats.size());
    rig.callback.getTransport().send (Command::Tempo, 0.5);
    rig.callback.getTransport().send (Command::Loop, 0.0, 1.0); // two beats, looping
    rig.callback.getTransport().send (Command::Play);

    rig.run (std::vector<float> (48000 * 5, 0.0f)); // 5 s of real time = 2.5 song seconds

    const auto clicks = rig.of (GT_EVENT_CLICK);
    REQUIRE(clicks.size() >= 5);
    for (size_t i = 0; i < 5; ++i)
    {
        CHECK(clicks[i].time_s == Approx (1.0 * (double) i).margin (0.001)); // one beat per second at half speed
        CHECK(clicks[i].position_s == Approx (i % 2 == 0 ? 0.0 : 0.5).margin (0.002));
    }
    // Disabled metronome: events still sent, nothing heard.
    CHECK(*std::max_element (rig.output.begin(), rig.output.end()) == 0.0f);
}

TEST_CASE("Calibration: plucks 40 ms after the clicks are measured at 40 ms", "[metronome][calibration]")
{
    Rig rig;
    std::vector<gt::Metronome::Beat> beats;
    for (int i = 0; i < 20; ++i)
        beats.push_back ({ 0.6 * i, i % 4 == 0 });
    rig.callback.getMetronome().setBeats (beats.data(), (int) beats.size());
    rig.callback.getTransport().send (Command::Play);

    // A short damped pluck (A3) 40 ms after each click, as the round trip would deliver it.
    std::vector<float> input ((size_t) (48000 * 12.5), 0.0f);
    for (const auto& beat : beats)
    {
        const auto start = (size_t) ((beat.time + 0.040) * 48000);
        for (size_t i = 0; i < 9600 && start + i < input.size(); ++i)
        {
            const double t = (double) i / 48000;
            input[start + i] += (float) (0.5 * std::exp (-t / 0.05) * std::sin (2 * 3.14159265358979 * 220.0 * t));
        }
    }
    rig.run (input);

    const auto clicks = rig.of (GT_EVENT_CLICK);
    const auto onsets = rig.of (GT_EVENT_ONSET);
    REQUIRE(clicks.size() == 20);
    REQUIRE(onsets.size() == 20);
    std::vector<double> delays;
    for (size_t i = 0; i < 20; ++i)
        delays.push_back (onsets[i].time_s - clicks[i].time_s);
    std::sort (delays.begin(), delays.end());
    const double median = delays[10];
    INFO("median delay " << median * 1000 << " ms, spread " << (delays.back() - delays.front()) * 1000 << " ms");
    CHECK(median == Approx (0.040).margin (0.006));
    CHECK(delays.back() - delays.front() < 0.006); // detector jitter: a few ms

    // With that latency compensated, the NoteOns land on the beats.
    rig.events.clear();
    rig.callback.setLatencyCompensation (median);
    rig.callback.getTransport().send (Command::Seek, 0.0);
    rig.run (input);
    for (const auto& note : rig.of (GT_EVENT_NOTE_ON))
    {
        const double nearest = std::round (note.position_s / 0.6) * 0.6;
        CHECK(std::abs (note.position_s - nearest) < 0.010);
    }
}
