// gt_engine.h - C API of the real-time guitar engine, consumed by .NET through P/Invoke.
// Grows lot by lot; see docs/dossier.md, section "API du moteur".
//
// Threading: every function may be called from any single non-real-time thread, but not
// concurrently. Device work runs on the engine's own JUCE message thread.
// Strings are UTF-8. Functions returning int return GT_OK (0) or a negative GT_ERR_* code;
// gt_last_error() then describes the failure.
#pragma once

#include <stdint.h>

#if defined(_WIN32)
  #if defined(GT_ENGINE_BUILD)
    #define GT_API __declspec(dllexport)
  #else
    #define GT_API __declspec(dllimport)
  #endif
#else
  #define GT_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

enum
{
    GT_OK = 0,
    GT_ERR_NOT_INITIALISED = -1,
    GT_ERR_INVALID_ARGUMENT = -2,
    GT_ERR_AUDIO = -3,
    GT_ERR_INTERNAL = -4
};

enum GtEventType
{
    GT_EVENT_LEVEL = 1,     // lot 1: peak levels since the previous Level event
    GT_EVENT_NOTE_ON = 2,   // lot 2: a new note, timestamped at its attack
    GT_EVENT_NOTE_OFF = 3,  // lot 2
    GT_EVENT_PITCH = 4,     // lot 2: current pitch, about 30 times per second (tuner)
    GT_EVENT_POSITION = 5,  // lot 4: song position, about 30 times per second and after each change
    GT_EVENT_ONSET = 6,     // lot 5: any attack, pitched or not (muted strum), at its time; level set
    GT_EVENT_CLICK = 7,     // lot 5: a metronome click, at its exact sample; midi = 1 on an accent
    GT_EVENT_EVALUATION = 8, // lot 6: an expected event judged (expected_id, result, offset_ms, cents)
    GT_EVENT_TRANSPORT = 9   // lot 17: a transport command applied, at the start of the block that applied
                             // it (time_s): midi = command (GtTransportCommand, 5 = loop), position_s = its
                             // position (seek, loop start), tempo_ratio = its tempo, offset_ms = loop end in s
};

enum GtResult
{
    GT_RESULT_CORRECT = 1,     // right pitch within the timing tolerance
    GT_RESULT_WRONG_NOTE = 2,  // attack within the timing tolerance, another pitch (midi = played)
    GT_RESULT_TIMING = 3,      // right pitch, 80 to 250 ms off (offset_ms < 0: early, > 0: late)
    GT_RESULT_MISSED = 4,      // nothing matched by the end of the widened window
    GT_RESULT_EXTRA = 5,       // an attack with no expected event within 250 ms (expected_id = -1)
    GT_RESULT_INCOMPLETE = 6   // lot 7: chord with at least one note missing
};
// For a chord (expected event with several notes), the Evaluation's midi field is the mask of the
// expected notes not heard: bit i = midi[i] of the GtExpectedEvent missing (0 when complete).

enum GtTransportCommand
{
    GT_TRANSPORT_PLAY = 1,  // start from the current position
    GT_TRANSPORT_PAUSE = 2,
    GT_TRANSPORT_SEEK = 3,  // position_s: new song position
    GT_TRANSPORT_TEMPO = 4  // tempo_ratio: 0.4 to 1.5 in the app (0.1 to 4 accepted)
};

// One engine event. Flat, fixed-layout struct (mirrored in C#); unused fields are zero.
// Every event carries the song position at its own time, so a NoteOn can be compared
// directly with the expected notes.
typedef struct GtEvent
{
    int32_t type;           // GtEventType
    int32_t midi;           // NoteOn / NoteOff / Pitch: MIDI note (nearest); Evaluation: played note or -1;
                            // Position: 0 paused, 1 playing, 2 waiting for the right note (wait mode)
    double time_s;          // engine clock: seconds of audio processed since the device started
    double position_s;      // song position (seconds at 100 % tempo) at time_s
    int32_t expected_id;    // Evaluation: id of the expected event, -1 for an extra note
    int32_t result;         // Evaluation: GtResult
    float input_peak;       // Level: input peak, linear 0..1 (raw guitar signal)
    float output_peak;      // Level: output peak, linear 0..1
    float frequency_hz;     // NoteOn / Pitch
    float cents;            // NoteOn / Pitch: deviation from the nearest note; Evaluation: pitch error
    float level;            // NoteOn: attack level; Pitch: current level (linear RMS)
    float tempo_ratio;      // transport tempo ratio at time_s
    float offset_ms;        // Evaluation: played minus expected time, in real milliseconds
    int32_t flags;          // NoteOn: GT_NOTE_PITCH_APPROXIMATE, GT_NOTE_LEGATO
} GtEvent;

// NoteOn flag: the pitch was measured while the previous note still sounded (another string
// ringing) or without an attack (legato): the semitone is right, the cents are approximate.
#define GT_NOTE_PITCH_APPROXIMATE 1
// NoteOn flag: no attack of its own, the pitch of a sounding note changed (hammer-on, pull-off,
// slide; also a ringing string or chord read as another semitone). Always with PITCH_APPROXIMATE.
#define GT_NOTE_LEGATO 2

// One event to play, from the tablature (lot 6). Sorted by time_s when loaded.
typedef struct GtExpectedEvent
{
    int32_t id;
    int32_t note_count;     // 1 to 6
    double time_s;          // song seconds
    double duration_s;
    int32_t midi[6];        // expected pitches (any string is accepted: unison)
    int32_t techniques;     // bit 0 bend, 1 slide, 2 hammer/pull, 3 palm mute; lot 28: bit 4 muted strum
                            // (dead notes only, note_count 0: an attack, no pitch), bit 5 downstroke,
                            // bit 6 upstroke (strummed chord: most strings are enough)
    int32_t reserved;
} GtExpectedEvent;

// Engine and JUCE versions, e.g. "0.3.0 (JUCE v8.0.17)". Owned by the engine, never freed.
GT_API const char* gt_version(void);

// Starts / stops the engine (message thread, device manager). gt_init is idempotent.
GT_API int gt_init(void);
GT_API void gt_shutdown(void);

// Copies the last error message into buf (truncated, always NUL-terminated).
// Returns the full message length in bytes.
GT_API int gt_last_error(char* buf, int size);

// JSON writers below return the full JSON length in bytes (excluding the NUL), or a negative
// error. When the length is >= size, nothing is written: call again with a larger buffer.

// [{"type":"ASIO","inputs":["..."],"outputs":["..."]}, ...]
GT_API int gt_list_devices(char* json_out, int size);

// Opens input and output on one device type (one driver). input_channel is the index of the
// guitar channel on the input device. sample_rate / buffer_size: 0 = device default.
GT_API int gt_open_audio(const char* device_type, const char* in_dev, const char* out_dev,
                         int input_channel, int sample_rate, int buffer_size);
GT_API void gt_close_audio(void);

// {"open":true,"type":..,"input":..,"output":..,"inputChannel":0,"inputChannels":[..],
//  "sampleRate":48000,"bufferSize":256,"sampleRates":[..],"bufferSizes":[..],
//  "inputLatencyMs":..,"outputLatencyMs":..,"bufferMs":..}
GT_API int gt_get_audio_state(char* json_out, int size);

// Latencies reported by the driver, in milliseconds (buffer included on each side).
GT_API int gt_get_latency_ms(float* in_ms, float* out_ms);

// Opens the driver's own settings window (ASIO only), without blocking the caller.
// Returns GT_ERR_AUDIO when the open device has no such panel.
GT_API int gt_show_driver_panel(void);

// Plays a WAV file as if it were the guitar input (tests and replaying recordings).
// The device must be open. NULL or "" stops the simulation.
GT_API int gt_simulate_input(const char* wav_path);

// Records the raw guitar input (what the detection hears, before any effect) to a mono 16-bit
// WAV file at the device rate, for at most max_seconds. The device must be open.
// gt_record_stop writes the file and gives its length in seconds (may be NULL).
GT_API int gt_record_start(const char* wav_path, double max_seconds);
GT_API int gt_record_stop(double* seconds_out);

// Lot 11: where the last recording sits on the song. The first block recorded while the transport
// played gives a recorded sample index and the song position at that sample (seconds at 100 %
// tempo), with the tempo ratio then. GT_ERR_INVALID_ARGUMENT when the transport never played
// during the recording. Still valid after gt_record_stop.
GT_API int gt_record_anchor(int64_t* sample_out, double* position_s_out, double* tempo_ratio_out);

// Lot 17: the engine clock (GtEvent.time_s) of the first sample of the last recording, so that every
// event can be placed on it: recording seconds = time_s - start. GT_ERR_INVALID_ARGUMENT when nothing
// was recorded yet. Still valid after gt_record_stop.
GT_API int gt_record_start_time(double* engine_time_s_out);

// One note heard in a recording (lot 11, gt_transcribe_wav).
typedef struct GtHeardNote
{
    double time_s;          // seconds from the start of the file
    double duration_s;
    int32_t midi;
    float level;            // attack level, linear peak
} GtHeardNote;

// Free transcription of a WAV file (a recording of the raw guitar): attacks, single notes and
// chords. Off the audio thread, takes a few seconds for minutes of audio; does not need gt_init.
// Fills up to max notes and returns how many were heard (call again with a larger buffer if
// more than max), or an error code < 0.
GT_API int gt_transcribe_wav(const char* wav_path, GtHeardNote* out, int max);

// Copies the raw guitar input to every output channel when on (default: on).
GT_API void gt_set_monitoring(int on);

// Non-blocking: copies up to max pending events, returns how many were copied.
GT_API int gt_poll_events(GtEvent* out, int max);

// Song transport, driven by the audio clock (a device must be open for the position to move).
// cmd: GtTransportCommand; position_s is used by SEEK, tempo_ratio by TEMPO.
GT_API void gt_transport(int cmd, double position_s, float tempo_ratio);

// A-B loop in song seconds: playback jumps back to start_s on reaching end_s. end_s <= start_s: off.
GT_API void gt_set_loop(double start_s, double end_s);

// Metronome: beat grid in song seconds (sorted; negative times for a count-in) with accents
// (non-zero = first beat of a bar). Clicks and GT_EVENT_CLICK follow the transport.
// Clicks are heard only when the metronome is on; Click events are always sent.
GT_API int gt_set_beats(const double* times_s, const int32_t* accents, int count);
GT_API void gt_set_metronome(int on, float gain);

// Guide voice: the song itself played by the engine (plucked strings on the expected events given
// by gt_load_expected), following the transport, its tempo and its loop. Headphones only.
// gain (lot 26): 0 to 1, relative to the player's guitar: at 1 the guide's notes have the attack level
// of the notes the player picks (measured by the engine on every note it hears, smoothed in dB;
// -20 dBFS until the first one). Off: what rings fades out within 10 ms. An instrument (lot 13) is
// scaled by gain from its own level.
GT_API void gt_set_guide(int on, float gain);

// A recorded note of the user's guitar for the guide voice: mono samples starting at the attack.
typedef struct GtGuideSample
{
    const float* data;
    int32_t length;         // samples
    int32_t midi;           // the note played
    double sample_rate;
} GtGuideSample;

// The guide plays these recorded notes (copied; each one's attack level brought to 1), read faster or
// slower for notes up to 7 semitones away; other notes keep the synthesized string. count 0:
// synthesized strings only.
GT_API int gt_set_guide_samples(const GtGuideSample* samples, int count);

// Lot 27: short clips the app announces with (a spoken « Plus vite : 88 », a chime): mono samples at
// their own rate (copied, each brought to the same loudness). Headphones only, at the player's level.
typedef struct GtVoiceClip
{
    const float* data;
    int32_t length;         // samples
    double sample_rate;
} GtVoiceClip;

GT_API int gt_set_voice_clips(const GtVoiceClip* clips, int count);

// Plays clip `index` once, from its start, at the next audio block (-1: stops the one playing).
// Real-time safe: only an index is posted.
GT_API void gt_play_voice_clip(int index);

// Round-trip latency in seconds, measured by calibration: subtracted from the song position of
// input-derived events (NoteOn, NoteOff, Pitch, Onset).
GT_API void gt_set_latency_compensation(double seconds);

// Lowest pitch the note detector searches, in Hz (default 70: down to drop D). A guitar tuned
// lower (drop C: C2 at 65.4 Hz) needs less; clamped to 55..70. Costs CPU below the default.
GT_API void gt_set_lowest_frequency(float hz);

// Evaluation (lot 6): the song's expected events (copied), the tolerances of a correct note
// (timing in real ms, pitch in cents) and the wait mode (the song stops on each note until it is
// played right; only wrong notes count). Results arrive as GT_EVENT_EVALUATION.
GT_API int gt_load_expected(const GtExpectedEvent* events, int count);
GT_API void gt_set_tolerances(float timing_ms, float pitch_cents);
GT_API void gt_set_wait_mode(int on);

// Lot 28, rhythm only (strings muted by the left hand): every expected event is judged on its attack
// alone, on time or not, whatever pitch sounds; an attack with no event near is an extra stroke.
GT_API void gt_set_rhythm_only(int on);

// Effect plugin (lot 8): a VST3 such as Guitar Rig, on the headphone path only (detection keeps
// reading the raw guitar). The editor opens in its own window. The state is an opaque block the
// app stores per song. gt_plugin_get_state returns the state size; it writes it only when it fits.
GT_API int gt_plugin_load(const char* vst3_path);
GT_API void gt_plugin_unload(void);
GT_API int gt_plugin_get_state(void* buf, int size);
GT_API int gt_plugin_set_state(const void* buf, int size);
GT_API int gt_plugin_show_editor(int show);
GT_API void gt_plugin_set_bypass(int bypass);

// Instrument that plays the song (lot 13): a VST3 instrument such as Kontakt. While one is loaded,
// the guide sends it the song's notes as MIDI instead of playing them itself (notes below E2 an
// octave up); its sound goes straight to the headphones, not through the effect. Its sound (a
// Kontakt library, its amp) is chosen in its editor and kept in its state, like the effect's.
GT_API int gt_instrument_load(const char* vst3_path);
GT_API void gt_instrument_unload(void);
GT_API int gt_instrument_get_state(void* buf, int size);
GT_API int gt_instrument_set_state(const void* buf, int size);
GT_API int gt_instrument_show_editor(int show);
GT_API int gt_instrument_editor_visible(void); // 1 while its window is shown

#ifdef __cplusplus
}
#endif
