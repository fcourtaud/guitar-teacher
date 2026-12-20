#pragma once

#include <atomic>
#include <vector>

namespace gt
{
// Lot 27: short recorded clips (a spoken « Plus vite : 88 », a chime) played once in the headphones,
// on request: the app announces a faster loop. Prepared off the audio thread (setClips: the clips are
// copied and brought to a known loudness by the engine); play() only posts an index, the audio thread
// starts it at its next block and mixes it in, read at its own rate (linear interpolation). Nothing is
// allocated, locked or waited on in process(). Never into the detection: headphones only.
class Announcer
{
public:
    struct Clip
    {
        std::vector<float> data; // mono, loudness brought to 1 (loudestRms)
        double rate = 48000.0;
    };

    void prepare (double sampleRate) noexcept { deviceRate = sampleRate > 0.0 ? sampleRate : 48000.0; }

    // Control thread: the buffer must stay alive until replaced and the audio thread moved on (the
    // engine waits for two callbacks before freeing the previous one). nullptr: none.
    void setClips (const Clip* clips, int count) noexcept;

    // Control thread: plays clip `index` from its start at the next block (-1: stops the one playing).
    void play (int index) noexcept { request.store (index < 0 ? 1 : index + 2, std::memory_order_release); }

    // Level of a clip at 1 relative to the player's attacks (the guide's reference): the voice is as
    // loud as the guitar, a little under.
    static constexpr float relativeGain = 0.7f;

    // Audio thread: adds the clip being played into the outputs, at `reference` (the player's attack level).
    void process (float* const* outputs, int numOutputs, int numSamples, float reference) noexcept;

    bool isPlaying() const noexcept { return playingClip.load (std::memory_order_relaxed) >= 0; }

    // Loudness of a clip: its loudest 50 ms RMS (speech or a chime alike).
    static float loudestRms (const float* data, int length, double sampleRate) noexcept;

private:
    std::atomic<const Clip*> clips { nullptr };
    std::atomic<int> clipCount { 0 };
    std::atomic<int> request { 0 }; // 0: nothing asked, 1: stop, else index + 2
    std::atomic<int> playingClip { -1 };
    double readPosition = 0.0; // audio thread
    double deviceRate = 48000.0;
};
} // namespace gt
