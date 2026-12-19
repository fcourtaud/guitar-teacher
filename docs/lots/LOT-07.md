# Lot 7 — Accords

Statut : livré le 28/11/2026 sur des accords synthétiques. Reste la validation avec la guitare (voir `docs/a-tester-avec-la-guitare.md`).

## Fait

- **Accords jugés par comparaison avec l'attendu** (moteur 0.7.0, `engine/src/chord_analyzer.*`), sans transcription libre :
  - un accord attendu est déclenché par l'**attaque** (`Onset`), pas par la hauteur unique du détecteur, qui ne veut rien dire sur un accord ;
  - 40 ms après l'attaque, le temps que le grattage se termine, une transformée de Fourier porte sur 170 ms de son (4 096 points à 24 kHz, complétés à 16 384) ;
  - chaque note attendue est cherchée **sur ses propres partiels** (jusqu'au 6ᵉ). Un partiel qui coïncide avec celui d'une autre note de l'accord ne prouve rien : le Mi 4 d'un accord de Mi est le 4ᵉ harmonique du Mi grave. Une note sans partiel propre est « invérifiable » et comptée présente ;
  - un partiel compte s'il dépasse de 3 fois le fond local, mesuré **hors du lobe de la fenêtre**, et s'il n'est pas à plus de 40 dB sous le pic le plus fort.
- **Résultats** : accord complet = juste (ou décalé selon le temps) ; au moins une note vérifiable absente = **accord incomplet**, avec le masque des notes manquantes ; plus de la moitié absente = fausse note (autre accord). En mode attente, un accord incomplet ne libère pas la lecture.
- Les notes que le détecteur monophonique annonce pendant qu'un accord résonne ne comptent ni comme fausses ni comme en trop.
- **Écran de jeu** : sur le manche, les cordes entendues en vert et les cordes manquantes en rouge ; « accords incomplets » dans le score ; marque rouge sous l'accord dans la tablature.
- **Jeu de test** : `open_chords.wav` (12 accords ouverts courants : E, Em, A, Am, D, Dm, G, C, E7, A7, D7, B7, grattés de la grave à l'aiguë, 12 ms entre deux cordes) et `open_chords_missing_string.wav` (les mêmes avec une corde vérifiable omise), alignés sur `assets/tabs/accords.tex` (60 bpm, une blanche par accord).

## Testé

- C++ : **12 accords sur 12 validés** (critère : 90 %) et **12 cordes manquantes sur 12 signalées**, chacune avec la bonne note ; aucune note en trop pendant les grattages.
- C# : `accords.tex` correspond aux fichiers de test ; masque des cordes manquantes → notes en rouge ; accord complet sans manque.
- **Vu dans l'appli**, avec le moteur et le périphérique réels : accords complets `100 % · justes 12 · en trop 0` ; accords à corde manquante : Mi sans son Sol# (corde 3) affiché en rouge, les autres cordes en vert ; « accords incomplets » compté pour chaque accord.
- Tests : 38 C++ et 70 C#.

## Limites connues

- Une note doublée à l'octave dans l'accord (Mi 3 et Mi 4 dans un accord de Mi) ne peut pas être prouvée absente : seule une corde dont la note a des partiels propres est contrôlée.
- Une corde à vide qui résonne par sympathie peut être prise pour jouée. À vérifier sur la vraie guitare (seuil de -40 dB).
- Jeu de test synthétique : le critère des 90 % est à confirmer sur de vrais grattages.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| Module JUCE `juce_dsp` | 8.0.17 | Transformée de Fourier rapide (déjà dans JUCE) |
