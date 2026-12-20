#include "evaluator.h"

#include <algorithm>
#include <bit>
#include <cmath>

namespace gt
{
void Evaluator::setExpected (Expected* events, int count) noexcept
{
    list.store (nullptr, std::memory_order_release);
    listCount.store (events != nullptr ? count : 0, std::memory_order_release);
    list.store (events, std::memory_order_release);
}

void Evaluator::setTolerances (float timingMs, float pitchCents) noexcept
{
    timing.store (std::clamp (timingMs, 10.0f, 240.0f) / 1000.0f);
    pitch.store (std::clamp (pitchCents, 5.0f, 50.0f));
}

void Evaluator::setChordAnalysis (const NoteDetector* detector, ChordAnalyzer* analyzer) noexcept
{
    chordSource = detector;
    chordAnalyzer = analyzer;
    chordWindow.assign (ChordAnalyzer::windowLength, 0.0f);
    earlierWindow.assign (ChordAnalyzer::windowLength, 0.0f);
    bandWindow.assign (ChordAnalyzer::windowLength, 0.0f);
}

void Evaluator::restartFrom (double position, double tempoRatio) noexcept
{
    pendingChordCount = 0;
    bandFor = -1;
    lastStroke = -1.0;
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    seenList = events;
    first = 0;
    waitedIndex = -1;
    deferredIndex = -1;
    if (events == nullptr)
        return;
    // Events already behind the new position are not judged; the others are open again. In wait mode
    // there is no timing window: a note just before the loop start or the seek is not waited on
    // (the song would stop on a note outside the loop).
    const double from = waitMode.load() ? position - 1e-6 : position - lateWindow * std::max (0.1, tempoRatio);
    for (int i = 0; i < count; ++i)
        events[i].state = events[i].event.time_s < from ? State::Skipped : State::Pending;
    while (first < count && events[first].state != State::Pending)
        ++first;
}

void Evaluator::transportStarted() noexcept
{
    playerActed = false;
    bandFor = -1;
}

void Evaluator::followList (double position, double tempoRatio) noexcept
{
    if (list.load (std::memory_order_acquire) != seenList)
        restartFrom (position, tempoRatio);
}

float Evaluator::pitchError (const GtExpectedEvent& e, const GtEvent& note, bool allowOctave) const noexcept
{
    // Smallest distance in cents between the played pitch and one of the expected notes (any string).
    const double played = note.midi * 100.0 + note.cents;
    float best = 1e9f;
    for (int i = 0; i < e.note_count && i < 6; ++i)
    {
        double diff = played - e.midi[i] * 100.0;
        if (allowOctave && std::abs (std::abs (diff) - 1200.0) < std::abs (diff))
        {
            // An octave on a single note: detection error, mostly the octave below ringing with it
            // (G#3 played over G#2 read G#2 +33 c). Within the semitone, it is that note.
            diff = std::abs (std::abs (diff) - 1200.0) <= octaveReadingCents ? 0.0 : std::abs (diff) - 1200.0;
        }
        best = std::min (best, (float) std::abs (diff));
    }
    return best;
}

void Evaluator::emit (const Expected* expected, int result, const GtEvent* played, double offsetSeconds,
                      float cents, EventSink& sink) noexcept
{
    GtEvent event {};
    event.type = GT_EVENT_EVALUATION;
    event.expected_id = expected != nullptr ? expected->event.id : -1;
    event.result = result;
    event.midi = played != nullptr ? played->midi : -1;
    event.time_s = played != nullptr ? played->time_s : 0.0;
    event.offset_ms = (float) (offsetSeconds * 1000.0);
    event.cents = cents;
    event.frequency_hz = played != nullptr ? played->frequency_hz : 0.0f;
    event.level = played != nullptr ? played->level : 0.0f;
    // Position: where the note was played, or where the missed note was expected.
    event.position_s = played != nullptr ? played->position_s : (expected != nullptr ? expected->event.time_s : 0.0);
    event.tempo_ratio = played != nullptr ? played->tempo_ratio : 0.0f;
    sink.emit (event);
}

void Evaluator::onNoteOn (const GtEvent& note, EventSink& sink) noexcept
{
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (events == nullptr || events != seenList)
        return;
    const bool approximate = (note.flags & GT_NOTE_PITCH_APPROXIMATE) != 0;
    if (! approximate)
        lastCleanNote = note.time_s;
    if ((note.flags & GT_NOTE_LEGATO) == 0)
        playerActed = true;
    if (rhythmOnly.load())
        return; // lot 28: muted strings, only attacks count (onOnset)
    const double ratio = std::max (0.1, (double) note.tempo_ratio);
    const double window = timing.load() * ratio, late = lateWindow * ratio;
    // An approximate pitch (another note ringing, legato) is judged on the semitone alone.
    const float tolerance = (note.flags & GT_NOTE_PITCH_APPROXIMATE) != 0 ? std::max (pitch.load(), 50.0f) : pitch.load();

    if (waitMode.load())
    {
        // Waiting on the first pending event: the right pitch releases it, a wrong one is counted.
        if (first >= count || events[first].event.note_count != 1)
            return; // a chord is released by its attack and spectrum, a muted strum by its attack (onOnset)
        auto& waited = events[first];
        // A pitch change without an attack is only a played note where the score has a legato
        // note; elsewhere it is mostly a ringing string read as its neighbour semitone (or an
        // octave): it neither releases the note nor counts as wrong.
        const bool legato = (note.flags & GT_NOTE_LEGATO) != 0;
        constexpr int legatoTechniques = 2 | 4; // slide, hammer-on / pull-off
        if (legato && (waited.event.techniques & legatoTechniques) == 0)
            return;
        const float error = pitchError (waited.event, note, waited.event.note_count == 1 && ! legato);
        if (error <= tolerance)
        {
            waited.state = State::Resolved;
            emit (&waited, GT_RESULT_CORRECT, &note, 0.0, error, sink);
            while (first < count && events[first].state != State::Pending)
                ++first;
        }
        else if (! legato)
        {
            // Read while another string rang: often a mix of the two notes (G2 + A2 read G#2).
            // The spectrum check of the attack decides.
            if (approximate && attackCheckPending (first))
            {
                deferredWrong = note;
                deferredIndex = first;
                deferredError = error;
            }
            else if (! approximate)
            {
                countWrong (waited, note, error, sink);
            }
            // Approximate with no attack being checked: the note faded in without an attack, mostly
            // a ringing string heard as the others are muted (A2 read while muting before an E2).
        }
        return;
    }

    // 1. The nearest pending event with this pitch within the late window: correct or off-time.
    Expected* bestPitch = nullptr;
    double bestPitchOffset = 0.0;
    float bestPitchError = 0.0f;
    // 2. Otherwise the nearest pending event within the timing window: wrong note.
    Expected* nearest = nullptr;
    double nearestOffset = 0.0;
    for (int i = first; i < count; ++i)
    {
        auto& e = events[i];
        const double offset = note.position_s - e.event.time_s;
        if (offset < -late)
            break; // sorted by time: the rest is further ahead
        if (e.state != State::Pending || offset > late || e.event.note_count != 1)
            continue; // chords and muted strums are judged on their attack (onOnset)
        const float error = pitchError (e.event, note, e.event.note_count == 1);
        if (error <= tolerance && (bestPitch == nullptr || std::abs (offset) < std::abs (bestPitchOffset)))
        {
            bestPitch = &e;
            bestPitchOffset = offset;
            bestPitchError = error;
        }
        if (std::abs (offset) <= window && (nearest == nullptr || std::abs (offset) < std::abs (nearestOffset)))
        {
            nearest = &e;
            nearestOffset = offset;
        }
    }

    if (bestPitch != nullptr)
    {
        bestPitch->state = State::Resolved;
        const bool onTime = std::abs (bestPitchOffset) <= window;
        emit (bestPitch, onTime ? GT_RESULT_CORRECT : GT_RESULT_TIMING, &note, bestPitchOffset / ratio, bestPitchError, sink);
    }
    else if (nearest != nullptr)
    {
        nearest->state = State::Resolved;
        emit (nearest, GT_RESULT_WRONG_NOTE, &note, nearestOffset / ratio, pitchError (nearest->event, note, false), sink);
    }
    else
    {
        // Extra only when no expected event lies within the late window (even resolved ones:
        // a second stroke on a note already judged is not an extra note).
        // Nor is a note heard while a chord rings: the monophonic detector wanders between its strings.
        bool anyNear = false;
        for (int i = 0; i < count && ! anyNear; ++i)
        {
            const auto& e = events[i].event;
            anyNear = events[i].state != State::Skipped
                   && (std::abs (note.position_s - e.time_s) < late
                       || (e.note_count > 1 && note.position_s >= e.time_s && note.position_s < e.time_s + e.duration_s));
        }
        if (! anyNear)
            emit (nullptr, GT_RESULT_EXTRA, &note, 0.0, 0.0f, sink);
    }
    while (first < count && events[first].state != State::Pending)
        ++first;
}

void Evaluator::countWrong (const Expected& waited, const GtEvent& note, float error, EventSink& sink) noexcept
{
    followWaited();
    const int midi = std::clamp (note.midi, 0, 127);
    const uint64_t bit = uint64_t { 1 } << (midi % 64);
    if ((wrongCounted[midi / 64] & bit) != 0)
        return;
    wrongCounted[midi / 64] |= bit;
    emit (&waited, GT_RESULT_WRONG_NOTE, &note, 0.0, error, sink);
}

bool Evaluator::attackCheckPending (int index) const noexcept
{
    for (int p = 0; p < pendingChordCount; ++p)
        if (pendingChords[p].index == index)
            return true;
    return false;
}

void Evaluator::followWaited() noexcept
{
    if (waitedIndex == first)
        return;
    waitedIndex = first;
    wrongCounted[0] = wrongCounted[1] = 0;
    chordCounted = 0;
}

void Evaluator::onOnset (const GtEvent& onset, EventSink& sink) noexcept
{
    playerActed = true;
    if (onStroke (onset, sink))
        return;
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (events == nullptr || events != seenList || chordAnalyzer == nullptr || pendingChordCount >= 8 || rhythmOnly.load())
        return;
    const double ratio = std::max (0.1, (double) onset.tempo_ratio);
    const double late = lateWindow * ratio;

    // The nearest pending chord within the late window. In wait mode: the event being waited on,
    // a chord or a single note (checked on the spectrum when the detector read nothing clean).
    int best = -1;
    double bestOffset = 0.0;
    for (int i = first; i < count; ++i)
    {
        const auto& e = events[i];
        const double offset = onset.position_s - e.event.time_s;
        if (offset < -late && ! waitMode.load())
            break;
        if (e.state != State::Pending || (e.event.note_count < 2 && ! waitMode.load()) || offset > late)
            continue;
        if (waitMode.load() && i != first)
            break;
        if (best < 0 || std::abs (offset) < std::abs (bestOffset))
        {
            best = i;
            bestOffset = offset;
        }
    }
    if (best < 0)
        return;
    // The other strings of the same strum. In wait mode a later attack (a slow strum, or the
    // chord played again before the first verdict) gets its own window.
    for (int p = 0; p < pendingChordCount; ++p)
        if (pendingChords[p].index == best && (! waitMode.load() || onset.time_s - pendingChords[p].onsetTime < 0.09))
            return;
    pendingChords[pendingChordCount++] = { best, onset.time_s, waitMode.load() ? 0.0 : bestOffset / ratio, onset };
}

bool Evaluator::onStroke (const GtEvent& onset, EventSink& sink) noexcept
{
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (events == nullptr || events != seenList)
        return false;
    // The other strings of a strum just judged (a slow strum gives several attacks).
    if (lastStroke >= 0.0 && onset.time_s - lastStroke < strumSpread && onset.time_s >= lastStroke)
        return true;
    const double ratio = std::max (0.1, (double) onset.tempo_ratio);
    const double window = timing.load() * ratio, late = lateWindow * ratio;

    // The nearest pending attack-only event within the late window; in wait mode, the waited event.
    int best = -1;
    double bestOffset = 0.0;
    bool anyNear = false;
    for (int i = waitMode.load() ? first : 0; i < count; ++i)
    {
        const auto& e = events[i];
        const double offset = onset.position_s - e.event.time_s;
        if (offset < -late && ! waitMode.load())
            break;
        if (waitMode.load() && i != first)
            break;
        if (std::abs (offset) < late && e.state != State::Skipped)
            anyNear = true;
        if (e.state != State::Pending || ! attackOnly (e.event) || (! waitMode.load() && offset > late))
            continue;
        if (best < 0 || std::abs (offset) < std::abs (bestOffset))
        {
            best = i;
            bestOffset = offset;
        }
    }
    if (best < 0)
    {
        // Rhythm only: a stroke where the pattern has none is an extra stroke.
        if (rhythmOnly.load() && ! waitMode.load() && ! anyNear)
        {
            GtEvent played = onset;
            played.midi = -1;
            emit (nullptr, GT_RESULT_EXTRA, &played, 0.0, 0.0f, sink);
            lastStroke = onset.time_s;
            return true;
        }
        return rhythmOnly.load();
    }
    auto& e = events[best];
    e.state = State::Resolved;
    lastStroke = onset.time_s;
    GtEvent played = onset;
    played.midi = -1;
    const bool onTime = waitMode.load() || std::abs (bestOffset) <= window;
    emit (&e, onTime ? GT_RESULT_CORRECT : GT_RESULT_TIMING, &played, waitMode.load() ? 0.0 : bestOffset / ratio, 0.0f, sink);
    while (first < count && events[first].state != State::Pending)
        ++first;
    return true;
}

void Evaluator::processChords (EventSink& sink) noexcept
{
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (events == nullptr || events != seenList || chordSource == nullptr || chordAnalyzer == nullptr)
    {
        pendingChordCount = 0;
        return;
    }
    for (int p = 0; p < pendingChordCount;)
    {
        auto& pending = pendingChords[p];
        if (! chordSource->copyWindow (pending.onsetTime + chordWindowDelay, ChordAnalyzer::windowLength, chordWindow.data()))
        {
            ++p; // not all received yet
            continue;
        }
        if (pending.index < count && events[pending.index].state == State::Pending && events[pending.index].event.note_count == 1)
        {
            // Wait mode, single note: only when no clean reading came from this attack.
            auto& e = events[pending.index];
            if (pending.index == first && lastCleanNote < pending.onsetTime - 0.005)
            {
                float after = 0.0f, before = 0.0f;
                // The fundamental alone: the upper partials of the waited note may belong to the
                // note really played (A2 played, E3 waited: 330 Hz in both).
                const auto heard = chordAnalyzer->analyse (chordWindow.data(), e.event.midi, 1, nullptr, &after, 1);
                const double earlierStart = pending.onsetTime - 0.01 - ChordAnalyzer::windowLength / chordSource->analysisSampleRate();
                if (chordSource->copyWindow (earlierStart, ChordAnalyzer::windowLength, earlierWindow.data()))
                    chordAnalyzer->analyse (earlierWindow.data(), e.event.midi, 1, nullptr, &before, 1);
                if (heard.missingMask == 0 && after > before * std::pow (10.0f, attackRiseDb / 10.0f))
                {
                    e.state = State::Resolved;
                    GtEvent played = pending.onset;
                    played.midi = e.event.midi[0];
                    emit (&e, GT_RESULT_CORRECT, &played, 0.0, 0.0f, sink);
                    while (first < count && events[first].state != State::Pending)
                        ++first;
                }
            }
        }
        else if (pending.index < count && events[pending.index].state == State::Pending)
        {
            auto& e = events[pending.index];
            const auto heard = chordAnalyzer->analyse (chordWindow.data(), e.event.midi, e.event.note_count);
            int missing = std::popcount (heard.missingMask);
            const int verifiable = std::popcount (heard.verifiableMask);
            GtEvent played = pending.onset;
            played.midi = (int32_t) heard.missingMask; // Evaluation of a chord: bit i = note i missing
            int result;
            // Lot 28: a written strum (down or up stroke) is right when most of its strings sound; a
            // beginner's strum often misses one. Counted on the notes the analyser can check (a note
            // whose partials all belong to others proves nothing). Strict for plucked chords.
            const bool strummed = (e.event.techniques & (downStroke | upStroke)) != 0;
            if (strummed && missing > 0 && missing * 2 < verifiable)
            {
                played.midi = 0;
                missing = 0;
            }
            if (missing == 0)
                result = std::abs (pending.offsetSeconds) <= timing.load() ? GT_RESULT_CORRECT : GT_RESULT_TIMING;
            else if (missing * 2 > verifiable)
                result = GT_RESULT_WRONG_NOTE; // most strings not the expected ones: another chord
            else
                result = GT_RESULT_INCOMPLETE;
            const bool release = ! waitMode.load() || result == GT_RESULT_CORRECT || result == GT_RESULT_TIMING;
            if (release)
                e.state = State::Resolved;
            // While waiting, the same verdict on the same chord counts once (the chord rings on,
            // or is played again with the same string missing).
            bool counted = false;
            if (waitMode.load() && ! release && pending.index == first)
            {
                followWaited();
                const uint64_t bit = uint64_t { 1 } << (heard.missingMask & 63u);
                counted = (chordCounted & bit) != 0;
                chordCounted |= bit;
            }
            if (! counted)
                emit (&e, result, &played, pending.offsetSeconds, 0.0f, sink);
            while (first < count && events[first].state != State::Pending)
                ++first;
        }
        pendingChords[p] = pendingChords[--pendingChordCount];
    }

    trackWaitedBand (sink);

    // A wrong note held for its attack's check: counted now if the waited note was not found.
    if (deferredIndex >= 0 && ! attackCheckPending (deferredIndex))
    {
        if (deferredIndex == first && first < count && events[first].state == State::Pending)
            countWrong (events[first], deferredWrong, deferredError, sink);
        deferredIndex = -1;
    }
}

namespace
{
// Goertzel on a Hann window: amplitude of a sine at f, in dBFS (the Hann window halves it: 4 / n).
float amplitudeDb (const float* x, int n, double f, double fs) noexcept
{
    const double k = 2.0 * std::cos (2.0 * 3.14159265358979323846 * f / fs);
    double s1 = 0.0, s2 = 0.0;
    for (int i = 0; i < n; ++i)
    {
        const double w = 0.5 - 0.5 * std::cos (2.0 * 3.14159265358979323846 * i / (n - 1));
        const double s0 = x[i] * w + k * s1 - s2;
        s2 = s1;
        s1 = s0;
    }
    const double power = s1 * s1 + s2 * s2 - k * s1 * s2;
    return (float) (20.0 * std::log10 (4.0 * std::sqrt (std::max (power, 0.0)) / n + 1e-12));
}
} // namespace

void Evaluator::trackWaitedBand (EventSink& sink) noexcept
{
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (! waitMode.load() || rhythmOnly.load() || events == nullptr || events != seenList || first >= count || chordSource == nullptr
        || chordAnalyzer == nullptr || events[first].state != State::Pending || events[first].event.note_count != 1)
    {
        bandFor = -1;
        return;
    }
    if (! playerActed)
    {
        bandFor = -1; // tracked from the first attack, with its look-back
        return;
    }
    auto& e = events[first];
    const double fs = chordSource->analysisSampleRate();
    const double now = chordSource->receivedTime();
    const double f0 = 440.0 * std::pow (2.0, (e.event.midi[0] - 69) / 12.0);
    // Six periods at least: the band of a low string must not take in its neighbours.
    const double length = std::clamp (6.0 / f0, 0.05, 0.1);
    const int n = std::min ((int) std::lround (length * fs), (int) bandWindow.size());
    if (bandFor != first)
    {
        bandFor = first;
        bandCount = 0;
        // From a little before: a string picked again just after the previous note was released.
        bandNext = now - length - bandLookBack;
        repickTime = -1.0;
        repickOctave = false;
    }

    // The octave below needs six of its own periods: a longer window, ending with the note's own.
    const double belowLength = std::clamp (12.0 / f0, 0.05, 0.1);
    const int belowN = std::min ((int) std::lround (belowLength * fs), (int) bandWindow.size());
    while (repickTime < 0.0 && bandNext + length <= now)
    {
        const double start = bandNext;
        bandNext += bandHop;
        if (! chordSource->copyWindow (start + length - belowLength, belowN, bandWindow.data()))
            continue;
        if (bandCount == bandHistory)
        {
            for (float* history : { bandDb, upperDb, belowDb, belowThirdDb })
                std::copy (history + 1, history + bandHistory, history);
            --bandCount;
        }
        const int at = bandCount++;
        bandDb[at] = amplitudeDb (bandWindow.data() + (belowN - n), n, f0, fs);
        upperDb[at] = amplitudeDb (bandWindow.data(), belowN, 2.0 * f0, fs);
        belowDb[at] = amplitudeDb (bandWindow.data(), belowN, 0.5 * f0, fs);
        belowThirdDb[at] = amplitudeDb (bandWindow.data(), belowN, 1.5 * f0, fs);

        // The dip: the lowest of the last 150 ms, below what rang before it and below now.
        const int recent = std::min (bandCount - 1, 15);
        if (recent < 3)
            continue;
        int low = bandCount - 1 - recent;
        for (int j = low; j < bandCount - 1; ++j)
            if (bandDb[j] < bandDb[low])
                low = j;
        float before = -400.0f;
        for (int j = 0; j < low; ++j)
            before = std::max (before, bandDb[j]);
        const float current = bandDb[at];
        // The note rang clearly before and rings again (not the noise of a silence).
        if (before > repickGateDb && current > repickGateDb && before - bandDb[low] >= repickDipDb
            && current - bandDb[low] >= repickDipDb && current >= before - 8.0f)
        {
            // The window of the minimum ends about when the string sounds again.
            repickTime = start + length - (bandCount - 1 - low) * bandHop;
            bandCount = 0;
            break;
        }

        // The octave above a ringing note: compared with 80 to 150 ms earlier (the strongest
        // there, beating), the 2nd partial holds 30 ms above it; the note below is steady.
        if (bandCount < 16)
            continue;
        float upperPast = -400.0f, belowPast = -400.0f, thirdPast = -400.0f, belowLowest = 400.0f;
        for (int j = at - 15; j <= at - 8; ++j)
        {
            upperPast = std::max (upperPast, upperDb[j]);
            belowPast = std::max (belowPast, belowDb[j]);
            thirdPast = std::max (thirdPast, belowThirdDb[j]);
        }
        for (int j = at - 15; j <= at; ++j)
            belowLowest = std::min (belowLowest, belowDb[j]);
        const float upperNow = std::min ({ upperDb[at], upperDb[at - 1], upperDb[at - 2] });
        if (belowPast > repickGateDb && current > repickGateDb && upperNow > repickGateDb && upperNow - upperPast >= octaveRiseDb
            && belowDb[at] - belowPast <= 1.5f && belowThirdDb[at] - thirdPast <= 1.5f
            && belowPast - belowLowest < 6.0f)
        {
            repickTime = start + length - 3 * bandHop;
            repickOctave = true;
            bandCount = 0;
            break;
        }
    }

    if (repickTime < 0.0)
        return;
    bool present = true;
    if (repickOctave)
    {
        // The waited note's band is the ringing note's partial: nothing more to check on the
        // spectrum. Only that no other note was read cleanly around it (a detector reading comes
        // about 60 ms after an attack).
        if (now < repickTime + octaveConfirmDelay)
            return;
    }
    else
    {
        if (! chordSource->copyWindow (repickTime + chordWindowDelay, ChordAnalyzer::windowLength, chordWindow.data()))
            return;
        float after = 0.0f;
        present = chordAnalyzer->analyse (chordWindow.data(), e.event.midi, 1, nullptr, &after, 1).missingMask == 0;
    }
    // Another note read cleanly around it: the dip was that note's (strings muted, then played).
    if (present && lastCleanNote < repickTime - 0.1)
    {
        e.state = State::Resolved;
        GtEvent played {};
        played.type = GT_EVENT_NOTE_ON;
        played.midi = e.event.midi[0];
        played.time_s = repickTime;
        played.position_s = e.event.time_s;
        played.tempo_ratio = 1.0f;
        emit (&e, GT_RESULT_CORRECT, &played, 0.0, 0.0f, sink);
        while (first < count && events[first].state != State::Pending)
            ++first;
    }
    repickTime = -1.0;
    repickOctave = false;
}

void Evaluator::expire (double position, double tempoRatio, EventSink& sink) noexcept
{
    Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (events == nullptr)
        return;
    if (events != seenList)
        restartFrom (position, tempoRatio);
    if (waitMode.load())
        return; // nothing is missed while the song waits for the player

    const double ratio = std::max (0.1, tempoRatio);
    const double deadline = position - (lateWindow + arrivalMargin + latency.load()) * ratio;
    const double chordDeadline = deadline - (chordWindowDelay + ChordAnalyzer::windowLength / 24000.0) * ratio;
    for (int i = first; i < count && events[i].event.time_s < deadline; ++i)
    {
        if (events[i].state != State::Pending)
            continue;
        if (events[i].event.note_count > 1 && ! rhythmOnly.load() && events[i].event.time_s >= chordDeadline)
            continue; // its analysis may still be on the way
        events[i].state = State::Resolved;
        emit (&events[i], GT_RESULT_MISSED, nullptr, 0.0, 0.0f, sink);
    }
    while (first < count && events[first].state != State::Pending)
        ++first;
}

double Evaluator::barrier() const noexcept
{
    const Expected* events = list.load (std::memory_order_acquire);
    const int count = listCount.load (std::memory_order_acquire);
    if (! waitMode.load() || events == nullptr || events != seenList || first >= count)
        return std::numeric_limits<double>::infinity();
    return events[first].event.time_s;
}
} // namespace gt
