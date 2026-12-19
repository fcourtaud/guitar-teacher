# Lot 8 — Guitar Rig

Statut : livré le 28/11/2026. Reste l'écoute au casque avec la guitare (voir `docs/a-tester-avec-la-guitare.md`).

## Fait

- **Hôte VST3 dans le moteur** (version 0.8.0) : module JUCE `juce_audio_processors`, qui contient le SDK VST3. Guitar Rig 7 se charge depuis `C:\Program Files\Common Files\VST3\Guitar Rig 7.vst3`.
- **Le plugin est sur le chemin du casque seulement** (`engine/src/plugin_slot.*`) : la guitare mono alimente toutes ses entrées, sa sortie va au casque, puis le métronome s'y ajoute. La détection lit toujours la guitare brute. Le plugin peut être contourné (son clair) ou retiré ; il est libéré seulement quand le fil audio l'a quitté.
- **Éditeur** dans une fenêtre JUCE propre au moteur, toujours au premier plan ; la fermer la masque.
- **État** : lecture et écriture de l'état complet du plugin (`gt_plugin_get_state`, `gt_plugin_set_state`).
- **API C** : `gt_plugin_load`, `gt_plugin_unload`, `gt_plugin_get_state`, `gt_plugin_set_state`, `gt_plugin_show_editor`, `gt_plugin_set_bypass`.
- **Appli** :
  - onglet « Audio », section « Effet (Guitar Rig) » : chemin du plugin, Charger, Ouvrir l'éditeur, Retirer, Contourner ; rechargé au démarrage s'il était chargé à la fermeture ;
  - onglet « Morceau » : « Mémoriser le son pour ce morceau » garde le réglage de Guitar Rig avec le morceau ; il est rétabli à chaque ouverture du morceau.
- **Problème trouvé et réglé** : appelé depuis un fil COM « STA » qui attend sans traiter ses messages (le fil d'interface d'Avalonia, ou PowerShell), le chargement de Guitar Rig se bloquait indéfiniment. Le même chargement passe en 1,1 s depuis un programme natif. Les appels au plugin partent donc d'un fil d'arrière-plan, un à la fois, et l'interface continue de traiter ses messages. Pour la même raison, à la fermeture, le plugin puis le moteur (qui libère le module VST3) sont arrêtés en arrière-plan avant de fermer la fenêtre.
- Outil de diagnostic `engine/tools/plugin_probe.cpp` (hôte JUCE minimal) ; `tools/capture-window.ps1 -WindowTitle` capture une autre fenêtre, comme l'éditeur.

## Testé

- C++ : un effet de saturation à la place de Guitar Rig change le son du casque (écart > 0,1) **sans changer la détection : mêmes notes, mêmes attaques, mêmes temps, mêmes cents** ; contourner ou retirer l'effet rend la guitare brute.
- Guitar Rig 7 réel par l'API C depuis un programme natif, avec et sans audio ouvert : chargé en 1,1 s, état de 4 978 octets lu et réécrit, déchargé.
- **Dans l'appli** : Guitar Rig 7 chargé au démarrage (« Guitar Rig 7 chargé »), **éditeur ouvert et affiché** (presets, chaîne de signal, vumètres), puis fermeture propre de l'appli en 0,5 s avec l'éditeur ouvert.
- C# : panneau d'effet (chargement, échec, rechargement au démarrage, retrait, contournement, son mémorisé et rétabli par morceau).
- Tests : 40 C++ et 75 C#.

## Critères d'acceptation

- Son traité au casque sans craquement : **à écouter avec la guitare** (impossible à vérifier sans elle).
- La détection reste identique avec ou sans saturation : oui, vérifié par test sur le chemin audio réel.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| Module JUCE `juce_audio_processors` (avec le SDK VST3 de Steinberg qu'il contient) | 8.0.17 | Héberger Guitar Rig, prévu par la spec. Double licence du SDK VST3 (Steinberg / GPLv3) : usage personnel |

## La partition jouée avec ta guitare (06/12/2026)

« Entendre la partition » jouait une corde synthétique (Karplus-Strong), même à travers Guitar Rig : un son « MIDI » pour l'utilisateur. Elle rejoue maintenant **ses propres notes**, enregistrées en brut et passées dans Guitar Rig comme sa guitare.

- **Moteur :** la voix guide lit une note enregistrée, plus vite ou plus lentement pour atteindre la hauteur voulue (interpolation linéaire), quand il en a une à 7 demi-tons au plus (5 au départ, élargi pour le do# grave du drop C#). Au-delà, la corde synthétique joue. La fin de la note est fondue en 60 ms environ.
  - Les notes passent par `gt_set_guide_samples` : elles sont copiées, et le pic de chacune est ramené à 1.
  - Quand la banque change, les voix qui lisaient l'ancienne s'arrêtent avant qu'elle soit libérée.
- **Appli, écran Audio :** « Sons de la partition depuis le dernier enregistrement » transcrit la dernière prise de « Enregistrer la guitare », puis en découpe les notes propres :
  - attaquées seules, 20 dB au-dessus de ce qui sonnait juste avant, sans autre note dans la demi-seconde qui précède ;
  - tenues au moins 0,6 s avant la note suivante (3 s au plus) ;
  - pour chaque hauteur, la plus longue.

  Elles sont gardées dans `%APPDATA%\GuitarTeacher\sons-guitare\<note MIDI>.wav` et rechargées au démarrage. Une hauteur réenregistrée remplace l'ancienne. La ligne sous le bouton dit ce qui joue : « Partition jouée avec 15 notes de ta guitare (G2 à D5)… ».
- **Sur la séance du 06/12** (7 min de « Test détection ») : 15 notes propres, de G2 à D5. Avec 7 demi-tons de transposition, elles couvrent du do grave au la aigu.
- **Tests :**
  - moteur : une note enregistrée joue à sa hauteur, transposée d'un ton pour un si, et une note trop loin garde la corde synthétique ; changer de banque arrête les voix qui la lisaient ;
  - appli : notes gardées ou écartées, la plus longue par hauteur, sauvegarde puis relecture, phrase d'état.
- **Reste à faire :**
  - Une prise dédiée (chaque corde à vide, puis cases 5, 7, 12, chaque note laissée sonner) donnerait une banque complète et moins transposée.
  - Les accords sont joués note par note avec ces sons, grattés du grave à l'aigu comme avant.
  - Pas encore de vélocité selon la nuance écrite.

Dépendance ajoutée : aucune.

## La partition jouée avec la banque FreePats (07/12/2026)

Décision de l'utilisateur : ses propres notes n'ont pas d'intérêt, la partition est jouée **uniquement** avec une banque de guitare libre. Le bouton « Sons de la partition depuis le dernier enregistrement » et le découpage des prises sont retirés.

- **Banque choisie : FreePats « Electric Guitar FSBS (direct) »**, version 2022-09-11 (https://freepats.zenvoid.org/ElectricGuitar/clean-electric-guitar.html).
  - Une Fender enregistrée directement en sortie de guitare, sans ampli : le son passe dans Guitar Rig comme la vraie guitare.
  - Licence CC0 1.0 : domaine public, sans condition.
  - 18 hauteurs de C2 à C#6, 24 bits, 48 kHz, 2 nuances et 4 prises par note. Avec 7 demi-tons de transposition, elle couvre tout le manche, drop C# compris.
- **Installation (une fois, à la main) :**
  1. Télécharger `EGuitarFSBS-direct-SFZ+WAV-20220911.7z` (153 Mio) dans `%APPDATA%\GuitarTeacher\banque-freepats\archive`.
  2. Le décompresser avec 7-Zip (`winget install 7zip.7zip`) dans `%APPDATA%\GuitarTeacher\banque-freepats\extrait`. Le `tar` de Windows ne lit pas son filtre de compression.
  3. Au démarrage suivant, l'appli importe la banque dans `%APPDATA%\GuitarTeacher\sons-freepats\<note MIDI>.wav`, en tâche de fond.
- **Import (`GuitarSamples.ImportSfz`) :**
  - lecture minimale du SFZ : `<group>`, `<region>`, `pitch_keycenter`, `lovel`, `sample` ;
  - pour chaque hauteur, la première prise de la nuance la plus forte ;
  - la note commence 5 ms avant son attaque, dure 3 s au plus, et sa fin est fondue.
- **Testé :** un SFZ construit (deux nuances, deux prises, silence avant l'attaque) donne une note par hauteur, prise dans la nuance forte et coupée à l'attaque. L'import ne se refait pas si les notes sont déjà là.
- **Dépendance ajoutée :** la banque FreePats, comme données (CC0, hors dépôt git, installée à la main). Aucune bibliothèque nouvelle : SFZ et WAV sont lus par le code de l'appli. 7-Zip ne sert qu'à décompresser l'archive une fois.
- **Reste à faire :** les notes de l'utilisateur, dans `%APPDATA%\GuitarTeacher\sons-guitare`, ne sont plus utilisées. Il a demandé leur suppression, puis interrompu l'opération : elles sont toujours là.

## Vers un instrument VST pour la partition (12/12/2026)

L'utilisateur trouve que la banque FreePats sonne synthétique, notes d'origine comprises (versions « Direct » et « Clean »). Décision : jouer la partition sur un instrument VST3 de guitare.

- Premier pas : l'outil `engine/tools/render_instrument.cpp` (cible `render_instrument`) joue les notes d'un morceau sur un instrument VST3, hors temps réel, et écrit un WAV. Usage : `render_instrument <instrument.vst3> <attendus.csv> <sortie.wav> [début_s] [fin_s] [préchargement_s]`.
- Avant de brancher l'instrument dans le moteur, l'utilisateur écoute ce rendu sur son riff.
- Candidat proposé : Spitfire LABS Electric Guitars (gratuit, VST3 Windows). Sa note la plus grave n'est pas connue ; le drop C# demande un C#2.
