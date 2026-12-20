#include "strum_direction.h"

#include <algorithm>
#include <cmath>

namespace gt
{
namespace
{
constexpr double pi = 3.14159265358979323846;

// Time (ms) at which the envelope of the band around `frequency` reaches half its peak.
float arrival (const float* x, int n, double fs, double frequency) noexcept
{
    // Complex demodulation, then two one-pole low-pass filters (cut-off about 25 Hz).
    const double a = std::exp (-2.0 * pi * 25.0 / fs);
    double re1 = 0.0, im1 = 0.0, re2 = 0.0, im2 = 0.0;
    double peak = 0.0;
    // Two passes: the peak first, then the first crossing of half the peak.
    for (int pass = 0; pass < 2; ++pass)
    {
        re1 = im1 = re2 = im2 = 0.0;
        for (int i = 0; i < n; ++i)
        {
            const double phase = 2.0 * pi * frequency * i / fs;
            const double re = x[i] * std::cos (phase), im = -x[i] * std::sin (phase);
            re1 = a * re1 + (1.0 - a) * re;
            im1 = a * im1 + (1.0 - a) * im;
            re2 = a * re2 + (1.0 - a) * re1;
            im2 = a * im2 + (1.0 - a) * im1;
            const double level = std::sqrt (re2 * re2 + im2 * im2);
            if (pass == 0)
                peak = std::max (peak, level);
            else if (level >= 0.5 * peak)
                return (float) (1000.0 * i / fs);
        }
    }
    return (float) (1000.0 * n / fs);
}
} // namespace

StrumDirection estimateStrumDirection (const float* samples, int count, double sampleRate, const int32_t* midi, int noteCount) noexcept
{
    StrumDirection result;
    noteCount = std::clamp (noteCount, 0, 6);
    if (samples == nullptr || count <= 0 || noteCount < 2)
        return result;
    double meanPitch = 0.0, meanTime = 0.0;
    for (int k = 0; k < noteCount; ++k)
    {
        const double f = 440.0 * std::pow (2.0, (midi[k] - 69) / 12.0);
        // The earlier of the fundamental and the 2nd partial (weak fundamentals on low strings).
        result.arrivalMs[k] = std::min (arrival (samples, count, sampleRate, f), arrival (samples, count, sampleRate, 2.0 * f));
        meanPitch += midi[k];
        meanTime += result.arrivalMs[k];
    }
    meanPitch /= noteCount;
    meanTime /= noteCount;
    double sxy = 0.0, sxx = 0.0, syy = 0.0;
    float earliest = 1e9f, latest = -1e9f;
    for (int k = 0; k < noteCount; ++k)
    {
        const double dx = midi[k] - meanPitch, dy = result.arrivalMs[k] - meanTime;
        sxy += dx * dy;
        sxx += dx * dx;
        syy += dy * dy;
        earliest = std::min (earliest, result.arrivalMs[k]);
        latest = std::max (latest, result.arrivalMs[k]);
    }
    result.spreadMs = latest - earliest;
    result.correlation = (sxx > 0.0 && syy > 0.0) ? (float) (sxy / std::sqrt (sxx * syy)) : 0.0f;
    // Sure only with a clear trend over a spread a hand makes (a strum takes 10 to 60 ms).
    if (result.spreadMs >= 4.0f && std::abs (result.correlation) >= 0.6f)
        result.direction = result.correlation > 0 ? 1 : -1;
    return result;
}
} // namespace gt
