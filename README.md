# Guitar Teacher

*Learn guitar on your real guitar: the app shows the tab, listens to every note you play and tells you what was right, wrong, early or late. Windows; interface in English, French, German and Spanish.*

Guitar Teacher shows the tab and the score, listens to every note played on a real guitar plugged into an audio interface, and reports note by note what sounded right, what was wrong, early or late, and which string of a chord did not ring.

- Wait mode: the score stops on the note to play until you find it.
- Loops, adjustable tempo, metronome, the score played along with you.
- Tuner, session history and the passages that keep resisting.
- Guitar Pro and alphaTex import, transcription of PDF sheets by a vision model (Anthropic API or an OpenAI-compatible router, with your own key, set in the « AI model » screen), and recording of an idea played into a tab.

Download and help: https://guitar-teacher.cheapbutsmart.com (also in [English](https://guitar-teacher.cheapbutsmart.com/en/), [Deutsch](https://guitar-teacher.cheapbutsmart.com/de/) and [Español](https://guitar-teacher.cheapbutsmart.com/es/)).

## Architecture

- `engine/`: real-time engine in C++20 / JUCE 8, built as a DLL (ASIO or WASAPI audio input, note and chord detection, evaluation, hosting of VST3 plugins such as Guitar Rig).
- `app/`: .NET 10 / Avalonia 12 application (screens, library, SQLite history, score rendering by alphaTab), linked to the engine by the C API `engine/include/gt_engine.h`.
- The detection always works on the raw signal, before any effect; it is tested on the recordings in `assets/test-audio/`.
- Interface texts: `app/App/Resources/Ui*.resx` and `app/Core/Resources/CoreText*.resx` (French neutral, then `en`, `de`, `es`). Web site: `site/` (French) and `site/en`, `site/de`, `site/es`, built by `tools/site-langues/build.py`.

The specification and the notes of each development batch are in `docs/`, in French: it is the developer's working documentation.

## Building

Requirements: Windows 11, Visual Studio 2026 with the C++ workload, .NET 10 SDK (`global.json`).

```powershell
.\build.ps1                         # engine (configure, build, tests), then app (build, tests)
.\build.ps1 -Configuration Release
```

JUCE, Catch2 and the Steinberg ASIO SDK are downloaded by CMake on the first build (SHA-256 checked for the ASIO SDK).

## Publishing

A version is published by pushing a `vX.Y.Z` tag: the workflow `.github/workflows/release.yml` builds, tests, packages with [Velopack](https://velopack.io), uploads the installer, the update feed and the web site to the server, and creates the GitHub Release. Locally: `.\tools\publier.ps1 -Version X.Y.Z` (PowerShell 7). Details: `docs/distribution.md`.

## License

Guitar Teacher is distributed under the **GNU Affero General Public License v3.0** (`LICENSE`), like JUCE, on which the engine is built. Third-party components and their licenses are listed in `THIRD-PARTY-NOTICES.md`.

The songs installed with the app are exercises written for it. No commercial song tab is distributed.

## En français

Guitar Teacher affiche la tablature et la partition, écoute chaque note jouée sur une vraie guitare branchée à une interface audio, et signale note par note ce qui a sonné juste, faux, en avance ou en retard. L'interface existe en français, anglais, allemand et espagnol ; la langue se choisit avec le logo en haut à gauche, à côté des couleurs. Téléchargement et aide : https://guitar-teacher.cheapbutsmart.com. La documentation de développement (`docs/`) est en français.
