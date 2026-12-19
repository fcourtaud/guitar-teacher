# Lot 17 — Mode contributeur : les séances du prof, rejouables à l'identique

Hors spec, demandé le 17/12/2026 : « un mode contributeur dans lequel le prof de guitare joue le morceau avec un enregistrement automatique. Tu ne conserverais que les éléments nécessaires pour ton debug futur. Cela générerait un zip qu'il pourrait me remettre et que tu pourrais ensuite analyser […] afin de résoudre les éventuels problèmes de calage. »

Le prof joue sans faute : toute faute signalée est une erreur de l'outil. Le but est de pouvoir rejouer chacune de ses séances dans le moteur, exactement comme en direct, puis de corriger le moteur et de voir le verdict changer.

## Fait

- **Moteur** (API 0.8.0 inchangée en version, nouveaux points d'entrée) :
  - `gt_record_start_time` : l'horloge moteur du premier échantillon de la prise. Un événement se place sur la prise par `time_s - début`. Le fil audio la note à son premier bloc enregistré (un atomique, ni allocation ni verrou).
  - **Événement `GT_EVENT_TRANSPORT` (9)** : chaque commande de transport appliquée (lecture, pause, déplacement, tempo, boucle), émise au début du bloc qui l'applique, avec ses valeurs.
    - Le transport garde les commandes appliquées par le dernier `advance()` (32 au plus par bloc, dans un tableau fixe).
    - Ces événements passent tels quels, sans position de morceau tamponnée.
- **Outil `replay_session <dossier>`** (`engine/tools/replay_session.cpp`) :
  - découpe la prise en blocs de la taille du tampon de l'interface ;
  - réapplique chaque commande avant le bloc où elle l'a été en direct, ainsi que les options changées en cours de séance ;
  - règle la latence, les tolérances, le mode attente et la fréquence la plus basse comme en direct ;
  - compare ses verdicts à ceux du direct, dans l'ordre, sur la note, le résultat et l'écart à moins de 1 ms.
  - Code de sortie : 0 si tout est identique, 1 sinon. `--all` affiche aussi les notes entendues, en direct et au rejeu.
- **Appli, `ContributorRecorder`** (`App/Services`) :
  - **Début de séance** (Lecture depuis le début ou depuis la boucle) : il démarre la prise de la guitare brute, 15 min au plus, avec un tampon alloué d'avance d'environ 11,5 Mo par minute.
  - **Pré-prise de 0,3 s** : en mode contributeur, la lecture part 0,3 s après le début de la prise. Au rejeu, le détecteur s'installe ainsi sur ce qui sonne déjà, sans le juger, comme en direct. Sans ce délai, une corde qui sonne au départ donnait une fausse note fantôme au rejeu (vu à l'essai, voir « Testé »).
  - **Pendant la séance**, il garde les événements NoteOn, NoteOff, Onset, Position, Click, Evaluation et Transport, dans l'ordre reçu : l'évaluation d'une note oubliée n'a pas d'heure propre. Les options changées en cours de route (mode attente, précision) sont notées à leur place.
  - **Fin de séance** (bilan, fin du morceau, retour au début, autre morceau, fermeture), il écrit un dossier `%APPDATA%\GuitarTeacher\contributeur\<date-heure>` :
    - `prise.wav` ;
    - `attendus.csv` : les notes envoyées au moteur, après « Sans capo », au format de `replay_wait` ;
    - `evenements.csv` : les événements, en secondes de prise ;
    - `rejeu.txt` : tampon, fréquence, tolérances, mode attente, latence calibrée, fréquence la plus basse ;
    - `seance.json` : versions, interface, réglages, score et fautes par mesure ;
    - `morceau.<ext>`.
  - **Rien de personnel :** aucun chemin, aucun nom d'utilisateur ; des noms de dossier en ASCII.
  - **Tri :** une séance où rien n'a été joué n'est pas gardée. Une séance sans faute garde son journal, sans prise. Au-delà de 2 Go en attente, les nouvelles séances ne gardent que leur journal.
  - **Export :** un zip `GuitarTeacher-contributeur-<date>.zip` sur le Bureau. Les séances partent ensuite dans `contributeur\envoye`.
  - Si « S'enregistrer » ou l'écran Enregistrer tient déjà l'enregistreur, la séance n'est pas enregistrée. Inversement, « S'enregistrer » pendant une séance du mode contributeur répond « Le mode contributeur enregistre déjà cette séance. ».
- **Réglage** `Contributor.Enabled` dans `settings.json` : tant qu'il n'a jamais été choisi, il est actif dans une copie installée (dossier `premier-demarrage` présent) et coupé en développement.
- **Écran Audio** : case « Mode contributeur », nombre de séances à envoyer, bouton « Exporter pour le développeur… » (qui ouvre l'Explorateur sur le zip). Une pastille « Contributeur » s'affiche dans l'en-tête quand le mode est actif.
- **`tools/contributeur.ps1 -Zip <zip>`** : décompresse, résume chaque séance (morceau, tempo, mode, latence, fautes par mesure), puis lance `replay_session`. Il est cité dans `CLAUDE.md`.
- **Documentation :**
  - mode opératoire, chapitre 11 réécrit autour du mode contributeur : ce qui est enregistré, le tri, l'export, la remise sur la clé ;
  - mentions aux chapitres 3, 4, 7 et 13, et au dépannage ;
  - LISEZ-MOI ; section lot 17 de `a-tester-avec-la-guitare.md`.
- `CLAUDE.md` : matériel de développement mis à jour (Focusrite Scarlett Solo depuis le 17/12).

## Testé

- **Moteur :** 79 tests verts. Nouveaux tests :
  - l'heure du premier échantillon est celle du bloc où la prise commence, et elle reste lisible après l'arrêt ;
  - les quatre commandes d'un bloc donnent quatre événements Transport à son début, avec leurs valeurs, et un bloc sans commande n'en donne aucun.
- **Appli :** 257 tests verts. `ContributorTests` (5) :
  - séance avec faute : prise gardée, attendus au bon format, journal calé sur la prise sans les événements de l'accordeur, `rejeu.txt`, manifeste sans chemin du poste ;
  - séance sans faute : journal seul ; séance vide : rien ;
  - mode coupé, ou enregistreur déjà pris : rien ;
  - export : zip de deux séances, puis mise de côté, et rien au second export ;
  - réglage actif d'office dans une copie installée, choix gardé.
- **De bout en bout, appli et moteur réels** (Focusrite ouverte, scénario de fautes en entrée simulée), séance puis `replay_session` :
  - **mode attente : 9 verdicts sur 9 identiques ;**
  - **mode normal : 17 sur 17** (fausses notes, oubliées, en trop, écarts au dixième de ms près).
  - Premier essai, sans pré-prise : tout identique, mais un verdict fantôme en tête au rejeu. L'entrée simulée jouait déjà avant la prise, ce qui a conduit à la pré-prise de 0,3 s.
  - Second écart corrigé : le journal était trié par heure, ce qui faisait remonter les notes oubliées (sans heure propre). Il garde désormais l'ordre reçu.
- **Export par le bouton** (automatisation d'interface) : zip sur le Bureau, avec ses 6 fichiers (la prise de 1,04 Mo y pèse 0,66 Mo). La séance est passée dans `envoye` et le compteur est revenu à zéro. `tools/contributeur.ps1` sur ce zip : « rejeu identique au direct ».
- **Mise en page de l'écran Audio** vérifiée par capture : le panneau tient sans rogner la carte Effet.
- **Données de l'utilisateur :**
  - mode attente et mode contributeur remis comme avant (contributeur coupé sur le poste de développement) ;
  - dossier `contributeur` et zip d'essai supprimés ;
  - restent dans l'historique trois séances d'essai sur « Scénario de fautes », un morceau de test.

## Essai final sur poste vierge et fermeture bornée

- **Windows Sandbox, installateur 0.17.0** (un seul essai, annoncé à l'utilisateur) :
  - fenêtre affichée en 3 s, avec les 9 morceaux de test dans la bibliothèque et la pastille « Contributeur » (mode actif d'office) ;
  - l'en-tête affiche « Recherche des périphériques audio… » : le recensement reste bloqué par la carte son redirigée de la sandbox, mais il ne bloque plus la fenêtre (lot 16).
- **Défaut trouvé :** dans ce cas, la fermeture ne se terminait pas, car l'arrêt du moteur attend le fil de messages JUCE bloqué. Le processus restant aurait tenu le verrou d'instance unique.
  - **Correctif** (`App.axaml.cs`) : la libération des plugins et du moteur a 10 s. Au-delà, le processus se termine (les séances et les réglages sont déjà écrits).
  - Cela couvre aussi la fermeture bloquée avec Kontakt et Guitar Rig vue le 12/12 (LOT-14).
  - Fermeture normale vérifiée ensuite : 0,9 s, Guitar Rig chargé. Le cas bloqué n'a pas été rejoué en sandbox.

## Dépendances ajoutées

- Aucune. Le zip vient de `System.IO.Compression` (.NET). Le rejeu réutilise `gt_core`.

## Reste à faire

- **Une vraie prise à la guitare** (voir `a-tester-avec-la-guitare.md`, lot 17) : vérifier « rejeu identique » avec Guitar Rig chargé et un vrai jeu.
- **Changement de pilote ou de tampon pendant une séance :** non prévu. Le rejeu suppose un tampon constant, ce qui est le cas en ASIO.
- **Options changées en cours de séance :** elles sont rejouées à l'heure du dernier événement reçu, pas au bloc près. C'est rare : une séance commence en général après les réglages.
- **Mémoire :** 15 min de prise réservent environ 170 Mo pendant la séance.
- **Le calage lui-même :** c'est l'objet des zips à venir. Pour chaque faute « décalée » à tort, rejouer, puis comparer l'attaque entendue, l'écart et la latence calibrée.
