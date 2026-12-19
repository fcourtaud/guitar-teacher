#pragma once

#include <algorithm>
#include <cmath>

namespace gt
{
// Tracks the absolute peak of a signal between two reads. Real-time safe.
class PeakMeter
{
public:
    void process (const float* samples, int count) noexcept
    {
        if (samples == nullptr)
            return;
        for (int i = 0; i < count; ++i)
            peak = std::max (peak, std::abs (samples[i]));
    }

    // Returns the peak since the last call and starts a new measurement.
    float takePeak() noexcept
    {
        const float value = peak;
        peak = 0.0f;
        return value;
    }

private:
    float peak = 0.0f;
};
} // namespace gt
