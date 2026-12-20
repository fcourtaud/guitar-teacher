#include "engine.h"
#include "wav_io.h"

#include <algorithm>

namespace gt
{
//==============================================================================
// JUCE's MessageManager must be created on the thread that pumps its messages: on Windows its
// hidden message window belongs to that thread. The host (.NET) has its own UI loop, so the
// engine runs a dedicated one.
class Engine::MessageThread final : public juce::Thread
{
public:
    MessageThread() : juce::Thread ("gt_engine message thread")
    {
        startThread (juce::Thread::Priority::high);
        ready.wait (10000);
    }

    ~MessageThread() override
    {
        if (auto* mm = juce::MessageManager::getInstanceWithoutCreating())
            mm->stopDispatchLoop();
        stopThread (5000);
    }

    void run() override
    {
        // GUI initialisation on this thread: the plugin editor windows (lot 8) live here.
        juce::initialiseJuce_GUI();
        auto* mm = juce::MessageManager::getInstance();
        mm->setCurrentThreadAsMessageThread();
        ready.signal();
        mm->runDispatchLoop();
        juce::shutdownJuce_GUI();
    }

private:
    juce::WaitableEvent ready;
};

// The plugin's own editor in a window of the engine's message thread. Closing hides it.
class Engine::EditorWindow final : public juce::DocumentWindow
{
public:
    EditorWindow (juce::AudioProcessorEditor* editor, const juce::String& title)
        : juce::DocumentWindow (title, juce::Colours::black, juce::DocumentWindow::closeButton | juce::DocumentWindow::minimiseButton)
    {
        setUsingNativeTitleBar (true);
        setContentOwned (editor, true);
        setResizable (editor->isResizable(), false);
        centreWithSize (getWidth(), getHeight());
        setAlwaysOnTop (true);
    }

    void closeButtonPressed() override { setVisible (false); }
};

template <typename Function>
auto Engine::onMessageThread (Function&& function)
{
    return juce::MessageManager::callSync (std::forward<Function> (function));
}

//==============================================================================
Engine::Engine() : messageThread (std::make_unique<MessageThread>()) {}

Engine::~Engine()
{
    unloadVst3 (true);
    unloadVst3 (false);
    closeAudio();
    messageThread.reset();
}

PluginSlot& Engine::slotFor (bool instrument) noexcept
{
    return instrument ? callback.getInstrumentSlot() : callback.getPluginSlot();
}

juce::String Engine::loadVst3 (bool instrument, const juce::String& vst3Path)
{
    unloadVst3 (instrument);
    auto result = onMessageThread ([&]() -> juce::String
    {
        if (pluginFormats == nullptr)
        {
            pluginFormats = std::make_unique<juce::AudioPluginFormatManager>();
            pluginFormats->addFormat (std::make_unique<juce::VST3PluginFormat>());
        }
        juce::OwnedArray<juce::PluginDescription> types;
        juce::VST3PluginFormat vst3;
        vst3.findAllTypesForFile (types, vst3Path);
        if (types.isEmpty())
            return "No VST3 plugin found in " + vst3Path;

        juce::String error;
        auto instance = pluginFormats->createPluginInstance (*types[0], 48000.0, 512, error);
        if (instance == nullptr)
            return "The plugin could not be created: " + error;
        if (instrument)
            instance->enableAllBuses();
        slotFor (instrument).install (std::move (instance));
        if (instrument)
            callback.getGuide().setMidiOutput (true);
        return {};
    });
    return result.value_or ("Engine message thread unavailable.");
}

void Engine::unloadVst3 (bool instrument)
{
    onMessageThread ([this, instrument]
    {
        (instrument ? instrumentWindow : editorWindow).reset(); // the editor goes before its processor
        if (instrument)
            callback.getGuide().setMidiOutput (false);
        slotFor (instrument).remove();
    });
}

juce::MemoryBlock Engine::getVst3State (bool instrument)
{
    auto result = onMessageThread ([this, instrument]
    {
        juce::MemoryBlock state;
        if (auto* plugin = slotFor (instrument).current())
            plugin->getStateInformation (state);
        return state;
    });
    return result.value_or (juce::MemoryBlock());
}

juce::String Engine::setVst3State (bool instrument, const void* data, int size)
{
    auto result = onMessageThread ([&]() -> juce::String
    {
        auto* plugin = slotFor (instrument).current();
        if (plugin == nullptr)
            return "No plugin loaded.";
        plugin->setStateInformation (data, size);
        return {};
    });
    return result.value_or ("Engine message thread unavailable.");
}

juce::String Engine::showVst3Editor (bool instrument, bool show)
{
    auto result = onMessageThread ([&]() -> juce::String
    {
        auto* plugin = slotFor (instrument).current();
        if (plugin == nullptr)
            return "No plugin loaded.";
        auto& window = instrument ? instrumentWindow : editorWindow;
        if (! show)
        {
            if (window != nullptr)
                window->setVisible (false);
            return {};
        }
        if (window == nullptr)
        {
            auto* editor = plugin->createEditorAndMakeActive();
            if (editor == nullptr)
                return "This plugin has no editor.";
            window = std::make_unique<EditorWindow> (editor, plugin->getName() + " - Guitar Teacher");
        }
        window->setVisible (true);
        window->toFront (true);
        return {};
    });
    return result.value_or ("Engine message thread unavailable.");
}

bool Engine::isEditorVisible (bool instrument)
{
    auto result = onMessageThread ([this, instrument]
    {
        const auto& window = instrument ? instrumentWindow : editorWindow;
        return window != nullptr && window->isVisible();
    });
    return result.value_or (false);
}

bool Engine::isSupportedType (const juce::String& typeName)
{
    // DirectSound is too slow for monitoring; everything else JUCE offers on Windows is kept.
    return typeName == "ASIO" || typeName.startsWith ("Windows Audio");
}

juce::var Engine::listDevices()
{
    auto result = onMessageThread ([]
    {
        juce::AudioDeviceManager scanner;
        juce::OwnedArray<juce::AudioIODeviceType> types;
        scanner.createAudioDeviceTypes (types);

        // ASIO first: it is the recommended driver for the guitar (lowest latency).
        std::stable_sort (types.begin(), types.end(), [] (auto* a, auto* b)
        {
            return a->getTypeName() == "ASIO" && b->getTypeName() != "ASIO";
        });

        juce::Array<juce::var> list;
        for (auto* type : types)
        {
            if (! isSupportedType (type->getTypeName()))
                continue;

            type->scanForDevices();
            auto* entry = new juce::DynamicObject();
            entry->setProperty ("type", type->getTypeName());
            entry->setProperty ("separateInputsAndOutputs", type->hasSeparateInputsAndOutputs());

            juce::Array<juce::var> inputs, outputs;
            for (const auto& name : type->getDeviceNames (true))
                inputs.add (name);
            for (const auto& name : type->getDeviceNames (false))
                outputs.add (name);
            entry->setProperty ("inputs", inputs);
            entry->setProperty ("outputs", outputs);
            list.add (juce::var (entry));
        }
        return juce::var (list);
    });
    return result.value_or (juce::var (juce::Array<juce::var>()));
}

juce::String Engine::openAudio (const juce::String& type, const juce::String& input, const juce::String& output,
                                int channel, int sampleRate, int bufferSize)
{
    if (! isSupportedType (type))
        return "Unsupported device type: " + type;
    if (channel < 0 || channel > 255)
        return "Invalid input channel: " + juce::String (channel);

    closeAudio();

    auto result = onMessageThread ([&]() -> juce::String
    {
        auto manager = std::make_unique<juce::AudioDeviceManager>();

        // One explicit setup, opened once: avoids JUCE opening default devices first.
        juce::XmlElement state ("DEVICESETUP");
        state.setAttribute ("deviceType", type);
        state.setAttribute ("audioInputDeviceName", input);
        state.setAttribute ("audioOutputDeviceName", output);
        if (sampleRate > 0)
            state.setAttribute ("audioDeviceRate", sampleRate);
        if (bufferSize > 0)
            state.setAttribute ("audioDeviceBufferSize", bufferSize);
        juce::BigInteger inputChannels;
        inputChannels.setBit (channel);
        state.setAttribute ("audioDeviceInChans", inputChannels.toString (2));

        auto error = manager->initialise (1, 2, &state, false);
        if (error.isEmpty() && manager->getCurrentAudioDevice() == nullptr)
            error = "The device could not be opened.";
        if (error.isEmpty() && manager->getCurrentAudioDeviceType() != type)
            error = "Device type not available: " + type;
        if (error.isNotEmpty())
            return error;

        // Some ASIO drivers (ASIO4ALL) change their preferred size when the sample rate is set, and
        // JUCE then falls back to that preferred size on the first open. A second setup at the
        // now-current rate keeps the size that was asked for.
        if (auto* device = manager->getCurrentAudioDevice();
            bufferSize > 0 && device->getCurrentBufferSizeSamples() != bufferSize
            && device->getAvailableBufferSizes().contains (bufferSize))
        {
            auto setup = manager->getAudioDeviceSetup();
            setup.bufferSize = bufferSize;
            error = manager->setAudioDeviceSetup (setup, true);
            if (error.isNotEmpty())
                return error;
        }

        events.clear();
        manager->addAudioCallback (&callback);
        deviceManager = std::move (manager);
        return {};
    });

    if (! result.has_value())
        return "Engine message thread unavailable.";
    if (result->isEmpty())
        inputChannel = channel;
    return *result;
}

juce::String Engine::simulateInput (const juce::String& wavPath)
{
    // Stop the current simulation and let the audio thread leave the old buffer before freeing it.
    callback.setSimulatedInput (nullptr, 0);
    callback.waitForCallbacks (2, 500);
    simulatedSamples.clear();
    simulatedSamples.shrink_to_fit();

    if (wavPath.isEmpty())
        return {};

    const auto state = getAudioState();
    if (! (bool) state.getProperty ("open", false))
        return "Open an audio device first: the simulated input replaces its guitar channel.";
    const double deviceRate = state.getProperty ("sampleRate", 48000.0);

    wav::Audio audio;
    try
    {
        audio = wav::read (std::filesystem::path (wavPath.toWideCharPointer()));
    }
    catch (const std::exception& e)
    {
        return e.what();
    }

    // Linear resampling to the device rate: enough for a test signal.
    const double ratio = audio.sampleRate / deviceRate;
    const auto length = (size_t) ((double) audio.samples.size() / ratio);
    simulatedSamples.resize (length);
    for (size_t i = 0; i < length; ++i)
    {
        const double at = (double) i * ratio;
        const auto index = (size_t) at;
        const double frac = at - (double) index;
        const float a = audio.samples[index];
        const float b = index + 1 < audio.samples.size() ? audio.samples[index + 1] : a;
        simulatedSamples[i] = (float) (a + (b - a) * frac);
    }
    callback.setSimulatedInput (simulatedSamples.data(), (int) simulatedSamples.size());
    return {};
}

juce::String Engine::startRecording (const juce::String& wavPath, double maxSeconds)
{
    // A recording in progress is dropped: the audio thread must leave its buffer first.
    callback.setRecordBuffer (nullptr, 0);
    callback.waitForCallbacks (2, 500);

    if (wavPath.isEmpty())
        return "No file given for the recording.";
    const auto state = getAudioState();
    if (! (bool) state.getProperty ("open", false))
        return "Open an audio device first: the recording takes its guitar channel.";
    recordRate = state.getProperty ("sampleRate", 48000.0);
    const auto capacity = (int64_t) (juce::jlimit (1.0, 3600.0, maxSeconds) * recordRate);
    try
    {
        recordSamples.assign ((size_t) capacity, 0.0f);
    }
    catch (const std::bad_alloc&)
    {
        return "Not enough memory for a recording of this length.";
    }
    recordPath = wavPath;
    callback.setRecordBuffer (recordSamples.data(), capacity);
    return {};
}

juce::String Engine::stopRecording (double& seconds)
{
    seconds = 0.0;
    if (recordPath.isEmpty())
        return "No recording in progress.";
    callback.setRecordBuffer (nullptr, 0);
    callback.waitForCallbacks (2, 500);

    wav::Audio audio;
    audio.sampleRate = recordRate;
    audio.samples.assign (recordSamples.begin(), recordSamples.begin() + (std::ptrdiff_t) callback.recordedSamples());
    const auto path = std::filesystem::path (recordPath.toWideCharPointer());
    recordPath = {};
    recordSamples.clear();
    recordSamples.shrink_to_fit();
    try
    {
        if (path.has_parent_path())
            std::filesystem::create_directories (path.parent_path());
        wav::write (path, audio);
    }
    catch (const std::exception& e)
    {
        return e.what();
    }
    seconds = (double) audio.samples.size() / recordRate;
    return {};
}

void Engine::closeAudio()
{
    callback.setSimulatedInput (nullptr, 0);
    callback.setRecordBuffer (nullptr, 0); // a recording is dropped with its device
    if (deviceManager == nullptr)
        return;
    onMessageThread ([this]
    {
        deviceManager->removeAudioCallback (&callback);
        deviceManager->closeAudioDevice();
        deviceManager.reset();
    });
}

juce::var Engine::getAudioState()
{
    auto result = onMessageThread ([this]
    {
        auto* state = new juce::DynamicObject();
        auto* device = deviceManager != nullptr ? deviceManager->getCurrentAudioDevice() : nullptr;
        state->setProperty ("open", device != nullptr);
        if (device == nullptr)
            return juce::var (state);

        const auto setup = deviceManager->getAudioDeviceSetup();
        const double rate = device->getCurrentSampleRate();
        const int buffer = device->getCurrentBufferSizeSamples();

        juce::Array<juce::var> channelNames, rates, buffers;
        for (const auto& name : device->getInputChannelNames())
            channelNames.add (name);
        for (auto r : device->getAvailableSampleRates())
            rates.add (r);
        for (auto b : device->getAvailableBufferSizes())
            buffers.add (b);

        state->setProperty ("type", deviceManager->getCurrentAudioDeviceType());
        state->setProperty ("input", setup.inputDeviceName);
        state->setProperty ("output", setup.outputDeviceName);
        state->setProperty ("inputChannel", inputChannel);
        state->setProperty ("inputChannels", channelNames);
        state->setProperty ("sampleRate", rate);
        state->setProperty ("bufferSize", buffer);
        state->setProperty ("sampleRates", rates);
        state->setProperty ("bufferSizes", buffers);
        state->setProperty ("bufferMs", 1000.0 * buffer / rate);
        state->setProperty ("inputLatencyMs", 1000.0 * device->getInputLatencyInSamples() / rate);
        state->setProperty ("outputLatencyMs", 1000.0 * device->getOutputLatencyInSamples() / rate);
        state->setProperty ("monitoring", callback.isMonitoring());
        state->setProperty ("simulating", callback.isSimulating());
        state->setProperty ("recording", callback.isRecording());
        state->setProperty ("recordedSeconds", (double) callback.recordedSamples() / device->getCurrentSampleRate());
        auto* plugin = callback.getPluginSlot().current();
        state->setProperty ("plugin", plugin != nullptr ? plugin->getName() : juce::String());
        auto* instrument = callback.getInstrumentSlot().current();
        state->setProperty ("instrument", instrument != nullptr ? instrument->getName() : juce::String());
        state->setProperty ("pluginBypassed", callback.getPluginSlot().isBypassed());
        return juce::var (state);
    });
    return result.value_or (juce::var());
}

void Engine::transport (int command, double position, float tempoRatio) noexcept
{
    auto& t = callback.getTransport();
    switch (command)
    {
        case GT_TRANSPORT_PLAY:  t.send (Transport::Command::Play); break;
        case GT_TRANSPORT_PAUSE: t.send (Transport::Command::Pause); break;
        case GT_TRANSPORT_SEEK:  t.send (Transport::Command::Seek, position); break;
        case GT_TRANSPORT_TEMPO: t.send (Transport::Command::Tempo, tempoRatio); break;
        default: break;
    }
}

void Engine::setLoop (double start, double end) noexcept
{
    callback.getTransport().send (Transport::Command::Loop, start, end);
}

void Engine::setBeats (const double* times, const int32_t* accents, int count)
{
    // Let the audio thread leave the old grid before freeing it.
    callback.getMetronome().setBeats (nullptr, 0);
    callback.waitForCallbacks (2, 500);
    beats.clear();
    for (int i = 0; i < count; ++i)
        beats.push_back ({ times[i], accents != nullptr && accents[i] != 0 });
    std::sort (beats.begin(), beats.end(), [] (const auto& a, const auto& b) { return a.time < b.time; });
    callback.getMetronome().setBeats (beats.data(), (int) beats.size());
}

void Engine::loadExpected (const GtExpectedEvent* newEvents, int count)
{
    // Let the audio thread leave the old list before freeing it.
    callback.getEvaluator().setExpected (nullptr, 0);
    callback.getGuide().setNotes (nullptr, 0);
    callback.waitForCallbacks (2, 500);
    expected.clear();
    for (int i = 0; i < count; ++i)
        expected.push_back ({ newEvents[i] });
    std::stable_sort (expected.begin(), expected.end(),
                      [] (const auto& a, const auto& b) { return a.event.time_s < b.event.time_s; });
    callback.getEvaluator().setExpected (expected.data(), (int) expected.size());

    // The same notes, one per string, for the guide voice.
    // Lot 28: an upstroke is strummed from the highest string; a muted strum is three muted strings.
    guideNotes.clear();
    for (const auto& e : expected)
    {
        const bool up = (e.event.techniques & Evaluator::upStroke) != 0;
        for (int n = 0; n < std::clamp (e.event.note_count, 0, 6); ++n)
            guideNotes.push_back ({ e.event.time_s, e.event.duration_s, e.event.midi[n], up });
        if (e.event.note_count == 0 && (e.event.techniques & Evaluator::mutedStrum) != 0)
            for (int midi : { 45, 50, 55 })
                guideNotes.push_back ({ e.event.time_s, 0.05, midi, up, true });
    }
    Guide::strum (guideNotes, 0.009); // chords played like a downstroke, not as a block
    callback.getGuide().setNotes (guideNotes.data(), (int) guideNotes.size());
}

void Engine::setGuide (bool on, float gain) noexcept
{
    callback.getGuide().setEnabled (on);
    callback.getGuide().setGain (juce::jlimit (0.0f, 1.0f, gain));
}

void Engine::setGuideSamples (const GtGuideSample* samples, int count)
{
    // Let the audio thread leave the old notes before freeing them (none at start-up: no wait).
    if (! guideSamples.empty())
    {
        callback.getGuide().setSamples (nullptr, 0);
        callback.waitForCallbacks (2, 500);
    }
    guideSamples.clear();
    for (int i = 0; i < count; ++i)
    {
        const auto& s = samples[i];
        if (s.data == nullptr || s.length < 2 || s.sample_rate <= 0.0)
            continue;
        Guide::Sample sample;
        sample.midi = s.midi;
        sample.rate = s.sample_rate;
        sample.data.assign (s.data, s.data + s.length);
        // Same loudness for every note: its attack level at 1 (lot 26; the guide scales it to the
        // player's own attacks).
        const float level = Guide::attackRms (sample.data.data(), (int) sample.data.size(), sample.rate);
        if (level <= 0.0f)
            continue;
        for (float& v : sample.data)
            v /= level;
        guideSamples.push_back (std::move (sample));
    }
    callback.getGuide().setSamples (guideSamples.empty() ? nullptr : guideSamples.data(), (int) guideSamples.size());
}

void Engine::setVoiceClips (const GtVoiceClip* clips, int count)
{
    // Same hand-over as the guide's samples: the audio thread leaves the old clips before they are freed.
    // Without a running device no callback reads them: no wait (the app sends clips at each tempo change).
    if (! voiceClips.empty())
    {
        callback.getAnnouncer().setClips (nullptr, 0);
        if (callback.isRunning())
            callback.waitForCallbacks (2, 500);
    }
    voiceClips.clear();
    for (int i = 0; i < count; ++i)
    {
        const auto& c = clips[i];
        Announcer::Clip clip;
        if (c.data != nullptr && c.length >= 2 && c.sample_rate > 0.0)
        {
            clip.rate = c.sample_rate;
            clip.data.assign (c.data, c.data + c.length);
            // Brought to a loudness of 1: the announcer plays it at the player's own level.
            if (const float level = Announcer::loudestRms (clip.data.data(), (int) clip.data.size(), clip.rate); level > 1.0e-4f)
                for (float& v : clip.data)
                    v /= level;
        }
        voiceClips.push_back (std::move (clip)); // an empty clip keeps the indexes: it plays nothing
    }
    callback.getAnnouncer().setClips (voiceClips.empty() ? nullptr : voiceClips.data(), (int) voiceClips.size());
}

void Engine::playVoiceClip (int index) noexcept
{
    callback.getAnnouncer().play (index);
}

void Engine::setMetronome (bool on, float gain) noexcept
{
    callback.getMetronome().setEnabled (on);
    callback.getMetronome().setGain (juce::jlimit (0.0f, 1.0f, gain));
}

bool Engine::showDriverPanel()
{
    const auto hasPanel = onMessageThread ([this]
    {
        auto* device = deviceManager != nullptr ? deviceManager->getCurrentAudioDevice() : nullptr;
        return device != nullptr && device->hasControlPanel();
    });
    if (! hasPanel.value_or (false))
        return false;

    // Driver panels can be modal: run it on the message thread without blocking the caller.
    juce::MessageManager::callAsync ([this]
    {
        if (auto* device = deviceManager != nullptr ? deviceManager->getCurrentAudioDevice() : nullptr)
            device->showControlPanel();
    });
    return true;
}

bool Engine::getLatencyMs (float& inputMs, float& outputMs)
{
    const auto state = getAudioState();
    if (! (bool) state.getProperty ("open", false))
        return false;
    inputMs = (float) (double) state.getProperty ("inputLatencyMs", 0.0);
    outputMs = (float) (double) state.getProperty ("outputLatencyMs", 0.0);
    return true;
}
} // namespace gt
