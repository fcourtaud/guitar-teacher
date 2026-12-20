#pragma once

#include "audio_callback.h"

#include <juce_audio_processors/juce_audio_processors.h>

#include <juce_audio_devices/juce_audio_devices.h>

#include <memory>

namespace gt
{
// Owns the JUCE message thread, the audio device and the event queue.
// Public methods are called from one non-real-time caller thread (the .NET side);
// device work is forwarded to the message thread, as JUCE requires.
class Engine
{
public:
    Engine();
    ~Engine();

    // Device types we support (ASIO, WASAPI flavours) with their input and output device names.
    juce::var listDevices();

    // Returns an empty string on success, else the error.
    juce::String openAudio (const juce::String& type, const juce::String& input, const juce::String& output,
                            int inputChannel, int sampleRate, int bufferSize);
    void closeAudio();

    juce::var getAudioState();
    bool getLatencyMs (float& inputMs, float& outputMs);

    // Shows the driver's settings window asynchronously; false if the device has none.
    bool showDriverPanel();

    // Plays a WAV file as if it were the guitar (resampled to the device rate); empty path stops.
    // Returns an empty string on success, else the error.
    juce::String simulateInput (const juce::String& wavPath);

    // Records the raw guitar (what the detector hears) to a mono WAV file, up to maxSeconds.
    // Errors as text, empty on success. stopRecording writes the file and gives its length.
    juce::String startRecording (const juce::String& wavPath, double maxSeconds);
    juce::String stopRecording (double& seconds);
    bool recordAnchor (AudioCallback::RecordAnchor& anchor) const noexcept { return callback.recordAnchor (anchor); }
    double recordStartTime() const noexcept { return callback.recordStartTime(); }

    void setMonitoring (bool on) noexcept { callback.setMonitoring (on); }
    int pollEvents (GtEvent* out, int max) noexcept { return events.pop (out, max); }

    // Song transport (see gt_transport / gt_set_loop).
    void transport (int command, double position, float tempoRatio) noexcept;
    void setLoop (double start, double end) noexcept;

    // Metronome beat grid (copied) and settings; see gt_set_beats.
    void setBeats (const double* times, const int32_t* accents, int count);
    void setMetronome (bool on, float gain) noexcept;

    // The song played as a guide (see gt_set_guide); its notes come from loadExpected.
    void setGuide (bool on, float gain) noexcept;
    // Recorded notes of the user's guitar for the guide (copied; see gt_set_guide_samples).
    void setGuideSamples (const GtGuideSample* samples, int count);
    void setVoiceClips (const GtVoiceClip* clips, int count);
    void playVoiceClip (int index) noexcept;
    void setLatencyCompensation (double seconds) noexcept { callback.setLatencyCompensation (seconds); }

    // Evaluation (see gt_load_expected).
    void loadExpected (const GtExpectedEvent* newEvents, int count);
    void setTolerances (float timingMs, float pitchCents) noexcept { callback.getEvaluator().setTolerances (timingMs, pitchCents); }
    void setWaitMode (bool on) noexcept { callback.getEvaluator().setWaitMode (on); }
    void setRhythmOnly (bool on) noexcept { callback.getEvaluator().setRhythmOnly (on); }
    void setLowestFrequency (float hz) noexcept { callback.setLowestFrequency (hz); }

    // Effect plugin (lot 8) and instrument that plays the song (lot 13). Errors as text, empty on success.
    juce::String loadPlugin (const juce::String& vst3Path) { return loadVst3 (false, vst3Path); }
    void unloadPlugin() { unloadVst3 (false); }
    juce::MemoryBlock getPluginState() { return getVst3State (false); }
    juce::String setPluginState (const void* data, int size) { return setVst3State (false, data, size); }
    juce::String showPluginEditor (bool show) { return showVst3Editor (false, show); }
    void setPluginBypass (bool bypass) noexcept { callback.getPluginSlot().setBypassed (bypass); }

    juce::String loadInstrument (const juce::String& vst3Path) { return loadVst3 (true, vst3Path); }
    void unloadInstrument() { unloadVst3 (true); }
    juce::MemoryBlock getInstrumentState() { return getVst3State (true); }
    juce::String setInstrumentState (const void* data, int size) { return setVst3State (true, data, size); }
    juce::String showInstrumentEditor (bool show) { return showVst3Editor (true, show); }
    bool isInstrumentEditorVisible() { return isEditorVisible (true); }

    static bool isSupportedType (const juce::String& typeName);

private:
    class MessageThread;
    class EditorWindow;

    template <typename Function>
    auto onMessageThread (Function&& function);

    PluginSlot& slotFor (bool instrument) noexcept;
    juce::String loadVst3 (bool instrument, const juce::String& vst3Path);
    void unloadVst3 (bool instrument);
    juce::MemoryBlock getVst3State (bool instrument);
    juce::String setVst3State (bool instrument, const void* data, int size);
    juce::String showVst3Editor (bool instrument, bool show);
    bool isEditorVisible (bool instrument);

    std::unique_ptr<MessageThread> messageThread;
    EngineEventQueue events;
    AudioCallback callback { events };
    std::unique_ptr<juce::AudioDeviceManager> deviceManager; // lives on the message thread
    int inputChannel = 0;
    std::vector<float> simulatedSamples; // read by the audio thread while simulating
    std::vector<float> recordSamples;    // written by the audio thread while recording
    juce::String recordPath;
    double recordRate = 48000.0;
    std::vector<Metronome::Beat> beats;  // read by the audio thread
    std::vector<Guide::Note> guideNotes; // read by the audio thread
    std::vector<Guide::Sample> guideSamples; // read by the audio thread
    std::vector<Announcer::Clip> voiceClips;  // read by the audio thread
    std::vector<Evaluator::Expected> expected; // read and updated by the audio thread
    std::unique_ptr<juce::AudioPluginFormatManager> pluginFormats; // message thread
    std::unique_ptr<EditorWindow> editorWindow;                    // message thread
    std::unique_ptr<EditorWindow> instrumentWindow;                // message thread
};
} // namespace gt
