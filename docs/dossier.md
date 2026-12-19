# Outil guitare — dossier de programmation Claude Code

Copie du Claude Doc « Outil guitare — dossier de programmation Claude Code », version du 28/11/2026 : https://claude.ai/artifact/3DjFBmXPoUksDWjENPEPVy

Écarts volontaires avec le Claude Doc :
- Nommage : le dépôt garde le nom `guitar-teacher` et la solution `GuitarTeacher.sln` (décision du 28/11/2026). Le Claude Doc écrit `guitar-tutor` / `GuitarTutor.sln`.
- Avalonia 12 au lieu de 11 (décision du 28/11/2026, repli sur 11 possible en cas de blocage).
- Le schéma d'architecture est retranscrit en texte.

## Contexte et objectifs

On construit un outil Windows d'apprentissage de la guitare en mode tutoriel : il affiche la tablature et le manche, écoute la guitare et signale chaque faute, de note ou de rythme.

- **Usage** : projet strictement personnel, non distribué. Pas de contrainte de licence ; Guitar Rig est utilisé avec la licence de l'utilisateur.
- **Contenu** : en priorité les tablatures PDF fournies par le professeur (portée + tablature), puis les fichiers Guitar Pro.
- **Matériel** : câble Rocksmith pour le premier développement ; passage ultérieur possible sur une interface à pilote ASIO natif (Behringer UMC202HD ou UMC204HD), sans changement de code.
- **Méthode** : livraison incrémentale. Chaque lot produit un exécutable qui marche et se teste avec la guitare branchée.

**Hors périmètre v1** : identification de la corde jouée (une note à l'unisson est validée quelle que soit la corde), multi-utilisateur, mobile, distribution.

## Architecture

Un moteur C++ fait tout le temps réel ; l'application .NET ne fait qu'afficher et piloter.

```
Guitare ──► Interface audio ──────────────────────────────► Casque
                 │                                            ▲
                 │ signal d'entrée copié en deux              │ sortie audio
┌────────────────┼────────────────────────────────────────────┼──────┐
│ Moteur C++ · DLL JUCE · temps réel                          │      │
│                ├──────────────────────┐                     │      │
│                ▼                      ▼                     │      │
│   Détection · signal brut      Guitar Rig · VST3 ───────────┘      │
│                │                                                   │
│                ▼                                                   │
│   Évaluation vs tablature                                          │
└────────────────┼──────────────────────▲────────────────────────────┘
                 │ événements           │ commandes · API C
┌────────────────▼──────────────────────┼────────────────────────────┐
│ Application .NET 10 · Avalonia                                     │
│   Écran de jeu            Morceaux et imports       Historique     │
│   (tablature + manche)    (Guitar Pro, alphaTex,    SQLite         │
│                            PDF)                     (séances et    │
│                                                      fautes)       │
└────────────────────────────────────────────────────────────────────┘
```

Le signal d'entrée est copié en deux : la détection lit toujours le son brut, Guitar Rig ne produit que le son écouté. Entrée et sortie passent par la même interface et un seul pilote, et Guitar Rig tourne dans le moteur, jamais en application séparée.

## Stack, dépôt et règles pour Claude Code

Deux langages, un seul dépôt : C++20 pour tout ce qui est temps réel, C# .NET 10 pour tout le reste.

| Couche | Techno | Rôle |
| --- | --- | --- |
| Moteur audio | C++20, JUCE 8, CMake | ASIO/WASAPI, hôte VST3, détection, horloge |
| Pont | API C (`extern "C"`), P/Invoke | Commandes et file d'événements |
| Application | C# .NET 10, Avalonia 12, MVVM (CommunityToolkit.Mvvm) | Écrans, manche, séances, bilans |
| Tablature | alphaTab (rendu WebView ou export SVG) + parseur alphaTex | Affichage et import |
| Données | SQLite (Microsoft.Data.Sqlite) | Morceaux, séances, fautes |
| Tests | Catch2 (C++), xUnit (C#) | Tests unitaires et tests sur fichiers WAV |

**Arborescence**

```
guitar-teacher/
  CLAUDE.md              règles ci-dessous, lues à chaque session
  docs/                  ce dossier + un fichier par lot
  engine/                C++ : CMakeLists.txt, src/, include/gt_engine.h, tests/
  app/                   C# : GuitarTeacher.sln, App/, Core/, Interop/, Tests/
  assets/test-audio/     enregistrements WAV de référence (notes, accords, erreurs)
  assets/tabs/           tablatures d'exemple (.gp, .tex, .pdf)
```

**Règles à copier dans CLAUDE.md**

1. Un lot à la fois. Ne commence pas le lot suivant sans validation explicite.
2. Chaque lot se termine par : build vert, tests verts, notes de livraison dans `docs/lots/LOT-xx.md` (fait, testé, reste à faire).
3. Le thread audio ne fait jamais d'allocation, de verrou, d'entrée-sortie ni d'appel vers .NET. Communication par files sans verrou (`juce::AbstractFifo`).
4. Le C# ne touche jamais au flux audio en temps réel. Il envoie des commandes et lit des événements.
5. La détection travaille toujours sur le signal brut, avant Guitar Rig.
6. Toute logique de détection est testée sur les WAV de `assets/test-audio/`, sans matériel.
7. Aucune dépendance nouvelle sans la justifier dans les notes de lot.
8. Code et commentaires en anglais, documentation en français.

## Lots à livrer

Onze lots, chacun utilisable seul : on a un accordeur dès le lot 2, un lecteur de tablature au lot 4 et un vrai tutoriel au lot 6.

| Lot | Contenu | Critères d'acceptation | Statut |
| --- | --- | --- | --- |
| 0 — Socle | Dépôt, CMake + JUCE en DLL, solution Avalonia, P/Invoke `gt_version()`, CLAUDE.md | Un seul script build le moteur et l'appli ; la fenêtre affiche la version du moteur | À faire |
| 1 — Entrées-sorties audio | Liste des périphériques, entrée et sortie choisies séparément (ASIO, WASAPI exclusif), passage direct entrée → sortie, vumètre | Guitare entendue au casque via le câble Rocksmith ; latence aller-retour affichée ; choix mémorisé | À faire |
| 2 — Détection de notes | YIN ou McLeod + détection d'attaque, événements `NoteOn` (hauteur, cents, horodatage), écran accordeur | 95 % des notes justes reconnues sur les WAV de test, de E2 à E6 ; aucune erreur d'octave sur les cordes graves du jeu de test | À faire |
| 3 — Morceaux et tablature | Modèle de morceau, import Guitar Pro et alphaTex, conversion en liste d'événements, affichage alphaTab | Un fichier .gp et un .tex d'exemple s'affichent ; la liste d'événements est testée | À faire |
| 4 — Écran de jeu | Tablature avec curseur, manche horizontal (accord en cours plein, suivant en transparence), lecture, pause, tempo de 40 à 150 %, boucle A-B | 60 images/s sur le manche ; curseur et manche synchronisés sur tout un morceau | À faire |
| 5 — Calibration et métronome | Assistant de calibration (jouer sur des clics), compensation de latence, métronome et décompte | Après calibration, écart moyen mesuré inférieur à 20 ms sur 16 clics (10 ms à l'origine, assoupli le 28/11/2026 : un humain ne rejoue pas son propre placement à 10 ms près d'un essai à l'autre) | À faire |
| 6 — Évaluation et fautes | Appariement joué / attendu, tolérances réglables, typologie des fautes, couleurs et flèches sur le manche, mode attente | Les cinq types de fautes sont détectés sur des WAV scénarisés ; le mode attente bloque jusqu'à la bonne note | À faire |
| 7 — Accords | Détection polyphonique par comparaison à l'attendu (chroma ou spectre), accord incomplet | 90 % des accords ouverts courants validés ; une corde manquante est signalée | À faire |
| 8 — Guitar Rig | Hôte VST3 dans le moteur, chargement et sauvegarde de l'état du plugin, éditeur dans une fenêtre JUCE, preset associé à chaque morceau ou exercice | Son traité au casque sans craquement ; la détection reste identique avec ou sans saturation | À faire |
| 9 — Bilans et historique | Enregistrement SQLite des séances et fautes, bilan de fin de séance, passages les plus ratés, progression par morceau | Bilan affiché en fin de séance ; historique consultable par morceau | À faire |
| 10 — Import PDF du prof | Rendu des pages en image, conversion par modèle de vision en alphaTex, écran de correction côte à côte PDF / rendu | Une page partition + tablature du prof est convertie, corrigée et jouable | À faire |

## API du moteur et modèle de données

L'API C est volontairement petite : des commandes vers le moteur, une file d'événements lue par .NET toutes les 10 ms environ.

```c
// gt_engine.h — première version, à compléter lot par lot
int  gt_init(void);
void gt_shutdown(void);
int  gt_list_devices(char* json_out, int size);           // types et noms, JSON
int  gt_open_audio(const char* in_dev, const char* out_dev,
                   int sample_rate, int buffer_size);
int  gt_get_latency_ms(float* in_ms, float* out_ms);
void gt_set_monitoring(int on);
int  gt_load_expected(const GtExpectedEvent* events, int count); // morceau en cours
void gt_transport(int cmd, double position_s, float tempo_ratio);
void gt_set_tolerances(float timing_ms, float pitch_cents);
int  gt_poll_events(GtEvent* out, int max);              // non bloquant
int  gt_plugin_load(const char* vst3_path);
int  gt_plugin_get_state(void* buf, int size);
int  gt_plugin_set_state(const void* buf, int size);
void gt_plugin_show_editor(int show);
```

**Événements renvoyés par le moteur**

| Événement | Champs | Lot |
| --- | --- | --- |
| `NoteOn` | horodatage, fréquence, n° MIDI, écart en cents, niveau | 2 |
| `NoteOff` | horodatage, n° MIDI | 2 |
| `ChordDetected` | horodatage, notes présentes, score | 7 |
| `Evaluation` | id de l'événement attendu, résultat, type de faute, écart en ms et en cents | 6 |
| `Position` | position de lecture, tempo | 4 |
| `Level` | crête entrée et sortie | 1 |

**Événement attendu (issu de la tablature)** : id, temps en secondes, durée, liste de notes (corde, case, n° MIDI), technique (bend, slide, hammer, palm mute).

**Base SQLite** : `songs` (titre, source, chemin, preset Guitar Rig), `sessions` (morceau, date, tempo, score), `faults` (séance, id d'événement, type, écart). La tablature elle-même reste stockée en fichier .gp ou .tex.

## Fautes et règles d'évaluation

Chaque note attendue ouvre une fenêtre de tolérance ; ce qui est joué dedans est apparié à la note attendue la plus proche, puis classé.

| Faute | Règle de détection | Affichage sur le manche |
| --- | --- | --- |
| Juste | Bonne hauteur (± 30 cents) dans la fenêtre (± 80 ms) | Vert |
| Fausse note | Attaque dans la fenêtre, hauteur différente | Rouge, avec la note jouée en contour |
| Décalage rythmique | Bonne hauteur, écart entre 80 et 250 ms | Orange, flèche ← en avance ou → en retard, écart en ms |
| Note oubliée | Rien d'apparié à la fin de la fenêtre élargie | Gris barré |
| Note en trop | Attaque sans note attendue à moins de 250 ms | Point rouge hors de la grille |
| Accord incomplet | Au moins une note de l'accord absente | Cordes manquantes en rouge |

**Règles complémentaires**

- **Unisson** : une note est validée quelle que soit la corde, la tablature indique la position.
- **Octave** : une erreur d'exactement une octave sur une note isolée est considérée comme une erreur de détection. On la confirme sur 3 trames avant de la compter.
- **Mode attente** : la lecture s'arrête sur chaque note jusqu'à ce qu'elle soit juste ; seules les fausses notes comptent.
- **Réglages** : les tolérances de temps et de justesse sont modifiables, avec trois profils : débutant, normal, exigeant.

## Risques, points ouverts et mode d'emploi

**Risques**

| Risque | Lot | Parade |
| --- | --- | --- |
| Latence du câble Rocksmith sans ASIO natif | 1 | WASAPI exclusif ou ASIO4ALL ; mesure dès le lot 1 ; bascule sur UMC202HD si besoin |
| Deux périphériques, deux horloges (câble en entrée, carte du PC en sortie) | 1 | Monitoring coupé si craquements ; l'évaluation ne dépend que de l'entrée |
| Erreurs d'octave de l'algorithme | 2 | Jeu de WAV dédié, confirmation sur plusieurs trames |
| Accords difficiles à valider | 7 | Comparaison à l'attendu, pas de transcription libre |
| Hébergement VST3 de Guitar Rig | 8 | Lot isolé et tardif ; l'appli marche sans lui |
| Qualité de conversion des PDF | 10 | Écran de correction obligatoire ; demander d'abord les fichiers sources au prof |

**Points ouverts**

- Rendu alphaTab dans Avalonia : WebView ou export SVG. À trancher au lot 3.
- Modèle de vision du lot 10 : Claude (`claude-opus-5-5`), appelé par un routeur compatible OpenAI configuré par l'utilisateur (décision de l'utilisateur du 29/11/2026) ; l'API Anthropic directe reste possible (voir `docs/lots/LOT-10.md`).
- Logiciel utilisé par le prof pour ses tablatures : Guitar Pro, d'après le PDF « Empty Promises » (polices GPBravura). Lui demander les fichiers .gp.

**Mode d'emploi avec Claude Code**

1. Exporter ce dossier en Markdown dans `docs/dossier.md` et créer `CLAUDE.md` avec les règles de la section Stack.
2. Enregistrer les WAV de test avant le lot 2 : chaque corde à vide, une gamme, quelques accords, des notes volontairement fausses ou décalées.
3. Lancer chaque lot en mode plan : « Lis docs/dossier.md, propose le plan du lot N, attends ma validation. »
4. Valider le plan, laisser implémenter, puis tester soi-même avec la guitare.
5. Mettre le statut du lot à jour ici et committer les notes de livraison avant de passer au suivant.
