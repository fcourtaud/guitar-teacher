using System.Runtime.InteropServices;

namespace GuitarTeacher.Interop;

/// <summary>Raw P/Invoke declarations matching engine/include/gt_engine.h.</summary>
internal static partial class NativeMethods
{
    private const string Library = "gt_engine";

    internal const int GtOk = 0;

    // Returns a pointer owned by the engine: never freed on the managed side.
    [LibraryImport(Library, EntryPoint = "gt_version")]
    internal static partial nint GtVersion();

    [LibraryImport(Library, EntryPoint = "gt_init")]
    internal static partial int GtInit();

    [LibraryImport(Library, EntryPoint = "gt_shutdown")]
    internal static partial void GtShutdown();

    [LibraryImport(Library, EntryPoint = "gt_last_error")]
    internal static unsafe partial int GtLastError(byte* buffer, int size);

    [LibraryImport(Library, EntryPoint = "gt_list_devices")]
    internal static unsafe partial int GtListDevices(byte* json, int size);

    [LibraryImport(Library, EntryPoint = "gt_open_audio", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int GtOpenAudio(string deviceType, string input, string output,
                                            int inputChannel, int sampleRate, int bufferSize);

    [LibraryImport(Library, EntryPoint = "gt_close_audio")]
    internal static partial void GtCloseAudio();

    [LibraryImport(Library, EntryPoint = "gt_get_audio_state")]
    internal static unsafe partial int GtGetAudioState(byte* json, int size);

    [LibraryImport(Library, EntryPoint = "gt_show_driver_panel")]
    internal static partial int GtShowDriverPanel();

    [LibraryImport(Library, EntryPoint = "gt_simulate_input", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int GtSimulateInput(string? wavPath);

    [LibraryImport(Library, EntryPoint = "gt_record_start", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int GtRecordStart(string wavPath, double maxSeconds);

    [LibraryImport(Library, EntryPoint = "gt_record_stop")]
    internal static unsafe partial int GtRecordStop(double* seconds);

    [LibraryImport(Library, EntryPoint = "gt_record_anchor")]
    internal static unsafe partial int GtRecordAnchor(long* sample, double* positionSeconds, double* tempoRatio);

    [LibraryImport(Library, EntryPoint = "gt_record_start_time")]
    internal static unsafe partial int GtRecordStartTime(double* engineTimeSeconds);

    [LibraryImport(Library, EntryPoint = "gt_transcribe_wav", StringMarshalling = StringMarshalling.Utf8)]
    internal static unsafe partial int GtTranscribeWav(string wavPath, GtHeardNote* notes, int max);

    [LibraryImport(Library, EntryPoint = "gt_set_monitoring")]
    internal static partial void GtSetMonitoring(int on);

    [LibraryImport(Library, EntryPoint = "gt_transport")]
    internal static partial void GtTransport(int command, double positionSeconds, float tempoRatio);

    [LibraryImport(Library, EntryPoint = "gt_set_loop")]
    internal static partial void GtSetLoop(double startSeconds, double endSeconds);

    [LibraryImport(Library, EntryPoint = "gt_set_beats")]
    internal static unsafe partial int GtSetBeats(double* times, int* accents, int count);

    [LibraryImport(Library, EntryPoint = "gt_set_metronome")]
    internal static partial void GtSetMetronome(int on, float gain);

    [LibraryImport(Library, EntryPoint = "gt_set_guide")]
    internal static partial void GtSetGuide(int on, float gain);

    [LibraryImport(Library, EntryPoint = "gt_set_latency_compensation")]
    internal static partial void GtSetLatencyCompensation(double seconds);

    [LibraryImport(Library, EntryPoint = "gt_load_expected")]
    internal static unsafe partial int GtLoadExpected(GtExpectedEvent* events, int count);

    [LibraryImport(Library, EntryPoint = "gt_set_tolerances")]
    internal static partial void GtSetTolerances(float timingMs, float pitchCents);

    [LibraryImport(Library, EntryPoint = "gt_set_wait_mode")]
    internal static partial void GtSetWaitMode(int on);

    [LibraryImport(Library, EntryPoint = "gt_set_rhythm_only")]
    internal static partial void GtSetRhythmOnly(int on);

    [LibraryImport(Library, EntryPoint = "gt_set_guide_samples")]
    internal static unsafe partial int GtSetGuideSamples(GtGuideSample* samples, int count);

    [LibraryImport(Library, EntryPoint = "gt_set_voice_clips")]
    internal static unsafe partial int GtSetVoiceClips(GtVoiceClip* clips, int count);

    [LibraryImport(Library, EntryPoint = "gt_play_voice_clip")]
    internal static partial void GtPlayVoiceClip(int index);

    [LibraryImport(Library, EntryPoint = "gt_set_lowest_frequency")]
    internal static partial void GtSetLowestFrequency(float hz);

    [LibraryImport(Library, EntryPoint = "gt_plugin_load", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int GtPluginLoad(string vst3Path);

    [LibraryImport(Library, EntryPoint = "gt_plugin_unload")]
    internal static partial void GtPluginUnload();

    [LibraryImport(Library, EntryPoint = "gt_plugin_get_state")]
    internal static unsafe partial int GtPluginGetState(byte* buffer, int size);

    [LibraryImport(Library, EntryPoint = "gt_plugin_set_state")]
    internal static unsafe partial int GtPluginSetState(byte* buffer, int size);

    [LibraryImport(Library, EntryPoint = "gt_plugin_show_editor")]
    internal static partial int GtPluginShowEditor(int show);

    [LibraryImport(Library, EntryPoint = "gt_plugin_set_bypass")]
    internal static partial void GtPluginSetBypass(int bypass);

    [LibraryImport(Library, EntryPoint = "gt_instrument_load", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int GtInstrumentLoad(string vst3Path);

    [LibraryImport(Library, EntryPoint = "gt_instrument_unload")]
    internal static partial void GtInstrumentUnload();

    [LibraryImport(Library, EntryPoint = "gt_instrument_get_state")]
    internal static unsafe partial int GtInstrumentGetState(byte* buffer, int size);

    [LibraryImport(Library, EntryPoint = "gt_instrument_set_state")]
    internal static unsafe partial int GtInstrumentSetState(byte* buffer, int size);

    [LibraryImport(Library, EntryPoint = "gt_instrument_show_editor")]
    internal static partial int GtInstrumentShowEditor(int show);

    [LibraryImport(Library, EntryPoint = "gt_instrument_editor_visible")]
    internal static partial int GtInstrumentEditorVisible();

    [LibraryImport(Library, EntryPoint = "gt_poll_events")]
    internal static unsafe partial int GtPollEvents(GtEvent* events, int max);
}
