#include "announcer.h"

#include <algorithm>
#include <cmath>

namespace gt
{
void Announcer::setClips (const Clip* newClips, int count) noexcept
{
    clipCount.store (0, std::memory_order_release);
    clips.store (newClips, std::memory_order_release);
    clipCount.store (newClips != nullptr ? std::max (0, count) : 0, std::memory_order_release);
}

void Announcer::process (float* const* outputs, int numOutputs, int numSamples, float reference) noexcept
{
    const int asked = request.exchange (0, std::memory_order_acq_rel);
    const Clip* list = clips.load (std::memory_order_acquire);
    const int count = clipCount.load (std::memory_order_acquire);
    int clip = playingClip.load (std::memory_order_relaxed);
    if (asked != 0)
    {
        clip = asked >= 2 && asked - 2 < count ? asked - 2 : -1;
        readPosition = 0.0;
    }
    if (clip < 0 || list == nullptr || clip >= count)
    {
        playingClip.store (-1, std::memory_order_relaxed);
        return;
    }
    const Clip& c = list[clip];
    const auto length = (int) c.data.size();
    const double step = c.rate / deviceRate;
    const float gain = reference * relativeGain;
    for (int i = 0; i < numSamples; ++i)
    {
        const auto index = (int) readPosition;
        if (index + 1 >= length)
        {
            clip = -1;
            break;
        }
        const auto fraction = (float) (readPosition - index);
        const float value = gain * (c.data[(size_t) index] + fraction * (c.data[(size_t) index + 1] - c.data[(size_t) index]));
        for (int ch = 0; ch < numOutputs; ++ch)
            if (outputs[ch] != nullptr)
                outputs[ch][i] += value;
        readPosition += step;
    }
    playingClip.store (clip, std::memory_order_relaxed);
}

float Announcer::loudestRms (const float* data, int length, double sampleRate) noexcept
{
    if (data == nullptr || length <= 0 || sampleRate <= 0.0)
        return 0.0f;
    const int window = std::max (1, (int) (0.05 * sampleRate));
    double sum = 0.0, loudest = 0.0;
    for (int i = 0; i < length; ++i)
    {
        sum += (double) data[i] * data[i];
        if (i >= window)
            sum -= (double) data[i - window] * data[i - window];
        if (i >= window - 1 || i == length - 1)
            loudest = std::max (loudest, sum / std::min (window, i + 1));
    }
    return (float) std::sqrt (std::max (0.0, loudest));
}
} // namespace gt
