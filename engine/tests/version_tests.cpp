#include "gt_engine.h"

#include <catch2/catch_test_macros.hpp>

#include <string>

TEST_CASE("gt_version reports engine and JUCE versions", "[api]")
{
    const char* raw = gt_version();
    REQUIRE(raw != nullptr);

    const std::string version(raw);
    CHECK(version.starts_with(GT_ENGINE_TEST_EXPECTED_VERSION));
    CHECK(version.find("JUCE v8.") != std::string::npos);
}

TEST_CASE("gt_version returns a stable pointer", "[api]")
{
    CHECK(gt_version() == gt_version());
}
