#include "event_queue.h"

#include <catch2/catch_test_macros.hpp>

#include <array>

TEST_CASE("EventQueue returns items in order, across the wrap-around", "[queue]")
{
    gt::EventQueue<int, 8> queue;
    std::array<int, 8> out {};

    for (int round = 0; round < 5; ++round)
    {
        for (int i = 0; i < 5; ++i)
            REQUIRE(queue.push (round * 10 + i));

        REQUIRE(queue.pop (out.data(), (int) out.size()) == 5);
        for (int i = 0; i < 5; ++i)
            CHECK(out[(size_t) i] == round * 10 + i);
    }
}

TEST_CASE("EventQueue drops and counts items when full", "[queue]")
{
    gt::EventQueue<int, 4> queue; // AbstractFifo keeps one slot free
    int pushed = 0;
    for (int i = 0; i < 10; ++i)
        pushed += queue.push (i) ? 1 : 0;

    CHECK(pushed == 3);
    CHECK(queue.droppedCount() == 7);
}

TEST_CASE("EventQueue pop respects the requested maximum", "[queue]")
{
    gt::EventQueue<int, 16> queue;
    for (int i = 0; i < 6; ++i)
        queue.push (i);

    std::array<int, 16> out {};
    CHECK(queue.pop (out.data(), 4) == 4);
    CHECK(queue.pop (out.data(), 16) == 2);
    CHECK(out[0] == 4);
}
