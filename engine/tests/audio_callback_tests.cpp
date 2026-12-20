#include "audio_callback.h"
#include "guide.h"
#include "wav_io.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <cmath>
#include <filesystem>
#include <vector>

namespace
{
struct Harness
{
    gt::EngineEventQueue events;
    gt::AudioCallback callback { events };
    std::vector<float> input, left, right;

    explicit Harness (int blockSize)
        : input ((size_t) blockSize), left ((size_t) blockSize, 9.0f), right ((size_t) blockSize, 9.0f)
    {
        callback.prepare (48000.0);
    }

    void run()
    {
        const float* inputs[] { input.data() };
        float* outputs[] { left.data(), right.data() };
        callback.audioDeviceIOCallbackWithContext (inputs, 1, outputs, 2, (int) input.size(), {});
    }
};
} // namespace

TEST_CASE("Monitoring copies the raw guitar to every output", "[callback]")
{
    Harness h (64);
    for (size_t i = 0; i < h.input.size(); ++i)
        h.input[i] = (float) i / 100.0f;

    h.run();

    CHECK(h.left == h.input);
    CHECK(h.right == h.input);
}

TEST_CASE("Without monitoring the outputs are silent", "[callback]")
{
    Harness h (64);
    std::fill (h.input.begin(), h.input.end(), 0.5f);
    h.callback.setMonitoring (false);

    h.run();

    CHECK(std::all_of (h.left.begin(), h.left.end(), [] (float s) { return s == 0.0f; }));
    CHECK(std::all_of (h.right.begin(), h.right.end(), [] (float s) { return s == 0.0f; }));
}

TEST_CASE("Level events report input and output peaks about 30 times per second", "[callback]")
{
    Harness h (480); // 10 ms at 48 kHz
    std::fill (h.input.begin(), h.input.end(), 0.0f);
    h.input[100] = -0.8f;

    for (int block = 0; block < 100; ++block) // one second of audio
        h.run();

    // A click every 10 ms is also a 100 Hz tone for the detector: keep only the Level events.
    std::vector<GtEvent> all (256);
    all.resize ((size_t) h.events.pop (all.data(), (int) all.size()));
    std::vector<GtEvent> out;
    std::copy_if (all.begin(), all.end(), std::back_inserter (out), [] (const GtEvent& e) { return e.type == GT_EVENT_LEVEL; });
    const int count = (int) out.size();
    CHECK(count >= 25);
    CHECK(count <= 35);

    CHECK(out[0].input_peak == Catch::Approx (0.8f));
    CHECK(out[0].output_peak == Catch::Approx (0.8f));
    CHECK(out[(size_t) count - 1].time_s == Catch::Approx (1.0).margin (0.04));
    CHECK(h.callback.getClockSeconds() == Catch::Approx (1.0));
}

TEST_CASE("A simulated input replaces the guitar until it runs out", "[callback]")
{
    Harness h (64);
    std::fill (h.input.begin(), h.input.end(), 0.25f);
    std::vector<float> file (100, -0.5f);
    h.callback.setSimulatedInput (file.data(), (int) file.size());
    REQUIRE(h.callback.isSimulating());

    h.run(); // samples 0..63 from the file
    CHECK(h.left[0] == -0.5f);
    CHECK(h.left[63] == -0.5f);

    h.run(); // 36 more from the file, then silence to complete the block
    CHECK(h.left[35] == -0.5f);
    CHECK(h.left[36] == 0.0f);
    CHECK_FALSE(h.callback.isSimulating());

    h.run(); // file exhausted: back to the real input
    CHECK(h.left[0] == 0.25f);

    h.callback.setSimulatedInput (nullptr, 0);
    CHECK_FALSE(h.callback.isSimulating());
}

TEST_CASE("The recording keeps the raw guitar, not the headphone signal, until its buffer is full", "[callback]")
{
    Harness h (64);
    h.callback.setMonitoring (false); // what is heard does not matter: the raw input is recorded
    std::vector<float> buffer (100, 9.0f);
    h.callback.setRecordBuffer (buffer.data(), (int64_t) buffer.size());
    REQUIRE(h.callback.isRecording());

    for (size_t i = 0; i < h.input.size(); ++i)
        h.input[i] = (float) i / 1000.0f;
    h.run();
    CHECK(h.callback.recordedSamples() == 64);
    CHECK(buffer[0] == 0.0f);
    CHECK(buffer[63] == 0.063f);

    h.run(); // only 36 more fit
    CHECK(h.callback.recordedSamples() == 100);
    CHECK(buffer[64] == 0.0f);
    CHECK(buffer[99] == 0.035f);

    h.run(); // full: nothing written past the end
    CHECK(h.callback.recordedSamples() == 100);

    h.callback.setRecordBuffer (nullptr, 0);
    CHECK_FALSE(h.callback.isRecording());
    CHECK(h.callback.recordedSamples() == 100); // still readable after the stop
}

TEST_CASE("A simulated input is what gets recorded", "[callback]")
{
    Harness h (64);
    std::vector<float> file (64, -0.5f), buffer (64, 0.0f);
    h.callback.setSimulatedInput (file.data(), (int) file.size());
    h.callback.setRecordBuffer (buffer.data(), (int64_t) buffer.size());
    h.run();
    CHECK(buffer[10] == -0.5f);
    h.callback.setRecordBuffer (nullptr, 0);
    h.callback.setSimulatedInput (nullptr, 0);
}

TEST_CASE("A device without input still produces silence and levels", "[callback]")
{
    gt::EngineEventQueue events;
    gt::AudioCallback callback (events);
    callback.prepare (48000.0);
    std::vector<float> out (1600, 1.0f);
    float* outputs[] { out.data() };

    callback.audioDeviceIOCallbackWithContext (nullptr, 0, outputs, 1, (int) out.size(), {});

    CHECK(std::all_of (out.begin(), out.end(), [] (float s) { return s == 0.0f; }));
    GtEvent event {};
    CHECK(events.pop (&event, 1) == 1);
    CHECK(event.input_peak == 0.0f);
}

TEST_CASE("The recording knows the engine time of its first sample", "[callback][contributor]")
{
    Harness h (64);
    CHECK(h.callback.recordStartTime() < 0.0);
    h.run(); // 64 samples before the recording starts
    h.run();
    std::vector<float> buffer (1000, 0.0f);
    h.callback.setRecordBuffer (buffer.data(), (int64_t) buffer.size());
    CHECK(h.callback.recordStartTime() < 0.0);

    h.run();
    h.run();

    // Recording seconds of an event = its time_s - recordStartTime().
    CHECK(h.callback.recordStartTime() == Catch::Approx (128.0 / 48000.0));
    h.callback.setRecordBuffer (nullptr, 0);
    CHECK(h.callback.recordStartTime() == Catch::Approx (128.0 / 48000.0)); // still readable after the stop
}

TEST_CASE("Each transport command applied gives a Transport event at its block's start", "[callback][contributor]")
{
    Harness h (64);
    h.run();
    auto& transport = h.callback.getTransport();
    transport.send (gt::Transport::Command::Seek, -2.5);
    transport.send (gt::Transport::Command::Tempo, 0.8);
    transport.send (gt::Transport::Command::Loop, 1.25, 3.5);
    transport.send (gt::Transport::Command::Play);
    h.run();

    std::vector<GtEvent> got;
    GtEvent e {};
    while (h.events.pop (&e, 1) == 1)
        if (e.type == GT_EVENT_TRANSPORT)
            got.push_back (e);

    REQUIRE(got.size() == 4);
    for (const auto& t : got)
        CHECK(t.time_s == Catch::Approx (64.0 / 48000.0)); // the start of the second block
    CHECK(got[0].midi == GT_TRANSPORT_SEEK);
    CHECK(got[0].position_s == -2.5);
    CHECK(got[1].midi == GT_TRANSPORT_TEMPO);
    CHECK(got[1].tempo_ratio == Catch::Approx (0.8));
    CHECK(got[2].midi == 5); // loop
    CHECK(got[2].position_s == 1.25);
    CHECK(got[2].offset_ms == Catch::Approx (3.5));
    CHECK(got[3].midi == GT_TRANSPORT_PLAY);

    h.run(); // nothing new applied: no Transport event
    bool more = false;
    while (h.events.pop (&e, 1) == 1)
        more = more || e.type == GT_EVENT_TRANSPORT;
    CHECK_FALSE(more);
}

TEST_CASE("The guide's reference is the attack level of the notes the player picks", "[callback][guide][level]")
{
    // Lot 26: a real take (raw guitar). The guide at 100 % is as loud as these attacks.
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    const auto audio = gt::wav::read (std::filesystem::path (GT_TEST_AUDIO_DIR) / "real" / "accord-re-repete.wav");
    std::vector<float> out (128);
    std::vector<GtEvent> batch (1024);
    double sumDb = 0.0;
    int notes = 0;
    for (size_t at = 0; at + 128 <= audio.samples.size(); at += 128)
    {
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 128, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_NOTE_ON && (batch[(size_t) i].flags & GT_NOTE_LEGATO) == 0)
            {
                sumDb += 20.0 * std::log10 (batch[(size_t) i].level);
                ++notes;
            }
    }
    REQUIRE(notes >= 10);
    const double reference = 20.0 * std::log10 (callback.getGuide().referenceLevel());
    CHECK(std::abs (reference - sumDb / notes) < 3.0);

    // The same chord (open D) played by the guide at 100 %: as loud as the player's, and no clipping.
    gt::Guide guide;
    guide.prepare (48000.0);
    guide.observeAttack (callback.getGuide().referenceLevel());
    std::vector<gt::Guide::Note> chord { { 0.1, 1.5, 50 }, { 0.1, 1.5, 57 }, { 0.1, 1.5, 62 }, { 0.1, 1.5, 66 } };
    gt::Guide::strum (chord, 0.009);
    guide.setNotes (chord.data(), (int) chord.size());
    guide.setEnabled (true);
    guide.setGain (1.0f);
    std::vector<float> played;
    std::vector<float> block (128);
    for (double t = 0.0; t < 0.6; t += 128 / 48000.0)
    {
        std::fill (block.begin(), block.end(), 0.0f);
        float* outs[] { block.data() };
        guide.process (outs, 1, 128, t, t + 128 / 48000.0, 1.0, true, false, 0.0, 0.0);
        played.insert (played.end(), block.begin(), block.end());
    }
    const auto from = (size_t) (0.1 * 48000.0);
    const double guideDb = 20.0 * std::log10 (gt::Guide::attackRms (played.data() + from, (int) (played.size() - from), 48000.0));
    INFO("player " << sumDb / notes << " dB, guide " << guideDb << " dB");
    CHECK(std::abs (guideDb - sumDb / notes) < 3.0);
    float peak = 0.0f;
    for (float v : played)
        peak = std::max (peak, std::abs (v));
    CHECK(peak < 1.0f);
}
