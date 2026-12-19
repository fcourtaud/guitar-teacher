// Lot 8: an effect on the headphone path must change what is heard and nothing that is detected.
// A small distortion processor stands in for Guitar Rig (the real plugin is checked by hand).
#include "audio_callback.h"

#include <catch2/catch_test_macros.hpp>

#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <vector>

namespace
{
// Heavy saturation, like an amp model: what Guitar Rig would do to the headphone signal.
class Saturation final : public juce::AudioProcessor
{
public:
    Saturation()
        : juce::AudioProcessor (BusesProperties()
                                    .withInput ("In", juce::AudioChannelSet::stereo())
                                    .withOutput ("Out", juce::AudioChannelSet::stereo()))
    {
    }

    int prepared = 0;

    const juce::String getName() const override { return "Saturation"; }
    void prepareToPlay (double, int) override { ++prepared; }
    void releaseResources() override {}
    void processBlock (juce::AudioBuffer<float>& buffer, juce::MidiBuffer&) override
    {
        for (int ch = 0; ch < buffer.getNumChannels(); ++ch)
            for (int i = 0; i < buffer.getNumSamples(); ++i)
                buffer.setSample (ch, i, std::tanh (20.0f * buffer.getSample (ch, i)) * 0.5f);
    }
    double getTailLengthSeconds() const override { return 0.0; }
    bool acceptsMidi() const override { return false; }
    bool producesMidi() const override { return false; }
    juce::AudioProcessorEditor* createEditor() override { return nullptr; }
    bool hasEditor() const override { return false; }
    int getNumPrograms() override { return 1; }
    int getCurrentProgram() override { return 0; }
    void setCurrentProgram (int) override {}
    const juce::String getProgramName (int) override { return {}; }
    void changeProgramName (int, const juce::String&) override {}
    void getStateInformation (juce::MemoryBlock&) override {}
    void setStateInformation (const void*, int) override {}
};

struct Run
{
    std::vector<float> output;
    std::vector<GtEvent> notes;
};

// A few seconds of guitar-like notes through the callback, with or without the effect.
Run play (bool withEffect)
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    if (withEffect)
        callback.getPluginSlot().install (std::make_unique<Saturation>());

    std::vector<float> input (48000 * 3, 0.0f);
    const int notes[] { 45, 52, 57, 64 };
    for (int n = 0; n < 4; ++n)
        for (size_t i = 0; i < 24000; ++i)
        {
            const double t = (double) i / 48000.0;
            const double f = 440.0 * std::pow (2.0, (notes[n] - 69) / 12.0);
            input[(size_t) (n * 30000) + i + 6000] += (float) (0.3 * std::exp (-3.0 * t) * (std::sin (2 * 3.14159265 * f * t) + 0.4 * std::sin (4 * 3.14159265 * f * t)));
        }

    Run run;
    std::vector<float> left (256), right (256);
    std::vector<GtEvent> batch (4096);
    for (size_t at = 0; at + 256 <= input.size(); at += 256)
    {
        const float* in[] { input.data() + at };
        float* outs[] { left.data(), right.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 2, 256, {});
        run.output.insert (run.output.end(), left.begin(), left.end());
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_NOTE_ON || batch[(size_t) i].type == GT_EVENT_ONSET)
                run.notes.push_back (batch[(size_t) i]);
    }
    return run;
}
} // namespace

TEST_CASE("The effect changes the headphones, not the detection", "[plugin]")
{
    const auto clean = play (false);
    const auto saturated = play (true);

    // Heard: the saturation is there.
    double difference = 0.0;
    for (size_t i = 0; i < clean.output.size(); ++i)
        difference = std::max (difference, (double) std::abs (clean.output[i] - saturated.output[i]));
    CHECK(difference > 0.1);

    // Detected: exactly the same notes and attacks, at the same times.
    REQUIRE(clean.notes.size() == saturated.notes.size());
    REQUIRE(clean.notes.size() >= 8);
    for (size_t i = 0; i < clean.notes.size(); ++i)
    {
        CHECK(clean.notes[i].type == saturated.notes[i].type);
        CHECK(clean.notes[i].midi == saturated.notes[i].midi);
        CHECK(clean.notes[i].time_s == saturated.notes[i].time_s);
        CHECK(clean.notes[i].cents == saturated.notes[i].cents);
    }
}

// Diagnostic, not run by default: the real Guitar Rig through the C API, from a native process.
// gt_engine_tests "[.guitarrig]"  (GT_RIG_AUDIO=1 also opens the WASAPI shared device first)
TEST_CASE("Guitar Rig loads through the C API", "[.guitarrig]")
{
    auto step = [] (const char* what) { std::printf ("%10.1f ms  %s\n", juce::Time::getMillisecondCounterHiRes(), what); std::fflush (stdout); };
    REQUIRE(gt_init() == GT_OK);
    step ("init");
    if (std::getenv ("GT_RIG_AUDIO") != nullptr)
    {
        CHECK(gt_open_audio ("Windows Audio", "Microphone Array (AMD Audio Device)", "Haut-parleurs (Realtek(R) Audio)", 0, 0, 0) == GT_OK);
        step ("audio open");
    }
    const int loaded = gt_plugin_load ("C:\\Program Files\\Common Files\\VST3\\Guitar Rig 7.vst3");
    step ("plugin load returned");
    CHECK(loaded == GT_OK);
    const int size = gt_plugin_get_state (nullptr, 0);
    std::printf ("state %d bytes\n", size);
    CHECK(size > 0);
    gt_plugin_unload();
    step ("unloaded");
    gt_shutdown();
    step ("shutdown");
}

// "Entendre la partition": the guide is a second guitar into the effect, so it gets the amp's sound.
namespace
{
std::vector<float> playGuide (bool withEffect, bool monitoring)
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    callback.setMonitoring (monitoring);
    if (withEffect)
        callback.getPluginSlot().install (std::make_unique<Saturation>());
    static const gt::Guide::Note notes[] { { 0.05, 0.5, 57 } };
    callback.getGuide().setNotes (notes, 1);
    callback.getGuide().setEnabled (true);
    callback.getTransport().send (gt::Transport::Command::Play);

    std::vector<float> silence (256, 0.0f), out (256), all;
    std::vector<GtEvent> batch (4096);
    for (int block = 0; block < 100; ++block)
    {
        const float* in[] { silence.data() };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
        all.insert (all.end(), out.begin(), out.end());
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            CHECK (batch[(size_t) i].type != GT_EVENT_NOTE_ON); // never heard by the detection
    }
    return all;
}

float peakOf (const std::vector<float>& s)
{
    float peak = 0.0f;
    for (float v : s)
        peak = std::max (peak, std::abs (v));
    return peak;
}
} // namespace

TEST_CASE("The guide goes through the effect", "[plugin][guide]")
{
    const auto clean = playGuide (false, true);
    const auto amped = playGuide (true, true);
    REQUIRE(peakOf (clean) > 0.01f);
    CHECK(peakOf (clean) < 0.45f);
    CHECK(peakOf (amped) > 0.45f); // the saturation (tanh x20, * 0.5) is heard on the guide
    CHECK(peakOf (amped) <= 0.5f);  // and nothing is added after it

    // Monitoring off (the guitar is not heard): the guide still goes through the amp.
    CHECK(peakOf (playGuide (true, false)) > 0.45f);
}

TEST_CASE("Bypass and removal give the raw guitar back", "[plugin]")
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    auto effect = std::make_unique<Saturation>();
    auto* raw = effect.get();
    callback.getPluginSlot().install (std::move (effect));
    CHECK(raw->prepared >= 1);

    std::vector<float> input (256, 0.01f), out (256);
    const float* in[] { input.data() };
    float* outs[] { out.data() };

    callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
    CHECK(out[10] > 0.05f); // saturated

    callback.getPluginSlot().setBypassed (true);
    callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
    CHECK(out[10] == 0.01f);

    callback.getPluginSlot().setBypassed (false);
    callback.getPluginSlot().remove();
    callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
    CHECK(out[10] == 0.01f);
}
