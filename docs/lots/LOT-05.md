# Lot 5 — Calibration et métronome

Statut : livré le 28/11/2026. Reste la calibration réelle avec la guitare (voir `docs/a-tester-avec-la-guitare.md`).

## Fait

- **Métronome dans le moteur** (version 0.5.0, `engine/src/metronome.*`) : les clics sont calés sur la grille des temps du morceau, envoyée par l'appli (`gt_set_beats`). Ils suivent le tempo, les changements de tempo et la boucle A-B. Le clic d'accent sur le premier temps est plus aigu (1,6 kHz, 1 kHz sinon). Les clics sont mêlés à la sortie casque ; `gt_set_metronome` les active et règle leur volume.
- **Événements** : `Click` à l'échantillon près, `Onset` à chaque attaque, même sans hauteur (corde étouffée).
- **Décompte** : une mesure de clics avant le point de départ, au tempo et à la mesure du début. La position du morceau devient négative pendant le décompte ; l'écran affiche « Décompte… » et la première note en transparence.
- **Grille des temps** calculée depuis la partition (`Song.Beats`) : unité de temps de la signature (noire en 4/4, croche en 6/8), reprises dépliées, une mesure de décompte avant 0.
- **Calibration** (onglet « Audio ») : 4 clics de décompte puis 16 clics à 100 bpm. L'écart médian entre clics et attaques donne la latence aller-retour, en résistant à un coup manqué ou en trop. Elle est enregistrée **par configuration** (pilote, entrée, sortie, fréquence, tampon) et retranchée par le moteur de la position de chaque note détectée (`gt_set_latency_compensation`). Le bouton « Vérifier » rejoue la série et contrôle que l'écart moyen après compensation, avec son signe, reste sous 20 ms ; la régularité du joueur s'affiche à part. (Correction du 28/11/2026, après le premier essai à la guitare : la vérification prenait la moyenne des écarts sans leur signe, donc la régularité du joueur, et l'objectif de 10 ms a été porté à 20 ms avec l'utilisateur. Chaque essai est gardé dans `%APPDATA%\GuitarTeacher\calibration` pour diagnostic.)
- **Écran de jeu** : cases « Métronome » et « Décompte » ; la barre de lecture tient sur une ligne et passe à la ligne si la fenêtre est étroite ; un message « Rendu de la tablature… » s'affiche pendant le premier rendu (environ 2 s).
- Options `--calibrate` et `--verify` pour les vérifications automatiques.

## Testé

- C++ : clics à l'échantillon près, décompte en temps négatifs, accents, son présent à l'instant annoncé ; tempo à 50 % et tour de boucle ; **calibration de bout en bout dans le moteur** : des attaques jouées 40 ms après chaque clic sont mesurées à 40 ms ± 6 ms, et après compensation les notes retombent sur les temps à moins de 10 ms.
- C# : calcul de latence (coup manqué, coup en trop, vérification), assistant de calibration (déroulement, enregistrement, réussite et échec de la vérification, trop peu d'attaques), mémorisation de la latence par configuration, grille des temps et décompte de l'exemple (80 puis 100 bpm), lecture avec et sans décompte.
- **Vu dans l'appli**, avec le moteur et le périphérique réels et un fichier d'attaques comme entrée : calibration à 16/16 clics, puis vérification réussie (écart moyen 0,0 ms). Avec ce fichier, la valeur mesurée n'est pas la latence du matériel.
- Détection : le nouveau fichier `calibration_strokes` porte le jeu de test à 150 notes, toutes trouvées.
- Tests : 28 C++ et 56 C#.

## Dépendances ajoutées

Aucune.

## Correctif du 06/12/2026 : la calibration ne démarrait pas

Avec un morceau ouvert en mode attente dont la première note est à 0 s (« Test détection »), la calibration restait bloquée : le transport s'arrêtait sur cette note en attendant qu'elle soit jouée, et aucun clic ne partait. La calibration emprunte maintenant le transport au morceau, comme l'écran « Enregistrer » : plus de notes attendues ni de mode attente pendant la mesure, puis le morceau reprend ses réglages. Test : `Calibrate_BorrowsTheTransport_SoASongInWaitModeDoesNotHoldIt`. Vérifié dans l'appli : les clics défilent.
