# Lot 13 — La partition jouée par un instrument VST3 (Kontakt)

Hors spec, demandé en séance le 12/12/2026 : « Entendre la partition » sonnait synthétique, avec la corde synthétique comme avec la banque FreePats (notes d'origine comprises). Écouté et validé par l'utilisateur avant le branchement : un rendu de « Shaped Heart Box » par Shreddage 3 Stratus FREE dans Kontakt (outil `render_instrument`, voir LOT-08).

## Fait

- **Moteur, voix guide :** quand un instrument est chargé, la voix guide lui envoie les notes du morceau en MIDI au lieu de les jouer elle-même.
  - Note-on au bon échantillon, note-off à la fin de la note.
  - Une même note rejouée pendant qu'elle est tenue est d'abord relâchée.
  - Tout est relâché à l'arrêt, au déplacement dans le morceau, au changement de morceau, et quand le mode attente bloque la lecture.
  - Les notes sous E2 sont jouées une octave au-dessus : Stratus est échantillonnée en accordage standard, et le C#2 du drop C# ne sonnait pas (vérifié au rendu).
  - Le tampon MIDI est alloué dans `prepare()` : rien n'est alloué sur le fil audio.
- **Moteur, emplacement d'instrument :** un second `PluginSlot`, rendu à chaque bloc tant qu'il est chargé (les notes résonnent). Son son va directement au casque, sans passer par l'effet : la bibliothèque a son propre ampli, et Guitar Rig reste pour la guitare de l'utilisateur.
- **API C :** `gt_instrument_load`, `gt_instrument_unload`, `gt_instrument_get_state`, `gt_instrument_set_state`, `gt_instrument_show_editor`, `gt_instrument_editor_visible`. Le chargement des VST3 est commun à l'effet et à l'instrument.
- **Appli, écran Audio** (carte de l'effet) : « Charger Kontakt 8 », « Choisir le son… » (ouvre la fenêtre de Kontakt ; le son est mémorisé à sa fermeture), « Retirer ».
  - Réglages : section `Instrument` de `settings.json` (chemin du VST3, utilisé ou non).
  - Le son est l'état du plugin, dans `%APPDATA%\GuitarTeacher\instrument.state`. Il a été repris du réglage fait par l'utilisateur pour le rendu.
  - Au démarrage, l'instrument est chargé s'il est utilisé et installé ; sinon, les notes FreePats jouent.
- **Appli, écran Morceau :** à côté de l'état du son, « Partition jouée par Kontakt 8 » ou « … par les notes FreePats », quand « Entendre la partition » est coché.

## Testé

- Moteur : notes en MIDI aux bons échantillons, C#2 envoyé en C#3, note rejouée relâchée puis frappée, tout relâché à l'arrêt, aucun MIDI sans instrument. 77 tests.
- Appli : chargement avec le son mémorisé, rien si l'instrument n'est pas installé, son mémorisé à la fermeture de sa fenêtre, retrait mémorisé pour le démarrage suivant. 222 tests.
- Vu dans l'appli (capture) : « Partition jouée par Kontakt 8 » au démarrage.
- **Reste à entendre à la guitare :** la partition jouée par Stratus dans l'appli, au tempo, en boucle, en mode attente.

## Dépendances ajoutées

- Aucune bibliothèque de code. L'instrument est un logiciel installé par l'utilisateur : Kontakt 8 (Kontakt Player gratuit, via Native Access) et la bibliothèque Shreddage 3 Stratus FREE (Impact Soundworks, gratuite, compte de l'utilisateur). Le moteur charge n'importe quel instrument VST3.

## Reste à faire

- Nuances : toutes les notes à la vélocité 100.
- Techniques (glissés, bends, étouffées) : envoyées comme des notes simples ; Stratus a des commandes dédiées (keyswitches), non utilisées.
- Plus grave que E2 : réglage d'accordage de Stratus non exploré ; l'octave au-dessus est un pis-aller.
- Le lot 13 n'est pas dans la table des lots du Claude Doc : proposer de l'y ajouter.
