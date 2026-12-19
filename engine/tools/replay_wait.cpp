// Diagnostic: replays a guitar recording through the real audio callback in wait mode, offline
// (faster than real time), and prints what the engine heard and judged, note by note.
//
//   replay_wait <recording.wav> <expected.csv> [timing_ms pitch_cents] [--all] [--follow <releases.csv>]
//               [--pitch <from_s> <to_s>] [--lowest <hz>] [--loop <from_s> <to_s>]
//
// --loop: the A-B loop of the song screen, in song seconds (as the app sends it).
//
// --lowest: lowest pitch searched by the detector (the guitar's tuning, as the app sets it).
//
// --pitch: also prints the tuner pitch readings (about 30 per second) between these recording times.
//
// --follow: the player's real progress (recording time at which each event id was released during
// the session, lines "time_s,id"). At each of these times the song is put back on the next event,
// as the player was: an event the engine had not released by then is listed as "not released", an
// engine ahead of the player is set back ("ahead"). Without it, a changed verdict shifts the rest
// of the session (the player's retries no longer line up).
//
// The song starts at the count-in bar (as the app plays it), so the first note is waited on.
// For every attack while a chord is waited on, prints each chord note's margin in dB (> 0: heard)
// from the analysis window of that attack.
//
// expected.csv: id,time_s,duration_s,techniques,bar,midi (midi: pitches separated by spaces), as
// written by the app's expected-event export. Prints NoteOn, Onset and Evaluation events with the
// recording time; --all also prints every Position change.
#include "audio_callback.h"
#include "chord_analyzer.h"
#include "wav_io.h"

#include <cmath>

#include <cstdio>
#include <fstream>
#include <map>
#include <sstream>
#include <string>
#include <vector>

namespace
{
const char* resultName (int r)
{
    switch (r)
    {
        case GT_RESULT_CORRECT: return "CORRECT";
        case GT_RESULT_WRONG_NOTE: return "WRONG";
        case GT_RESULT_TIMING: return "TIMING";
        case GT_RESULT_MISSED: return "MISSED";
        case GT_RESULT_EXTRA: return "EXTRA";
        case GT_RESULT_INCOMPLETE: return "INCOMPLETE";
        default: return "?";
    }
}

std::string noteName (int midi)
{
    static const char* names[] { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
    if (midi < 0)
        return "-";
    return std::string (names[midi % 12]) + std::to_string (midi / 12 - 1);
}
} // namespace

int main (int argc, char** argv)
{
    if (argc < 3)
    {
        std::fprintf (stderr, "usage: replay_wait <recording.wav> <expected.csv> [timing_ms pitch_cents] [--all]\n");
        return 2;
    }
    bool all = false;
    std::string followPath;
    double pitchFrom = 1.0, pitchTo = 0.0;
    float lowest = 0.0f;
    double loopFrom = 0.0, loopTo = 0.0;
    std::vector<std::string> positional;
    for (int i = 1; i < argc; ++i)
    {
        const std::string arg = argv[i];
        if (arg == "--all")
            all = true;
        else if (arg == "--follow" && i + 1 < argc)
            followPath = argv[++i];
        else if (arg == "--lowest" && i + 1 < argc)
            lowest = std::stof (argv[++i]);
        else if (arg == "--loop" && i + 2 < argc)
        {
            loopFrom = std::stod (argv[++i]);
            loopTo = std::stod (argv[++i]);
        }
        else if (arg == "--pitch" && i + 2 < argc)
        {
            pitchFrom = std::stod (argv[++i]);
            pitchTo = std::stod (argv[++i]);
        }
        else
            positional.push_back (arg);
    }
    std::vector<std::pair<double, int>> follow; // (recording time, id released then)
    if (! followPath.empty())
    {
        std::ifstream csv (followPath);
        std::string line;
        while (std::getline (csv, line))
        {
            std::stringstream f (line);
            std::string time, id;
            if (std::getline (f, time, ',') && std::getline (f, id, ','))
                try { follow.emplace_back (std::stod (time), std::stoi (id)); } catch (...) {}
        }
    }
    size_t nextFollow = 0;
    int notReleased = 0;
    const float timingMs = positional.size() > 2 ? std::stof (positional[2]) : 80.0f;
    const float pitchCents = positional.size() > 3 ? std::stof (positional[3]) : 30.0f;

    std::vector<GtExpectedEvent> events;
    std::map<int, int> barOf;
    {
        std::ifstream csv (positional[1]);
        std::string line;
        std::getline (csv, line);
        while (std::getline (csv, line))
        {
            std::stringstream f (line);
            std::string id, time, duration, techniques, bar, midi;
            std::getline (f, id, ',');
            std::getline (f, time, ',');
            std::getline (f, duration, ',');
            std::getline (f, techniques, ',');
            std::getline (f, bar, ',');
            std::getline (f, midi, ',');
            GtExpectedEvent e {};
            e.id = std::stoi (id);
            e.time_s = std::stod (time);
            e.duration_s = std::stod (duration);
            e.techniques = std::stoi (techniques);
            std::stringstream m (midi);
            int pitch = 0;
            while (m >> pitch && e.note_count < 6)
                e.midi[e.note_count++] = pitch;
            barOf[e.id] = std::stoi (bar);
            events.push_back (e);
        }
    }
    const auto audio = gt::wav::read (positional[0]);

    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    if (lowest > 0.0f)
        callback.setLowestFrequency (lowest);
    callback.prepare (audio.sampleRate);
    callback.setMonitoring (false);
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : events)
        list.push_back ({ e });
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getEvaluator().setTolerances (timingMs, pitchCents);
    callback.getEvaluator().setWaitMode (true);
    constexpr double countIn = 4.0; // seconds: before the first note, as the app counts in
    if (loopTo > loopFrom)
        callback.getTransport().send (gt::Transport::Command::Loop, loopFrom, loopTo);
    callback.getTransport().send (gt::Transport::Command::Seek, loopFrom - countIn);
    callback.getTransport().send (gt::Transport::Command::Play);

    // Shadow detector, fed the same audio: its ring buffer gives the chord windows to inspect.
    struct NullSink final : gt::EventSink
    {
        void emit (const GtEvent&) noexcept override {}
    } nullSink;
    gt::NoteDetector shadow;
    shadow.prepare (audio.sampleRate);
    gt::ChordAnalyzer analyzer;
    analyzer.prepare (shadow.analysisSampleRate());
    std::vector<float> chordWindow (gt::ChordAnalyzer::windowLength);
    std::vector<double> chordOnsets;
    size_t waited = 0; // index of the first event not released yet
    std::map<int, size_t> indexOf;
    for (size_t i = 0; i < events.size(); ++i)
        indexOf[events[i].id] = i;

    std::printf ("%zu expected events, %.1f s of audio at %.0f Hz, tolerances %.0f ms / %.0f cents\n", events.size(),
                 audio.samples.size() / audio.sampleRate, audio.sampleRate, timingMs, pitchCents);
    std::printf ("  wav_s   song_s  event\n");

    constexpr int block = 128; // the ASIO buffer of the user's setup
    std::vector<float> out (block);
    std::vector<GtEvent> batch (4096);
    int lastState = -1, correct = 0, wrong = 0, incomplete = 0;
    for (size_t at = 0; at + block <= audio.samples.size(); at += block)
    {
        // The player moved on at this time: if the engine still waits on that event (or before),
        // the song goes to the next one.
        while (nextFollow < follow.size() && (double) at / audio.sampleRate >= follow[nextFollow].first)
        {
            const size_t target = indexOf.count (follow[nextFollow].second) ? indexOf[follow[nextFollow].second] + 1 : 0;
            if (waited > target)
            {
                std::printf ("%7.3f          ~~ ahead: back to id %2d\n", (double) at / audio.sampleRate,
                             target < events.size() ? events[target].id : -1);
                waited = target;
                callback.getTransport().send (gt::Transport::Command::Seek,
                                              target < events.size() ? events[target].time_s : events.back().time_s + 1.0);
                callback.getTransport().send (gt::Transport::Command::Play);
            }
            else if (waited < target)
            {
                for (size_t k = waited; k < target; ++k)
                    std::printf ("%7.3f          !! not released id %2d bar %2d\n", (double) at / audio.sampleRate,
                                 events[k].id, barOf[events[k].id]);
                notReleased += (int) (target - waited);
                waited = target;
                callback.getTransport().send (gt::Transport::Command::Seek,
                                              target < events.size() ? events[target].time_s : events.back().time_s + 1.0);
                callback.getTransport().send (gt::Transport::Command::Play);
            }
            ++nextFollow;
        }
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, block, {});
        if (callback.getTransport().wrappedInLastBlock())
        {
            waited = 0;
            while (waited < events.size() && events[waited].time_s < loopFrom - 1e-6)
                ++waited;
            std::printf ("%7.3f          ~~ loop: back to %.3f s\n", (double) at / audio.sampleRate, loopFrom);
        }
        shadow.process (audio.samples.data() + at, block, nullSink);
        for (size_t c = 0; c < chordOnsets.size();)
        {
            if (! shadow.copyWindow (chordOnsets[c] + gt::Evaluator::chordWindowDelay, gt::ChordAnalyzer::windowLength,
                                     chordWindow.data()))
            {
                ++c;
                continue;
            }
            if (waited < events.size())
            {
                const auto& e = events[waited];
                float margins[6] {}, after[6] {}, before[6] {};
                // As the evaluator: a single note is checked on its fundamental alone.
                const int harmonics = e.note_count == 1 ? 1 : 6;
                const auto heard = analyzer.analyse (chordWindow.data(), e.midi, e.note_count, margins, after, harmonics);
                // The same notes just before the attack: how much the attack added.
                std::vector<float> earlier (gt::ChordAnalyzer::windowLength);
                const double earlierStart = chordOnsets[c] - 0.01 - gt::ChordAnalyzer::windowLength / shadow.analysisSampleRate();
                const bool hasEarlier = shadow.copyWindow (earlierStart, gt::ChordAnalyzer::windowLength, earlier.data());
                if (hasEarlier)
                    analyzer.analyse (earlier.data(), e.midi, e.note_count, nullptr, before, harmonics);
                std::printf ("%7.3f          %s id %2d window:", chordOnsets[c], e.note_count > 1 ? "chord" : "note ", e.id);
                if (e.note_count == 1)
                    std::printf (" rise %+.0f dB", hasEarlier ? 10.0 * std::log10 ((after[0] + 1e-12) / (before[0] + 1e-12)) : 99.0);
                for (int k = 0; k < e.note_count; ++k)
                    std::isnan (margins[k]) ? (void) std::printf (" %s ?", noteName (e.midi[k]).c_str())
                                            : (void) std::printf (" %s %+.0f", noteName (e.midi[k]).c_str(), margins[k]);
                std::printf ("  (missing mask %u)\n", heard.missingMask);
            }
            chordOnsets.erase (chordOnsets.begin() + (long) c);
        }
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
        {
            const auto& e = batch[(size_t) i];
            switch (e.type)
            {
                case GT_EVENT_NOTE_ON:
                    std::printf ("%7.3f %7.3f  note  %-4s (%d) %+5.0f c  level %.4f%s\n", e.time_s, e.position_s,
                                 noteName (e.midi).c_str(), e.midi, e.cents, e.level,
                                 (e.flags & GT_NOTE_PITCH_APPROXIMATE) ? "  approx" : "");
                    break;
                case GT_EVENT_ONSET:
                    std::printf ("%7.3f %7.3f  onset level %.4f\n", e.time_s, e.position_s, e.level);
                    if (waited < events.size())
                        chordOnsets.push_back (e.time_s);
                    break;
                case GT_EVENT_EVALUATION:
                {
                    const auto it = barOf.find (e.expected_id);
                    std::printf ("%7.3f %7.3f  >> %-10s id %2d bar %2d  played %s\n", callback.getClockSeconds(),
                                 e.position_s, resultName (e.result), e.expected_id, it != barOf.end() ? it->second : 0,
                                 e.result == GT_RESULT_INCOMPLETE ? ("mask " + std::to_string (e.midi)).c_str()
                                                                  : noteName (e.midi).c_str());
                    correct += e.result == GT_RESULT_CORRECT || e.result == GT_RESULT_TIMING;
                    wrong += e.result == GT_RESULT_WRONG_NOTE;
                    incomplete += e.result == GT_RESULT_INCOMPLETE;
                    if ((e.result == GT_RESULT_CORRECT || e.result == GT_RESULT_TIMING) && indexOf.count (e.expected_id))
                        while (waited < events.size() && waited <= indexOf[e.expected_id])
                            ++waited;
                    break;
                }
                case GT_EVENT_PITCH:
                    if (e.time_s >= pitchFrom && e.time_s <= pitchTo)
                        std::printf ("%7.3f          pitch %-4s %+4.0f c  level %.4f\n", e.time_s, noteName (e.midi).c_str(),
                                     e.cents, e.level);
                    break;
                case GT_EVENT_POSITION:
                    if (all && e.midi != lastState)
                        std::printf ("%7.3f          state %s\n", e.time_s, e.midi == 2 ? "waiting" : e.midi == 1 ? "playing" : "paused");
                    lastState = e.midi;
                    break;
                default:
                    break;
            }
        }
    }
    std::printf ("correct %d, wrong %d, incomplete %d, not released %d, song position %.2f\n", correct, wrong,
                 incomplete, notReleased, callback.getTransport().position());
    return 0;
}
