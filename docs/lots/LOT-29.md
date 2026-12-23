# Lot 29 — Ne plus juger « en retard » à cause du matériel

Demandé le 23/12/2026, après le retour d'un guitariste qui teste l'appli : 13 % de réussite sur un morceau qu'il connaît par cœur, et l'obligation de « tout jouer en avance ».

**La cause n'est pas confirmée.** Aucune séance n'a été reçue de sa part, et ni son pilote, ni son tampon, ni son calage ne sont connus. L'absence de calage est une piste : avec un pilote ASIO natif et un petit tampon, elle ne suffirait pas à expliquer un tel score.

## Fait

- **Latence du pilote par défaut** (`AudioSetupViewModel.AppliedLatency`) : tant que l'interface n'est pas calée, le moteur retranche l'aller-retour annoncé par le pilote, au lieu de 0. Une annonce négative ou supérieure à 250 ms est ignorée. L'interface reste signalée « pas encore calée ».
- **Tampon changé depuis le panneau du pilote** : la configuration réellement ouverte est relue toutes les 2 s, et le calage de ce tampon s'applique. Avant, celui de l'ancien tampon restait en place.
- **Calage jamais inférieur à la latence du pilote** (accord de l'utilisateur le 23/12/2026). Les calages du poste de développement étaient négatifs (−72 ms sur la Focusrite à 64 échantillons), ce qu'aucun matériel ne peut faire : le joueur anticipe les clics, et ses essais dérivent pendant une même série, de −47 à −263 ms sur l'un d'eux. Un tel calage fait juger en retard quelqu'un qui joue juste.
  - La limite vaut aussi pour les calages déjà enregistrés. La mesure reste telle quelle dans `settings.json` ; seule la valeur appliquée est bornée.
  - Après le calage ou « Vérifier », l'appli explique que le joueur est en avance sur les clics, au lieu de demander de recaler sans fin.
  - Conséquence : qui anticipe verra ses notes jugées plus en avance qu'avant.
- **Écran Morceau** : un bandeau signale une interface jamais calée et mène à l'écran Audio. « Plus tard » le masque. Il n'apparaît ni pendant la lecture, ni pendant la vérification de l'accordage.
- **Retard constant** (`TimingDrift`) : sur les 24 dernières notes reconnues (16 au moins), si 85 % sont en retard et que la médiane atteint 40 ms, le même bandeau donne le retard et propose le calage. Les notes oubliées, fausses ou en trop ne comptent pas, ni le mode attente, où l'écart vaut toujours 0.
- **Écran Rythme** : même avertissement quand l'interface n'est pas calée. Le retard constant n'y est pas mesuré.
- **Une seule valeur appliquée** : l'écran Enregistrer et le mode contributeur utilisent la latence appliquée par le moteur, sinon le rejeu différerait du direct. `seance.json` distingue `latence_calibree_ms` (nulle sans calage), `latence_appliquee_ms` et `latence_annoncee_ms`. `tools/contributeur.ps1` affiche « non calé » le cas échéant.
- **Aide, page « Caler le temps »** : les boutons portent leur vrai nom, dans les quatre langues.

Aucune dépendance ajoutée. Le moteur n'a pas changé.

## Testé

- `.\build.ps1` : 101 tests C++ et 826 tests C# verts, dont `Lot29Tests` et deux nouveaux tests de `AudioSetupViewModelTests` (tampon changé, annonce invraisemblable).
- **Vu dans l'appli**, en 1200 × 760, sur une copie des réglages sans calage (`GUITAR_TEACHER_DATA`, Windows Audio partagé) : bandeau de l'écran Morceau après « Passer », bandeau de l'écran Rythme, bouton « Calage du temps » qui mène à l'écran Audio. Aucun écran ne défile.
- Le bandeau de retard constant n'est vérifié que par les tests, avec des verdicts simulés.

## Reste à faire

- Obtenir une séance du guitariste, et la rejouer avec `tools\contributeur.ps1`.
- À la prochaine version : page « Nouveautés ».
- Essais à la guitare : voir `docs/a-tester-avec-la-guitare.md`.
