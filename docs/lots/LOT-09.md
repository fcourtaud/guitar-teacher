# Lot 9 — Bilans et historique

Statut : livré le 28/11/2026.

## Fait

- **Base SQLite** (`%APPDATA%\GuitarTeacher\guitar-teacher.db`, `app/Core/History/HistoryStore.cs`), selon le modèle du dossier :
  - `songs` : titre, source (gp, tex…), chemin, **preset Guitar Rig** ;
  - `sessions` : morceau, date, durée, tempo, profil de tolérance, mode attente, boucle, score et nombre de chaque faute ;
  - `faults` : séance, événement attendu (-1 pour une note en trop), **mesure**, type, écart en ms, note jouée, position.
  - La tablature reste dans son fichier .gp ou .tex.
- **Séance** : elle commence à une lecture depuis le début du morceau ou de la boucle. Elle se termine **à la fin du morceau**, au retour au début, à l'ouverture d'un autre morceau, sur le bouton « Bilan » ou à la fermeture de l'appli. Elle est enregistrée si au moins une note a été jugée.
- **Bilan de fin de séance** (fenêtre par-dessus l'écran de jeu) : score, détail des fautes, tempo, durée, comparaison avec le meilleur score précédent, et **les trois mesures les plus ratées**, chacune avec un bouton « Travailler en boucle » qui règle la boucle sur cette mesure.
- **Onglet « Historique »** : morceaux joués (nombre de séances, meilleur score), progression du score séance par séance (graphique), **passages les plus ratés toutes séances confondues**, et liste des séances (date, tempo, score, détail, boucle, mode attente).
- Le son Guitar Rig de chaque morceau (lot 8) est désormais rangé dans la table `songs`, comme prévu par la spec, et non plus dans le fichier de réglages.

## Testé

- C# :
  - base : séances par morceau et dans l'ordre, réouverture de la base, mesures les plus ratées cumulées sur plusieurs séances, preset rangé avec le morceau ;
  - fin de séance : enregistrement, bilan du scénario de fautes (64 %, justes 9, fausses 1, décalées 2, oubliées 1, en trop 1, mesures 1, 2 et 3 les plus ratées) ;
  - seconde séance comparée au meilleur score (+36 points) ; pas de séance sans note jugée ; « Travailler en boucle ».
- **Vu dans l'appli**, scénario rejoué jusqu'au bout : le bilan s'affiche seul à la fin du morceau ; l'onglet « Historique » montre les séances, le graphique de progression et les passages les plus ratés cumulés (mesure 1 : 4 fautes sur deux séances…).
- Tests : 40 C++ et 82 C#.

## Reste à faire

- Rien de bloquant.
- Pistes pour plus tard :
  - effacer une séance ou un morceau de l'historique (aujourd'hui, seulement en supprimant la base) ;
  - comparer à la séance précédente au même tempo plutôt qu'au meilleur score toutes conditions confondues ;
  - progression par mesure dans le temps (aujourd'hui, seulement un cumul des fautes).
- À vérifier avec la guitare : voir la section « Lot 9 » de `docs/a-tester-avec-la-guitare.md`.

## Critères d'acceptation

- Bilan affiché en fin de séance : oui.
- Historique consultable par morceau : oui.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| Microsoft.Data.Sqlite | 11.0.0 | Prévue par la spec pour les morceaux, séances et fautes |
