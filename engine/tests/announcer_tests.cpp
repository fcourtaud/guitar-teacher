#include "announcer.h"

#include <catch2/catch_approx.hpp>
#include <catch2/catch_test_macros.hpp>

#include <cmath>
#include <vector>

using Catch::Approx;

namespace
{
constexpr double rate = 48000.0;

// A clip of `seconds` of a 440 Hz tone at its rate, brought to a loudness of 1 as the engine does.
gt::Announcer::Clip tone (double seconds, double clipRate)
{
    gt::Announcer::Clip clip;
    clip.rate = clipRate;
    for (int i = 0; i < (int) (seconds * clipRate); ++i)
        clip.data.push_back ((float) std::sin (2.0 * 3.14159265358979 * 440.0 * i / clipRate));
    const float level = gt::Announcer::loudestRms (clip.data.data(), (int) clip.data.size(), clipRate);
    for (float& v : clip.data)
        v /= level;
    return clip;
}

std::vector<float> render (gt::Announcer& announcer, double seconds, float reference, int block = 256)
{
    std::vector<float> all;
    std::vector<float> out ((size_t) block);
    for (double t = 0.0; t < seconds; t += block / rate)
    {
        std::fill (out.begin(), out.end(), 0.0f);
        float* outs[] { out.data() };
        announcer.process (outs, 1, block, reference);
        all.insert (all.end(), out.begin(), out.end());
    }
    return all;
}

double rms (const std::vector<float>& s, size_t from, size_t to)
{
    double sum = 0.0;
    for (size_t i = from; i < to; ++i)
        sum += (double) s[i] * s[i];
    return std::sqrt (sum / (double) (to - from));
}

size_t lastSound (const std::vector<float>& s)
{
    for (size_t i = s.size(); i-- > 0;)
        if (std::abs (s[i]) > 1e-6f)
            return i;
    return 0;
}
} // namespace

TEST_CASE ("Announcer is silent until asked, then plays its clip once at the player's level", "[announcer]")
{
    gt::Announcer announcer;
    announcer.prepare (rate);
    std::vector<gt::Announcer::Clip> clips { tone (0.5, rate) };
    announcer.setClips (clips.data(), (int) clips.size());

    auto before = render (announcer, 0.2, 0.1f);
    CHECK (lastSound (before) == 0);
    CHECK (std::abs (before[0]) < 1e-6f);

    announcer.play (0);
    auto out = render (announcer, 1.0, 0.1f);
    CHECK (std::abs (out[0]) < 1e-6f); // sin(0)
    // At the reference (-20 dBFS) times the announcer's relative gain.
    CHECK (rms (out, 2400, 21600) == Approx (0.1 * gt::Announcer::relativeGain).epsilon (0.02));
    // Once: it ends with the clip (half a second), the rest is silent.
    CHECK (lastSound (out) < (size_t) (0.5 * rate) + 2);
    CHECK_FALSE (announcer.isPlaying());
}

TEST_CASE ("Announcer reads a clip at its own rate", "[announcer]")
{
    gt::Announcer announcer;
    announcer.prepare (rate);
    std::vector<gt::Announcer::Clip> clips { tone (0.5, 22050.0) }; // the rate of a speech synthesizer
    announcer.setClips (clips.data(), (int) clips.size());
    announcer.play (0);
    auto out = render (announcer, 1.0, 0.1f);
    // Half a second at 22 050 Hz lasts half a second at 48 kHz.
    CHECK ((double) lastSound (out) / rate == Approx (0.5).margin (0.002));
}

TEST_CASE ("Announcer stops on request, restarts on a new one, ignores an unknown clip", "[announcer]")
{
    gt::Announcer announcer;
    announcer.prepare (rate);
    std::vector<gt::Announcer::Clip> clips { tone (2.0, rate), tone (0.2, rate) };
    announcer.setClips (clips.data(), (int) clips.size());

    announcer.play (0);
    render (announcer, 0.1, 0.1f);
    CHECK (announcer.isPlaying());
    announcer.play (-1);
    auto stopped = render (announcer, 0.1, 0.1f);
    CHECK (lastSound (stopped) == 0);
    CHECK_FALSE (announcer.isPlaying());

    announcer.play (1);
    auto second = render (announcer, 0.5, 0.1f);
    CHECK (lastSound (second) < (size_t) (0.2 * rate) + 2);

    announcer.play (7); // no such clip: nothing
    auto none = render (announcer, 0.1, 0.1f);
    CHECK (lastSound (none) == 0);

    announcer.setClips (nullptr, 0);
    announcer.play (0);
    auto empty = render (announcer, 0.1, 0.1f);
    CHECK (lastSound (empty) == 0);
}

TEST_CASE ("Announcer measures a clip's loudness on its loudest 50 ms", "[announcer]")
{
    std::vector<float> clip ((size_t) rate, 0.0f);
    for (int i = 24000; i < 26400; ++i) // 50 ms of a square wave at 0.5, in a second of silence
        clip[(size_t) i] = (i % 2 == 0) ? 0.5f : -0.5f;
    CHECK (gt::Announcer::loudestRms (clip.data(), (int) clip.size(), rate) == Approx (0.5).epsilon (0.01));
    CHECK (gt::Announcer::loudestRms (nullptr, 0, rate) == 0.0f);
}
