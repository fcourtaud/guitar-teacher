# Lot 4 — Écran de jeu

Statut : livré le 28/11/2026.

## Fait

- **Horloge du morceau dans le moteur** (version 0.4.0, `engine/src/transport.*`) : cadencée par l'audio. Elle gère lecture, pause, déplacement, tempo (0,1 à 4 dans le moteur, 40 à 150 % dans l'appli) et boucle A-B. Les commandes passent par une file sans verrou et sont appliquées au début de chaque bloc audio.
- **Chaque événement porte la position dans le morceau** à son propre instant : un `NoteOn` est daté à l'attaque, dans le temps du morceau, prêt à être comparé aux notes attendues (lot 6). `GtEvent` passe de 40 à 48 octets ; un nouvel événement `Position` part environ 30 fois par seconde et à chaque changement.
- **API C** : `gt_transport(cmd, position_s, tempo_ratio)` comme prévu par la spec, et `gt_set_loop(start_s, end_s)`.
- **Écran de jeu** (onglet « Morceau ») :
  - barre de lecture : retour au début, lecture / pause, position et mesure, tempo de 40 à 150 % par pas de 5, boucle de la mesure X à la mesure Y ;
  - curseur bleu sur la tablature, qui glisse d'une note à la suivante sur la même ligne, avec défilement automatique vers la ligne jouée ;
  - un clic sur une note de la tablature y amène la lecture ;
  - manche horizontal, Mi aigu en haut comme sur la tablature : la note ou l'accord en cours est plein avec le numéro de case, le suivant est en transparence, et une barre indique le temps avant le prochain événement ;
  - l'événement en cours est surligné dans la liste.
- **Affichage fluide** : l'interface reçoit la position environ 30 fois par seconde et l'extrapole à chaque image (`SongClock`) ; un petit écart est rattrapé en douceur, un saut (déplacement, tour de boucle) est appliqué tout de suite.
- **Correctif** : alphaTab n'est pas utilisable depuis deux fils à la fois (erreur « Collection was modified » vue en tests). Tous ses appels passent désormais par un verrou unique.
- Option `--play` pour les vérifications automatiques.

## Testé

- C++ : 4 tests du transport (avance au tempo, pause, déplacement, boucle, position passée) et un test de bout en bout : une note attaquée 1 s après un départ à 20 s est datée 21,0 s dans le morceau.
- C# : horloge interpolée (extrapolation, pause, correction douce, saut), écran de jeu avec un faux transport (périphérique requis, lecture / pause, tempo, boucle sur la première exécution des mesures, image à mi-chemin entre deux notes), recherche d'événement et de boucle.
- Vu à l'écran, en lecture réelle sur le périphérique WASAPI : curseur, liste et manche synchronisés à 1,9 s, 14,0 s et 16,6 s ; défilement vers la deuxième ligne ; **manche à 60 images/s**.
- Tests : 25 C++ et 47 C#.

## Critères d'acceptation

- 60 images/s sur le manche : mesuré à l'écran (« manche : 60 img/s »).
- Curseur et manche synchronisés sur tout un morceau : l'un comme l'autre sont calculés à chaque image à partir de la même position.

## Dépendances ajoutées

Aucune.

## Réglages de jeu gardés (06/12/2026)

- **Fait :** les réglages de jeu de l'écran Morceau sont gardés d'un morceau et d'une séance à l'autre, dans `settings.json` (section `Practice`) :
  - le tempo et la tolérance (Débutant, Normal…) ;
  - le métronome, le décompte et le mode attente ;
  - « Entendre la partition » et son volume ;
  - le manche en plein écran.

  Une boucle placée par Claude (MCP) peut toujours changer le tempo, et ce tempo est gardé lui aussi.
- **Testé :** 1 test (réglages modifiés, puis relus par un nouvel écran Morceau ; le reste des réglages est intact).
- **Reste :** rien. Si tu préfères un tempo propre à chaque morceau, c'est à ajouter.
