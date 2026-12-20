// Tests through the C API, as .NET uses it. They enumerate the real audio drivers but never
// open a device: opening is checked by hand and by the app (see docs/lots/LOT-01.md).
#include "gt_engine.h"

#include <catch2/catch_test_macros.hpp>

#include <juce_core/juce_core.h>

#include <string>
#include <vector>

namespace
{
std::string lastError()
{
    std::vector<char> buf ((size_t) gt_last_error (nullptr, 0) + 1);
    gt_last_error (buf.data(), (int) buf.size());
    return buf.data();
}

juce::var readJson (int (*writer) (char*, int))
{
    const int length = writer (nullptr, 0);
    REQUIRE(length > 0);
    std::vector<char> buf ((size_t) length + 1);
    REQUIRE(writer (buf.data(), (int) buf.size()) == length);
    return juce::JSON::parse (juce::String::fromUTF8 (buf.data()));
}
} // namespace

TEST_CASE("Calls before gt_init fail cleanly", "[api]")
{
    gt_shutdown();
    char buf[16];
    CHECK(gt_list_devices (buf, sizeof (buf)) == GT_ERR_NOT_INITIALISED);
    CHECK(lastError().find ("gt_init") != std::string::npos);
    GtEvent event;
    CHECK(gt_poll_events (&event, 1) == 0);
}

TEST_CASE("gt_list_devices lists only supported driver types", "[api]")
{
    REQUIRE(gt_init() == GT_OK);
    REQUIRE(gt_init() == GT_OK); // idempotent

    const auto devices = readJson (gt_list_devices);
    REQUIRE(devices.isArray());
    REQUIRE(devices.size() > 0);

    bool hasWasapi = false;
    for (const auto& entry : *devices.getArray())
    {
        const auto type = entry["type"].toString();
        CHECK((type == "ASIO" || type.startsWith ("Windows Audio")));
        CHECK(entry["inputs"].isArray());
        CHECK(entry["outputs"].isArray());
        hasWasapi = hasWasapi || type == "Windows Audio (Exclusive Mode)";
    }
    CHECK(hasWasapi);

    gt_shutdown();
}

TEST_CASE("The engine reports a closed device and rejects bad arguments", "[api]")
{
    REQUIRE(gt_init() == GT_OK);

    const auto state = readJson (gt_get_audio_state);
    CHECK_FALSE((bool) state["open"]);

    float in = 0, out = 0;
    CHECK(gt_get_latency_ms (&in, &out) == GT_ERR_AUDIO);
    CHECK(gt_open_audio (nullptr, "a", "b", 0, 0, 0) == GT_ERR_INVALID_ARGUMENT);
    CHECK(gt_open_audio ("DirectSound", "a", "b", 0, 0, 0) == GT_ERR_AUDIO);
    CHECK(lastError().find ("Unsupported") != std::string::npos);

    // Recording needs an open device; stopping without a recording is reported, not a crash.
    CHECK(gt_record_start ("unused.wav", 10.0) == GT_ERR_AUDIO);
    CHECK(lastError().find ("Open an audio device") != std::string::npos);
    double seconds = -1.0;
    CHECK(gt_record_stop (&seconds) == GT_ERR_AUDIO);
    CHECK(seconds == 0.0);

    gt_shutdown();
}

TEST_CASE("The engine survives repeated init / shutdown cycles", "[api]")
{
    for (int i = 0; i < 3; ++i)
    {
        REQUIRE(gt_init() == GT_OK);
        CHECK(readJson (gt_list_devices).isArray());
        gt_shutdown();
    }
}

TEST_CASE("Voice clips are checked, copied, and can be cleared", "[api][announcer]")
{
    gt_shutdown();
    CHECK(gt_set_voice_clips (nullptr, 0) == GT_ERR_NOT_INITIALISED);
    gt_play_voice_clip (0); // before gt_init: nothing, no crash

    REQUIRE(gt_init() == GT_OK);
    CHECK(gt_set_voice_clips (nullptr, 2) == GT_ERR_INVALID_ARGUMENT);
    CHECK(gt_set_voice_clips (nullptr, -1) == GT_ERR_INVALID_ARGUMENT);

    std::vector<float> chime (4800, 0.25f);
    GtVoiceClip clips[] = { { chime.data(), (int32_t) chime.size(), 48000.0 }, { nullptr, 0, 22050.0 } };
    CHECK(gt_set_voice_clips (clips, 2) == GT_OK);
    chime.assign (chime.size(), 0.0f); // the engine kept its own copy
    gt_play_voice_clip (0);
    gt_play_voice_clip (1);  // an empty clip: nothing
    gt_play_voice_clip (7);  // unknown: nothing
    gt_play_voice_clip (-1); // stop
    CHECK(gt_set_voice_clips (clips, 2) == GT_OK); // replaced while none plays (no device open)
    CHECK(gt_set_voice_clips (nullptr, 0) == GT_OK);
    gt_shutdown();
}
