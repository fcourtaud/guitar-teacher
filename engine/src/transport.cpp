#include "transport.h"

#include <algorithm>
#include <cmath>

namespace gt
{
bool Transport::send (Command command, double a, double b) noexcept
{
    return commands.push ({ command, a, b });
}

bool Transport::applyCommands() noexcept
{
    bool changed = false;
    applied = 0;
    Message messages[32];
    for (int n; (n = commands.pop (messages, 32)) > 0;)
    {
        for (int i = 0; i < n; ++i)
        {
            const auto& m = messages[i];
            switch (m.command)
            {
                case Command::Play:  playing = true; break;
                case Command::Pause: playing = false; break;
                case Command::Seek:  currentPosition = m.a; break; // may be negative: count-in
                case Command::Tempo: ratio = std::clamp (m.a, 0.1, 4.0); break;
                case Command::Loop:  loopStart = m.a; loopEnd = m.b; break;
            }
            if (applied < maxApplied)
                appliedList[applied++] = { m.command, m.a, m.b };
            changed = true;
        }
    }

    startPosition = currentPosition;
    published.store (currentPosition, std::memory_order_release);
    return changed;
}

bool Transport::move (double seconds) noexcept
{
    bool changed = false;
    startPosition = currentPosition;
    wrapped = false;
    const bool wasHeld = held;
    held = false;
    if (playing)
    {
        currentPosition += seconds * ratio;
        // Also when the song is already just past the waited note: a loop wrap lands a fraction of a
        // block after the loop start, where the first note of the loop usually is. It stays there.
        if (currentPosition >= barrier)
        {
            currentPosition = std::max (startPosition, barrier);
            held = true;
        }
        const bool looping = loopEnd > loopStart;
        if (looping && currentPosition >= loopEnd)
        {
            currentPosition = wrapToLoopStart ? loopStart : loopStart + std::fmod (currentPosition - loopEnd, loopEnd - loopStart);
            wrapped = true;
            changed = true;
        }
    }
    published.store (currentPosition, std::memory_order_release);
    return changed || held != wasHeld;
}

double Transport::positionSecondsAgo (double secondsAgo) const noexcept
{
    if (! playing)
        return currentPosition;
    return currentPosition - secondsAgo * ratio;
}
} // namespace gt
