#pragma once

#include "gt_engine.h"

#include <atomic>
#include <vector>

namespace gt
{
// Receives detector events. Implementations called from the audio thread must be real-time safe.
struct EventSink
{
    virtual ~EventSink() = default;
    virtual void emit (const GtEvent& event) noexcept = 0;
};

struct DetectorSettings
{
    float minHz = 70.0f;            // below D2 (drop D) with margin; lower with setLowestFrequency
    float absoluteMinHz = 55.0f;    // A1: buffers are sized for it (drop B and lower tunings)
    float maxHz = 1400.0f;          // above E6 (24th fret of the high E string)
    float gateDb = -50.0f;          // below this level nothing is detected
    float yinThreshold = 0.15f;     // YIN aperiodicity accepted as a pitched frame
    int stableFrames = 3;           // consecutive agreeing frames before a NoteOn
    float onsetRiseDb = 6.0f;       // energy rise that marks a new attack (9 missed a chord strummed again
                                    // while still ringing: real recording of 29/11, rises of 6 to 9 dB)
    double minOnsetGap = 0.1;       // the strings of one strum sound up to ~60 ms apart: one attack
    // Over strings already sounding (the level went above the gate in the previous ringingPeakSpan
    // seconds), an attack must also lift the high band above its peak of that span. Two low notes of a chord beat (G2 and B2: 25 Hz) and swing
    // the level by 6 to 8 dB every 40 ms, high band included, but never above its earlier peaks
    // (+0.3 dB at most), when every attack on a ringing chord did (+2.2 dB at least): real
    // recordings of 29/11 and 06/12.
    // The broadband level topping its own earlier peak also marks an attack (beating: +0.3 dB at
    // most; a strum on a ringing G chord: +2.1 dB).
    double ringingPeakSpan = 0.15;
    float ringingOverPeakDb = 1.2f;
    float ringingLevelOverPeakDb = 1.5f;
    // Over ringing strings, the rise that marks an attack once it tops the earlier peaks: the same
    // string picked again while it rings lifts the level by 3 to 4 dB only (the other strings keep
    // the level up). Real recording of 06/12 (let ring, D#3 picked again): +3.9 dB. Not within
    // ringingAfterOnset of an attack: a strum keeps building up for 120 ms (+3 to +6 dB).
    float ringingOnsetRiseDb = 3.0f;
    double ringingAfterOnset = 0.2;
    // Legato: the pitch of a sounding note must move this far (semitones) from where the note
    // started. A ringing note read near the boundary between two semitones flips from one to the
    // other every 20 ms otherwise (real recording of 06/12).
    float legatoMinChange = 0.7f;
    // A pitch change this soon after an attack corrects the attack's first reading (taken while
    // the previous string still rang): it is that attack's note, not a legato one.
    double attackSettling = 0.4;
    double pitchEventInterval = 1.0 / 30.0; // tuner updates, seconds
};

// Monophonic note detector: decimation, YIN pitch, energy-based onsets, note state machine.
// prepare() allocates; process() never allocates, locks or blocks (audio thread).
// Emits GT_EVENT_NOTE_ON (timestamped at the attack), GT_EVENT_NOTE_OFF and GT_EVENT_PITCH.
class NoteDetector
{
public:
    void prepare (double sampleRate, const DetectorSettings& settings = {});

    // Lowest pitch searched (any thread): a guitar tuned lower than drop D (drop C: C2 at 65 Hz)
    // needs it below the default 70 Hz, which costs CPU and some robustness. Clamped to
    // absoluteMinHz..minHz; applied from the next analysis hop.
    void setLowestFrequency (float hz) noexcept;

    // Event times are seconds of input processed since prepare(), as the engine clock.
    void process (const float* samples, int count, EventSink& sink) noexcept;

    struct PitchFrame
    {
        bool voiced = false;
        float frequency = 0.0f;
        float aperiodicity = 1.0f;
    };

    // YIN on an arbitrary buffer (exposed for tests). Uses the analysis window of prepare().
    // The result is refined on the fundamental alone (see refineOnFundamental).
    PitchFrame estimatePitch (const float* window) noexcept;

    double analysisSampleRate() const noexcept { return fs; }
    // Engine time of the end of the signal received so far.
    double receivedTime() const noexcept { return (double) written / fs; }

    // Copies `length` analysis-rate samples starting at engine time `start` (seconds since
    // prepare()). False when they are not all received yet or already overwritten.
    bool copyWindow (double start, int length, float* destination) const noexcept;
    int analysisWindowLength() const noexcept { return integration + maxTau + 2; }

private:
    struct Biquad
    {
        float b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0, z1 = 0, z2 = 0;
        void lowpass (double sampleRate, double cutoff, double q);
        float process (float x) noexcept
        {
            const float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return y;
        }
    };

    void analyse (EventSink& sink) noexcept;

    // String partials are slightly sharp (inharmonicity) and pull YIN up to ~10 cents on low notes;
    // a note still ringing on another string pulls it too. Band-pass the window around the
    // fundamental and search the period again, close to the estimate.
    float refineOnFundamental (const float* x, float frequency) noexcept;
    void startNote (int midi, float frequency, float cents, double time, bool legato, EventSink& sink) noexcept;
    void stopNote (double time, EventSink& sink) noexcept;
    float hopLevelDb (bool highFrequency) const noexcept;
    float recentMinimum (const std::vector<float>& history) const noexcept;

    DetectorSettings settings;
    double fs = 24000.0;       // analysis rate after decimation
    int decimation = 2, decimationPhase = 0;
    Biquad lowpass1, lowpass2;

    std::vector<float> ring;   // decimated signal, power-of-two size
    size_t ringMask = 0;
    long long written = 0;     // decimated samples written since prepare()

    int hop = 96, sinceHop = 0;
    int integration = 768, minTau = 16, maxTau = 343, allocatedMaxTau = 437;
    std::atomic<float> lowestHz { 70.0f };
    std::vector<float> window, difference, fundamental;

    // Level history, one entry per hop; an attack compares the level to the one a window earlier.
    std::vector<float> levelHistory, highHistory;
    size_t historyPos = 0, referenceLag = 4;
    // Broadband level and high band, one entry per hop, ringingPeakSpan (plus the reference lag) long.
    std::vector<float> levelPeakHistory, highPeakHistory;
    size_t highPeakPos = 0;
    int levelWindow = 384;

    // Note state.
    bool sounding = false;
    int soundingMidi = 0;
    double soundingExactMidi = 0.0; // fractional pitch the note started at
    float notePeakDb = -120.0f;
    int unvoicedHops = 0;

    bool pending = false;      // an attack waits for a stable pitch
    double pendingOnset = 0.0, lastOnset = -1.0;
    float pendingPeakDb = -120.0f;
    int candidateMidi = -1, candidateCount = 0;
    double candidateStart = 0.0;
    float candidateFrequencies[16] {};
    double lastPitchEvent = -1.0;
    bool overlapped = false;
    int lastEndedMidi = -1;
    double lastEnded = -1.0;
};
} // namespace gt
