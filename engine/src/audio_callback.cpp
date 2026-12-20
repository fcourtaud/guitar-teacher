#include "audio_callback.h"

#include <algorithm>
#include <cstring>

namespace gt
{
void AudioCallback::prepare (double rate) noexcept
{
    sampleRate.store (rate > 0.0 ? rate : 48000.0);
    samplesProcessed.store (0);
    samplesPerLevelEvent = juce::jmax (1, juce::roundToInt (sampleRate.load() / levelEventsPerSecond));
    samplesSinceLevelEvent = 0;
    inputMeter.takePeak();
    outputMeter.takePeak();
    detector.prepare (sampleRate.load()); // allocates: never called from the audio thread
    metronome.prepare (sampleRate.load());
    guide.prepare (sampleRate.load());
    announcer.prepare (sampleRate.load());
    chordAnalyzer.prepare (detector.analysisSampleRate());
    evaluator.setChordAnalysis (&detector, &chordAnalyzer);
    if (simulatedBlock.size() < 16384)
        simulatedBlock.assign (16384, 0.0f);
    if (guideBlock.size() < 16384)
    {
        guideBlock.assign (16384, 0.0f);
        effectMix.assign (16384, 0.0f);
    }
    pluginSlot.prepare (sampleRate.load(), 4096);
    instrumentSlot.prepare (sampleRate.load(), 4096);
}

void AudioCallback::setSimulatedInput (const float* samples, int length) noexcept
{
    simulatedData.store (nullptr, std::memory_order_release);
    simulatedLength.store (samples != nullptr ? length : 0, std::memory_order_release);
    simulatedPosition.store (0, std::memory_order_release);
    simulatedData.store (samples, std::memory_order_release);
    simulatedGeneration.fetch_add (1, std::memory_order_acq_rel);
}

void AudioCallback::setRecordBuffer (float* buffer, int64_t capacity) noexcept
{
    recordData.store (nullptr, std::memory_order_release);
    if (buffer == nullptr)
        return; // stopped: the count of samples written stays readable
    recordCapacity.store (capacity, std::memory_order_release);
    recordWritten.store (0, std::memory_order_release);
    anchorSample.store (-1, std::memory_order_release);
    recordStartClock.store (-1.0, std::memory_order_release);
    recordData.store (buffer, std::memory_order_release);
}

bool AudioCallback::recordAnchor (RecordAnchor& anchor) const noexcept
{
    const auto sample = anchorSample.load (std::memory_order_acquire);
    if (sample < 0)
        return false;
    anchor.sample = sample;
    anchor.position = anchorPosition.load (std::memory_order_relaxed);
    anchor.tempoRatio = anchorTempo.load (std::memory_order_relaxed);
    return true;
}

bool AudioCallback::isSimulating() const noexcept
{
    return simulatedData.load (std::memory_order_acquire) != nullptr
        && simulatedPosition.load (std::memory_order_acquire) < simulatedLength.load (std::memory_order_acquire);
}

void AudioCallback::waitForCallbacks (int count, int timeoutMs) const noexcept
{
    const auto target = callbackCount.load() + count;
    const auto deadline = juce::Time::getMillisecondCounter() + (juce::uint32) timeoutMs;
    while (callbackCount.load() < target && juce::Time::getMillisecondCounter() < deadline)
        juce::Thread::sleep (2);
}

void AudioCallback::audioDeviceAboutToStart (juce::AudioIODevice* device)
{
    prepare (device != nullptr ? device->getCurrentSampleRate() : 48000.0);
    running.store (true, std::memory_order_release);
    if (device != nullptr)
        pluginSlot.prepare (device->getCurrentSampleRate(), device->getCurrentBufferSizeSamples());
        instrumentSlot.prepare (device->getCurrentSampleRate(), device->getCurrentBufferSizeSamples());
}

double AudioCallback::getClockSeconds() const noexcept
{
    return (double) samplesProcessed.load (std::memory_order_relaxed) / sampleRate.load (std::memory_order_relaxed);
}

void AudioCallback::audioDeviceIOCallbackWithContext (const float* const* inputs, int numInputs,
                                                      float* const* outputs, int numOutputs, int numSamples,
                                                      const juce::AudioIODeviceCallbackContext&)
{
    // Only the guitar channel is enabled on the input device, so it is always inputs[0].
    const float* guitar = (numInputs > 0 && inputs != nullptr) ? inputs[0] : nullptr;

    // Simulated input (a WAV file played as if it were the guitar).
    const int generation = simulatedGeneration.load (std::memory_order_acquire);
    if (generation != seenGeneration)
    {
        seenGeneration = generation;
        simulatedPosition.store (0, std::memory_order_release);
    }
    if (const float* data = simulatedData.load (std::memory_order_acquire);
        data != nullptr && numSamples <= (int) simulatedBlock.size())
    {
        const int position = simulatedPosition.load (std::memory_order_relaxed);
        const int available = juce::jmax (0, simulatedLength.load (std::memory_order_acquire) - position);
        if (available > 0)
        {
            const int count = juce::jmin (available, numSamples);
            std::memcpy (simulatedBlock.data(), data + position, sizeof (float) * (size_t) count);
            std::memset (simulatedBlock.data() + count, 0, sizeof (float) * (size_t) (numSamples - count));
            simulatedPosition.store (position + count, std::memory_order_release);
            guitar = simulatedBlock.data();
        }
    }
    callbackCount.fetch_add (1, std::memory_order_release);
    inputMeter.process (guitar, numSamples);

    // Recording: a copy into memory prepared by the control thread (no allocation, no I/O here).
    int64_t recordBlockStart = -1;
    if (float* record = recordData.load (std::memory_order_acquire); record != nullptr && guitar != nullptr)
    {
        const auto at = recordWritten.load (std::memory_order_relaxed);
        recordBlockStart = at;
        if (at == 0) // the clock of this block's first sample, which is the recording's first
            recordStartClock.store ((double) samplesProcessed.load (std::memory_order_relaxed)
                                        / sampleRate.load (std::memory_order_relaxed),
                                    std::memory_order_release);
        const auto count = std::min ((int64_t) numSamples, recordCapacity.load (std::memory_order_relaxed) - at);
        if (count > 0)
        {
            std::memcpy (record + at, guitar, sizeof (float) * (size_t) count);
            recordWritten.store (at + count, std::memory_order_release);
        }
    }

    // Song clock first: clicks are placed and events stamped against this block's positions.
    const double rate = sampleRate.load (std::memory_order_relaxed);
    const double blockStartTime = (double) samplesProcessed.load (std::memory_order_relaxed) / rate;
    const auto processed = samplesProcessed.fetch_add (numSamples, std::memory_order_relaxed) + numSamples;
    blockEndTime = (double) processed / rate;
    // Commands first (a Seek, then Play), then the evaluator opens the notes from the position they
    // gave, and only then the wait-mode barrier is set and the song moves (lot 26: before, the
    // barrier of the old position let the song run past the first note of the new one).
    const bool commanded = transport.applyCommands();
    for (int i = 0; i < transport.appliedCount(); ++i)
        if (const auto c = transport.appliedCommand (i).command; c == Transport::Command::Play || c == Transport::Command::Seek)
            evaluator.transportStarted();
    if (std::abs (transport.position() - lastBlockEndPosition) > 1e-6)
        evaluator.restartFrom (transport.position(), transport.tempoRatio());
    else
        evaluator.followList (transport.position(), transport.tempoRatio()); // a song loaded since
    transport.setBarrier (evaluator.barrier());
    transport.setWrapToLoopStart (evaluator.isWaitMode());
    const bool transportChanged = transport.move (numSamples / rate) || commanded;

    // Lot 17: each command applied, at this block's start, so a session can be replayed exactly.
    for (int i = 0; i < transport.appliedCount(); ++i)
    {
        const auto& command = transport.appliedCommand (i);
        GtEvent event {};
        event.type = GT_EVENT_TRANSPORT;
        event.midi = (int32_t) command.command;
        event.time_s = blockStartTime;
        event.position_s = command.command == Transport::Command::Tempo ? 0.0 : command.a;
        event.tempo_ratio = command.command == Transport::Command::Tempo ? (float) command.a : 0.0f;
        event.offset_ms = command.command == Transport::Command::Loop ? (float) command.b : 0.0f;
        events.push (event); // as is: no song position stamped on it
    }

    // A loop wrap opens the expected events again from the loop start (a seek did it above).
    if (transport.wrappedInLastBlock())
        evaluator.restartFrom (transport.getLoopStart(), transport.tempoRatio());
    lastBlockEndPosition = transport.position();

    // The recording's place on the song, once: this block's first sample and its song position.
    if (recordBlockStart >= 0 && anchorSample.load (std::memory_order_relaxed) < 0 && transport.isPlaying()
        && ! transport.isHeld() && ! transport.wrappedInLastBlock())
    {
        anchorPosition.store (transport.blockStartPosition(), std::memory_order_relaxed);
        anchorTempo.store (transport.tempoRatio(), std::memory_order_relaxed);
        anchorSample.store (recordBlockStart, std::memory_order_release);
    }

    // The song itself, when asked ("guide"), rendered on its own first: it goes through the effect
    // like a second guitar, so it gets the amp's sound. Headphones only, never into the detection.
    const bool guideInBlock = numSamples <= (int) guideBlock.size();
    bool guideSounding = false;
    if (guideInBlock)
    {
        std::memset (guideBlock.data(), 0, sizeof (float) * (size_t) numSamples);
        float* guideOut[] { guideBlock.data() };
        guide.process (guideOut, 1, numSamples, transport.blockStartPosition(), transport.position(),
                       transport.tempoRatio(), transport.isPlaying(), transport.wrappedInLastBlock(),
                       transport.getLoopStart(), transport.getLoopEnd());
        guideSounding = guide.activeVoices() > 0;
    }

    // Headphones: the guitar (and the guide) through the effect (Guitar Rig) when there is one,
    // else the raw guitar plus the guide.
    const bool monitor = monitoring.load (std::memory_order_relaxed) && guitar != nullptr;
    const float* effectInput = monitor ? guitar : nullptr;
    if (guideSounding)
    {
        if (monitor)
            juce::FloatVectorOperations::add (effectMix.data(), guitar, guideBlock.data(), numSamples);
        else
            std::memcpy (effectMix.data(), guideBlock.data(), sizeof (float) * (size_t) numSamples);
        effectInput = effectMix.data();
    }
    if (! (effectInput != nullptr && pluginSlot.process (effectInput, outputs, numOutputs, numSamples)))
    {
        for (int ch = 0; ch < numOutputs; ++ch)
        {
            if (outputs[ch] == nullptr)
                continue;
            if (monitor)
                std::memcpy (outputs[ch], guitar, sizeof (float) * (size_t) numSamples);
            else
                std::memset (outputs[ch], 0, sizeof (float) * (size_t) numSamples);
            if (guideSounding)
                juce::FloatVectorOperations::add (outputs[ch], guideBlock.data(), numSamples);
        }
    }
    metronome.process (outputs, numOutputs, numSamples, blockStartTime, transport.blockStartPosition(),
                       transport.position(), transport.tempoRatio(), transport.isPlaying(),
                       transport.wrappedInLastBlock(), transport.getLoopStart(), transport.getLoopEnd(), sink);
    if (! guideInBlock) // larger block than the scratch buffers: the guide is added as it is
        guide.process (outputs, numOutputs, numSamples, transport.blockStartPosition(), transport.position(),
                       transport.tempoRatio(), transport.isPlaying(), transport.wrappedInLastBlock(),
                       transport.getLoopStart(), transport.getLoopEnd());
    // The instrument plays the guide's notes (MIDI), on every block: its notes ring on.
    // Its level follows the guide's volume (lot 26), relative to the instrument's own: no reference
    // ties a sampled instrument to the player's guitar.
    instrumentSlot.render (guide.midiBlock(), outputs, numOutputs, numSamples, guide.isEnabled() ? guide.getGain() : 0.0f);
    // Lot 27: an announcement (« Plus vite : 88 »), straight to the headphones, at the guitar's level.
    announcer.process (outputs, numOutputs, numSamples, guide.referenceLevel());
    if (numOutputs > 0)
        outputMeter.process (outputs[0], numSamples);

    // Detection always reads the raw guitar signal, never what is sent to the headphones.
    detector.process (guitar, numSamples, sink);
    if (transport.isPlaying())
    {
        evaluator.processChords (sink);
        evaluator.expire (transport.position(), transport.tempoRatio(), sink);
    }

    samplesSinceLevelEvent += numSamples;
    if (samplesSinceLevelEvent >= samplesPerLevelEvent)
    {
        samplesSinceLevelEvent = 0;
        GtEvent event {};
        event.type = GT_EVENT_LEVEL;
        event.time_s = blockEndTime;
        event.input_peak = inputMeter.takePeak();
        event.output_peak = outputMeter.takePeak();
        sink.emit (event);
        emitPosition (blockEndTime);
    }
    else if (transportChanged)
    {
        emitPosition (blockEndTime);
    }
}

void AudioCallback::emitPosition (double engineTime) noexcept
{
    GtEvent event {};
    event.type = GT_EVENT_POSITION;
    event.midi = transport.isHeld() ? 2 : (transport.isPlaying() ? 1 : 0);
    event.time_s = engineTime;
    sink.emit (event);
}

void AudioCallback::QueueSink::emit (const GtEvent& event) noexcept
{
    if (event.type == GT_EVENT_EVALUATION)
    {
        owner.events.push (event); // carries its own song position
        return;
    }
    GtEvent stamped = event;
    const bool fromInput = event.type == GT_EVENT_NOTE_ON || event.type == GT_EVENT_NOTE_OFF
                        || event.type == GT_EVENT_PITCH || event.type == GT_EVENT_ONSET;
    const double latency = fromInput ? owner.latencyCompensation.load (std::memory_order_relaxed) : 0.0;
    stamped.position_s = owner.transport.positionSecondsAgo (owner.blockEndTime - event.time_s + latency);
    stamped.tempo_ratio = (float) owner.transport.tempoRatio();
    owner.events.push (stamped);
    // The player's attack level, for the guide's (lot 26), whenever a note is picked (tuning check included).
    if (stamped.type == GT_EVENT_NOTE_ON && (stamped.flags & GT_NOTE_LEGATO) == 0)
        owner.guide.observeAttack (stamped.level);
    if (stamped.type == GT_EVENT_NOTE_ON && owner.transport.isPlaying())
        owner.evaluator.onNoteOn (stamped, *this);
    if (stamped.type == GT_EVENT_ONSET && owner.transport.isPlaying())
        owner.evaluator.onOnset (stamped, *this);
}
} // namespace gt
