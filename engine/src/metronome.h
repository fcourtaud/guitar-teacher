#pragma once

#include "gt_engine.h"
#include "note_detector.h"

#include <atomic>
#include <vector>

namespace gt
{
// Metronome clicks on the song's beat grid (beat times in song seconds, given by the app).
// prepare() and setBeats() run off the audio thread; process() is real-time safe.
class Metronome
{
public:
    struct Beat
    {
        double time;  // song seconds
        bool accent;  // first beat of a bar
    };

    void prepare (double sampleRate);

    // Control thread: the buffer must stay alive until replaced and the audio thread moved on
    // (the engine waits for two callbacks before freeing the previous one).
    void setBeats (const Beat* beats, int count) noexcept;
    void setEnabled (bool on) noexcept { enabled.store (on); }
    void setGain (float newGain) noexcept { gain.store (newGain); }
    bool isEnabled() const noexcept { return enabled.load(); }

    // Audio thread. The song moved from positionStart to positionEnd during this block of numSamples
    // (playing at tempoRatio; wrapped = the A-B loop jumped back from loopEnd to loopStart).
    // Adds clicks into the outputs and emits a GT_EVENT_CLICK per click, at its exact sample.
    void process (float* const* outputs, int numOutputs, int numSamples, double blockStartTime,
                  double positionStart, double positionEnd, double tempoRatio, bool playing,
                  bool wrapped, double loopStart, double loopEnd, EventSink& sink) noexcept;

private:
    void startClicksBetween (double from, double to, double positionAtSampleZero, double tempoRatio,
                             int sampleShift, int numSamples, double blockStartTime, EventSink& sink) noexcept;
    int firstBeatAtOrAfter (double time) const noexcept;

    double sampleRate = 48000.0;
    std::vector<float> accentClick, normalClick;

    std::atomic<const Beat*> beats { nullptr };
    std::atomic<int> beatCount { 0 };
    std::atomic<bool> enabled { false };
    std::atomic<float> gain { 0.5f };

    // Audio-thread state.
    const float* playingClick = nullptr;
    int playingLength = 0, playingPosition = 0, clickDelay = 0;
    int nextBeat = 0;
    double lastPosition = -1e9;
    const Beat* seenBeats = nullptr;
};
} // namespace gt
