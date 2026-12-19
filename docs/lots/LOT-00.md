# Lot 0 — Socle

Statut : livré le 28/11/2026, en attente de validation par l'utilisateur.

## Fait

- Dépôt git initialisé. Le prototype NAudio/WPF est conservé dans le commit `515ffad`, puis supprimé.
- Spec copiée dans `docs/dossier.md` ; règles dans `CLAUDE.md`.
- Moteur C++20 (`engine/`) : `gt_engine.dll` construite par CMake + Ninja, presets `x64-debug` et `x64-release`. L'API expose `gt_version()`.
- Application .NET 10 (`app/GuitarTeacher.sln`) :
  - `App` : Avalonia 12.2.0, MVVM avec CommunityToolkit.Mvvm ; la fenêtre affiche la version du moteur.
  - `Core` : vide, prêt pour le modèle de morceau (lot 3).
  - `Interop` : P/Invoke (`LibraryImport`) vers `gt_engine.dll`, qui est copiée automatiquement dans les dossiers de sortie de l'appli et des tests.
  - `Tests` : xUnit.
- Script unique `build.ps1` : entre dans l'environnement de VS, compile et teste le moteur, puis compile et teste l'appli. Il s'arrête à la première erreur.

## Testé

- Tests C++ (Catch2) : `gt_version` renvoie la version du moteur et celle de JUCE, avec un pointeur stable.
- Test C# (xUnit) : charge la vraie DLL et lit la version. Il prouve que le pont C# → C++ fonctionne.
- Appli lancée et fenêtre capturée (`tools/capture-window.ps1`) en Debug et en Release : elle affiche « Moteur 0.1.0 (JUCE v8.0.17) ».
- Sans `gt_engine.dll`, la fenêtre s'ouvre quand même et affiche « Moteur indisponible » avec la cause. Le message, d'abord coupé, passe désormais à la ligne.
- Builds Debug → Release → Debug enchaînés depuis un dossier de build vide : tous verts.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| JUCE | 8.0.17-security | Prévue par la spec : pilotes audio ASIO/WASAPI, hôte VST3. Dernier tag de la branche 8. Téléchargée par CMake (`FetchContent`) |
| Catch2 | 3.16.1 | Prévue par la spec pour les tests C++. Téléchargée par CMake |
| Avalonia | 12.2.0 | Prévue en 11 par la spec ; passage en 12 décidé par l'utilisateur le 28/11/2026. Aucun blocage rencontré |
| CommunityToolkit.Mvvm | 8.4.2 | Prévue par la spec pour le MVVM |
| xUnit | 2.9.3 | Prévue par la spec pour les tests C# |
| AvaloniaUI.DiagnosticsSupport | 2.2.3 | Fournie par le modèle Avalonia : outils de développement en Debug seulement |

## Reste à faire

- Lot 1 : activer ASIO dans JUCE (`JUCE_ASIO=1`, en-têtes de `ASIOSDK/common`). Le SDK ASIO 2.3.4 du 15/10/2025 a été vérifié : https://download.steinberg.net/sdk_downloads/ASIO-SDK_2.3.4_2025-10-15.zip, SHA-256 `d5ebf0c20dd2c5f43771fd0c1418f4b361bf52434ee670097cfa6b3a335e2eca`, double licence Steinberg / GPLv3. Il sera récupéré par CMake (`FetchContent` avec contrôle du SHA-256) et ne sera pas versionné dans le dépôt.
