#pragma once

#include "event_queue.h"

#include <atomic>

namespace gt
{
// Song clock, advanced by the audio thread: position in song seconds (at 100 % tempo; negative
// during a count-in),
// play / pause, tempo ratio and an optional A-B loop. Control threads send commands through a
// lock-free queue; the audio thread applies them at the start of each block.
class Transport
{
public:
    enum class Command : int { Play = 1, Pause = 2, Seek = 3, Tempo = 4, Loop = 5 };

    // Control thread (not real-time).
    bool send (Command command, double a = 0.0, double b = 0.0) noexcept;

    // Audio thread: applies pending commands, then advances by `seconds` of real time.
    // Returns true when the state changed in a way the UI must hear about at once (command, loop wrap).
    bool advance (double seconds) noexcept
    {
        const bool commanded = applyCommands();
        const bool moved = move (seconds);
        return commanded || moved;
    }
    // The same in two steps, so the wait-mode barrier can be set between them from the position
    // the commands gave (lot 26: a Seek then Play in one block waited on the old position's note).
    bool applyCommands() noexcept;
    bool move (double seconds) noexcept;

    double position() const noexcept { return currentPosition; }
    // Position before the last advance(), and whether the A-B loop jumped back during it.
    double blockStartPosition() const noexcept { return startPosition; }
    bool wrappedInLastBlock() const noexcept { return wrapped; }
    double getLoopStart() const noexcept { return loopStart; }
    double getLoopEnd() const noexcept { return loopEnd; }
    double tempoRatio() const noexcept { return ratio; }
    bool isPlaying() const noexcept { return playing; }

    // Song position at an engine time `secondsAgo` before the end of the last advanced block.
    double positionSecondsAgo (double secondsAgo) const noexcept;

    // Lot 17: the commands applied by the last advance(), in order (at most maxApplied per block).
    struct Applied
    {
        Command command;
        double a, b;
    };
    static constexpr int maxApplied = 32;
    int appliedCount() const noexcept { return applied; }
    const Applied& appliedCommand (int index) const noexcept { return appliedList[index]; }

    // Wait mode: the song does not move past this position (+infinity: no barrier).
    void setBarrier (double position) noexcept { barrier = position; }
    // Wait mode (lot 26): a loop wrap lands exactly on the loop start, where the loop's first note is
    // waited on, instead of a fraction of a block past it (where the guide played it unasked).
    void setWrapToLoopStart (bool on) noexcept { wrapToLoopStart = on; }
    bool isHeld() const noexcept { return held; }

    // Thread-safe snapshot for state queries from the control thread.
    double publishedPosition() const noexcept { return published.load (std::memory_order_acquire); }

private:
    struct Message
    {
        Command command;
        double a, b;
    };

    EventQueue<Message, 256> commands;
    Applied appliedList[maxApplied] {};
    int applied = 0;
    double currentPosition = 0.0, startPosition = 0.0, ratio = 1.0, loopStart = 0.0, loopEnd = 0.0;
    bool wrapped = false, held = false, wrapToLoopStart = false;
    double barrier = 1e300;
    bool playing = false;
    std::atomic<double> published { 0.0 };
};
} // namespace gt
