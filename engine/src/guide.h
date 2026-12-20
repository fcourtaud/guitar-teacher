#pragma once

#include <array>
#include <atomic>
#include <cstdint>
#include <vector>

#include <juce_audio_basics/juce_audio_basics.h>

namespace gt
{
// The song played by the engine, so the user can hear it at the chosen tempo ("guide" voice).
// Plucked strings (Karplus-Strong with a fractional allpass for tuning, a pick-position comb on the
// pluck and a pickup tap, like an electric guitar's dry signal) on the expected notes, following
// the transport like the metronome: tempo, loop, seek. The engine sends it through the effect
// (Guitar Rig) when there is one, so it gets the amp's sound. Headphones only: detection keeps
// reading the raw guitar.
// Recorded notes of the user's own guitar (setSamples) replace the synthesized string when one
// lies within maxTranspose semitones: it is read faster or slower to reach the note.
// With an instrument (a VST3 such as Kontakt, setMidiOutput), the notes are sent to it as MIDI
// instead (midiBlock()): note-on at the note's sample, note-off at its end, on stop, seek or song
// change. Notes below the instrument's lowest are played an octave up (drop tunings on a guitar
// instrument sampled in standard tuning).
// prepare(), setNotes() and setSamples() run off the audio thread; process() is real-time safe
// (fixed voices, buffers allocated in prepare()).
class Guide
{
public:
    struct Note
    {
        double time;      // song seconds
        double duration;  // song seconds
        int midi;
        bool up = false;    // lot 28: an upstroke, highest string first (strum())
        bool muted = false; // lot 28: a muted string, a short percussive click at this pitch
        // Lot 26: a chord of n strings is as loud as one note picked (1 / sqrt n each, set by strum):
        // the player's attack level, the reference, is that of the whole chord.
        float weight = 1.0f;
    };

    static constexpr int voiceCount = 24;

    // A recorded note: mono, its attack level at 1 (attackRms), starting at the attack.
    struct Sample
    {
        int midi = 0;
        double rate = 48000.0;
        std::vector<float> data;
    };

    // Farthest a recorded note is shifted (semitones); beyond, the synthesized string plays.
    static constexpr int maxTranspose = 7; // a G2 recorded down to C2 (drop C)

    // Notes struck together (a chord) are spread like a downstroke: lowest string first, each next
    // string `perString` seconds later; an upstroke (first note `up`) from the highest string.
    // Keeps the list sorted by time. Control thread.
    static void strum (std::vector<Note>& notes, double perString);

    void prepare (double sampleRate);

    // Control thread: the buffer must stay alive until replaced and the audio thread moved on
    // (the engine waits for two callbacks before freeing the previous one). Sorted by time.
    void setNotes (const Note* notes, int count) noexcept;
    // Control thread, same hand-over rule as setNotes. Sorted or not; nullptr: synthesized strings only.
    void setSamples (const Sample* samples, int count) noexcept;
    void setEnabled (bool on) noexcept { enabled.store (on); }
    // Lot 26: the gain is relative to the player's own guitar: at 1 the guide's notes have the
    // attack level of the notes the player picks (observeAttack), at 0 it is silent.
    void setGain (float newGain) noexcept { gain.store (newGain); }
    // Audio thread: the attack level (linear RMS over 16 ms, the NoteOn level) of a note the player
    // picked. The guide follows it (smoothed in dB); before any, a typical guitar level.
    void observeAttack (float rms) noexcept;
    float referenceLevel() const noexcept { return reference; }
    // Attack level of a synthesized string, its line at 0.7 of full scale (measured from E1 to C7: this
    // value within 3 dB, see the guide tests). Recorded notes are brought to an attack level of 1.
    static constexpr float synthAttackRms = 0.224f;
    static constexpr float defaultReference = 0.1f; // -20 dBFS: a guitar on an interface's instrument input
    // A recorded note's attack level (largest 16 ms RMS of its first 100 ms): recorded notes are
    // brought to 1 by the engine before setSamples.
    static float attackRms (const float* data, int length, double sampleRate) noexcept;
    bool isEnabled() const noexcept { return enabled.load(); }
    float getGain() const noexcept { return gain.load (std::memory_order_relaxed); }
    // Control thread: the notes go to an instrument as MIDI (on), or to the guide's own voices.
    void setMidiOutput (bool on) noexcept { midiOutput.store (on); }
    bool hasMidiOutput() const noexcept { return midiOutput.load(); }
    void setInstrumentLowestNote (int midi) noexcept { instrumentLowest.store (midi); }
    // Audio thread, after process(): the MIDI of the block (empty without an instrument).
    juce::MidiBuffer& midiBlock() noexcept { return midiEvents; }

    // Audio thread: same timing arguments as Metronome::process. Adds the sounding strings into the outputs.
    void process (float* const* outputs, int numOutputs, int numSamples, double positionStart, double positionEnd,
                  double tempoRatio, bool playing, bool wrapped, double loopStart, double loopEnd) noexcept;

    // Voices currently sounding (tests).
    int activeVoices() const noexcept;

private:
    struct Voice
    {
        std::vector<float> line;  // delay line, sized in prepare()
        int length = 0, index = 0;
        float allpassCoefficient = 0, allpassIn = 0, allpassOut = 0, previous = 0;
        float brightness = 0.5f;  // loop filter: (1 - b) x[n] + b x[n-1]; 0.5 is the darkest
        float loss = 0.996f;      // per trip round the loop while the note lasts
        int pickupTap = 1;        // pickup position, as a tap along the loop
        float toneState = 0, dcIn = 0, dcOut = 0;
        int64_t samplesLeft = 0;  // until the note ends (then it is damped)
        int delay = 0;            // start offset inside the current block
        float level = 0;          // tail energy estimate, to free the voice
        bool active = false;
        uint64_t startedAt = 0;
        // A recorded note instead of the string: read position and speed, release envelope.
        const Sample* sample = nullptr;
        double readPosition = 0.0, step = 1.0;
        float envelope = 1.0f, velocity = 1.0f;
    };

    void startNotesBetween (double from, double to, double positionAtSampleZero, double tempoRatio, int sampleShift,
                            int numSamples) noexcept;
    void start (const Note& note, int offset, double tempoRatio) noexcept;
    bool startSample (Voice& voice, const Note& note) noexcept;
    void releaseAll() noexcept;
    int firstNoteAtOrAfter (double time) const noexcept;
    float noise() noexcept;

    double sampleRate = 48000.0;
    float toneCoefficient = 0.5f;
    std::array<Voice, voiceCount> voices;

    std::atomic<const Note*> notes { nullptr };
    std::atomic<int> noteCount { 0 };
    std::atomic<const Sample*> samples { nullptr };
    std::atomic<int> sampleCount { 0 };
    const Sample* seenSamples = nullptr;
    float sampleRelease = 0.9996f; // per sample once a recorded note ends: about 60 ms
    std::atomic<bool> enabled { false };
    std::atomic<float> gain { 0.6f };
    float reference = defaultReference; // audio thread
    float fade = 1.0f; // audio thread: 1, or falling to 0 once switched off
    bool heardAttack = false;

    // MIDI to an instrument: the block's events, and the notes waiting for their note-off.
    struct Held
    {
        int midi = 0;
        int64_t samplesLeft = 0; // from the start of the current block
    };
    static constexpr int maxHeld = 64;
    void startMidi (const Note& note, int offset, double tempoRatio) noexcept;
    void noteOff (int index, int offset) noexcept;
    std::atomic<bool> midiOutput { false };
    std::atomic<int> instrumentLowest { 40 }; // E2, a guitar in standard tuning
    juce::MidiBuffer midiEvents;
    std::array<Held, maxHeld> held {};
    int heldCount = 0;
    bool wasMidi = false;

    // Audio-thread state.
    int nextNote = 0;
    double lastPosition = -1e9;
    const Note* seenNotes = nullptr;
    bool wasPlaying = false;
    uint64_t starts = 0;
    uint32_t seed = 0x12345678u;
};
} // namespace gt
