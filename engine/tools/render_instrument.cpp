// Diagnostic: plays the notes of a song on a VST3 instrument, offline, and writes the sound to a WAV
// (to hear an instrument on the user's songs before it is wired into the engine).
// Usage: render_instrument <instrument.vst3> <expected.csv> <out.wav> [from_s] [to_s] [preload_s] [--state file]
//        render_instrument --edit <instrument.vst3> <state file>: opens the instrument's window to
//        load a sound in it (a Kontakt library); its state is saved when the window is closed.
//        render_instrument --effect <effect.vst3> <state file> <in.wav> <out.wav> [state read back]:
//        plays a guitar recording through an effect (Guitar Rig) set to a state, offline; the state
//        the effect reports afterwards is written to the last file (to check it took the state).
//   expected.csv: id,time_s,duration_s,techniques,bar,midi (midi: notes separated by spaces), as
//   written for replay_wait. Notes in [from_s, to_s) are played, at velocity 100.
//   preload_s: silence processed first, with the message loop running (sample libraries load
//   their samples in the background after the instance is created). Default 8.
#include "wav_io.h"

#include <juce_audio_processors/juce_audio_processors.h>

#include <algorithm>
#include <cstdio>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>

#if JUCE_WINDOWS
 #ifndef NOMINMAX
  #define NOMINMAX
 #endif
 #include <windows.h>
#endif

namespace
{
// The message loop for a while: plugins load and finish their work there (no modal loop in JUCE here).
void pumpMessages (int milliseconds)
{
    const auto until = juce::Time::getMillisecondCounter() + (juce::uint32) milliseconds;
    do
    {
       #if JUCE_WINDOWS
        MSG message;
        while (PeekMessageW (&message, nullptr, 0, 0, PM_REMOVE))
        {
            TranslateMessage (&message);
            DispatchMessageW (&message);
        }
       #endif
        juce::Thread::sleep (1);
    } while (juce::Time::getMillisecondCounter() < until);
}

struct Note
{
    double time = 0.0, duration = 0.0;
    int midi = 0;
};

std::vector<Note> readNotes (const char* path, double from, double to)
{
    std::ifstream in (path);
    std::string line;
    std::getline (in, line); // header
    std::vector<Note> notes;
    while (std::getline (in, line))
    {
        std::stringstream fields (line);
        std::string id, time, duration, techniques, bar, midi;
        std::getline (fields, id, ',');
        std::getline (fields, time, ',');
        std::getline (fields, duration, ',');
        std::getline (fields, techniques, ',');
        std::getline (fields, bar, ',');
        std::getline (fields, midi);
        const double t = std::stod (time);
        if (t < from || t >= to)
            continue;
        std::stringstream pitches (midi);
        for (int m; pitches >> m;)
            notes.push_back ({ t - from, std::stod (duration), m });
    }
    return notes;
}

// Loads the first VST3 of `path`, prepared at 48 kHz, blocks of 512.
std::unique_ptr<juce::AudioPluginInstance> loadInstrument (const char* path, juce::AudioPluginFormatManager& formats)
{
    juce::VST3PluginFormat vst3;
    juce::OwnedArray<juce::PluginDescription> types;
    vst3.findAllTypesForFile (types, juce::String::fromUTF8 (path));
    if (types.isEmpty())
    {
        std::printf ("no VST3 found in %s\n", path);
        return nullptr;
    }
    std::printf ("plugin: %s (%s), instrument: %s\n", types[0]->name.toRawUTF8(), types[0]->manufacturerName.toRawUTF8(),
                 types[0]->isInstrument ? "yes" : "no");
    juce::String error;
    auto instrument = formats.createPluginInstance (*types[0], 48000.0, 512, error);
    if (instrument == nullptr)
    {
        std::printf ("creation failed: %s\n", error.toRawUTF8());
        return nullptr;
    }
    instrument->enableAllBuses();
    instrument->prepareToPlay (48000.0, 512);
    std::printf ("audio inputs: %d, outputs: %d\n", instrument->getTotalNumInputChannels(), instrument->getTotalNumOutputChannels());
    return instrument;
}

// --edit: the instrument's window, to load a sound in it (a Kontakt library...). Its state is
// written to `stateFile` when the window is closed.
int edit (const char* path, const char* stateFile)
{
    juce::ScopedJuceInitialiser_GUI gui;
    juce::AudioPluginFormatManager formats;
    formats.addFormat (std::make_unique<juce::VST3PluginFormat>());
    auto instrument = loadInstrument (path, formats);
    if (instrument == nullptr)
        return 1;
    struct Window final : juce::DocumentWindow
    {
        Window() : DocumentWindow ("Instrument : choisir le son, puis fermer cette fenêtre", juce::Colours::darkgrey,
                                   juce::DocumentWindow::closeButton) {}
        void closeButtonPressed() override { closed = true; }
        bool closed = false;
    };
    Window window;
    window.setUsingNativeTitleBar (true);
    window.setContentNonOwned (instrument->createEditorIfNeeded(), true);
    window.centreWithSize (window.getWidth(), window.getHeight());
    window.setVisible (true);
    window.toFront (true);
    juce::AudioBuffer<float> buffer (std::max (2, instrument->getTotalNumOutputChannels()), 512);
    juce::MidiBuffer midi;
    while (! window.closed)
    {
        buffer.clear();
        instrument->processBlock (buffer, midi); // some instruments load only while processed
        pumpMessages (10);
    }
    juce::MemoryBlock state;
    instrument->getStateInformation (state);
    window.clearContentComponent();
    juce::File (juce::String::fromUTF8 (stateFile)).replaceWithData (state.getData(), state.getSize());
    std::printf ("state: %d bytes written to %s\n", (int) state.getSize(), stateFile);
    instrument->releaseResources();
    return 0;
}
// --effect: a recording through an effect set to `stateFile`; the input is fed to every input channel.
int effect (const char* path, const char* stateFile, const char* inWav, const char* outWav, const char* readBack)
{
    juce::ScopedJuceInitialiser_GUI gui;
    juce::AudioPluginFormatManager formats;
    formats.addFormat (std::make_unique<juce::VST3PluginFormat>());
    auto plugin = loadInstrument (path, formats);
    if (plugin == nullptr)
        return 1;
    juce::MemoryBlock state;
    if (! juce::File (juce::String::fromUTF8 (stateFile)).loadFileAsData (state))
    {
        std::printf ("cannot read %s\n", stateFile);
        return 1;
    }
    plugin->setStateInformation (state.getData(), (int) state.getSize());
    constexpr int block = 512;
    const auto input = gt::wav::read (inWav);
    const int inputs = plugin->getTotalNumInputChannels();
    const int outputs = std::max (1, plugin->getTotalNumOutputChannels());
    juce::AudioBuffer<float> buffer (std::max (inputs, outputs), block);
    juce::MidiBuffer midi;
    for (int i = 0; i < 200; ++i) // let it settle (its own loading, in the message loop)
    {
        buffer.clear();
        plugin->processBlock (buffer, midi);
        pumpMessages (10);
    }
    gt::wav::Audio out;
    out.sampleRate = 48000.0;
    float peak = 0.0f;
    const auto total = (int64_t) input.samples.size() + (int64_t) (2.0 * out.sampleRate);
    for (int64_t at = 0; at < total; at += block)
    {
        buffer.clear();
        for (int i = 0; i < block; ++i)
            if (at + i < (int64_t) input.samples.size())
                for (int ch = 0; ch < inputs; ++ch)
                    buffer.setSample (ch, i, input.samples[(size_t) (at + i)]);
        plugin->processBlock (buffer, midi);
        for (int i = 0; i < block; ++i)
        {
            float sum = 0.0f;
            for (int ch = 0; ch < outputs; ++ch)
                sum += buffer.getSample (ch, i);
            out.samples.push_back (sum / (float) outputs);
            peak = std::max (peak, std::abs (out.samples.back()));
        }
        pumpMessages (0);
    }
    if (readBack != nullptr)
    {
        juce::MemoryBlock after;
        plugin->getStateInformation (after);
        juce::File (juce::String::fromUTF8 (readBack)).replaceWithData (after.getData(), after.getSize());
    }
    plugin->releaseResources();
    plugin.reset();
    if (peak > 0.0f)
        for (auto& s : out.samples)
            s *= 0.8f / peak;
    gt::wav::write (outWav, out);
    std::printf ("%.1f s written to %s (peak before normalising %.3f)\n", out.samples.size() / out.sampleRate, outWav, peak);
    return peak > 0.0f ? 0 : 1;
}
} // namespace

int main (int argc, char** argv)
{
    if (argc == 4 && std::string (argv[1]) == "--edit")
        return edit (argv[2], argv[3]);
    if ((argc == 6 || argc == 7) && std::string (argv[1]) == "--effect")
        return effect (argv[2], argv[3], argv[4], argv[5], argc == 7 ? argv[6] : nullptr);
    // Positional arguments, then an optional --state <file> (written by --edit).
    std::vector<const char*> args;
    const char* stateFile = nullptr;
    for (int i = 1; i < argc; ++i)
    {
        if (std::string (argv[i]) == "--state" && i + 1 < argc)
            stateFile = argv[++i];
        else
            args.push_back (argv[i]);
    }
    if (args.size() < 3)
    {
        std::printf ("usage: render_instrument <instrument.vst3> <expected.csv> <out.wav> [from_s] [to_s] [preload_s] [--state file]\n"
                     "       render_instrument --edit <instrument.vst3> <state file>\n"
                     "       render_instrument --effect <effect.vst3> <state file> <in.wav> <out.wav> [state read back]\n");
        return 2;
    }
    const double from = args.size() > 3 ? std::atof (args[3]) : 0.0;
    const double to = args.size() > 4 ? std::atof (args[4]) : 1e9;
    const double preload = args.size() > 5 ? std::atof (args[5]) : 8.0;
    const auto notes = readNotes (args[1], from, to);
    if (notes.empty())
    {
        std::printf ("no note in [%g, %g) s\n", from, to);
        return 1;
    }

    juce::ScopedJuceInitialiser_GUI gui;
    juce::AudioPluginFormatManager formats;
    formats.addFormat (std::make_unique<juce::VST3PluginFormat>());
    auto instrument = loadInstrument (args[0], formats);
    if (instrument == nullptr)
        return 1;
    constexpr double rate = 48000.0;
    constexpr int block = 512;
    if (stateFile != nullptr)
    {
        juce::MemoryBlock state;
        if (! juce::File (juce::String::fromUTF8 (stateFile)).loadFileAsData (state))
        {
            std::printf ("cannot read %s\n", stateFile);
            return 1;
        }
        instrument->setStateInformation (state.getData(), (int) state.getSize());
    }
    const int channels = std::max (1, instrument->getTotalNumOutputChannels());
    juce::AudioBuffer<float> buffer (std::max (channels, instrument->getTotalNumInputChannels()), block);
    juce::MidiBuffer midi;

    // Let the library load its samples.
    for (double t = 0.0; t < preload; t += block / rate)
    {
        buffer.clear();
        midi.clear();
        instrument->processBlock (buffer, midi);
        pumpMessages ((int) (1000.0 * block / rate));
    }

    struct Event
    {
        int64_t sample;
        bool on;
        int midi;
    };
    std::vector<Event> events;
    double end = 0.0;
    for (const auto& n : notes)
    {
        events.push_back ({ (int64_t) std::llround (n.time * rate), true, n.midi });
        events.push_back ({ (int64_t) std::llround ((n.time + n.duration) * rate), false, n.midi });
        end = std::max (end, n.time + n.duration);
    }
    // Note-off before note-on at the same sample (a note repeated: release, then strike again).
    std::stable_sort (events.begin(), events.end(), [] (const Event& a, const Event& b)
                      { return a.sample != b.sample ? a.sample < b.sample : (! a.on && b.on); });

    gt::wav::Audio out;
    out.sampleRate = rate;
    const auto total = (int64_t) ((end + 2.0) * rate); // 2 s of ringing after the last note
    size_t next = 0;
    float peak = 0.0f;
    for (int64_t at = 0; at < total; at += block)
    {
        buffer.clear();
        midi.clear();
        for (; next < events.size() && events[next].sample < at + block; ++next)
        {
            const auto& e = events[next];
            const auto message = e.on ? juce::MidiMessage::noteOn (1, e.midi, (juce::uint8) 100)
                                      : juce::MidiMessage::noteOff (1, e.midi);
            midi.addEvent (message, (int) (e.sample - at));
        }
        instrument->processBlock (buffer, midi);
        for (int i = 0; i < block; ++i)
        {
            float sum = 0.0f;
            for (int ch = 0; ch < channels; ++ch)
                sum += buffer.getSample (ch, i);
            out.samples.push_back (sum / (float) channels);
            peak = std::max (peak, std::abs (out.samples.back()));
        }
        pumpMessages (0);
    }
    instrument->releaseResources();
    instrument.reset();

    if (peak > 0.0f)
        for (auto& s : out.samples)
            s *= 0.8f / peak;
    gt::wav::write (argv[3], out);
    std::printf ("%d notes, %.1f s written to %s (peak before normalising %.3f)\n", (int) notes.size(),
                 out.samples.size() / rate, argv[3], peak);
    return peak > 0.0f ? 0 : 1;
}
