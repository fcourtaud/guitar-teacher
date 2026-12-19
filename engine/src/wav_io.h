// Minimal WAV reader / writer for test audio (PCM 16/24/32-bit and float 32-bit, any channel count).
// Header-only, no JUCE: used by the engine (simulated input), the test-audio generator and the tests.
#pragma once

#include <cstdint>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <stdexcept>
#include <string>
#include <vector>

namespace gt::wav
{
// UTF-8 text of a path, for messages (path::string() can throw on non-ANSI names).
inline std::string describe (const std::filesystem::path& path)
{
    const auto utf8 = path.u8string();
    return std::string (utf8.begin(), utf8.end());
}

struct Audio
{
    double sampleRate = 48000.0;
    std::vector<float> samples; // mono (channels are averaged on read)
};

inline void write (const std::filesystem::path& path, const Audio& audio)
{
    std::ofstream out (path, std::ios::binary);
    if (! out)
        throw std::runtime_error ("Cannot write " + describe (path));

    const auto put32 = [&] (uint32_t v) { out.write (reinterpret_cast<const char*> (&v), 4); };
    const auto put16 = [&] (uint16_t v) { out.write (reinterpret_cast<const char*> (&v), 2); };
    const auto rate = (uint32_t) audio.sampleRate;
    const auto dataBytes = (uint32_t) (audio.samples.size() * 2);

    out.write ("RIFF", 4); put32 (36 + dataBytes); out.write ("WAVE", 4);
    out.write ("fmt ", 4); put32 (16); put16 (1); put16 (1); put32 (rate); put32 (rate * 2); put16 (2); put16 (16);
    out.write ("data", 4); put32 (dataBytes);
    for (float s : audio.samples)
    {
        const float clipped = s > 1.0f ? 1.0f : (s < -1.0f ? -1.0f : s);
        put16 ((uint16_t) (int16_t) (clipped * 32767.0f));
    }
}

inline Audio read (const std::filesystem::path& path)
{
    std::ifstream in (path, std::ios::binary);
    if (! in)
        throw std::runtime_error ("Cannot read " + describe (path));
    std::vector<char> bytes ((std::istreambuf_iterator<char> (in)), {});
    if (bytes.size() < 12 || std::memcmp (bytes.data(), "RIFF", 4) != 0 || std::memcmp (bytes.data() + 8, "WAVE", 4) != 0)
        throw std::runtime_error ("Not a WAV file: " + describe (path));

    const auto u16 = [&] (size_t at) { uint16_t v; std::memcpy (&v, bytes.data() + at, 2); return v; };
    const auto u32 = [&] (size_t at) { uint32_t v; std::memcpy (&v, bytes.data() + at, 4); return v; };

    uint16_t format = 0, channels = 0, bits = 0;
    uint32_t rate = 0;
    size_t dataAt = 0, dataSize = 0;
    for (size_t at = 12; at + 8 <= bytes.size();)
    {
        const auto size = u32 (at + 4);
        if (std::memcmp (bytes.data() + at, "fmt ", 4) == 0)
        {
            format = u16 (at + 8); channels = u16 (at + 10); rate = u32 (at + 12); bits = u16 (at + 22);
            if (format == 0xFFFE && size >= 40) // WAVE_FORMAT_EXTENSIBLE: sub-format in the GUID
                format = u16 (at + 32);
        }
        else if (std::memcmp (bytes.data() + at, "data", 4) == 0)
        {
            dataAt = at + 8;
            dataSize = std::min<size_t> (size, bytes.size() - dataAt);
        }
        at += 8 + size + (size & 1);
    }
    if (dataAt == 0 || channels == 0 || ! (format == 1 || format == 3))
        throw std::runtime_error ("Unsupported WAV: " + describe (path));

    const size_t frameBytes = (size_t) channels * bits / 8;
    const size_t frames = dataSize / frameBytes;
    Audio audio;
    audio.sampleRate = rate;
    audio.samples.resize (frames);
    for (size_t f = 0; f < frames; ++f)
    {
        float sum = 0.0f;
        for (size_t c = 0; c < channels; ++c)
        {
            const char* p = bytes.data() + dataAt + f * frameBytes + c * bits / 8;
            if (format == 3 && bits == 32) { float v; std::memcpy (&v, p, 4); sum += v; }
            else if (bits == 16) { int16_t v; std::memcpy (&v, p, 2); sum += v / 32768.0f; }
            else if (bits == 24) { int32_t v = (uint8_t) p[0] | ((uint8_t) p[1] << 8) | ((int8_t) p[2] << 16); sum += v / 8388608.0f; }
            else if (bits == 32) { int32_t v; std::memcpy (&v, p, 4); sum += (float) (v / 2147483648.0); }
        }
        audio.samples[f] = sum / (float) channels;
    }
    return audio;
}
} // namespace gt::wav
