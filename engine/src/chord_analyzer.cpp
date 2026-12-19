#include "chord_analyzer.h"

#include <algorithm>
#include <cmath>
#include <limits>

namespace gt
{
namespace
{
constexpr int fftOrder = 14; // 16384 points: the 4096-sample window zero-padded, 1.5 Hz bins
constexpr int fftSize = 1 << fftOrder;
constexpr int maxHarmonic = 6;
constexpr double pi = 3.14159265358979323846;

double midiToHz (int midi) { return 440.0 * std::pow (2.0, (midi - 69) / 12.0); }

bool close (double a, double b, double cents) { return std::abs (1200.0 * std::log2 (a / b)) < cents; }
} // namespace

void ChordAnalyzer::prepare (double analysisSampleRate)
{
    fs = analysisSampleRate;
    fft = std::make_unique<juce::dsp::FFT> (fftOrder);
    window.resize (windowLength);
    for (int i = 0; i < windowLength; ++i)
        window[(size_t) i] = (float) (0.5 - 0.5 * std::cos (2.0 * pi * i / (windowLength - 1))); // Hann
    spectrum.assign ((size_t) fftSize * 2, 0.0f);
}

float ChordAnalyzer::peakAround (double frequency, bool ownPeak) const noexcept
{
    // Strongest bin within ±35 cents (string inharmonicity and tuning).
    const double binHz = fs / fftSize;
    const int from = (int) std::floor (frequency * std::pow (2.0, -35.0 / 1200.0) / binHz);
    const int to = (int) std::ceil (frequency * std::pow (2.0, 35.0 / 1200.0) / binHz);
    const int lo = std::max (1, from), hi = std::min (fftSize / 2 - 2, to);
    float peak = 0.0f;
    int best = lo;
    for (int k = lo; k <= hi; ++k)
        if (spectrum[(size_t) k] > peak)
        {
            peak = spectrum[(size_t) k];
            best = k;
        }
    // The maximum on the edge, still rising beyond it: the slope of a partial a semitone away
    // (E3's lobe reaches D#3 with a 170 ms window), not a partial here.
    if (ownPeak && ((best == lo && spectrum[(size_t) lo - 1] > peak) || (best == hi && spectrum[(size_t) hi + 1] > peak)))
        return 0.0f;
    return peak;
}

float ChordAnalyzer::floorAround (double frequency) const noexcept
{
    // Local floor beside the partial, outside the main lobe of the Hann window (about ±12 Hz for
    // 4096 samples at 24 kHz: ±240 cents at 82 Hz, so offsets in cents alone would stay in the lobe).
    // Median of six points, so a neighbouring partial does not lift it.
    const double binHz = fs / fftSize;
    const double lobeHz = 2.0 * fs / windowLength;
    float values[6];
    int n = 0;
    for (double factor : { 1.3, 1.7, 2.2 })
    {
        const double distance = std::max (factor * lobeHz, frequency * (std::pow (2.0, 0.6 * factor / 12.0) - 1.0));
        for (double sign : { -1.0, 1.0 })
        {
            const int k = (int) std::lround ((frequency + sign * distance) / binHz);
            if (k > 0 && k < fftSize / 2)
                values[n++] = spectrum[(size_t) k];
        }
    }
    if (n == 0)
        return 0.0f;
    std::sort (values, values + n);
    return values[n / 2];
}

ChordAnalyzer::Result ChordAnalyzer::analyse (const float* samples, const int32_t* midi, int count, float* marginDb,
                                              float* energy, int harmonics) noexcept
{
    Result result;
    if (fft == nullptr || count <= 0)
        return result;
    count = std::min (count, 6);

    std::fill (spectrum.begin(), spectrum.end(), 0.0f);
    for (int i = 0; i < windowLength; ++i)
        spectrum[(size_t) i] = samples[i] * window[(size_t) i];
    fft->performFrequencyOnlyForwardTransform (spectrum.data(), true);

    float strongest = 0.0f;
    for (int k = 1; k < fftSize / 2; ++k)
        strongest = std::max (strongest, spectrum[(size_t) k]);
    if (strongest <= 0.0f)
    {
        result.missingMask = (1u << count) - 1;
        result.verifiableMask = result.missingMask;
        for (int i = 0; i < count; ++i)
        {
            if (energy != nullptr)
                energy[i] = 0.0f;
            if (marginDb != nullptr)
                marginDb[i] = -1e9f;
        }
        return result;
    }

    for (int i = 0; i < count; ++i)
    {
        const double f0 = midiToHz (midi[i]);
        float evidence = 0.0f, margin = -1e9f, power = 0.0f;
        bool verifiable = false;
        for (int h = 1; h <= std::clamp (harmonics, 1, maxHarmonic); ++h)
        {
            const double partial = f0 * h;
            if (partial > 0.45 * fs)
                break;
            // A partial shared with another chord note proves nothing about this one.
            bool shared = false;
            for (int j = 0; j < count && ! shared; ++j)
                if (j != i && midi[j] != midi[i])
                    for (int g = 1; g <= maxHarmonic * 2 && ! shared; ++g)
                        shared = close (partial, midiToHz (midi[j]) * g, 40.0);
            if (shared)
                continue;
            verifiable = true;
            // A partial counts when it stands out of its neighbourhood and is not lost in the noise.
            // A single note checked on its fundamental: it must be a peak of its own (see peakAround).
            const float peak = peakAround (partial, harmonics == 1);
            const float floor = floorAround (partial);
            power += peak * peak;
            if (peak > 3.0f * floor && peak > strongest * 0.01f)
                evidence = std::max (evidence, peak);
            if (marginDb != nullptr && peak > 0.0f)
                margin = std::max (margin, 20.0f * std::log10 (std::min (peak / std::max (3.0f * floor, 1e-12f),
                                                                         peak / (strongest * 0.01f))));
            if (h == 1 && evidence > 0.0f && marginDb == nullptr && energy == nullptr)
                break; // the fundamental is there: enough
        }
        if (marginDb != nullptr)
            marginDb[i] = verifiable ? margin : std::numeric_limits<float>::quiet_NaN();
        if (energy != nullptr)
            energy[i] = power;
        if (verifiable)
        {
            result.verifiableMask |= 1u << i;
            if (evidence <= 0.0f)
                result.missingMask |= 1u << i;
        }
    }
    return result;
}
} // namespace gt
