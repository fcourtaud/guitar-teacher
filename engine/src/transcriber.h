#pragma once

#include <cstddef>
#include <vector>

namespace gt
{
// Lot 11: free transcription of a recording, to write a tablature draft (never on the audio
// thread: it allocates and takes its time).
// - Attacks and single notes come from the same NoteDetector as live play (onsets + YIN).
// - At each attack, a spectrum decides whether several notes sound (a chord): the notes are
//   picked one by one by harmonic salience, each one's partials are taken out of the spectrum
//   (keeping what exceeds a smooth envelope: a partial shared with another note), and picking
//   stops when what is left is weak. A single note stays a single note.
class Transcriber
{
public:
    struct Note
    {
        double time;      // seconds from the start of the recording
        double duration;  // seconds
        int midi;
        float level;      // attack level (linear peak)
    };

    struct Settings
    {
        double windowStart = 0.04;      // after the attack: past the pick noise
        double windowSeconds = 0.17;
        int harmonics = 10;
        float nextNoteRatio = 0.3f;     // salience of another note, relative to the first one
        float ownFundamentalDb = -24.0f;// a note's own fundamental, relative to the strongest peak
    };

    static std::vector<Note> transcribe (const float* samples, size_t count, double sampleRate, const Settings& settings);
    static std::vector<Note> transcribe (const float* samples, size_t count, double sampleRate)
    {
        return transcribe (samples, count, sampleRate, Settings {});
    }

    // The notes heard in a window starting at `start` (tests and diagnostics). yinMidi: the
    // single-note tracker's reading at this attack, or -1. next: the next attack (the window stops
    // before it); previous: the previous attack (what sounded between it and this one is taken off).
    static std::vector<int> notesAt (const float* samples, size_t count, double sampleRate, double start, int yinMidi,
                                     const Settings& settings, double next, double previous = -1.0e9);
};
} // namespace gt
