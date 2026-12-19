# Lot 2 — Détection de notes

Statut : livré le 28/11/2026 sur des enregistrements synthétiques. Reste la validation sur de vrais enregistrements de la guitare (voir `docs/a-tester-avec-la-guitare.md`).

## Fait

- **Détecteur monophonique** (`engine/src/note_detector.*`), dans le fil audio, sans allocation :
  - sous-échantillonnage vers 22 à 24 kHz, derrière un filtre anti-repliement de Butterworth d'ordre 4 ;
  - hauteur par YIN toutes les 4 ms, fenêtre de 46 ms, de 70 à 1 400 Hz (de D2 à E6, avec de la marge) ;
  - affinage sur la fondamentale seule : les harmoniques d'une corde sont un peu trop aigus et tiraient la mesure jusqu'à 10 cents trop haut sur les graves ;
  - attaques : montée d'énergie sur 16 ms par rapport aux 16 ms précédentes, et dans les aigus pour le bruit du médiator, confirmée par une montée globale ;
  - une note n'est annoncée qu'après 3 mesures concordantes (9 pour un saut d'une octave sans attaque) : c'est la règle d'octave du dossier ;
  - notes legato reconnues sans nouvelle attaque ; fin de note sur le seuil, sur une baisse de 40 dB ou après 150 ms sans hauteur.
- **Événements** : `NoteOn` horodaté à l'attaque (pas au moment de la reconnaissance), `NoteOff`, et `Pitch` environ 30 fois par seconde pour l'accordeur.
- **Entrée simulée** : `gt_simulate_input` rejoue un fichier WAV à la place de la guitare, avec la même horloge et la même détection. Elle est disponible dans l'onglet « Audio » (« Rejouer un fichier WAV… ») et par la ligne de commande `--simulate-input fichier.wav --tab tuner`.
- **Onglet « Accordeur »** : note (E2, Mi), aiguille de ±50 cents qui passe au vert sous 5 cents, fréquence, corde à vide la plus proche, liste des dernières notes reconnues.
- **Jeu de test synthétique** : `assets/test-audio/synth`, 6 fichiers, 130 notes, générés par `engine/tools/make_test_audio.cpp`.

## Testé

| Fichier | Notes trouvées | Erreurs d'octave | Notes en trop | Décalage max | Justesse (moyenne / max) |
| --- | --- | --- | --- | --- | --- |
| Gamme chromatique E2–E6 | 49/49 | 0 | 0 | 0 ms | 0,2 / 0,8 cent |
| Graves, fondamentale faible | 16/16 | 0 | 0 | 0 ms | 0,3 / 1,3 cent |
| Même note répétée (croches à 120) | 24/24 | 0 | 0 | 6 ms | 1,5 / 4,2 cents |
| Gamme rapide (doubles croches à 100) | 29/29 | 0 | 0 | 14 ms | 1,0 / 4,7 cents |
| Legato | 12/12 | 0 | 0 | 25 ms | non mesurée (voir limites) |
| Bruit seul | 0 attendue | — | 0 | — | — |

- Même résultat avec le signal 14 dB plus faible et des blocs de 1 024 échantillons.
- Hauteur de sons harmoniques purs, à 44,1 et 48 kHz : moins de 3 cents jusqu'à E5, moins de 5 cents jusqu'à E6.
- Coût : 4 % d'un cœur en Release.
- Vu à l'écran : la gamme chromatique rejouée dans l'appli fait défiler E2, F2, F#2… dans l'accordeur, avec le bon écart en cents.
- Tests : 21 C++ et 29 C#.

## Limites connues

- Les notes legato sont confirmées sur des fenêtres qui contiennent encore la note précédente : leur écart en cents dans le `NoteOn` est approximatif (jusqu'à 18 cents). Les événements `Pitch` donnent la valeur stable un instant après.
- Une note plus courte qu'environ 60 ms n'est pas reconnue (temps de confirmation).
- Le seuil de détection est fixé à –50 dBFS. Il faudra peut-être l'ajuster au niveau réel du câble Rocksmith.
- Le jeu synthétique est plus propre qu'une vraie guitare : le critère des 95 % reste à confirmer sur de vrais enregistrements.

## Dépendances ajoutées

Aucune.

## Après les essais à la guitare (28-29/11/2026)

- L'accordeur est juste sur les 6 cordes, conforme à un autre accordeur.
- Les notes aiguës sont reconnues à la bonne hauteur (`assets/tabs/notes-simples.tex`), mais quelques attaques en case 8 et plus passent sous le seuil : à régler avec de vrais enregistrements, pas au jugé.
- **Ajouté : enregistreur** dans l'onglet « Audio » (« Enregistrer la guitare »). Il enregistre la guitare brute, telle que la détection l'entend, avant tout effet, en WAV mono 16 bits à la fréquence du périphérique. Les prises vont dans `%APPDATA%\GuitarTeacher\enregistrements`. Le thread audio recopie dans une mémoire préparée à l'avance (10 minutes au plus) ; le fichier est écrit à l'arrêt. Testé dans le moteur, et dans l'appli en rejouant un fichier de test comme entrée : le signal est bien dans le WAV (le vrai câble a été vérifié pour le format seulement, la guitare étant muette à ce moment-là).

## Accordages drop dans l'accordeur (06/12/2026)

- **Choix de l'accordage :** il se fait dans l'en-tête de l'accordeur. On a le standard, les drop (D, C#, C, B), un demi-ton et un ton plus bas, et les open G, D et E ainsi que DADGAD. Les cordes affichées suivent l'accordage choisi. Le choix est gardé dans `settings.json` (section `"Tuner"`).
- **Corde loin de sa note :** quand une corde est jouée à plus d'un demi-ton de sa note dans cet accordage (jusqu'à 3 demi-tons), l'accordeur dit dans quel sens tourner la clé : « Corde 6 (D2) : descendre d'un ton ». La pastille « Juste » ne s'allume que sur la note visée.
- **Cordes très graves :** le détecteur ne cherchait pas sous 70 Hz, juste sous le ré grave du drop D. Le do# grave (69 Hz), le do grave (65 Hz) et le si grave (62 Hz) des drop C#, C et B étaient hors de portée.
  - L'accordage choisi est donc celui de la guitare : sous le drop D, le moteur cherche jusqu'à un demi-ton sous la corde la plus grave, à l'accordeur comme en jeu (`gt_set_lowest_frequency`, de 55 à 70 Hz). Les buffers sont dimensionnés pour 55 Hz à la préparation, et le changement se fait sans allocation, au pas d'analyse suivant. La valeur demandée survit au redémarrage du périphérique (« Appliquer »).
  - Baisser la limite pour tout le monde a été essayé et écarté. Le CPU du détecteur passait de 18 à 21 % (33 % dans la variante à 1024 échantillons), et deux des tests du mode attente sur la séance réelle échouaient : la lecture des cordes qui sonnent se dégrade.
- **Tests :**
  - moteur : un do grave synthétique est trouvé une fois la limite baissée ;
  - appli : cordes et consigne en drop D, présence des drop, choix gardé, limite du détecteur selon l'accordage.
- **Reste à faire :** l'écran Morceau ne regarde pas l'accordage de la partition, c'est celui de l'accordeur qui compte pour le détecteur.

Dépendance ajoutée : aucune.

## Vérification de l'accordage à l'ouverture d'un morceau (06/12/2026)

- **Fait :**
  - À l'ouverture d'un morceau (piste guitare à 6 cordes, audio ouvert), un panneau demande de jouer les cordes à vide une à une, en commençant par la plus grave. Exemple : « Accordage du morceau (drop C#) : joue la corde 6 à vide (C#2) et laisse-la sonner. »
  - Les 6 cordes sont affichées en pastilles : verte quand la corde est juste, bleue pour celle à jouer, rouge pour celle qui est fausse.
  - Chaque corde est jugée sur 10 lectures de hauteur (environ 0,36 s), dont les 3 premières (l'attaque) sont écartées. La médiane doit être à ±15 cents de la note.
  - Une lecture à plus de 3,5 demi-tons de la note attendue est ignorée : autre corde qui sonne encore, harmonique. Une lecture à l'octave est ramenée sur la note.
  - **Corde fausse :** l'accordeur s'ouvre sur l'accordage du morceau, déjà présélectionné. De retour sur l'écran Morceau, le panneau indique la corde et l'écart (« Corde 6 (C#2) trop haute de 40 cents »), avec « Revérifier ».
  - **Toutes justes :** l'accordeur prend l'accordage du morceau, et le panneau disparaît.
  - « Passer » ou « Lecture » ferment le panneau.
  - Le détecteur descend jusqu'à la corde la plus grave du morceau ouvert, quel que soit l'accordage de l'accordeur.
  - Un accordage inhabituel s'ajoute à la liste de l'accordeur, nommé par ses notes, et reste mémorisé.
- **Testé :**
  - 4 tests de la vérification : cordes justes, ancien accordage, autre corde ou octave, attaque écartée.
  - 3 tests de l'écran : tout juste puis accordeur réglé, corde fausse puis accordeur ouvert puis « Revérifier », pas de vérification sans audio.
  - Capture à 1200 × 760.
- **Reste :** l'essai réel, guitare en main. Il faut notamment vérifier que la tolérance de ±15 cents n'est pas trop stricte.
