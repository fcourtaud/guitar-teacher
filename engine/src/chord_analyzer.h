#pragma once

#include <juce_dsp/juce_dsp.h>

#include <cstdint>
#include <memory>
#include <vector>

namespace gt
{
// Checks which notes of an expected chord sound in a window of audio (lot 7): comparison with
// what is expected, not free transcription. Each note is judged on its own partials only: a
// partial that coincides with a partial of another chord note proves nothing (E4 in an E major
// chord is the 4th harmonic of E2). A note with no partial of its own is "unverifiable" and
// counted as present.
// prepare() allocates; analyse() is real-time safe.
class ChordAnalyzer
{
public:
    static constexpr int windowLength = 4096; // about 170 ms at the 24 kHz analysis rate

    struct Result
    {
        uint32_t missingMask = 0;     // bit i: expected note i not heard
        uint32_t verifiableMask = 0;  // bit i: note i has partials of its own
    };

    void prepare (double analysisSampleRate);

    // samples: windowLength samples at the analysis rate. midi: the expected notes.
    // marginDb (optional, `count` values, diagnostics): per note, how far its best own partial
    // clears both presence thresholds, in dB (> 0: heard; NaN: unverifiable).
    // energy (optional, `count` values): per note, the summed power of its own partials (compare
    // two windows of the same note: before and after an attack).
    // harmonics: partials looked at per note. 1 for a single note checked against whatever else
    // rings: its upper partials are shared by other notes (E3's 2nd is A2's 3rd).
    Result analyse (const float* samples, const int32_t* midi, int count, float* marginDb = nullptr,
                    float* energy = nullptr, int harmonics = 6) noexcept;

private:
    // ownPeak: zero when the strongest bin leans on the edge of the range (a neighbour's slope).
    float peakAround (double frequency, bool ownPeak) const noexcept;
    float floorAround (double frequency) const noexcept;

    double fs = 24000.0;
    std::unique_ptr<juce::dsp::FFT> fft;
    std::vector<float> window, spectrum;
};
} // namespace gt
