# Lot 28 — Le grattage (strumming)

Demandé le 20/12/2026 : lire, montrer et juger les accords grattés. L'utilisateur voit trois phases :
1. une démonstration du motif ;
2. le rythme seul, cordes étouffées ;
3. le jeu réel sur la tablature.

Pour la phase 2, il veut un **écran dédié**, avec :
- le motif entier en grosses flèches ;
- le tempo réglable ;
- l'écoute du motif ;
- des flèches qui passent au vert, à l'orange ou au rouge selon le moment du coup.

Partition de référence fournie : *Sweet Home Alabama* (privée, dans `prive/strumming/`, hors git).

## Fait

### Lecture de la partition (`EventListBuilder`, `Song.cs`)
- **Sens des coups** : flags `StrumDown` et `StrumUp` sur l'événement attendu. Deux écritures sont lues, en Guitar Pro comme en alphaTex :
  - les **flèches de grattage** (« brush » : `{bd}`, `{bu}`) ;
  - les **coups de médiator** (« pick stroke » : `{sd}` ⊓, `{su}` V).

  La partition de *Sweet Home Alabama* utilise les signes ⊓ et V, pas des flèches.
- **Coup étouffé** : un temps dont toutes les notes sont des notes mortes (`x`) devient un événement `MutedStrum` **sans note**. Il n'a pas de hauteur à vérifier, seulement une attaque.
- `ExpectedEvent.IsStrum` : un coup étouffé, ou un accord d'au moins deux notes avec un sens écrit.
- Les noms d'accords (`\chord`, `{ch "G"}`) existaient déjà : alphaTab les dessine au-dessus de la portée.
- **Affichage** : alphaTab dessine déjà les ⊓ et V au-dessus de la tablature, les flèches de grattage et les croix des notes mortes. Rien à activer : le rendu est vérifié sur capture.
- **Non géré** :
  - les barres obliques de rythme (« slashes ») sans cases. Le prompt demande d'écrire à leur place les notes de l'accord, prises sur son diagramme ;
  - les arpèges écrits avec `{ad}`/`{au}`, qui restent de simples accords.

### Moteur
- **Bits de techniques** (`gt_engine.h`) :
  - bit 4 : coup étouffé (`note_count` 0) ;
  - bit 5 : coup vers le bas ;
  - bit 6 : coup vers le haut.
- **Accord gratté** (`Evaluator::processChords`) :
  - Il est juste quand l'attaque tombe à temps et que la plupart de ses cordes sonnent. Dans un grattage, une corde ratée n'est pas une faute (« la majorité des cordes suffit »).
  - La majorité se compte sur les notes que l'analyse d'accord peut vérifier, celles dont un partiel n'appartient qu'à elles : moins de la moitié manquantes.
  - Pour un accord plaqué ou arpégé (sans sens écrit), le jugement du lot 7 ne change pas : il manque une note, c'est « accord incomplet ».
  - Si trop de cordes manquent, l'accord reste « accord incomplet ». Si la plupart des notes entendues sont étrangères, c'est « mauvais accord » (WRONG_NOTE, nommé ainsi pour un accord).
- **Coup étouffé** (`Evaluator::onStroke`) :
  - Il est jugé sur l'attaque seule (onset), sans hauteur : CORRECT, TIMING ou MISSED.
  - Les attaques à moins de 60 ms l'une de l'autre forment un seul coup : les cordes d'un même grattage.
- **Mode « rythme seul »** (`gt_set_rhythm_only`) :
  - Chaque événement est jugé sur son attaque seule, quelles que soient ses notes.
  - Une attaque sans événement proche est un coup en trop (EXTRA).
  - Les NoteOn et l'analyse d'accord sont ignorés.
  - Ce mode sert à l'écran Rythme.
- **Voix guide** (`Guide`) :
  - Un coup vers le haut est égrené de l'aigu vers le grave.
  - Un coup étouffé joue un bref clic sur trois cordes graves : 50 ms, sans note tenue.
  - Avec une sortie MIDI, le clic est omis : un instrument n'a pas de corde étouffée.
- Thread audio inchangé dans ses règles : aucune allocation, aucun verrou. Le mode rythme seul est un `std::atomic<bool>`.

### Le sens du coup : affiché, pas évalué
Il est estimé dans `strum_direction.cpp`, une étude hors ligne qui n'est pas utilisée en direct.

**Méthode** : pour chaque corde de l'accord, l'enveloppe de son fondamental et de son 2ᵉ harmonique est obtenue par démodulation complexe. On en tire le moment d'arrivée, puis la corrélation entre ce moment et la hauteur de la corde. Le verdict n'est « sûr » que si l'écart total atteint 4 ms et que |r| ≥ 0,6.

**Résultats** :

| Test | Juste | Incertain | Faux |
|---|---|---|---|
| Synthétique (5 accords × 5 vitesses × 2 sens) | 36 / 50 | 14 | 0 |
| Réel (`accord-re-repete.wav`, 19 coups de ré vers le bas) | 7 « bas » | 12 | 0 « haut » |

Six cas sur dix restent incertains sur une vraie guitare : les cordes d'un grattage démarrent à quelques millisecondes d'écart, et leurs partiels se mêlent.

**Choix** : le sens est affiché (flèches, texte de l'événement), il n'est pas jugé. Le dire faux une fois sur dix, ou ne rien dire six fois sur dix, enseignerait mal. L'écran Rythme et l'aide le disent.

### Écran « Travailler le rythme » (phases 1 et 2)
- **Accès** :
  - bouton « Travailler le rythme » sur l'écran Morceau, visible quand le morceau contient du grattage ;
  - onglet caché `rhythm` (`--tab rhythm`, aide `aide/rythme.html`).

  Il n'est pas dans le rail : sans morceau, l'écran n'a rien à montrer.
- **Motif** (`StrumPattern.FromSong`) :
  - les mesures grattées du passage : la boucle si elle est active, sinon les premières mesures grattées ;
  - réduites au plus petit groupe de 1, 2 ou 4 mesures qui se répète ;
  - la comparaison porte sur la place des coups, leur sens et leur étouffement, pas sur l'accord. G | C | D | G sur le même rythme donne donc un motif d'une mesure.
- **Grille** :
  - une rangée par mesure, en croches, ou en doubles croches quand un coup tombe entre deux croches ;
  - comptée « 1 & 2 & », ou « 1 e & a » en doubles ;
  - grosses flèches ↓ ↑, un « x » sous la flèche d'un coup étouffé ;
  - la case du coup joué s'encadre.
- **Tempo** :
  - curseur et boutons − / + (pas de 4 BPM), de 40 % à 150 % du tempo du morceau ;
  - indépendant du morceau ;
  - appliqué en direct par le ratio de tempo du transport.
- **« Écouter le motif » (phase 1)** :
  - La voix guide du moteur joue le motif en boucle, avec le métronome si la case est cochée.
  - Rien n'est jugé.
  - C'est la démonstration voulue par l'utilisateur. Le « Écouter le morceau » du lot 26, s'il arrive, reste une autre fonction, sans doublon : lui joue le morceau entier.
- **« Jouer cordes étouffées » (phase 2)** :
  - une mesure de décompte, puis le moteur en mode rythme seul ;
  - chaque verdict colore sa flèche :
    - **vert** : dans la tolérance de l'écran Morceau (Débutant 120 ms, Normal 80, Exigeant 50) ;
    - **orange** : au-delà, jusqu'au double de la tolérance (80 à 160 ms en Normal). À 90 BPM, une double croche dure 167 ms : jusque-là, le coup reste reconnaissable mais on l'entend traîner ou presser. Au-delà, il tombe sur la double croche voisine ;
    - **rouge** : plus loin, oublié ou coup en trop.
- **Tours** (`RhythmRounds`) :
  - Les tours sont posés bout à bout dans le moteur (environ 5 minutes, de 8 à 400 tours), au lieu de boucler le transport sur un seul. Sans cela, un coup un peu en avance sur le premier temps tomberait avant la fin de la boucle, où son événement n'attend pas encore.
  - L'identifiant de chaque coup est `tour × coups + rang`. Le tour se lit donc sans ambiguïté, même quand le verdict « oublié » du dernier coup arrive après le début du tour suivant ; ce verdict tardif ne change plus rien.
  - Quand tous les tours posés sont joués, le transport revient au début : l'écran s'arrête.
- **Bilan** :
  - « Dernier tour : 7 coups sur 8 au bon moment, 1 un peu décalé, 1 coup en trop » ;
  - la tendance des 5 derniers tours (« 8/8 · 7/8 · 8/8 ») ;
  - après **3 tours d'affilée tout en vert**, un encadré « Rythme acquis » et le bouton « Jouer sur la tablature » (phase 3) ;
  - changer le tempo remet le compte à zéro.
- **Moteur** :
  - L'écran emprunte le moteur à l'écran Morceau (`LendEngine`, comme Enregistrer) le temps de l'écoute ou du jeu.
  - Quitter l'écran arrête tout et rend le moteur.

### Écran Morceau (ajouts, sans toucher au reste)
- Textes de verdict : « mauvais accord » (accord dont les notes sont étrangères) et « coup étouffé oublié ».
- Description de l'événement : « Coup étouffé », « · coup vers le bas / haut ». Les techniques montrent ↓ / ↑.
- Bouton « Travailler le rythme », dans `SongViewModel.Strum.cs` (fichier partiel nouveau).

### Transcription par Claude (« Convertir », MCP)
- `TranscriptionPrompt.md` : coups ⊓ V → `{sd}` `{su}`, flèches → `{bd}` `{bu}`, coup étouffé → notes mortes sur les cordes frappées, barres obliques → notes de l'accord, accord gratté et nom ensemble (`{ch "D" sd}`).
- `Conventions.md` (MCP) : les mêmes syntaxes dans le tableau.
- **Essai** : j'ai joué le rôle de l'IA sur les deux premières mesures de *Sweet Home Alabama* (ré, do add9, sol ; croche, double, double ; ⊓ ⊓ V).
  - Le fichier `prive/strumming/sweet-home-alabama-intro.tex` est hors git.
  - Il se charge (192 coups lus avec leur sens), alphaTab dessine les ⊓ V et les noms d'accords.
  - L'écran Rythme montre le motif « 1 & a 2 & a 3 & a 4 & a » en doubles croches.

### Textes et aide
- 35 clés `Strum_…` et `Main_Rythme` dans les quatre langues.
- Aide :
  - nouvelle page `aide/rythme.html` (« Travailler le rythme », groupe Jouer) ;
  - section « Les accords grattés » dans `aide/fautes.html` ;
  - traduites par `tools/site-langues` ;
  - lien dans la navigation de toutes les pages.
- `HelpLinks` : l'écran `rhythm` ouvre `rythme.html`.

### Options de débogage
- `--rhythm` ouvre l'écran Rythme sur le morceau de `--open-song`.
- `--demo-listen` montre l'écran en écoute.
- `--demo-rhythm` montre deux tours de verdicts inventés.

## Testé
- **Moteur, `[strum]`** : 7 cas, 49 vérifications, sur des grattages synthétisés dans le test (cordes égrenées de 6 à 15 ms, bas et haut, bruit de fond) :
  - grattages bas, haut et avec une corde manquante : justes ;
  - le même accord plaqué sans une corde : « incomplet » ;
  - un grattage de 2 cordes sur 6 : pas juste ; un ré joué sur un mi mineur écrit : « mauvais accord » ;
  - coups étouffés à temps, 150 ms en retard (TIMING), absents (MISSED), puis un accord réel juste ;
  - mode rythme seul : 5 coups justes, un coup en trop compté EXTRA ;
  - unité de l'évaluateur : deux attaques à 30 ms forment un seul coup, les NoteOn sont ignorés ;
  - étude du sens : synthétique, puis réel (affiché seulement).
- **Moteur complet** : 86 cas, 1 174 vérifications, verts (lot 7 compris).
- **Appli, `StrumTests`** : 27 tests.
  - Lecture : ⊓ V, flèches, coup étouffé sans note, note seule non grattée ; la même partition écrite en Guitar Pro 7 par alphaTab (`Gp7Exporter`) et relue donne les mêmes coups. Aucun fichier .gp gratté venu d'ailleurs n'a été essayé.
  - Motif : 2 mesures répétées, 1 mesure, aucun, compte « 1 e & a ».
  - Couleurs aux bornes (80 / 81 / 160 / 161 ms, oublié) ; tours, y compris le verdict tardif d'un tour fini ; 3 tours verts ; remise à zéro.
  - Écran :
    - grille, flèches et coup étouffé ;
    - « Jouer » emprunte le moteur, passe en rythme seul, pose les tours bout à bout avec les bons identifiants, règle tempo, boucle et décompte, puis rend le moteur à l'arrêt ;
    - changement de tempo en direct ;
    - écoute sans jugement ;
    - message sans audio ;
    - couleurs, bilan et tendance ;
    - proposition de passer à la tablature ;
    - case courante d'un tour à l'autre ;
    - arrêt quand tous les tours posés sont joués ;
    - retour à l'écran Morceau : avec un vrai `SongViewModel`, ses événements, son tempo (80 %), sa boucle et sa voix guide reviennent au moteur, et le mode rythme seul est coupé.
- **Appli complète** : `.\build.ps1` vert.
- **Captures**, exe Debug lancé par moi avec `GUITAR_TEACHER_DATA` sur un dossier temporaire, fermé par son PID :
  - écran Morceau avec l'exercice `assets/tabs/grattage.tex` (⊓ V, croix, noms d'accords, bouton « Travailler le rythme ») ;
  - écran Rythme vide, en écoute et coloré, en français et en anglais ;
  - les deux mesures de *Sweet Home Alabama* (capture privée, hors git).

## Limites connues
- **Mauvais accord** : un mi mineur écrit et un ré joué donnent bien « mauvais accord » (2 notes vérifiables manquantes sur 3, test synthétique). Mais le contrôle d'accord du lot 7 cherche, pour chaque note attendue, ses propres partiels jusqu'au 6ᵉ. Un autre accord qui partage ces partiels passe pour juste : un do écrit et un mi joué sont jugés justes, aucune note vérifiable du do ne manque.
- **Accord gratté partiel** : sur un sol, les cordes graves seules (sol2 et si2) passent pour l'accord entier, car sol3, sol4 et si3 sont leurs partiels. Le test vérifie un grattage des deux cordes aiguës.
- **Coup étouffé pendant qu'un accord sonne** : l'attaque d'un coup étouffé se voit moins sur un accord qui résonne encore. À vérifier à la guitare.
- **Sens du coup** : non évalué (voir plus haut).
- **Une seule voix** : le grattage est lu sur la première voix de la piste, comme le reste.

## Reste à faire
- Vérifier à la guitare : voir `docs/a-tester-avec-la-guitare.md`, section du lot 28.
- Si les coups étouffés réels passent mal, ajuster le regroupement des attaques (60 ms) ou le seuil d'attaque.
- Plus tard, peut-être :
  - un « mauvais accord » plus sûr, en comparant les accords candidats et pas seulement l'accord attendu ;
  - le sens du coup, par une analyse plus fine (attaque par corde sur capteur hexaphonique, hors de portée ici).
