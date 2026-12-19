# Lot 11 — Enregistrer une partition en jouant

Statut : livré côté code, build et tests verts. Reste à essayer avec la guitare (voir « Reste à faire »).

Demande du 04/12/2026 : un mode enregistrement qui génère la partition de ce qui est joué, à éditer ensuite pour la corriger.

## Fait

### Parcours

1. Menu de la note, puis **Enregistrer**. Régler le titre, le tempo, la mesure (4/4, 3/4, 2/4, 6/8, 12/8) et la grille rythmique (doubles croches, croches ou noires).
2. **Enregistrer** : une mesure de décompte au métronome, puis on joue. Un grand compteur affiche la mesure et le temps.
3. **Arrêter** : l'appli écoute la prise, écrit la tablature et l'ouvre dans l'**Éditeur**, avec un aide-mémoire de la syntaxe et le rendu qui suit chaque correction.
4. **Jouer ce morceau** : le morceau entre dans la bibliothèque. Le bouton **Corriger** de l'écran Morceau rouvre la tablature dans l'éditeur. Après une correction, « Jouer ce morceau » remet la copie de la bibliothèque à jour.

Les fichiers sont gardés dans `%APPDATA%\GuitarTeacher\partitions` : la prise (`enregistrement-<date>.wav`, la guitare brute) et son brouillon (`.tex` du même nom).

### Moteur

- **Transcription libre** (`engine/src/transcriber.*`, `gt_transcribe_wav`), hors temps réel, sur le WAV de la prise.
  - Attaques et notes seules : le même `NoteDetector` que pendant le jeu (attaques et YIN).
  - Accords : à chaque attaque, un spectre analysé jusqu'à l'attaque suivante. Les notes sont choisies une à une par saillance harmonique (pondération de Klapuri). Les partiels de chaque note choisie sont retirés du spectre, sauf ce qui dépasse une enveloppe lisse : une autre note qui partage ce partiel.
  - Garde-fous contre les notes fantômes :
    - la note de YIN n'est retenue que si sa fondamentale sonne, sinon c'est une sous-harmonique (le Ré2 de ton accord de Ré) ;
    - un « accord » fait seulement de la note de YIN et de ses harmoniques redevient une note seule ;
    - un accord de deux notes exige une deuxième note franche ;
    - **les cordes qui sonnent encore ne comptent pas** : à chaque attaque, le spectre d'avant l'attaque est retiré de celui d'après. Un arpège laissé sonner reste une suite de notes seules ;
    - un accord re-gratté pendant qu'il sonne, dont le coup n'a fait remonter que quelques cordes (coup vers le haut), est réécrit en entier ;
    - de deux demi-tons voisins, seul le plus fort reste (reste d'une note, ou YIN décalé d'un demi-ton par les cordes qui sonnent).
- **Calage sur le métronome** (`gt_record_anchor`) : le premier bloc enregistré pendant que le transport joue donne une paire « échantillon enregistré, position dans le morceau ». La latence calibrée est retirée comme pour les notes jouées en direct, et les notes du décompte sont écartées.
- Aucune dépendance nouvelle : la FFT est celle de JUCE, déjà utilisée par l'analyse d'accords (lot 7).

### Appli

- `Core/Recording/TabWriter` écrit la tablature en alphaTex.
  - Le rythme est calé sur la grille. Des notes attaquées ensemble forment un accord.
  - Une note lâchée juste avant la suivante est écrite liée au jeu. Une note longue passe la barre de mesure en liaison. Ce qu'une seule valeur ne peut contenir dans une mesure devient un silence.
  - Les notes hors de la guitare sont déplacées d'une octave et comptées.
- `Core/Recording/Fingering` choisit les cordes et les cases sur toute la phrase à la fois, par programmation dynamique sur la position de la main (4 cases, cordes à vide libres). Un riff reste ainsi dans une position au lieu de dériver note après note.
- `RecordViewModel` emprunte le transport au morceau ouvert puis le lui rend : notes attendues, tempo, boucle, mode attente, guide. Pendant l'emprunt, l'écran Morceau ignore le moteur, pour ne pas arrêter la prise en arrivant au bout de son propre morceau.
- Les deux enregistreurs (écran Audio, écran Enregistrer) ne peuvent pas tourner en même temps.
- L'éditeur (ex-« Import PDF ») ouvre aussi un `.tex` seul, en mode brouillon : pas de pages, et jamais de conversion payante.

## Testé

- **Moteur** (59 tests) :
  - notes seules exactes et sans fantôme sur la gamme chromatique E2-E6, la gamme rapide, le legato, la note répétée et les graves à fondamentale faible ; rien dans le bruit ;
  - arpège de La mineur laissé sonner (chaque corde sonne encore à l'attaque suivante) : chaque attaque donne sa seule note ;
  - **ta prise réelle de l'accord de Ré : 19 attaques sur 19 donnent La3, Ré4 et Fa#4** ;
  - accords ouverts synthétiques : environ 75 % des notes trouvées, 1 à 3 notes en trop sur 12 accords ;
  - calage : un échantillon enregistré retombe exactement sur la position du transport, à demi-tempo compris.
- **Appli** (151 tests) :
  - relecture par alphaTab de chaque brouillon écrit (temps et hauteurs identiques) ;
  - accord de Ré placé en 2.1 3.2 2.3 ;
  - liaisons, mesure à 3/4, valeurs pointées, position de la main ;
  - parcours complet avec un moteur factice : décompte écarté, latence retirée, enregistreur déjà occupé, transport rendu au morceau ;
  - quitter l'écran Enregistrer arrête la prise ; un brouillon ne déclenche jamais de conversion payante, même par `--import x.tex --convert`.
- **De bout en bout dans l'appli, sans guitare** : ta prise de l'accord de Ré a été rejouée comme entrée guitare et enregistrée depuis l'écran. Le brouillon s'est ouvert dans l'éditeur avec les accords en 2.1 3.2 2.3, et le rendu s'affiche.

## Limites

- Le rythme est arrondi à la grille. Les triolets ne sont pas reconnus.
- Les cordes et les cases sont devinées : une même note existe à plusieurs endroits du manche.
- Pas de bends, glissés, hammer-ons ni sourdines : à ajouter à la correction.
- Les accords sont moins sûrs que les notes seules. Sur un accord ouvert de 5 ou 6 cordes, il manque souvent une ou deux notes qui doublent une harmonique d'une autre.

## Reste à faire

- Essai avec la guitare : voir `docs/a-tester-avec-la-guitare.md`, section « Lot 11 ».
- Selon les résultats : régler les seuils des accords sur de vraies prises (les ajouter à `assets/test-audio/real/` avec leur CSV), et réécouter la prise depuis l'éditeur.
