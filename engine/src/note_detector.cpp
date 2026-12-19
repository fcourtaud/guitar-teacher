#include "note_detector.h"

#include <algorithm>
#include <cmath>

namespace gt
{
namespace
{
constexpr double pi = 3.14159265358979323846;

float toDb (double power) { return power > 1e-14 ? (float) (10.0 * std::log10 (power)) : -140.0f; }

double frequencyToMidi (double hz) { return 69.0 + 12.0 * std::log2 (hz / 440.0); }

size_t nextPowerOfTwo (size_t n)
{
    size_t p = 1;
    while (p < n)
        p <<= 1;
    return p;
}
} // namespace

void NoteDetector::Biquad::lowpass (double sampleRate, double cutoff, double q)
{
    const double w0 = 2.0 * pi * cutoff / sampleRate;
    const double alpha = std::sin (w0) / (2.0 * q);
    const double cosw = std::cos (w0);
    const double a0 = 1.0 + alpha;
    b0 = (float) ((1.0 - cosw) / 2.0 / a0);
    b1 = (float) ((1.0 - cosw) / a0);
    b2 = b0;
    a1 = (float) (-2.0 * cosw / a0);
    a2 = (float) ((1.0 - alpha) / a0);
    z1 = z2 = 0.0f;
}

void NoteDetector::prepare (double sampleRate, const DetectorSettings& newSettings)
{
    settings = newSettings;
    decimation = std::max (1, (int) std::lround (sampleRate / 24000.0));
    fs = sampleRate / decimation;

    // 4th-order Butterworth anti-aliasing filter before decimation.
    const double cutoff = 0.4 * fs;
    lowpass1.lowpass (sampleRate, cutoff, 0.5411961);
    lowpass2.lowpass (sampleRate, cutoff, 1.3065630);
    decimationPhase = 0;

    hop = std::max (1, (int) std::lround (0.004 * fs));
    minTau = std::max (2, (int) std::floor (fs / settings.maxHz));
    allocatedMaxTau = (int) std::ceil (fs / std::min (settings.absoluteMinHz, settings.minHz));
    maxTau = (int) std::ceil (fs / settings.minHz);
    // A lower pitch asked before (the guitar's tuning) survives a device restart.
    lowestHz.store (std::clamp (lowestHz.load(), std::min (settings.absoluteMinHz, settings.minHz), settings.minHz));
    integration = (int) std::lround (0.032 * fs);

    // About 0.7 s of history: enough for the chord analysis window (lot 7) after an attack.
    ring.assign (std::max (nextPowerOfTwo ((size_t) (integration + allocatedMaxTau + 2) * 2), nextPowerOfTwo ((size_t) (0.6 * fs))), 0.0f);
    ringMask = ring.size() - 1;
    written = 0;
    sinceHop = 0;
    window.assign ((size_t) (integration + allocatedMaxTau + 2), 0.0f);
    fundamental.assign ((size_t) (integration + allocatedMaxTau + 2), 0.0f);
    difference.assign ((size_t) allocatedMaxTau + 2, 0.0f);

    levelWindow = (int) std::lround (0.016 * fs);
    referenceLag = (size_t) std::max (1, (int) std::lround ((double) levelWindow / hop));
    const size_t historyLength = referenceLag + 2;
    levelHistory.assign (historyLength, -140.0f);
    highHistory.assign (historyLength, -140.0f);
    historyPos = 0;
    highPeakHistory.assign (referenceLag + (size_t) std::max (1, (int) std::lround (settings.ringingPeakSpan * fs / hop)), -140.0f);
    levelPeakHistory.assign (highPeakHistory.size(), -140.0f);
    highPeakPos = 0;

    sounding = pending = false;
    soundingMidi = 0;
    notePeakDb = pendingPeakDb = -120.0f;
    unvoicedHops = 0;
    lastOnset = -1.0;
    candidateMidi = -1;
    candidateCount = 0;
    lastPitchEvent = -1.0;
    lastEndedMidi = -1;
    lastEnded = -1.0;
}

void NoteDetector::setLowestFrequency (float hz) noexcept
{
    lowestHz.store (std::clamp (hz, std::min (settings.absoluteMinHz, settings.minHz), settings.minHz));
}

void NoteDetector::process (const float* samples, int count, EventSink& sink) noexcept
{
    if (samples == nullptr)
        return;
    for (int i = 0; i < count; ++i)
    {
        const float filtered = lowpass2.process (lowpass1.process (samples[i]));
        if (++decimationPhase < decimation)
            continue;
        decimationPhase = 0;
        ring[(size_t) written & ringMask] = filtered;
        ++written;
        if (++sinceHop >= hop)
        {
            sinceHop = 0;
            analyse (sink);
        }
    }
}

bool NoteDetector::copyWindow (double start, int length, float* destination) const noexcept
{
    const auto first = (long long) std::llround (start * fs);
    if (first < 0 || first + length > written || written - first > (long long) ring.size())
        return false;
    for (int i = 0; i < length; ++i)
        destination[i] = ring[(size_t) (first + i) & ringMask];
    return true;
}

float NoteDetector::hopLevelDb (bool highFrequency) const noexcept
{
    // 16 ms: longer than one period of the lowest string, so the level does not follow the waveform.
    double power = 0.0;
    for (int i = 0; i < levelWindow; ++i)
    {
        const auto at = (size_t) (written - 1 - i);
        float s = ring[at & ringMask];
        if (highFrequency) // first difference: emphasises the pick noise of an attack
            s -= ring[(at - 1) & ringMask];
        power += (double) s * s;
    }
    return toDb (power / levelWindow);
}

float NoteDetector::recentMinimum (const std::vector<float>& history) const noexcept
{
    // The level measured one window ago (two hops around it), not overlapping the current window.
    const size_t n = history.size();
    return std::min (history[(historyPos + n - referenceLag) % n], history[(historyPos + n - referenceLag - 1) % n]);
}

NoteDetector::PitchFrame NoteDetector::estimatePitch (const float* x) noexcept
{
    // YIN (de Cheveigné & Kawahara, 2002): cumulative mean normalised difference function.
    PitchFrame frame;
    float runningSum = 0.0f;
    difference[0] = 1.0f;
    for (int tau = 1; tau <= maxTau; ++tau)
    {
        float d = 0.0f;
        for (int j = 0; j < integration; ++j)
        {
            const float delta = x[j] - x[j + tau];
            d += delta * delta;
        }
        runningSum += d;
        difference[(size_t) tau] = runningSum > 0.0f ? d * (float) tau / runningSum : 1.0f;
    }

    int best = -1;
    for (int tau = minTau; tau < maxTau; ++tau)
    {
        if (difference[(size_t) tau] < settings.yinThreshold)
        {
            while (tau + 1 < maxTau && difference[(size_t) tau + 1] < difference[(size_t) tau])
                ++tau;
            best = tau;
            break;
        }
    }
    if (best < 0)
    {
        // No dip under the threshold: keep the global minimum as an unvoiced estimate.
        best = (int) (std::min_element (difference.begin() + minTau, difference.begin() + maxTau) - difference.begin());
        frame.aperiodicity = difference[(size_t) best];
        return frame;
    }

    // Parabolic interpolation around the dip for sub-sample precision.
    const float left = difference[(size_t) best - 1], centre = difference[(size_t) best], right = difference[(size_t) best + 1];
    const float denominator = left - 2.0f * centre + right;
    const float shift = std::abs (denominator) > 1e-9f ? 0.5f * (left - right) / denominator : 0.0f;
    frame.voiced = true;
    frame.frequency = refineOnFundamental (x, (float) (fs / (best + std::clamp (shift, -0.5f, 0.5f))));
    frame.aperiodicity = centre;
    return frame;
}

float NoteDetector::refineOnFundamental (const float* x, float frequency) noexcept
{
    const int length = analysisWindowLength();
    // Low-pass just above the fundamental: removes the upper partials. (A narrow band-pass was
    // tried to also reject a neighbouring ringing note: it pulls the estimate to its own centre.)
    Biquad first, second;
    first.lowpass (fs, 1.3 * frequency, 0.7071);
    second.lowpass (fs, 1.3 * frequency, 0.7071);
    for (int i = 0; i < length; ++i)
        fundamental[(size_t) i] = second.process (first.process (x[i]));

    const double period = fs / frequency;
    const int low = std::max (2, (int) std::floor (period * 0.94));
    const int high = (int) std::ceil (period * 1.06) + 1;
    const int skip = std::min ((int) std::ceil (period), length / 4); // filter settling
    const int span = length - skip - high;
    if (span < (int) period)
        return frequency;

    // Plain difference function over the narrow range (no normalisation needed away from tau = 0).
    float bestValue = 0.0f, before = 0.0f, after = 0.0f, previous = 0.0f;
    int best = -1;
    for (int tau = low; tau <= high; ++tau)
    {
        float d = 0.0f;
        for (int j = skip; j < skip + span; ++j)
        {
            const float delta = fundamental[(size_t) j] - fundamental[(size_t) j + tau];
            d += delta * delta;
        }
        if (best >= 0 && tau == best + 1)
            after = d;
        if (best < 0 || d < bestValue)
        {
            best = tau;
            bestValue = d;
            before = previous;
        }
        previous = d;
    }
    if (best <= low || best >= high)
        return frequency; // minimum on the edge: keep the YIN estimate

    const float denominator = before - 2.0f * bestValue + after;
    const float shift = std::abs (denominator) > 1e-12f ? 0.5f * (before - after) / denominator : 0.0f;
    return (float) (fs / (best + std::clamp (shift, -0.5f, 0.5f)));
}

void NoteDetector::startNote (int midi, float frequency, float cents, double time, bool legato, EventSink& sink) noexcept
{
    if (sounding)
        stopNote (time, sink);
    GtEvent event {};
    event.type = GT_EVENT_NOTE_ON;
    event.midi = midi;
    event.time_s = time;
    event.frequency_hz = frequency;
    event.cents = cents;
    event.level = std::pow (10.0f, std::max (notePeakDb, pendingPeakDb) / 20.0f);
    event.flags = (overlapped ? GT_NOTE_PITCH_APPROXIMATE : 0) | (legato ? GT_NOTE_LEGATO | GT_NOTE_PITCH_APPROXIMATE : 0);
    sink.emit (event);
    sounding = true;
    soundingMidi = midi;
    soundingExactMidi = midi + cents / 100.0;
    unvoicedHops = 0;
}

void NoteDetector::stopNote (double time, EventSink& sink) noexcept
{
    if (! sounding)
        return;
    GtEvent event {};
    event.type = GT_EVENT_NOTE_OFF;
    event.midi = soundingMidi;
    event.time_s = time;
    sink.emit (event);
    sounding = false;
    lastEndedMidi = soundingMidi;
    lastEnded = time;
    candidateMidi = -1;
    candidateCount = 0;
}

void NoteDetector::analyse (EventSink& sink) noexcept
{
    // The lowest pitch searched may have changed (tuning lower than drop D): within the buffers.
    maxTau = std::min (allocatedMaxTau, (int) std::ceil (fs / lowestHz.load (std::memory_order_relaxed)));

    const double now = (double) written / fs;
    const double hopSeconds = hop / fs;
    const float level = hopLevelDb (false);
    const float high = hopLevelDb (true);

    // --- Attack detection: a sharp rise of the broadband or high-frequency energy. ---------------
    // Pick noise makes the high band jump; partials beating inside a ringing note can too, so a
    // high-band jump also needs some broadband rise to count as an attack.
    const float reference = recentMinimum (levelHistory);
    const float broadRise = level - reference;
    const float highRise = high - recentMinimum (highHistory);
    const float rise = (highRise > settings.onsetRiseDb && broadRise > 2.0f) ? highRise : broadRise;
    levelHistory[historyPos] = level;
    highHistory[historyPos] = high;
    historyPos = (historyPos + 1) % levelHistory.size();

    // Over strings already sounding: the high band must top its earlier peak (before the reference
    // window, so the attack's own rise is not in it). Sounding: the earlier level went above the
    // gate (the troughs of the beating of a fading chord dip below it).
    float earlierHighPeak = -140.0f, earlierLevelPeak = -140.0f;
    const size_t peakLength = highPeakHistory.size();
    for (size_t k = referenceLag; k < peakLength; ++k)
    {
        const size_t at = (highPeakPos + peakLength - k) % peakLength;
        earlierHighPeak = std::max (earlierHighPeak, highPeakHistory[at]);
        earlierLevelPeak = std::max (earlierLevelPeak, levelPeakHistory[at]);
    }
    highPeakPos = (highPeakPos + 1) % peakLength;
    highPeakHistory[highPeakPos] = high;
    levelPeakHistory[highPeakPos] = level;
    const bool newOverRinging = earlierLevelPeak <= settings.gateDb || high > earlierHighPeak + settings.ringingOverPeakDb
                             || level > earlierLevelPeak + settings.ringingLevelOverPeakDb;

    const bool overRinging = earlierLevelPeak > settings.gateDb && now - lastOnset > settings.ringingAfterOnset;
    const float neededRise = overRinging ? std::min (settings.onsetRiseDb, settings.ringingOnsetRiseDb) : settings.onsetRiseDb;
    if (level > settings.gateDb && rise > neededRise && newOverRinging && now - lastOnset > settings.minOnsetGap)
    {
        lastOnset = now - hopSeconds;
        GtEvent onset {};
        onset.type = GT_EVENT_ONSET;
        onset.time_s = lastOnset;
        onset.level = std::pow (10.0f, level / 20.0f);
        sink.emit (onset);
        pending = true;
        pendingOnset = lastOnset;
        pendingPeakDb = level;
        candidateMidi = -1;
        candidateCount = 0;
    }
    if (pending)
        pendingPeakDb = std::max (pendingPeakDb, level);
    if (sounding)
        notePeakDb = std::max (notePeakDb, level);

    // --- Note end. ------------------------------------------------------------------------------
    if (sounding && ! pending && (level < settings.gateDb || level < notePeakDb - 40.0f))
        stopNote (now, sink);

    if (level < settings.gateDb)
    {
        if (pending && now - pendingOnset > 0.25)
            pending = false;
        return;
    }

    // --- Pitch of the latest window. -------------------------------------------------------------
    const int length = analysisWindowLength();
    if (written < length)
        return;
    const double windowStart = now - length / fs;
    for (int i = 0; i < length; ++i)
        window[(size_t) i] = ring[(size_t) (written - length + i) & ringMask];
    const auto frame = estimatePitch (window.data());

    if (! frame.voiced)
    {
        if (sounding && ! pending && ++unvoicedHops * hopSeconds > 0.15)
            stopNote (now, sink);
        if (pending && now - pendingOnset > 0.25)
            pending = false;
        return;
    }
    unvoicedHops = 0;

    const double exactMidi = frequencyToMidi (frame.frequency);
    const int midi = (int) std::lround (exactMidi);
    const float cents = (float) ((exactMidi - midi) * 100.0);

    if (now - lastPitchEvent >= settings.pitchEventInterval)
    {
        lastPitchEvent = now;
        GtEvent event {};
        event.type = GT_EVENT_PITCH;
        event.midi = midi;
        event.time_s = now;
        event.frequency_hz = frame.frequency;
        event.cents = cents;
        event.level = std::pow (10.0f, level / 20.0f);
        sink.emit (event);
    }

    // After an attack, only windows lying entirely after it describe the new note.
    if (pending && windowStart < pendingOnset + 0.005)
        return;

    // Soon after an attack the first reading may be off (the previous string still rang): a
    // correction is allowed without the legato hysteresis, but must hold longer (see below).
    const bool settling = now - lastOnset <= settings.attackSettling;
    if (sounding && ! pending
        && (midi == soundingMidi || (! settling && std::abs (exactMidi - soundingExactMidi) < settings.legatoMinChange)))
    {
        // The current note goes on (its pitch may drift across a semitone boundary): no candidate.
        candidateMidi = -1;
        candidateCount = 0;
        return;
    }

    if (midi == candidateMidi)
    {
        if (candidateCount < (int) std::size (candidateFrequencies))
            candidateFrequencies[candidateCount] = frame.frequency;
        ++candidateCount;
    }
    else
    {
        candidateMidi = midi;
        candidateCount = 1;
        candidateStart = windowStart + 0.5 * length / fs;
        candidateFrequencies[0] = frame.frequency;
    }

    const auto confirm = [&] (double onsetTime, bool legato)
    {
        // Cents are approximate when the windows also hold the previous note: it was still
        // sounding (another string ringing), or the new note has no attack (legato).
        overlapped = ! pending || sounding || (lastEnded >= 0.0 && onsetTime - lastEnded < 0.05);
        if (! pending)
            pendingPeakDb = level; // legato: the note level is the current one
        const int n = std::min (candidateCount, (int) std::size (candidateFrequencies));
        std::sort (candidateFrequencies, candidateFrequencies + n);
        const float median = candidateFrequencies[n / 2];
        const double medianMidi = frequencyToMidi (median);
        notePeakDb = -120.0f;
        startNote (midi, median, (float) ((medianMidi - midi) * 100.0), onsetTime, legato, sink);
        pending = false;
        candidateCount = 0;
        candidateMidi = -1;
    };

    if (pending)
    {
        if (candidateCount >= settings.stableFrames)
            confirm (pendingOnset, false);
        else if (now - pendingOnset > 0.25)
            pending = false;
        return;
    }

    // Legato (hammer-on, pull-off, slide): a new stable pitch without a new attack.
    // An octave jump needs a longer confirmation: it is the typical detection error.
    if (sounding && midi != soundingMidi)
    {
        const bool octave = std::abs (midi - soundingMidi) % 12 == 0;
        // A ringing string read near a semitone boundary flips every 16 to 20 ms: a correction
        // after an attack must hold 32 ms.
        const int needed = octave ? 3 * settings.stableFrames : (settling ? 2 * settings.stableFrames + 2 : settings.stableFrames + 1);
        if (candidateCount >= needed)
            confirm (candidateStart, ! settling);
    }
    else if (! sounding && candidateCount >= settings.stableFrames + 2 && level > settings.gateDb + 6.0f
             && ! (midi == lastEndedMidi && now - lastEnded < 0.5))
    {
        // A note that faded in without a clear attack (swell, very soft playing); not the tail of
        // the note that just ended around the gate.
        confirm (candidateStart, false);
    }
}
} // namespace gt
