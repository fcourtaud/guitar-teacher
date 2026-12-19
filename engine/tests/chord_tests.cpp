// Lot 7: chords judged by comparison with the expected notes, on the synthetic strums of
// assets/test-audio/synth (open_chords*.wav and their .chords.csv).
#include "audio_callback.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>

#include <cstdio>
#include <filesystem>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

namespace
{
struct ChordLine
{
    int id = 0;
    std::string name;
    double time = 0.0;
    std::vector<int> midi;
    int missing = -1;
};

std::vector<ChordLine> readChords (const std::filesystem::path& path)
{
    std::vector<ChordLine> chords;
    std::ifstream csv (path);
    std::string line;
    std::getline (csv, line);
    while (std::getline (csv, line))
    {
        std::stringstream f (line);
        std::string id, name, time, midis, missing;
        std::getline (f, id, ',');
        std::getline (f, name, ',');
        std::getline (f, time, ',');
        std::getline (f, midis, ',');
        std::getline (f, missing, ',');
        ChordLine c { std::stoi (id), name, std::stod (time), {}, std::stoi (missing) };
        std::stringstream m (midis);
        for (int value; m >> value;)
            c.midi.push_back (value);
        chords.push_back (c);
    }
    return chords;
}

// Plays a chord WAV through the engine with the chords as expected events; returns the evaluations.
std::vector<GtEvent> evaluate (const std::string& name, const std::vector<ChordLine>& chords)
{
    const std::filesystem::path folder = std::filesystem::path (GT_TEST_AUDIO_DIR) / "synth";
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);

    std::vector<gt::Evaluator::Expected> list;
    for (const auto& c : chords)
    {
        GtExpectedEvent e {};
        e.id = c.id;
        e.time_s = c.time;
        e.duration_s = 2.0;
        for (int m : c.midi)
            e.midi[e.note_count++] = m;
        list.push_back ({ e });
    }
    callback.getEvaluator().setExpected (list.data(), (int) list.size());
    callback.getTransport().send (gt::Transport::Command::Play);

    const auto audio = gt::wav::read (folder / (name + ".wav"));
    std::vector<float> out (256);
    std::vector<GtEvent> batch (4096), evaluations;
    for (size_t at = 0; at + 256 <= audio.samples.size(); at += 256)
    {
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 256, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                evaluations.push_back (batch[(size_t) i]);
    }
    return evaluations;
}

const GtEvent* resultFor (const std::vector<GtEvent>& evaluations, int id)
{
    for (const auto& e : evaluations)
        if (e.expected_id == id)
            return &e;
    return nullptr;
}
} // namespace

TEST_CASE("At least 90 % of the common open chords are validated", "[chords][wav]")
{
    const auto chords = readChords (std::filesystem::path (GT_TEST_AUDIO_DIR) / "synth" / "open_chords.chords.csv");
    REQUIRE(chords.size() == 12);
    const auto evaluations = evaluate ("open_chords", chords);

    int validated = 0;
    for (const auto& c : chords)
    {
        const auto* r = resultFor (evaluations, c.id);
        std::printf ("%-3s %s\n", c.name.c_str(),
                     r == nullptr ? "no result" : r->result == GT_RESULT_CORRECT ? "correct"
                                                : r->result == GT_RESULT_INCOMPLETE ? "INCOMPLETE" : "other");
        if (r != nullptr && r->result == GT_RESULT_CORRECT)
            ++validated;
    }
    std::printf ("validated %d/%zu\n", validated, chords.size());
    CHECK(validated * 10 >= 9 * (int) chords.size());
    for (const auto& e : evaluations)
        CHECK(e.result != GT_RESULT_EXTRA); // the strings of a strum are not extra notes
}

TEST_CASE("A missing string is reported as an incomplete chord, with the right note", "[chords][wav]")
{
    const auto chords = readChords (std::filesystem::path (GT_TEST_AUDIO_DIR) / "synth" / "open_chords_missing_string.chords.csv");
    REQUIRE(chords.size() == 12);
    const auto evaluations = evaluate ("open_chords_missing_string", chords);

    int reported = 0;
    for (const auto& c : chords)
    {
        const auto* r = resultFor (evaluations, c.id);
        INFO(c.name << " without " << c.missing);
        REQUIRE(r != nullptr);
        CHECK(r->result == GT_RESULT_INCOMPLETE);
        const auto index = (size_t) (std::find (c.midi.begin(), c.midi.end(), c.missing) - c.midi.begin());
        CHECK(r->midi == (1 << index)); // exactly the left-out note
        if (r->result == GT_RESULT_INCOMPLETE && r->midi == (1 << index))
            ++reported;
    }
    std::printf ("missing string reported %d/%zu\n", reported, chords.size());
}
