#pragma once

#include <juce_core/juce_core.h>

#include <array>

namespace gt
{
// Lock-free single-producer / single-consumer queue of trivially copyable items.
// The producer (audio thread) never allocates or blocks; when full, items are dropped and counted.
template <typename T, int Capacity>
class EventQueue
{
public:
    bool push (const T& item) noexcept
    {
        const auto scope = fifo.write (1);
        if (scope.blockSize1 + scope.blockSize2 == 0)
        {
            dropped.fetch_add (1, std::memory_order_relaxed);
            return false;
        }
        storage[(size_t) scope.startIndex1] = item;
        return true;
    }

    int pop (T* out, int max) noexcept
    {
        const auto scope = fifo.read (juce::jmax (0, max));
        int copied = 0;
        for (int i = 0; i < scope.blockSize1; ++i)
            out[copied++] = storage[(size_t) (scope.startIndex1 + i)];
        for (int i = 0; i < scope.blockSize2; ++i)
            out[copied++] = storage[(size_t) (scope.startIndex2 + i)];
        return copied;
    }

    int droppedCount() const noexcept { return dropped.load (std::memory_order_relaxed); }

    // Not thread-safe: only while neither side is running.
    void clear() noexcept { fifo.reset(); }

private:
    juce::AbstractFifo fifo { Capacity };
    std::array<T, Capacity> storage {};
    std::atomic<int> dropped { 0 };
};
} // namespace gt
