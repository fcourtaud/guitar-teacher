#include "metronome.h"

#include <algorithm>
#include <cmath>

namespace gt
{
namespace
{
constexpr double pi = 3.14159265358979323846;

std::vector<float> makeClick (double sampleRate, double frequency)
{
    // 25 ms decaying sine burst: short, clear onset, easy to play along with.
    const auto length = (size_t) (0.025 * sampleRate);
    std::vector<float> click (length);
    for (size_t i = 0; i < length; ++i)
    {
        const double t = (double) i / sampleRate;
        click[i] = (float) (std::sin (2.0 * pi * frequency * t) * std::exp (-t / 0.006));
    }
    return click;
}
} // namespace

void Metronome::prepare (double rate)
{
    sampleRate = rate;
    accentClick = makeClick (rate, 1600.0);
    normalClick = makeClick (rate, 1000.0);
    playingClick = nullptr;
    lastPosition = -1e9;
}

void Metronome::setBeats (const Beat* newBeats, int count) noexcept
{
    beats.store (nullptr, std::memory_order_release);
    beatCount.store (newBeats != nullptr ? count : 0, std::memory_order_release);
    beats.store (newBeats, std::memory_order_release);
}

int Metronome::firstBeatAtOrAfter (double time) const noexcept
{
    const Beat* list = beats.load (std::memory_order_acquire);
    const int count = beatCount.load (std::memory_order_acquire);
    if (list == nullptr)
        return 0;
    return (int) (std::lower_bound (list, list + count, time, [] (const Beat& b, double t) { return b.time < t; }) - list);
}

void Metronome::startClicksBetween (double from, double to, double positionAtSampleZero, double tempoRatio,
                                    int sampleShift, int numSamples, double blockStartTime, EventSink& sink) noexcept
{
    const Beat* list = beats.load (std::memory_order_acquire);
    const int count = beatCount.load (std::memory_order_acquire);
    while (list != nullptr && nextBeat < count && list[nextBeat].time < to)
    {
        const auto& beat = list[nextBeat++];
        if (beat.time < from)
            continue;
        const int offset = std::clamp (sampleShift + (int) std::lround ((beat.time - positionAtSampleZero) / tempoRatio * sampleRate),
                                       0, numSamples - 1);
        if (enabled.load (std::memory_order_relaxed))
        {
            playingClick = beat.accent ? accentClick.data() : normalClick.data();
            playingLength = (int) (beat.accent ? accentClick.size() : normalClick.size());
            playingPosition = 0;
            clickDelay = offset;
        }
        GtEvent event {};
        event.type = GT_EVENT_CLICK;
        event.midi = beat.accent ? 1 : 0;
        event.time_s = blockStartTime + offset / sampleRate;
        sink.emit (event);
    }
}

void Metronome::process (float* const* outputs, int numOutputs, int numSamples, double blockStartTime,
                         double positionStart, double positionEnd, double tempoRatio, bool playing,
                         bool wrapped, double loopStart, double loopEnd, EventSink& sink) noexcept
{
    const Beat* list = beats.load (std::memory_order_acquire);
    if (list != seenBeats || std::abs (positionStart - lastPosition) > 1e-6)
    {
        // New grid, seek or loop: find the next beat again.
        seenBeats = list;
        nextBeat = firstBeatAtOrAfter (positionStart);
    }

    if (playing && tempoRatio > 0.0)
    {
        if (! wrapped)
        {
            startClicksBetween (positionStart, positionEnd, positionStart, tempoRatio, 0, numSamples, blockStartTime, sink);
        }
        else
        {
            const int wrapSample = (int) std::lround ((loopEnd - positionStart) / tempoRatio * sampleRate);
            startClicksBetween (positionStart, loopEnd, positionStart, tempoRatio, 0, numSamples, blockStartTime, sink);
            nextBeat = firstBeatAtOrAfter (loopStart);
            startClicksBetween (loopStart, positionEnd, loopStart, tempoRatio, wrapSample, numSamples, blockStartTime, sink);
        }
    }
    lastPosition = positionEnd;

    // Mix the sounding click (it may have been started inside this block).
    if (playingClick == nullptr)
        return;
    const float g = gain.load (std::memory_order_relaxed);
    for (int i = clickDelay; i < numSamples && playingPosition < playingLength; ++i, ++playingPosition)
        for (int ch = 0; ch < numOutputs; ++ch)
            if (outputs[ch] != nullptr)
                outputs[ch][i] += g * playingClick[playingPosition];
    clickDelay = 0;
    if (playingPosition >= playingLength)
        playingClick = nullptr;
}
} // namespace gt
