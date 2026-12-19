// Wait mode on excerpts of a real practice session (06/12/2026, "Test détection" piece, raw guitar
// through the Rocksmith cable). Each excerpt is a moment where the engine got it wrong before:
// a note played while another string rang was missed or read as its neighbour semitone, a ringing
// note flipping between two semitones counted as wrong notes, a fading chord made attacks up.
#include "audio_callback.h"
#include "evaluator.h"
#include "wav_io.h"

#include <catch2/catch_test_macros.hpp>

#include <algorithm>
#include <filesystem>
#include <initializer_list>
#include <vector>

namespace
{
std::filesystem::path excerpt (const char* name)
{
    return std::filesystem::path (GT_TEST_AUDIO_DIR) / "real" / name;
}

GtExpectedEvent event (int id, double time, std::initializer_list<int> midi, int techniques = 0)
{
    GtExpectedEvent e {};
    e.id = id;
    e.time_s = time;
    e.duration_s = 1.0;
    e.techniques = techniques;
    for (int m : midi)
        e.midi[e.note_count++] = m;
    return e;
}

// Plays the excerpt into the engine in wait mode (blocks of 128, as the user's ASIO setup). The
// first leadIn seconds only prime the detector (an excerpt cut while strings ring starts with a
// jump from silence); then the song starts, just before its first note. Returns the evaluations.
constexpr double leadIn = 0.2;

std::vector<GtEvent> playWaiting (const char* name, const std::vector<GtExpectedEvent>& song)
{
    gt::EngineEventQueue queue;
    gt::AudioCallback callback (queue);
    callback.prepare (48000.0);
    std::vector<gt::Evaluator::Expected> list;
    for (const auto& e : song)
        list.push_back ({ e });
    callback.getEvaluator().setTolerances (80.0f, 30.0f);
    callback.getEvaluator().setWaitMode (true);

    const auto audio = gt::wav::read (excerpt (name));
    REQUIRE(audio.sampleRate == 48000.0);
    std::vector<float> out (128);
    std::vector<GtEvent> batch (4096), evaluations;
    bool started = false;
    for (size_t at = 0; at + 128 <= audio.samples.size(); at += 128)
    {
        if (! started && (double) at / audio.sampleRate >= leadIn)
        {
            started = true;
            callback.getEvaluator().setExpected (list.data(), (int) list.size());
            callback.getTransport().send (gt::Transport::Command::Seek, -0.2);
            callback.getTransport().send (gt::Transport::Command::Play);
        }
        const float* in[] { audio.samples.data() + at };
        float* outs[] { out.data() };
        callback.audioDeviceIOCallbackWithContext (in, 1, outs, 1, 128, {});
        const int n = queue.pop (batch.data(), (int) batch.size());
        for (int i = 0; i < n; ++i)
            if (batch[(size_t) i].type == GT_EVENT_EVALUATION)
                evaluations.push_back (batch[(size_t) i]);
    }
    return evaluations;
}

long countOf (const std::vector<GtEvent>& evaluations, int result)
{
    return std::count_if (evaluations.begin(), evaluations.end(), [result] (const GtEvent& e) { return e.result == result; });
}
} // namespace

TEST_CASE("Real, wait mode: A2 played while G2 rings is the A2, not a wrong G#2", "[evaluator][real]")
{
    // G2 (low E string, 3rd fret) then the open A string while G2 still rings: the two notes give
    // no clean period; the detector read G#2 (between them). The spectrum of the attack has A2.
    const auto evaluations = playWaiting ("la-sur-sol-qui-sonne.wav", { event (0, 0.0, { 43 }), event (1, 1.0, { 45 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    REQUIRE(countOf (evaluations, GT_RESULT_CORRECT) == 2);
    CHECK(evaluations.back().expected_id == 1);
}

TEST_CASE("Real, wait mode: an A2 played over G2 does not release a note sharing its partials", "[evaluator][real]")
{
    // A2's 3rd partial is E3's 2nd (330 Hz), its 4th is E2's 4th: neither E3 nor E2 is played.
    for (int waited : { 52, 40 })
    {
        const auto evaluations = playWaiting ("la-sur-sol-qui-sonne.wav", { event (0, 0.0, { 43 }), event (1, 1.0, { waited }) });
        CHECK(countOf (evaluations, GT_RESULT_CORRECT) == 1); // the G2 only
    }
}

TEST_CASE("Real, wait mode: a ringing A2 flipping to G#2 and back is not a wrong note", "[evaluator][real]")
{
    // A2 read near the boundary with G#2 while it rings; the next note B2 must be waited on
    // without counting G#2, A2 or A#2 as wrong notes.
    const auto evaluations = playWaiting ("la-qui-sonne-puis-si.wav", { event (0, 0.0, { 45 }), event (1, 1.0, { 47 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    CHECK(countOf (evaluations, GT_RESULT_CORRECT) == 2);
}

TEST_CASE("Real, wait mode: D3 played while B2 rings releases the D3", "[evaluator][real]")
{
    // The detector heard the attack but read no pitch (B2 and D3 together).
    const auto evaluations = playWaiting ("re-sur-si-qui-sonne.wav", { event (0, 0.0, { 50 }) });
    REQUIRE(evaluations.size() == 1);
    CHECK(evaluations[0].result == GT_RESULT_CORRECT);
}

TEST_CASE("Real: a fading G chord makes no attack of its own", "[detector][real]")
{
    // One strum at 0.724 s, then the chord fades for 9 s. G2 and B2 beat at 25 Hz: the level
    // swings by 6 to 8 dB every 40 ms. Before, about 30 attacks were found in the fade.
    const auto audio = gt::wav::read (excerpt ("accord-sol-qui-resonne.wav"));
    gt::NoteDetector detector;
    detector.prepare (audio.sampleRate);
    struct Onsets final : gt::EventSink
    {
        std::vector<double> times;
        void emit (const GtEvent& e) noexcept override
        {
            if (e.type == GT_EVENT_ONSET)
                times.push_back (e.time_s);
        }
    } sink;
    for (size_t at = 0; at + 128 <= audio.samples.size(); at += 128)
        detector.process (audio.samples.data() + at, 128, sink);
    REQUIRE(sink.times.size() == 1);
    CHECK(std::abs (sink.times[0] - 0.724) < 0.03);
}

TEST_CASE("Real, wait mode: a G chord with its open D string muted is incomplete, said once", "[evaluator][real]")
{
    // The open D string does not sound in this strum (finger of the A string touching it): the
    // chord stays waited on and the fault is reported once, not on every beat of the fade.
    const auto evaluations = playWaiting ("accord-sol-qui-resonne.wav", { event (0, 0.0, { 43, 47, 50, 55, 62, 67 }) });
    REQUIRE(evaluations.size() == 1);
    CHECK(evaluations[0].result == GT_RESULT_INCOMPLETE);
    CHECK(evaluations[0].midi == 4); // bit 2: D3, the open D string
}

TEST_CASE("Real, wait mode: the same string picked again while it rings releases the note", "[evaluator][real]")
{
    // "Shaped Heart Box" in drop C#, let ring (06/12/2026): G#3 then D#3 on the D string, which
    // already rings from the bar's second note. Picked again over G#2, D#3 and G#3 ringing, the
    // level rises by 3.9 dB only: no attack was found and the D#3 was waited on for 20 s.
    const auto evaluations = playWaiting ("re-diese-rejoue-qui-sonne.wav", { event (0, 0.0, { 56 }), event (1, 1.0, { 51 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    REQUIRE(countOf (evaluations, GT_RESULT_CORRECT) == 2);
    CHECK(evaluations.back().expected_id == 1);
}

TEST_CASE("Real, wait mode: a string picked again under a louder ringing note is found on its own band", "[evaluator][real]")
{
    // Same riff, later take (06/12/2026): D#3 picked again while G#3 rings louder. The broadband
    // level moves by 1 dB, no attack at all; the D#3 band dips by 40 dB (the pick stops the string)
    // and comes back.
    const auto evaluations = playWaiting ("re-diese-rejoue-sous-sol-diese.wav", { event (0, 0.0, { 56 }), event (1, 1.0, { 51 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    REQUIRE(countOf (evaluations, GT_RESULT_CORRECT) == 2);
    CHECK(evaluations.back().expected_id == 1);
}

TEST_CASE("Real, wait mode: the noise of a silence is no string picked again", "[evaluator][real]")
{
    // The band of a waited note in the noise floor swings by 20 dB: below the gate, never a release.
    const auto evaluations = playWaiting ("silence-bruit.wav", { event (0, 0.0, { 44 }) });
    CHECK(evaluations.empty());
}

TEST_CASE("Real, wait mode: G#3 played over a ringing G#2 is the G#3, even read an octave low", "[evaluator][real]")
{
    // Same riff, take of 20:19 (06/12/2026): G#2, D#3, then G#3 while both ring. The G#3 band
    // already held the G#2's 2nd partial (it rises by 5 dB only) and the detector read G#2 +33 c:
    // over the pitch tolerance, it was counted wrong and the G#3 waited on.
    const auto evaluations = playWaiting ("sol-diese-sur-son-octave.wav",
                                          { event (0, 0.0, { 44 }), event (1, 1.0, { 51 }), event (2, 2.0, { 56 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    REQUIRE(countOf (evaluations, GT_RESULT_CORRECT) == 3);
    CHECK(evaluations.back().expected_id == 2);
}

TEST_CASE("Real, wait mode: a ringing string heard while the others are muted is no wrong note", "[evaluator][real]")
{
    // Same take: the strings are muted before the E2; a ringing string is read A2 with no attack.
    const auto evaluations = playWaiting ("cordes-etouffees-avant-mi.wav", { event (0, 0.0, { 40 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    CHECK(countOf (evaluations, GT_RESULT_CORRECT) == 1);
}

TEST_CASE("Real, wait mode: E3 played while E2 rings, then the B2 picked again", "[evaluator][real]")
{
    // Same riff, take of 21:17 (06/12/2026), the whole first bar as played: G#2 D#3 G#3 D#3
    // E2 B2 E3 B2, then the C#2 of the next bar. The E3 lies on the ringing E2's 2nd partial:
    // no attack, no reading; its own 2nd partial rises by 6 dB while the E2 holds. The B2 is
    // picked again 300 ms after.
    const auto evaluations = playWaiting ("riff-mi-aigu-sur-mi-grave.wav",
                                          { event (0, 0.0, { 44 }), event (1, 1.0, { 51 }), event (2, 2.0, { 56 }),
                                            event (3, 3.0, { 51 }), event (4, 4.0, { 40 }), event (5, 5.0, { 47 }),
                                            event (6, 6.0, { 52 }), event (7, 7.0, { 47 }), event (8, 8.0, { 37 }) });
    CHECK(countOf (evaluations, GT_RESULT_WRONG_NOTE) == 0);
    REQUIRE(countOf (evaluations, GT_RESULT_CORRECT) == 9);
    CHECK(evaluations.back().expected_id == 8);
}
