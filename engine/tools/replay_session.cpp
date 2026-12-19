// Lot 17: replays one session of a contributor bundle (mode contributeur) through the real audio
// callback, offline, and compares its verdicts with the ones the app gave live.
//
//   replay_session <session folder> [--all]
//
// The folder, written by the app (ContributorRecorder):
//   prise.wav        the raw guitar, from the session's first audio block
//   attendus.csv     expected events as sent to the engine: id,time_s,duration_s,techniques,bar,midi
//   evenements.csv   the engine events of the session, timed on the recording (prise_s):
//                    prise_s,type,midi,position_s,expected_id,result,frequency_hz,cents,level,tempo_ratio,offset_ms,flags
//                    type 9 (Transport) gives every command at the block that applied it; type 100 is an
//                    option changed during the session (midi = wait mode, offset_ms / cents = tolerances)
//   rejeu.txt        key=value: block_size, timing_ms, pitch_cents, wait_mode, latency_s, lowest_hz
//
// The recording is cut in blocks of the device's size, and each transport command is applied
// before the block it was applied to live: same clock, same song positions, same verdicts, as
// long as the engine has not changed. A changed verdict after an engine change is the point.
// --all also prints the notes heard (live and replayed). Exit code: 0 same verdicts, 1 different.

#include "audio_callback.h"
#include "wav_io.h"

#include <algorithm>
#include <cmath>
#include <filesystem>
#include <cstdio>
#include <fstream>
#include <map>
#include <sstream>
#include <string>
#include <vector>

namespace
{
struct Row
{
    double at = 0.0;   // recording seconds
    int type = 0, midi = 0, expectedId = -1, result = 0, flags = 0;
    double position = 0.0;
    float frequency = 0.0f, cents = 0.0f, level = 0.0f, tempo = 0.0f, offset = 0.0f;
};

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

std::vector<std::string> split (const std::string& line)
{
    std::vector<std::string> fields;
    std::stringstream s (line);
    std::string field;
    while (std::getline (s, field, ','))
        fields.push_back (field);
    return fields;
}

std::map<std::string, std::string> readSettings (const std::string& path)
{
    std::map<std::string, std::string> settings;
    std::ifstream file (path);
    std::string line;
    while (std::getline (file, line))
        if (const auto eq = line.find ('='); eq != std::string::npos)
            settings[line.substr (0, eq)] = line.substr (eq + 1);
    return settings;
}

double number (const std::map<std::string, std::string>& settings, const char* key, double fallback)
{
    const auto it = settings.find (key);
    try { return it != settings.end() ? std::stod (it->second) : fallback; } catch (...) { return fallback; }
}

std::string describe (const GtEvent& e, const std::map<int, int>& barOf)
{
    const auto bar = barOf.find (e.expected_id);
    char text[160];
    std::snprintf (text, sizeof text, "%-10s id %3d bar %3d  played %-5s %+6.0f ms %+4.0f c", resultName (e.result),
                   e.expected_id, bar != barOf.end() ? bar->second : 0,
                   e.result == GT_RESULT_INCOMPLETE ? "chord" : noteName (e.midi).c_str(), e.offset_ms, e.cents);
    return text;
}
} // namespace

int main (int argc, char** argv)
{
    if (argc < 2)
    {
        std::fprintf (stderr, "usage: replay_session <session folder> [--all]\n");
        return 2;
    }
    const std::string folder = argv[1];
    const bool all = argc > 2 && std::string (argv[2]) == "--all";
    const auto settings = readSettings (folder + "/rejeu.txt");

    std::vector<GtExpectedEvent> expected;
    std::map<int, int> barOf;
    {
        std::ifstream csv (folder + "/attendus.csv");
        std::string line;
        std::getline (csv, line); // header
        while (std::getline (csv, line))
        {
            const auto f = split (line);
            if (f.size() < 6)
                continue;
            GtExpectedEvent e {};
            e.id = std::stoi (f[0]);
            e.time_s = std::stod (f[1]);
            e.duration_s = std::stod (f[2]);
            e.techniques = std::stoi (f[3]);
            std::stringstream m (f[5]);
            for (int pitch = 0; m >> pitch && e.note_count < 6;)
                e.midi[e.note_count++] = pitch;
            barOf[e.id] = std::stoi (f[4]);
            expected.push_back (e);
        }
    }

    std::vector<Row> rows;
    {
        std::ifstream csv (folder + "/evenements.csv");
        std::string line;
        std::getline (csv, line); // header
        while (std::getline (csv, line))
        {
            const auto f = split (line);
            if (f.size() < 12)
                continue;
            Row r;
            r.at = std::stod (f[0]);
            r.type = std::stoi (f[1]);
            r.midi = std::stoi (f[2]);
            r.position = std::stod (f[3]);
            r.expectedId = std::stoi (f[4]);
            r.result = std::stoi (f[5]);
            r.frequency = std::stof (f[6]);
            r.cents = std::stof (f[7]);
            r.level = std::stof (f[8]);
            r.tempo = std::stof (f[9]);
            r.offset = std::stof (f[10]);
            r.flags = std::stoi (f[11]);
            rows.push_back (r);
        }
    }

    gt::wav::Audio audio;
    try
    {
        audio = gt::wav::read (std::filesystem::path (folder) / "prise.wav");
    }
    catch (const std::exception&)
    {
        std::fprintf (stderr, "No recording in %s (prise.wav): a session without fault keeps only its journal.\n", folder.c_str());
        return 2;
    }
    const int block = (int) number (settings, "block_size", 128);
    const float timingMs = (float) number (settings, "timing_ms", 80.0);
    const float pitchCents = (float) number (settings, "pitch_cents", 30.0);

    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    if (const double lowest = number (settings, "lowest_hz", 0.0); lowest > 0.0)
        callback.setLowestFrequency ((float) lowest);
    callback.prepare (audio.sampleRate);
    callback.setMonitoring (false);
    callback.setLatencyCompensation (number (settings, "latency_s", 0.0));
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : expected)
        list.push_back ({ e });
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getEvaluator().setTolerances (timingMs, pitchCents);
    callback.getEvaluator().setWaitMode (number (settings, "wait_mode", 0.0) != 0.0);

    std::printf ("%zu expected events, %.1f s of audio at %.0f Hz in blocks of %d, tolerances %.0f ms / %.0f cents, %s, latency %.1f ms\n",
                 expected.size(), audio.samples.size() / audio.sampleRate, audio.sampleRate, block, timingMs, pitchCents,
                 number (settings, "wait_mode", 0.0) != 0.0 ? "wait mode" : "normal mode", number (settings, "latency_s", 0.0) * 1000.0);

    // Commands in time order (the journal is in the order received; a missed note's evaluation has no time).
    std::vector<Row> commands, live;
    for (const auto& r : rows)
    {
        if (r.type == GT_EVENT_TRANSPORT || r.type == 100)
            commands.push_back (r);
        else if (r.type == GT_EVENT_EVALUATION)
            live.push_back (r);
        else if (all && r.type == GT_EVENT_NOTE_ON)
            std::printf ("%8.3f %8.3f  live   note %-4s %+4.0f c  level %.4f\n", r.at, r.position, noteName (r.midi).c_str(), r.cents, r.level);
    }
    std::stable_sort (commands.begin(), commands.end(), [] (const Row& a, const Row& b) { return a.at < b.at; });

    std::vector<std::pair<double, GtEvent>> replayed;
    std::vector<float> out ((size_t) block);
    std::vector<GtEvent> batch (4096);
    size_t nextCommand = 0;
    const double halfSample = 0.5 / audio.sampleRate;
    for (size_t at = 0; at + (size_t) block <= audio.samples.size(); at += (size_t) block)
    {
        const double blockStart = (double) at / audio.sampleRate;
        for (; nextCommand < commands.size() && commands[nextCommand].at <= blockStart + halfSample; ++nextCommand)
        {
            const auto& c = commands[nextCommand];
            auto& transport = callback.getTransport();
            if (c.type == 100)
            {
                callback.getEvaluator().setWaitMode (c.midi != 0);
                callback.getEvaluator().setTolerances (c.offset, c.cents);
                continue;
            }
            switch (c.midi)
            {
                case GT_TRANSPORT_PLAY:  transport.send (gt::Transport::Command::Play); break;
                case GT_TRANSPORT_PAUSE: transport.send (gt::Transport::Command::Pause); break;
                case GT_TRANSPORT_SEEK:  transport.send (gt::Transport::Command::Seek, c.position); break;
                case GT_TRANSPORT_TEMPO: transport.send (gt::Transport::Command::Tempo, c.tempo); break;
                case 5:                  transport.send (gt::Transport::Command::Loop, c.position, c.offset); break;
                default: break;
            }
        }
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, block, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
        {
            const auto& e = batch[(size_t) i];
            if (e.type == GT_EVENT_EVALUATION)
                replayed.emplace_back (callback.getClockSeconds(), e);
            else if (all && e.type == GT_EVENT_NOTE_ON)
                std::printf ("%8.3f %8.3f  replay note %-4s %+4.0f c  level %.4f\n", e.time_s, e.position_s,
                             noteName (e.midi).c_str(), e.cents, e.level);
        }
    }

    // Verdicts side by side, in order: the same when the note, the result and the offset agree.
    std::printf ("\n prise_s  song_s   live                                                replay\n");
    int same = 0, different = 0;
    const size_t count = std::max (live.size(), replayed.size());
    for (size_t i = 0; i < count; ++i)
    {
        std::string left = "(none)", right = "(none)";
        double at = 0.0, position = 0.0;
        bool equal = i < live.size() && i < replayed.size();
        if (i < live.size())
        {
            GtEvent e {};
            e.expected_id = live[i].expectedId;
            e.result = live[i].result;
            e.midi = live[i].midi;
            e.offset_ms = live[i].offset;
            e.cents = live[i].cents;
            left = describe (e, barOf);
            at = live[i].at;
            position = live[i].position;
        }
        if (i < replayed.size())
        {
            const auto& e = replayed[i].second;
            right = describe (e, barOf);
            if (i >= live.size())
            {
                at = replayed[i].first;
                position = e.position_s;
            }
            if (equal)
                equal = e.expected_id == live[i].expectedId && e.result == live[i].result && e.midi == live[i].midi
                     && std::abs (e.offset_ms - live[i].offset) < 1.0f;
        }
        (equal ? same : different)++;
        std::printf ("%8.3f %7.3f %s %-50s %s\n", at, position, equal ? "=" : "*", left.c_str(), equal ? "" : right.c_str());
    }
    std::printf ("\nverdicts: %d the same, %d different (live %zu, replay %zu)\n", same, different, live.size(), replayed.size());
    return different == 0 ? 0 : 1;
}
