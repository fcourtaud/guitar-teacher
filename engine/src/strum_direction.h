#pragma once

#include <cstdint>

namespace gt
{
// Lot 28, a study: which way a chord was strummed, read from the order its strings start.
// Each expected note's fundamental and 2nd partial are demodulated (narrow band around the
// frequency, about 25 Hz wide), and the time its envelope reaches half its peak is its arrival.
// A downstroke starts the low strings first: arrival time grows with pitch; an upstroke, the reverse.
// Not used live: on synthetic strums it is right, on real ones not proven (docs/lots/LOT-28.md),
// so the app shows the written direction without judging the played one.
struct StrumDirection
{
    int direction = 0;          // +1 down (low strings first), -1 up, 0 unsure
    float correlation = 0.0f;   // arrival time against pitch, -1..1
    float spreadMs = 0.0f;      // latest minus earliest arrival
    float arrivalMs[6] {};      // per expected note, from the start of the samples
};

// samples: mono, starting a little before the attack (about 10 ms), at least 90 ms long.
// midi: the chord's notes (2 to 6). Offline: allocates nothing, not meant for the audio thread.
StrumDirection estimateStrumDirection (const float* samples, int count, double sampleRate, const int32_t* midi, int noteCount) noexcept;
} // namespace gt
