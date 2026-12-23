# Lot 29 — Ne plus juger « en retard » à cause du matériel

Demandé le 23/12/2026, après le retour d'un guitariste qui teste l'appli : 13 % de réussite sur un morceau qu'il connaît par cœur, et l'obligation de « tout jouer en avance ».

**La cause n'est pas confirmée.** Aucune séance n'a été reçue de sa part, et ni son pilote, ni son tampon, ni son calage ne sont connus. L'absence de calage est une piste : avec un pilote ASIO natif et un petit tampon, elle ne suffirait pas à expliquer un tel score.

## Fait

- **Latence du pilote par défaut** (`AudioSetupViewModel.AppliedLatency`) : tant que l'interface n'est pas calée, le moteur retranche l'aller-retour annoncé par le pilote, au lieu de 0. Une annonce négative ou supérieure à 250 ms est ignorée. L'interface reste signalée « pas encore calée ».
- **Tampon changé depuis le panneau du pilote** : la configuration réellement ouverte est relue toutes les 2 s, et le calage de ce tampon s'applique. Avant, celui de l'ancien tampon restait en place.
- **Écran Morceau** : un bandeau signale une interface jamais calée et mène à l'écran Audio. « Plus tard » le masque. Il n'apparaît ni pendant la lecture, ni pendant la vérification de l'accordage.
- **Retard constant** (`TimingDrift`) : sur les 24 dernières notes reconnues (16 au moins), si 85 % sont en retard et que la médiane atteint 40 ms, le même bandeau donne le retard et propose le calage. Les notes oubliées, fausses ou en trop ne comptent pas, ni le mode attente, où l'écart vaut toujours 0.
- **Écran Rythme** : même avertissement quand l'interface n'est pas calée. Le retard constant n'y est pas mesuré.
- **Une seule valeur appliquée** : l'écran Enregistrer et le mode contributeur utilisent la latence appliquée par le moteur, sinon le rejeu différerait du direct. `seance.json` distingue `latence_calibree_ms` (nulle sans calage), `latence_appliquee_ms` et `latence_annoncee_ms`. `tools/contributeur.ps1` affiche « non calé » le cas échéant.
- **Aide, page « Caler le temps »** : les boutons portent leur vrai nom, dans les quatre langues.

Aucune dépendance ajoutée. Le moteur n'a pas changé.

## Testé

- `.\build.ps1` : 101 tests C++ et 825 tests C# verts, dont `Lot29Tests` et deux nouveaux tests de `AudioSetupViewModelTests` (tampon changé, annonce invraisemblable).
- **Vu dans l'appli**, en 1200 × 760, sur une copie des réglages sans calage (`GUITAR_TEACHER_DATA`, Windows Audio partagé) : bandeau de l'écran Morceau après « Passer », bandeau de l'écran Rythme, bouton « Calage du temps » qui mène à l'écran Audio. Aucun écran ne défile.
- Le bandeau de retard constant n'est vérifié que par les tests, avec des verdicts simulés.

## Reste à faire

- **Calages négatifs, à décider.** Les calages du poste de développement sont négatifs (−72 ms sur la Focusrite à 64 échantillons), alors qu'un aller-retour ne peut pas l'être. L'horodatage du moteur est couvert par un test (attaques à 40 ms mesurées à 40 ms ± 6 ms). Les essais gardés montrent des écarts qui dérivent pendant une même série, de −47 à −263 ms sur l'un d'eux : le joueur anticipe les clics, et le calage prend cette anticipation pour du matériel. Un calage négatif fait ensuite juger en retard quelqu'un qui joue juste. Borner le calage par la latence du pilote changerait le jugement des séances actuelles : rien n'est modifié sans l'accord de l'utilisateur.
- Obtenir une séance du guitariste, et la rejouer avec `tools\contributeur.ps1`.
- À la prochaine version : page « Nouveautés ».
- Essais à la guitare : voir `docs/a-tester-avec-la-guitare.md`.
