#include "level_meter.h"

#include <catch2/catch_test_macros.hpp>

#include <array>

TEST_CASE("PeakMeter keeps the absolute peak until it is read", "[meter]")
{
    gt::PeakMeter meter;
    const std::array<float, 4> block { 0.1f, -0.7f, 0.3f, 0.0f };
    meter.process (block.data(), (int) block.size());

    CHECK(meter.takePeak() == 0.7f);
    CHECK(meter.takePeak() == 0.0f);
}

TEST_CASE("PeakMeter ignores a missing channel", "[meter]")
{
    gt::PeakMeter meter;
    meter.process (nullptr, 64);
    CHECK(meter.takePeak() == 0.0f);
}
