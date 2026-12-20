#include "plugin_slot.h"

namespace gt
{
PluginSlot::~PluginSlot()
{
    remove();
}

void PluginSlot::prepare (double rate, int maxBlockSize)
{
    sampleRate = rate;
    maxBlock = juce::jmax (maxBlockSize, 4096);
    const int channels = owned != nullptr ? juce::jmax (2, owned->getTotalNumInputChannels(), owned->getTotalNumOutputChannels()) : 2;
    buffer.setSize (channels, maxBlock, false, true, true);
    midi.ensureSize (256);
    if (owned != nullptr)
    {
        owned->setRateAndBufferSizeDetails (sampleRate, maxBlock);
        owned->prepareToPlay (sampleRate, maxBlock);
    }
}

void PluginSlot::install (std::unique_ptr<juce::AudioProcessor> processor)
{
    remove();
    if (processor == nullptr)
        return;
    owned = std::move (processor);
    prepare (sampleRate, maxBlock);
    active.store (owned.get(), std::memory_order_release);
}

void PluginSlot::remove()
{
    if (owned == nullptr)
        return;
    active.store (nullptr, std::memory_order_release);
    waitForAudio(); // the audio thread may still be inside processBlock
    owned->releaseResources();
    owned.reset();
}

bool PluginSlot::process (const float* guitar, float* const* outputs, int numOutputs, int numSamples) noexcept
{
    auto* processor = active.load (std::memory_order_acquire);
    if (processor == nullptr || bypassed.load (std::memory_order_relaxed) || guitar == nullptr
        || numSamples > buffer.getNumSamples())
        return false;

    // Mono guitar on every input channel of the effect.
    const int channels = buffer.getNumChannels();
    for (int ch = 0; ch < channels; ++ch)
        juce::FloatVectorOperations::copy (buffer.getWritePointer (ch), guitar, numSamples);
    juce::AudioBuffer<float> block (buffer.getArrayOfWritePointers(), channels, numSamples);
    midi.clear();
    processor->processBlock (block, midi);

    const int effectOutputs = juce::jmax (1, processor->getTotalNumOutputChannels());
    for (int ch = 0; ch < numOutputs; ++ch)
        if (outputs[ch] != nullptr)
            juce::FloatVectorOperations::copy (outputs[ch], block.getReadPointer (ch % effectOutputs), numSamples);
    return true;
}
bool PluginSlot::render (juce::MidiBuffer& notes, float* const* outputs, int numOutputs, int numSamples, float gain) noexcept
{
    auto* processor = active.load (std::memory_order_acquire);
    if (processor == nullptr || numSamples > buffer.getNumSamples())
        return false;
    const int channels = buffer.getNumChannels();
    juce::AudioBuffer<float> block (buffer.getArrayOfWritePointers(), channels, numSamples);
    block.clear();
    processor->processBlock (block, notes);

    const int instrumentOutputs = juce::jmax (1, processor->getTotalNumOutputChannels());
    for (int ch = 0; ch < numOutputs; ++ch)
        if (outputs[ch] != nullptr)
            juce::FloatVectorOperations::addWithMultiply (outputs[ch], block.getReadPointer (ch % instrumentOutputs), gain, numSamples);
    return true;
}
} // namespace gt
