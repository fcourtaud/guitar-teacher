#pragma once

#include <juce_audio_processors/juce_audio_processors.h>

#include <atomic>
#include <functional>
#include <memory>

namespace gt
{
// A VST3 on the headphone path: the effect (Guitar Rig) between the raw guitar and the headphones
// (process), or the instrument that plays the song's notes (render). Detection never reads its
// output. install() / remove() run on the message thread; process() and render() on the audio thread.
class PluginSlot
{
public:
    // waitForAudio: blocks until the audio thread went through a couple of callbacks, so a
    // processor can be freed once it is no longer reachable.
    explicit PluginSlot (std::function<void()> waitForAudio) : waitForAudio (std::move (waitForAudio)) {}
    ~PluginSlot();

    // Message thread. Prepares the processor for the device and makes it active.
    void install (std::unique_ptr<juce::AudioProcessor> processor);
    void remove();
    juce::AudioProcessor* current() const noexcept { return owned.get(); }

    // Device start (not the audio callback): sizes the buffers and prepares the processor.
    void prepare (double sampleRate, int maxBlockSize);

    void setBypassed (bool bypass) noexcept { bypassed.store (bypass); }
    bool isBypassed() const noexcept { return bypassed.load(); }

    // Audio thread: guitar (mono) through the effect into every output channel.
    // Returns false when there is no active effect (the caller then copies the raw guitar).
    bool process (const float* guitar, float* const* outputs, int numOutputs, int numSamples) noexcept;

    // Audio thread: the instrument plays `notes` (MIDI of the block) and its sound is added into
    // every output channel. Called on every block while installed (the notes ring on). False when
    // there is no active instrument.
    bool render (juce::MidiBuffer& notes, float* const* outputs, int numOutputs, int numSamples, float gain = 1.0f) noexcept;

private:
    std::function<void()> waitForAudio;
    std::unique_ptr<juce::AudioProcessor> owned;
    std::atomic<juce::AudioProcessor*> active { nullptr };
    std::atomic<bool> bypassed { false };
    juce::AudioBuffer<float> buffer;
    juce::MidiBuffer midi;
    double sampleRate = 48000.0;
    int maxBlock = 0;
};
} // namespace gt
