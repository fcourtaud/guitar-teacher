# Guitar Teacher

*Learn guitar on your real guitar: the app shows the tab, listens to every note you play and tells you what was right, wrong, early or late. Windows, French UI.*

Guitar Teacher affiche la tablature et la partition, écoute chaque note jouée sur une vraie guitare branchée à une interface audio, et signale note par note ce qui a sonné juste, faux, en avance ou en retard, et quelle corde d'un accord n'a pas sonné.

- Mode attente : la partition s'arrête sur la note à jouer jusqu'à ce qu'elle soit trouvée.
- Boucles, tempo réglable, métronome, partition jouée avec soi.
- Accordeur, historique des séances et passages qui résistent.
- Import de fichiers Guitar Pro et alphaTex, transcription de partitions PDF par un modèle de vision (API Anthropic ou routeur compatible OpenAI, avec sa propre clé, réglés dans l'écran « Modèle d'IA »), enregistrement d'une idée jouée en tablature.

Téléchargement et aide : https://guitar-teacher.cheapbutsmart.com

## Architecture

- `engine/` : moteur temps réel en C++20 / JUCE 8, compilé en DLL (entrée audio ASIO ou WASAPI, détection des notes et des accords, évaluation, hébergement de plugins VST3 comme Guitar Rig).
- `app/` : application .NET 10 / Avalonia 12 (écrans, bibliothèque, historique en SQLite, rendu de la partition par alphaTab), reliée au moteur par l'API C `engine/include/gt_engine.h`.
- La détection travaille toujours sur le signal brut, avant tout effet ; elle est testée sur les enregistrements de `assets/test-audio/`.

La spécification et les notes de chaque lot de développement sont dans `docs/` (en français).

## Construire

Prérequis : Windows 11, Visual Studio 2026 avec la charge de travail C++, SDK .NET 10 (`global.json`).

```powershell
.\build.ps1                         # moteur (configure, build, tests) puis appli (build, tests)
.\build.ps1 -Configuration Release
```

JUCE, Catch2 et le SDK ASIO de Steinberg sont téléchargés par CMake au premier build (SHA-256 vérifié pour le SDK ASIO).

## Publier

Une version se publie en poussant une étiquette `vX.Y.Z` : le workflow `.github/workflows/release.yml` construit, teste, empaquette avec [Velopack](https://velopack.io), dépose l'installateur, le flux de mises à jour et le site sur le serveur, et crée la GitHub Release. En local : `.\tools\publier.ps1 -Version X.Y.Z` (PowerShell 7). Détails : `docs/distribution.md`.

## Licence

Guitar Teacher est distribué sous licence **GNU Affero General Public License v3.0** (`LICENSE`), comme JUCE, sur lequel repose le moteur. Les composants tiers et leurs licences sont listés dans `THIRD-PARTY-NOTICES.md`.

Les morceaux fournis à l'installation sont des exercices écrits pour l'appli. Aucune tablature de chanson du commerce n'est distribuée.
