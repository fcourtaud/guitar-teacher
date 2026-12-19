# Lot 3 — Morceaux et tablature

Statut : livré le 28/11/2026.

## Décision : rendu alphaTab par Skia, sans WebView

Le point ouvert « WebView ou export SVG » est tranché pour une troisième voie : alphaTab .NET dessine lui-même la partition en images par son moteur Skia (AlphaSkia), dans l'appli.

- Pas de navigateur à embarquer ni de bibliothèque SVG ; la police musicale (Bravura) est fournie par alphaTab.
- Rendu à la densité de l'écran : le texte et les notes restent nets.
- alphaTab fournit la position de chaque temps dessiné (`BoundsLookup`) : le curseur et les couleurs de fautes des lots 4 et 6 se dessineront par-dessus l'image, dans Avalonia.

## Fait

- **Modèle de morceau** (`app/Core/Songs`) : `Song` (titre, artiste, partition alphaTab, piste, tempo de départ, événements) et `ExpectedEvent` (id, temps en secondes, durée, notes avec corde, case et numéro MIDI, techniques, mesure, identifiant du temps alphaTab pour l'affichage).
- **Import** : Guitar Pro (.gp, .gp3 à .gp5, .gpx), MusicXML et alphaTex (.tex) par alphaTab. La première piste de guitare à 6 cordes est retenue.
- **Liste d'événements** : le générateur MIDI d'alphaTab déplie les reprises et les fins alternatives ; ses changements de tempo convertissent les temps en secondes. Les silences et les notes liées ne créent pas d'événement, et les notes étouffées (x) sont ignorées. Les cordes sont numérotées comme le guitariste les compte (1 = Mi aigu). Les techniques retenues sont hammer-on / pull-off, glissé, tiré et étouffé.
- **Onglet « Morceau »** : bouton « Ouvrir un morceau… », titre, tempo, nombre d'événements et durée, la tablature rendue sur fond blanc et relayée en largeur quand la fenêtre change, et la liste des événements attendus. Cet onglet fonctionne même sans moteur audio.
- **Exemples** : `assets/tabs/exemple.tex`, un exercice original avec accord, silence, reprise, changement de tempo, liaison, hammer-on, glissé, étouffé et tiré ; `assets/tabs/exemple.gp` en est l'export Guitar Pro 7 par alphaTab.
- Option `--open-song fichier` pour les vérifications automatiques.

## Testé

- 8 tests de morceaux : titre et tempo ; numérotation des cordes ; reprise dépliée dans l'ordre de jeu (mesures 1-2-3-2-3-4) ; changement de tempo de 80 à 100 ; accord, silence et liaison ; techniques ; le `.gp` donne exactement les mêmes événements que le `.tex` ; un fichier illisible donne un message clair.
- Vu à l'écran : `exemple.gp` et `exemple.tex` s'affichent (portée et tablature, tempos, reprise, H, sl., P.M., tiré), avec 29 événements dans la liste.
- Tests : 21 C++ et 37 C#.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| AlphaTab | 1.9.0 | Prévue par la spec : import Guitar Pro et alphaTex, rendu, minutage (MPL-2.0) |
| AlphaSkia + AlphaSkia.Native.Windows | 4.0.157 | Moteur de rendu Skia d'alphaTab, choisi à la place d'une WebView |

## Reste à faire

- Choix de la piste quand un fichier en a plusieurs (aujourd'hui : la première guitare).
- Les notes étouffées (x) ne sont pas attendues : à revoir avec l'évaluation (lot 6).
