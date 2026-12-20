#include "gt_engine.h"

#include "engine.h"
#include "transcriber.h"
#include "wav_io.h"

#include <juce_core/juce_core.h>

#include <algorithm>
#include <cstring>
#include <filesystem>
#include <memory>
#include <mutex>
#include <string>

// The C# mirror (app/Interop/GtEvent.cs) relies on this exact layout.
static_assert (sizeof (GtEvent) == 64, "GtEvent layout changed: update GtEvent.cs");
static_assert (sizeof (GtExpectedEvent) == 56, "GtExpectedEvent layout changed: update GtExpectedEvent.cs");
static_assert (sizeof (GtHeardNote) == 24, "GtHeardNote layout changed: update NativeMethods.cs");

namespace
{
std::unique_ptr<gt::Engine> engine;
std::mutex errorMutex;
std::string lastError;

int fail (int code, const juce::String& message)
{
    std::scoped_lock lock (errorMutex);
    lastError = message.toStdString();
    return code;
}

// Writes text into buf when it fits (NUL included); always returns its byte length.
int writeText (const juce::String& text, char* buf, int size)
{
    const std::string utf8 = text.toStdString();
    const int length = (int) utf8.size();
    if (buf != nullptr && size > length)
        std::memcpy (buf, utf8.c_str(), (size_t) length + 1);
    return length;
}

template <typename Function>
int guarded (Function&& function)
{
    try
    {
        return function();
    }
    catch (const std::exception& e)
    {
        return fail (GT_ERR_INTERNAL, e.what());
    }
    catch (...)
    {
        return fail (GT_ERR_INTERNAL, "Unknown internal error.");
    }
}
} // namespace

const char* gt_version (void)
{
    // Built once, thread-safe since C++11; lives until the DLL is unloaded.
    static const std::string version = std::string (GT_ENGINE_VERSION) + " ("
        + juce::SystemStats::getJUCEVersion().toStdString() + ")";
    return version.c_str();
}

int gt_init (void)
{
    return guarded ([]
    {
        if (engine == nullptr)
            engine = std::make_unique<gt::Engine>();
        return GT_OK;
    });
}

void gt_shutdown (void)
{
    guarded ([]
    {
        engine.reset();
        return GT_OK;
    });
}

int gt_last_error (char* buf, int size)
{
    std::scoped_lock lock (errorMutex);
    const int length = (int) lastError.size();
    if (buf != nullptr && size > 0)
    {
        const int copied = juce::jmin (length, size - 1);
        std::memcpy (buf, lastError.data(), (size_t) copied);
        buf[copied] = '\0';
    }
    return length;
}

int gt_list_devices (char* json_out, int size)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        return writeText (juce::JSON::toString (engine->listDevices(), true), json_out, size);
    });
}

int gt_open_audio (const char* device_type, const char* in_dev, const char* out_dev,
                   int input_channel, int sample_rate, int buffer_size)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (device_type == nullptr || in_dev == nullptr || out_dev == nullptr)
            return fail (GT_ERR_INVALID_ARGUMENT, "Device type and names are required.");

        const auto error = engine->openAudio (juce::String::fromUTF8 (device_type),
                                              juce::String::fromUTF8 (in_dev),
                                              juce::String::fromUTF8 (out_dev),
                                              input_channel, sample_rate, buffer_size);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

void gt_close_audio (void)
{
    guarded ([]
    {
        if (engine != nullptr)
            engine->closeAudio();
        return GT_OK;
    });
}

int gt_get_audio_state (char* json_out, int size)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        return writeText (juce::JSON::toString (engine->getAudioState(), true), json_out, size);
    });
}

int gt_get_latency_ms (float* in_ms, float* out_ms)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (in_ms == nullptr || out_ms == nullptr)
            return fail (GT_ERR_INVALID_ARGUMENT, "Null output pointer.");
        return engine->getLatencyMs (*in_ms, *out_ms) ? GT_OK : fail (GT_ERR_AUDIO, "No audio device is open.");
    });
}

int gt_show_driver_panel (void)
{
    return guarded ([]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        return engine->showDriverPanel() ? GT_OK : fail (GT_ERR_AUDIO, "The open device has no driver panel.");
    });
}

int gt_simulate_input (const char* wav_path)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto error = engine->simulateInput (wav_path != nullptr ? juce::String::fromUTF8 (wav_path) : juce::String());
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

int gt_record_start (const char* wav_path, double max_seconds)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto error = engine->startRecording (wav_path != nullptr ? juce::String::fromUTF8 (wav_path) : juce::String(), max_seconds);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

int gt_record_anchor (int64_t* sample_out, double* position_s_out, double* tempo_ratio_out)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        gt::AudioCallback::RecordAnchor anchor;
        if (! engine->recordAnchor (anchor))
            return fail (GT_ERR_INVALID_ARGUMENT, "The song did not play during the recording.");
        if (sample_out != nullptr)
            *sample_out = anchor.sample;
        if (position_s_out != nullptr)
            *position_s_out = anchor.position;
        if (tempo_ratio_out != nullptr)
            *tempo_ratio_out = anchor.tempoRatio;
        return (int) GT_OK;
    });
}

int gt_record_start_time (double* engine_time_s_out)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const double start = engine->recordStartTime();
        if (start < 0.0)
            return fail (GT_ERR_INVALID_ARGUMENT, "Nothing was recorded yet.");
        if (engine_time_s_out != nullptr)
            *engine_time_s_out = start;
        return (int) GT_OK;
    });
}

int gt_transcribe_wav (const char* wav_path, GtHeardNote* out, int max)
{
    return guarded ([&]
    {
        if (wav_path == nullptr || *wav_path == 0 || max < 0 || (out == nullptr && max > 0))
            return fail (GT_ERR_INVALID_ARGUMENT, "No file given for the transcription.");
        gt::wav::Audio audio;
        try
        {
            audio = gt::wav::read (std::filesystem::path (juce::String::fromUTF8 (wav_path).toWideCharPointer()));
        }
        catch (const std::exception& e)
        {
            return fail (GT_ERR_INVALID_ARGUMENT, juce::String ("Unreadable WAV file: ") + e.what());
        }
        const auto notes = gt::Transcriber::transcribe (audio.samples.data(), audio.samples.size(), audio.sampleRate);
        for (int i = 0; i < std::min (max, (int) notes.size()); ++i)
            out[i] = { notes[(size_t) i].time, notes[(size_t) i].duration, notes[(size_t) i].midi, notes[(size_t) i].level };
        return (int) notes.size();
    });
}

int gt_record_stop (double* seconds_out)
{
    return guarded ([&]
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        double seconds = 0.0;
        const auto error = engine->stopRecording (seconds);
        if (seconds_out != nullptr)
            *seconds_out = seconds;
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

void gt_set_monitoring (int on)
{
    if (engine != nullptr)
        engine->setMonitoring (on != 0);
}

void gt_transport (int cmd, double position_s, float tempo_ratio)
{
    if (engine != nullptr)
        engine->transport (cmd, position_s, tempo_ratio);
}

void gt_set_loop (double start_s, double end_s)
{
    if (engine != nullptr)
        engine->setLoop (start_s, end_s);
}

int gt_set_beats (const double* times_s, const int32_t* accents, int count)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (count < 0 || (count > 0 && times_s == nullptr))
            return fail (GT_ERR_INVALID_ARGUMENT, "Invalid beat list.");
        engine->setBeats (times_s, accents, count);
        return GT_OK;
    });
}

void gt_set_metronome (int on, float gain)
{
    if (engine != nullptr)
        engine->setMetronome (on != 0, gain);
}

void gt_set_guide (int on, float gain)
{
    if (engine != nullptr)
        engine->setGuide (on != 0, gain);
}

int gt_set_guide_samples (const GtGuideSample* samples, int count)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (count < 0 || (count > 0 && samples == nullptr))
            return fail (GT_ERR_INVALID_ARGUMENT, "Invalid guide sample list.");
        engine->setGuideSamples (samples, count);
        return GT_OK;
    });
}

int gt_set_voice_clips (const GtVoiceClip* clips, int count)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (count < 0 || (count > 0 && clips == nullptr))
            return fail (GT_ERR_INVALID_ARGUMENT, "Invalid voice clip list.");
        engine->setVoiceClips (clips, count);
        return GT_OK;
    });
}

void gt_play_voice_clip (int index)
{
    if (engine != nullptr)
        engine->playVoiceClip (index);
}

void gt_set_latency_compensation (double seconds)
{
    if (engine != nullptr)
        engine->setLatencyCompensation (seconds);
}

int gt_load_expected (const GtExpectedEvent* events, int count)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (count < 0 || (count > 0 && events == nullptr))
            return fail (GT_ERR_INVALID_ARGUMENT, "Invalid expected event list.");
        engine->loadExpected (events, count);
        return GT_OK;
    });
}

void gt_set_tolerances (float timing_ms, float pitch_cents)
{
    if (engine != nullptr)
        engine->setTolerances (timing_ms, pitch_cents);
}

void gt_set_wait_mode (int on)
{
    if (engine != nullptr)
        engine->setWaitMode (on != 0);
}

void gt_set_rhythm_only (int on)
{
    if (engine != nullptr)
        engine->setRhythmOnly (on != 0);
}

void gt_set_lowest_frequency (float hz)
{
    if (engine != nullptr)
        engine->setLowestFrequency (hz);
}

int gt_plugin_load (const char* vst3_path)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (vst3_path == nullptr || *vst3_path == 0)
            return fail (GT_ERR_INVALID_ARGUMENT, "A VST3 path is required.");
        const auto error = engine->loadPlugin (juce::String::fromUTF8 (vst3_path));
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

void gt_plugin_unload (void)
{
    guarded ([]() -> int
    {
        if (engine != nullptr)
            engine->unloadPlugin();
        return GT_OK;
    });
}

int gt_plugin_get_state (void* buf, int size)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto state = engine->getPluginState();
        const int length = (int) state.getSize();
        if (buf != nullptr && size >= length)
            std::memcpy (buf, state.getData(), (size_t) length);
        return length;
    });
}

int gt_plugin_set_state (const void* buf, int size)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (buf == nullptr || size <= 0)
            return fail (GT_ERR_INVALID_ARGUMENT, "Empty plugin state.");
        const auto error = engine->setPluginState (buf, size);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

int gt_plugin_show_editor (int show)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto error = engine->showPluginEditor (show != 0);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

void gt_plugin_set_bypass (int bypass)
{
    if (engine != nullptr)
        engine->setPluginBypass (bypass != 0);
}

int gt_instrument_load (const char* vst3_path)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (vst3_path == nullptr || *vst3_path == 0)
            return fail (GT_ERR_INVALID_ARGUMENT, "A VST3 path is required.");
        const auto error = engine->loadInstrument (juce::String::fromUTF8 (vst3_path));
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

void gt_instrument_unload (void)
{
    guarded ([]() -> int
    {
        if (engine != nullptr)
            engine->unloadInstrument();
        return GT_OK;
    });
}

int gt_instrument_get_state (void* buf, int size)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto state = engine->getInstrumentState();
        const int length = (int) state.getSize();
        if (buf != nullptr && size >= length)
            std::memcpy (buf, state.getData(), (size_t) length);
        return length;
    });
}

int gt_instrument_set_state (const void* buf, int size)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        if (buf == nullptr || size <= 0)
            return fail (GT_ERR_INVALID_ARGUMENT, "Empty instrument state.");
        const auto error = engine->setInstrumentState (buf, size);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

int gt_instrument_show_editor (int show)
{
    return guarded ([&]() -> int
    {
        if (engine == nullptr)
            return fail (GT_ERR_NOT_INITIALISED, "gt_init has not been called.");
        const auto error = engine->showInstrumentEditor (show != 0);
        return error.isEmpty() ? GT_OK : fail (GT_ERR_AUDIO, error);
    });
}

int gt_instrument_editor_visible (void)
{
    return guarded ([]() -> int { return engine != nullptr && engine->isInstrumentEditorVisible() ? 1 : 0; });
}

int gt_poll_events (GtEvent* out, int max)
{
    if (engine == nullptr || out == nullptr || max <= 0)
        return 0;
    return engine->pollEvents (out, max);
}
