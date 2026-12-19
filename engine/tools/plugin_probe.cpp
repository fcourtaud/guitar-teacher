// Diagnostic: loads a VST3 plugin with a minimal JUCE host and reports each step with its duration.
// Usage: plugin_probe <path to .vst3> [main | thread-blocked | thread-pumping]
//   main            : everything on the main thread (normal JUCE host)
//   thread-blocked  : created on a secondary message thread, the main thread waits without pumping
//   thread-pumping  : same, but the main thread keeps pumping Windows messages while it waits
#include <juce_audio_processors/juce_audio_processors.h>

#include <atomic>
#include <cstdio>
#include <thread>

#if JUCE_WINDOWS
 #include <windows.h>
#endif

namespace
{
void step (const juce::String& what)
{
    std::printf ("%8.1f ms  %s\n", juce::Time::getMillisecondCounterHiRes(), what.toRawUTF8());
    std::fflush (stdout);
}

bool load (const juce::String& path)
{
    juce::VST3PluginFormat vst3;
    juce::OwnedArray<juce::PluginDescription> types;
    vst3.findAllTypesForFile (types, path);
    step (types.isEmpty() ? "no type found" : "found: " + types[0]->name);
    if (types.isEmpty())
        return false;
    juce::AudioPluginFormatManager formats;
    formats.addFormat (std::make_unique<juce::VST3PluginFormat>());
    juce::String error;
    auto instance = formats.createPluginInstance (*types[0], 48000.0, 512, error);
    step (instance != nullptr ? "instance created" : "creation failed: " + error);
    if (instance == nullptr)
        return false;
    instance->prepareToPlay (48000.0, 512);
    juce::MemoryBlock state;
    instance->getStateInformation (state);
    step ("state: " + juce::String ((int) state.getSize()) + " bytes");
    instance->releaseResources();
    instance.reset();
    step ("released");
    return true;
}
} // namespace

int main (int argc, char** argv)
{
    if (argc < 2)
        return 2;
    const auto path = juce::String::fromUTF8 (argv[1]);
    const juce::String mode = argc > 2 ? argv[2] : "main";
    step ("start, mode " + mode);

    if (mode == "main")
    {
        juce::ScopedJuceInitialiser_GUI gui;
        return load (path) ? 0 : 1;
    }

    // As in the engine: a secondary thread owns the MessageManager and runs its loop.
    std::atomic<bool> done { false };
    std::thread messageThread ([&]
    {
        juce::initialiseJuce_GUI();
        auto* mm = juce::MessageManager::getInstance();
        mm->setCurrentThreadAsMessageThread();
        mm->callAsync ([&] { load (path); done = true; juce::MessageManager::getInstance()->stopDispatchLoop(); });
        mm->runDispatchLoop();
        juce::shutdownJuce_GUI();
    });

    while (! done)
    {
       #if JUCE_WINDOWS
        if (mode == "thread-pumping")
        {
            MSG msg;
            while (PeekMessageW (&msg, nullptr, 0, 0, PM_REMOVE))
            {
                TranslateMessage (&msg);
                DispatchMessageW (&msg);
            }
        }
       #endif
        std::this_thread::sleep_for (std::chrono::milliseconds (5));
    }
    messageThread.join();
    step ("done");
    return 0;
}
