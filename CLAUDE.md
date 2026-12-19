# guitar-teacher

Outil Windows personnel d'apprentissage de la guitare : tablature, manche, écoute de la guitare et signalement des fautes.
La spec de référence est `docs/dossier.md` (copie du Claude Doc https://claude.ai/artifact/3DjFBmXPoUksDWjENPEPVy). La lire avant de proposer le plan d'un lot.

Architecture : moteur C++20/JUCE 8 en DLL (`engine/`, tout le temps réel) + application C# .NET 10/Avalonia 12 (`app/`), reliés par l'API C `engine/include/gt_engine.h` en P/Invoke.

## Règles

1. Un lot à la fois, enchaînés sans attendre de validation (décision de l'utilisateur du 28/11/2026). Ne poser une question que si son avis est indispensable. Téléchargements, tests et vérifications visuelles se font en autonomie.
2. Chaque lot se termine par : build vert, tests verts, notes de livraison dans `docs/lots/LOT-xx.md` (fait, testé, reste à faire).
3. Le thread audio ne fait jamais d'allocation, de verrou, d'entrée-sortie ni d'appel vers .NET. Communication par files sans verrou (`juce::AbstractFifo`).
4. Le C# ne touche jamais au flux audio en temps réel. Il envoie des commandes et lit des événements.
5. La détection travaille toujours sur le signal brut, avant Guitar Rig.
6. Toute logique de détection est testée sur les WAV de `assets/test-audio/`, sans matériel.
7. Aucune dépendance nouvelle sans la justifier dans les notes de lot.
8. Code et commentaires en anglais, documentation en français.

## Environnement

- Windows 11, Visual Studio 2026 Community avec C++. CMake et Ninja sont ceux fournis par VS et ne sont pas dans le PATH : les scripts les retrouvent via `vswhere`.
- SDK .NET 10 (voir `global.json`).
- Matériel de développement : depuis le 17/12/2026, Focusrite Scarlett Solo (pilote « Focusrite USB ASIO », guitare sur « 2 · Input 2 », casque sur l'interface). Avant : câble Rocksmith Real Tone avec ASIO4ALL, carte Realtek du PC en sortie.

## Vérifier soi-même

- Lancer l'appli et regarder sa fenêtre : `tools\capture-window.ps1 -Exe <exe> -Out <png>`, puis lire le PNG. Ne laisser à l'utilisateur que ce qui exige la guitare ou l'écoute au casque.
- Ce qui exige la guitare est listé dans `docs/a-tester-avec-la-guitare.md`, sans bloquer les lots suivants.
- Un zip du mode contributeur (séances du prof, lot 17) s'analyse avec `tools\contributeur.ps1 -Zip <zip>` : il rejoue chaque séance dans le moteur actuel (`replay_session`) et compare aux verdicts du direct. Voir `docs/lots/LOT-17.md`.

## Précautions

- Deux écrans bleus (0x1C7) sont survenus pendant des tests en WASAPI exclusif. Ne jamais lancer de tests audio en mode exclusif en boucle ni sans l'accord de l'utilisateur : un essai à la fois, à sa demande.
- L'ancien prototype NAudio/WPF a été supprimé au lot 0 ; il reste consultable dans le commit `515ffad` (backends WASAPI/ASIO, mesures de latence).

## Build

- `.\build.ps1` (ou `-Configuration Release`) : moteur C++ (configure, build, ctest) puis appli .NET (build, test). C'est la seule commande de référence.
- `dotnet build` seul échoue tant que `gt_engine.dll` n'a pas été construite par ce script.
