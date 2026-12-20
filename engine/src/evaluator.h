#pragma once

#include "chord_analyzer.h"
#include "gt_engine.h"
#include "note_detector.h"

#include <atomic>
#include <cstdint>
#include <limits>
#include <vector>

namespace gt
{
// Compares the detected notes with the expected events of the song (lot 6 rules, docs/dossier.md):
// right note within the timing window = correct; attack in the window with another pitch = wrong
// note; right pitch 80 to 250 ms off = timing fault; nothing by the end of the widened window =
// missed; an attack with no expected event within 250 ms = extra. An exact octave on a single
// note counts as correct (detection error); any string is accepted (unison).
// Windows are in real time: converted to song time with the tempo ratio.
// setExpected() runs on the control thread; everything else on the audio thread, real-time safe.
class Evaluator
{
public:
    enum class State : uint8_t { Pending, Resolved, Skipped };

    struct Expected
    {
        GtExpectedEvent event;
        State state = State::Pending;
    };

    static constexpr double lateWindow = 0.250;  // s, real time: beyond it a note is missed / extra
    // A note reaches the evaluator after detection (about 60 ms); expiry waits for it.
    static constexpr double arrivalMargin = 0.150;

    // Control thread: the array stays owned by the caller until replaced (engine waits for the
    // audio thread to move on before freeing it). The audio thread updates the states.
    void setExpected (Expected* events, int count) noexcept;
    void setTolerances (float timingMs, float pitchCents) noexcept;
    void setWaitMode (bool on) noexcept { waitMode.store (on); }
    // Lot 28: every event judged on its attack alone (strings muted: the rhythm of a strum pattern).
    void setRhythmOnly (bool on) noexcept { rhythmOnly.store (on); }

    // Lot 28, techniques bits (gt_engine.h): a muted strum has no pitch; a strummed chord (down or
    // up stroke written) is right when most of its strings sound.
    static constexpr int mutedStrum = 1 << 4, downStroke = 1 << 5, upStroke = 1 << 6;
    // Strokes of the same strum: further attacks this close to a stroke just judged belong to it.
    static constexpr double strumSpread = 0.06;
    void setLatency (double seconds) noexcept { latency.store (seconds); }

    // Chords (lot 7): the detector's recent signal and the analyser (set once, before audio starts).
    void setChordAnalysis (const NoteDetector* detector, ChordAnalyzer* analyzer) noexcept;
    // Analysis window after a chord attack: lets the strum finish, then about 170 ms of sound.
    static constexpr double chordWindowDelay = 0.040;
    // Wait mode, single note: when the detector read nothing clean for an attack (another string
    // still rang: two notes give no clear period), the attack is checked on the spectrum. The
    // waited note is played when it sounds after the attack and its own partials gained this much
    // over the window just before.
    static constexpr float attackRiseDb = 6.0f;

    // Audio thread.
    void restartFrom (double position, double tempoRatio) noexcept; // after a seek or a loop wrap
    // A list loaded since the last restart: opened from this position (audio thread, before the barrier).
    void followList (double position, double tempoRatio) noexcept;
    bool isWaitMode() const noexcept { return waitMode.load(); }
    // Play or a seek (lot 26): the player has done nothing yet. Until an attack, the waited note is
    // never found on the spectrum alone (strings still ringing from the tuning check beat, and their
    // partials looked like the note played again).
    void transportStarted() noexcept;
    void onNoteOn (const GtEvent& note, EventSink& sink) noexcept;
    void onOnset (const GtEvent& onset, EventSink& sink) noexcept;
    // Runs the chord analyses whose window is complete.
    void processChords (EventSink& sink) noexcept;
    // Wait mode, single note already ringing (let ring): picked again over other ringing strings,
    // the broadband level hardly moves (+1 dB, real recording of 06/12), but the note's own band
    // dips (the pick stops the string) and comes back. Band level every bandHop seconds.
    static constexpr double bandHop = 0.010;
    static constexpr float repickDipDb = 15.0f;
    static constexpr float repickGateDb = -50.0f; // the note's amplitude, before the dip and after
    // The octave above a ringing note (E3 played while E2 rings, let ring): the waited fundamental
    // is the ringing note's 2nd partial and hardly moves, no attack is found. The new string shows
    // on the waited note's 2nd partial (+6 to +15 dB), while the ringing note's own partials (1st,
    // 3rd) neither rise nor dip (a dip is that note picked again).
    static constexpr float octaveRiseDb = 5.0f;
    static constexpr double octaveConfirmDelay = 0.1;
    // The band of a newly waited note is measured from this long before (seconds).
    static constexpr double bandLookBack = 0.15;
    void expire (double position, double tempoRatio, EventSink& sink) noexcept;
    // Wait mode: the song must not pass this position (the next note not played yet).
    double barrier() const noexcept;

private:
    void emit (const Expected* expected, int result, const GtEvent* played, double offsetSeconds,
               float cents, EventSink& sink) noexcept;
    // Cents to the nearest expected note; with allowOctave, a reading an octave away counts as that
    // note, judged on the semitone only (its cents measure a mix of ringing octaves, not the string).
    float pitchError (const GtExpectedEvent& e, const GtEvent& note, bool allowOctave) const noexcept;
    static constexpr float octaveReadingCents = 50.0f;

    std::atomic<Expected*> list { nullptr };
    std::atomic<int> listCount { 0 };
    std::atomic<float> timing { 0.080f }, pitch { 30.0f };
    std::atomic<bool> waitMode { false };
    std::atomic<bool> rhythmOnly { false };
    // An event judged on its attack alone: a muted strum, or anything in rhythm-only mode.
    bool attackOnly (const GtExpectedEvent& e) const noexcept { return rhythmOnly.load() || e.note_count == 0; }
    // Rhythm: resolves the attack-only event an onset belongs to (true when the onset was used).
    bool onStroke (const GtEvent& onset, EventSink& sink) noexcept;
    double lastStroke = -1.0; // engine time of the latest attack judged as a stroke
    std::atomic<double> latency { 0.0 };

    Expected* seenList = nullptr;
    int first = 0; // first event that may still be pending
    // Wait mode: the wrong pitches already counted on the waited note (a ringing string is
    // detected again and again; each distinct wrong note counts once), and the chord verdicts
    // already given on the waited chord (bit = mask of the missing notes).
    int waitedIndex = -1;
    uint64_t wrongCounted[2] {};
    uint64_t chordCounted = 0;
    // Starts the counts above again when the waited event changed.
    void followWaited() noexcept;
    // Counts a wrong note on the waited event, once per pitch.
    void countWrong (const Expected& waited, const GtEvent& note, float error, EventSink& sink) noexcept;
    bool attackCheckPending (int index) const noexcept;

    // Engine time of the attack of the latest note read cleanly (no other string ringing).
    double lastCleanNote = -1.0;
    // Wait mode: a wrong note read while another string rang; counted only if the spectrum check
    // of its attack does not find the waited note.
    GtEvent deferredWrong {};
    int deferredIndex = -1;
    float deferredError = 0.0f;

    struct PendingChord
    {
        int index = -1;
        double onsetTime = 0.0;     // engine time of the attack
        double offsetSeconds = 0.0; // played minus expected, real time
        GtEvent onset {};
    };
    PendingChord pendingChords[8];
    int pendingChordCount = 0;
    const NoteDetector* chordSource = nullptr;
    ChordAnalyzer* chordAnalyzer = nullptr;
    std::vector<float> chordWindow, earlierWindow;

    // The waited note's band (see bandHop): the last 400 ms.
    void trackWaitedBand (EventSink& sink) noexcept;
    bool playerActed = false; // an attack since the last Play or seek (audio thread)
    static constexpr int bandHistory = 40;
    float bandDb[bandHistory] {};
    // Same hops: the waited note's 2nd partial, the octave below's fundamental and 3rd partial.
    float upperDb[bandHistory] {}, belowDb[bandHistory] {}, belowThirdDb[bandHistory] {};
    int bandCount = 0;
    int bandFor = -1;           // index of the waited event the band is measured for
    double bandNext = 0.0;      // engine time of the next band window
    double repickTime = -1.0;   // a dip and return found: checked once its window is complete
    bool repickOctave = false;  // found by the octave-above cue
    std::vector<float> bandWindow;
};
} // namespace gt
