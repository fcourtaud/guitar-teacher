#pragma once

#include "event_queue.h"
#include "gt_engine.h"
#include "level_meter.h"
#include "note_detector.h"
#include "evaluator.h"
#include "guide.h"
#include "announcer.h"
#include "metronome.h"
#include "plugin_slot.h"
#include "transport.h"

#include <juce_audio_devices/juce_audio_devices.h>

#include <atomic>
#include <cstdint>
#include <vector>

namespace gt
{
using EngineEventQueue = EventQueue<GtEvent, 4096>;

// Real-time audio callback: raw guitar input -> meters, optional monitoring to every output.
// No allocation, no lock, no I/O in audioDeviceIOCallbackWithContext.
class AudioCallback final : public juce::AudioIODeviceCallback
{
public:
    explicit AudioCallback (EngineEventQueue& events) : events (events) {}

    static constexpr double levelEventsPerSecond = 30.0;

    void setMonitoring (bool on) noexcept { monitoring.store (on, std::memory_order_relaxed); }
    // Lowest pitch the detector searches (tunings lower than drop D).
    void setLowestFrequency (float hz) noexcept { detector.setLowestFrequency (hz); }
    bool isMonitoring() const noexcept { return monitoring.load (std::memory_order_relaxed); }

    // Seconds of audio processed since the device started.
    double getClockSeconds() const noexcept;

    void audioDeviceAboutToStart (juce::AudioIODevice* device) override;
    void audioDeviceStopped() override { running.store (false, std::memory_order_release); }

    /// True between the device's start and its stop: callbacks are coming.
    bool isRunning() const noexcept { return running.load (std::memory_order_acquire); }
    void audioDeviceIOCallbackWithContext (const float* const* inputs, int numInputs,
                                           float* const* outputs, int numOutputs, int numSamples,
                                           const juce::AudioIODeviceCallbackContext& context) override;

    // Same as audioDeviceAboutToStart, without a device (tests).
    void prepare (double sampleRate) noexcept;

    // Simulated input: these samples (at the device rate) replace the guitar until they run out.
    // Called from a non-real-time thread; the caller keeps the buffer alive until
    // waitForCallbacks() returned after clearing it with (nullptr, 0).
    void setSimulatedInput (const float* samples, int length) noexcept;
    bool isSimulating() const noexcept;

    // Recording of the raw guitar, exactly what the detector receives: the audio thread copies it
    // into this buffer (at the device rate) until the buffer is full. A non-null buffer starts a new
    // recording; nullptr stops it and keeps the count. Same hand-over rule as setSimulatedInput.
    void setRecordBuffer (float* buffer, int64_t capacity) noexcept;
    int64_t recordedSamples() const noexcept { return recordWritten.load (std::memory_order_acquire); }
    bool isRecording() const noexcept { return recordData.load (std::memory_order_acquire) != nullptr; }

    // Where the recording sits on the song: the first block recorded while the transport played
    // gives one pair (recorded sample, song position at that sample) and the tempo ratio. False
    // while the transport has not played during this recording.
    struct RecordAnchor
    {
        int64_t sample = -1;
        double position = 0.0;
        double tempoRatio = 1.0;
    };
    bool recordAnchor (RecordAnchor& anchor) const noexcept;

    // Lot 17: engine clock (getClockSeconds) at the first recorded sample; negative before any.
    double recordStartTime() const noexcept { return recordStartClock.load (std::memory_order_acquire); }

    // Waits until the audio thread has gone through `count` more callbacks (or the timeout).
    void waitForCallbacks (int count, int timeoutMs) const noexcept;

    // Song transport (commands from the control thread, clock advanced here).
    Transport& getTransport() noexcept { return transport; }
    Metronome& getMetronome() noexcept { return metronome; }
    Guide& getGuide() noexcept { return guide; }
    Announcer& getAnnouncer() noexcept { return announcer; }
    Evaluator& getEvaluator() noexcept { return evaluator; }
    PluginSlot& getPluginSlot() noexcept { return pluginSlot; }
    // The instrument that plays the song (Kontakt...): straight to the headphones, not through the
    // effect (it has its own amp). While one is installed, the guide sends it MIDI.
    PluginSlot& getInstrumentSlot() noexcept { return instrumentSlot; }

    // Round-trip latency (s) subtracted from the song position of input-derived events
    // (NoteOn, NoteOff, Pitch, Onset): the note is placed where the player meant it.
    void setLatencyCompensation (double seconds) noexcept
    {
        latencyCompensation.store (seconds);
        evaluator.setLatency (seconds);
    }

private:
    // Stamps every event with the song position at its own time, then queues it.
    struct QueueSink final : EventSink
    {
        explicit QueueSink (AudioCallback& o) : owner (o) {}
        void emit (const GtEvent& event) noexcept override;
        AudioCallback& owner;
    };

    void emitPosition (double engineTime) noexcept;

    EngineEventQueue& events;
    QueueSink sink { *this };
    Transport transport;
    Metronome metronome;
    Guide guide;
    Announcer announcer;
    Evaluator evaluator;
    ChordAnalyzer chordAnalyzer;
    PluginSlot pluginSlot { [this] { waitForCallbacks (2, 500); } };
    PluginSlot instrumentSlot { [this] { waitForCallbacks (2, 500); } };
    double lastBlockEndPosition = 0.0;
    std::atomic<double> latencyCompensation { 0.0 };
    double blockEndTime = 0.0; // engine time at the end of the block being processed
    NoteDetector detector;
    std::atomic<bool> monitoring { true };
    std::atomic<double> sampleRate { 48000.0 };
    std::atomic<int64_t> samplesProcessed { 0 };

    std::atomic<const float*> simulatedData { nullptr };
    std::atomic<int> simulatedLength { 0 };
    std::atomic<int> simulatedGeneration { 0 };
    std::atomic<int> simulatedPosition { 0 };
    int seenGeneration = 0;
    std::atomic<int64_t> callbackCount { 0 };
    std::atomic<bool> running { false };
    std::vector<float> simulatedBlock; // scratch, sized in prepare()
    std::vector<float> guideBlock;     // the guide alone, then guitar + guide into the effect
    std::vector<float> effectMix;

    std::atomic<float*> recordData { nullptr };
    std::atomic<int64_t> recordCapacity { 0 };
    std::atomic<int64_t> recordWritten { 0 };
    std::atomic<int64_t> anchorSample { -1 };
    std::atomic<double> recordStartClock { -1.0 };
    std::atomic<double> anchorPosition { 0.0 };
    std::atomic<double> anchorTempo { 1.0 };

    PeakMeter inputMeter, outputMeter;
    int samplesPerLevelEvent = 1600;
    int samplesSinceLevelEvent = 0;
};
} // namespace gt
