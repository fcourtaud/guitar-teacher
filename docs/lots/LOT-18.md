# Lot 18 — L'interface « scène » : jouer, puis voir ce que l'appli a entendu

Hors spec, demandé le 18/12/2026. L'utilisateur trouvait que l'appli faisait « un peu trop logiciel de gestion ». La refonte a été dessinée avec lui sur un canevas de maquettes (écrans Morceau, En jeu, Partition annotée, puis les autres écrans et l'Apparence).

Ce qu'il a fixé :

- la partition et la tablature restent visibles pendant le jeu : « c'est une app d'apprentissage, pas un Guitar Hero » ;
- deux modes distincts :
  - **en jeu**, en plein écran, ne montre que ce qui est à jouer, avec le manche qui montre l'accord ;
  - **avant / après**, pour préparer la prochaine séance et voir ce qui a été entendu ;
- chaque note annotée : juste ou fausse, à temps ou non, et les cordes manquantes d'un accord ;
- aucun écran ne doit jamais défiler ;
- une couleur de base au choix, dont dérivent toutes les couleurs ;
- un mode clair, en plus du sombre, ou « comme Windows ».

Ni la détection ni le moteur audio n'ont changé.

## Fait

### 1. Thème sombre « scène » (`baa456f`)

- **Palette.**
  - Fond brun-noir #14110E.
  - Surfaces #191510 / #211C17.
  - Texte crème #E9E1D5, titres #F6EFE4, secondaire #B5A998.
  - Accent ambre #F2A541, comme le voyant d'un ampli.
  - Repères : vert « juste » #7CD4A8, corail « faux » #FF7A6B.
- **Contrôles.** Angles de 12 à 20 px. La palette Fluent est passée en sombre, avec l'accent ambre.
- **Polices** (`App/Assets/Fonts`) :
  - **Inter** pour le texte. Elle était déjà là, par le paquet `Avalonia.Fonts.Inter`.
  - **Bricolage Grotesque** pour les titres, et **JetBrains Mono** pour les chiffres (tempo, mesures, écarts en ms).
  - Ce sont des fichiers TTF statiques embarqués, sous licence SIL Open Font License 1.1 (`OFL-BricolageGrotesque.txt`, `OFL-JetBrainsMono.txt`).
  - *Justification de la dépendance* : de simples fichiers de police, sans code et sans paquet NuGet. L'OFL permet de les livrer avec l'appli. Ils sont nécessaires au dessin validé : un titre affiché et des chiffres à chasse fixe, qui ne bougent pas pendant le jeu.
- **Partition** : alphaTab la dessine à l'encre claire sur la carte sombre (`TabRenderer.Render(..., palette)`). L'Éditeur garde sa feuille blanche.
- **Contrôles dessinés par le code** (manche, courbe de l'historique, vumètre) : passés aux nouvelles couleurs et à Inter.

### 2. Navigation en colonne d'icônes (`a34b3e1`)

- Le bandeau d'en-tête et le menu laissent la place à un rail à gauche, de 96 px :
  - en haut, le logo (il ouvre l'Apparence, voir 5) ;
  - les entrées Bibliothèque, Morceau, Accordeur, Historique, Enregistrer, Éditeur, l'écran courant en ambre ;
  - en pied : Audio, avec une pastille verte « prête » ou grise « fermée » et le détail de l'interface en infobulle, puis la pastille « Contributeur » quand le mode est actif.
- Le pied de fenêtre disparaît.
- En-têtes des tableaux (Bibliothèque, Historique) en ton de surface, et non plus en ambre plein.

### 3. Écran Morceau, avant / après (`dfa59bd`)

- **En-tête compact** :
  - artiste en surtitre, titre de 30 px ;
  - pastilles : capo, « 73 bpm · 13 mesures », accordage ;
  - choix du son, et un menu **Outils** qui range sans les supprimer : Guitar Rig, Mémoriser ce son, Corriger la tablature, Réécouter ma dernière prise, Événements attendus, Bilan ;
  - Changer de morceau, S'enregistrer, et le bouton **Jouer**. Ce bouton nomme la boucle : « Jouer la mesure 3 », « Jouer, mesures 2 à 4 ».
- **À gauche, la partition annotée**, avec sa position (« mesure 1 sur 13 ») et le retour au début.
- **À droite, « Préparer la prochaine »** :
  - tempo −/+ par pas de 5 % (de 40 à 150 %) ;
  - précision demandée en trois segments, avec sa traduction (« À temps à ±120 ms, juste à ±45 cents ») ;
  - six interrupteurs : Mode attente, Boucle, Métronome, Décompte, Partition, Sans capo. Les explications sont en infobulle ;
  - les mesures de la boucle et le volume de la partition n'apparaissent que si on les active.
- **« Ce que l'appli a entendu »** :
  - anneau de score ;
  - décompte justes / fausses / hors temps / incomplets / oubliées ;
  - les trois dernières fautes dites en clair, par exemple « Mesure 1 : corde 2 (B3) non entendue » ou « Mesure 4 : G3 au lieu de A3 » ;
  - « Terminer la séance et voir le bilan ».
- **Aucun défilement de page** : seule la partition bouge, dans son cadre. Elle suit la ligne jouée.

### 4. En jeu, plein écran (`dfa59bd`)

- « Jouer » passe en plein écran, puis lance la lecture. L'ancien bouton Plein écran disparaît ; F11 et Échap marchent toujours.
- **Bandeau fin** :
  - quitter ;
  - titre et mesure ;
  - pilule d'attente (« J'attends : … », pastille qui pulse en mode attente) ;
  - tempo ;
  - S'enregistrer ;
  - Manche (M) ;
  - lecture / pause.
- **Au centre**, partition et tablature.
- **Bandeau du manche** :
  - MAINTENANT : la note ou l'accord à jouer en ambre, sur le manche et en clair (« Accord x32010 », « D3 + A3 », « … · lié (hammer-on / pull-off) ») ;
  - ENSUITE : l'accord suivant en gris.
- **Pied « À l'instant »** : les trois derniers verdicts, le plus récent d'abord (« Accord 02200x : corde 2 (B3) non entendue », « G2 : juste, 70 ms en retard »).

### 5. Partition annotée (`dfa59bd`)

- **Chaque note jugée est entourée là où alphaTab la dessine**, sur la portée (tête de note) et sur la tablature (chiffre). Le dessin repose sur `IncludeNoteBounds` d'alphaTab et sur `TabCursor.NoteMarks`.
  - Vert : juste. Corail : fausse. Gris : oubliée.
- **Accord incomplet, corde par corde** : les cordes non entendues sont en pointillé corail. Elles viennent du masque des notes manquantes que donne déjà le moteur (`INCOMPLETE`).
- **Le temps, sous chaque note** : un trait de repère et un point.
  - Point centré et vert : à temps (40 ms au plus).
  - Point décalé à gauche (en avance) ou à droite (en retard), en ambre, avec l'écart affiché (« +70 ms »).
- **Mode attente** : les notes attendues sont remplies d'ambre sur la partition.
- Notes en trop : point corail. Points A / B de la boucle : dans la couleur d'accent.

### 6. Le thème dérivé d'une couleur de base (`a5a9527`, `0a3858e`, `dd80a75`)

- **`ThemePalette.From(couleur)`** (Core, fonction pure) dérive tout le thème :
  - l'accent est la couleur choisie ;
  - fonds, surfaces, bordures et textes sont des teintes très sombres (ou très claires) de sa teinte, peu saturées. Une base grise donne un thème gris.
- **Contraste** :
  - le texte se maintient à 4,5:1 au moins sur chaque fond, quelle que soit la base. Il est éclairci jusqu'à l'atteindre ;
  - l'encre posée sur l'accent est sombre ou blanche, selon ce qui se lit le mieux.
- **Repères** : le vert « juste » et le corail « faux » restent fixes. Si la base passe à moins de 25° de l'un d'eux, celui-ci change de luminosité, à l'opposé de la base, pour rester distinct.
- **Trois modes** : Sombre, Clair, Comme Windows.
  - Les deux palettes se dérivent de la même base. En clair : fond ≈ hsl(h 30 % 96 %), surface ≈ 99 %, relief ≈ 92 %, bordures ≈ 84 %, texte ≈ 15 %, titres ≈ 8 %, secondaire ≈ 38 %.
  - L'accent reste la base pour les aplats (boutons, note attendue). Tout texte ou trait d'accent passe par `AccentInk` : la base en sombre, une variante foncée (≈ 35 %) en clair, assombrie jusqu'à 4,5:1.
  - Verdicts en clair : juste ≈ #1F8A5B, faux ≈ #D6453A, décalé ambre foncé, assombris si besoin pour tenir 4,5:1 sur les fonds.
  - La partition (encre alphaTab, lignes, repères de temps) suit le mode. Le manche garde son bois sombre et les couleurs de notes du mode sombre.
  - « Comme Windows » suit à chaud le mode clair ou sombre du système (`PlatformSettings.ColorValuesChanged`).
- **`ThemeService`** l'applique à chaud :
  - toutes les brosses `Gt*` sont recolorées sur place ; les écrans suivent sans redémarrage ;
  - l'accent Fluent aussi ;
  - le manche, la courbe de l'historique et l'encre de la partition, qui est redessinée.
- **Sélecteur**, ouvert par le logo du rail, d'après la maquette `Theme` :
  - le mode en trois segments ;
  - huit pastilles : Ambre, Cuivre, Framboise, Violet, Bleu, Sarcelle, Sauge, Ivoire ;
  - « Autre couleur » en #RRVVBB ;
  - l'aperçu des douze couleurs dérivées.
- **Réglage gardé** : `settings.json`, `Appearance.BaseColor` et `Appearance.Mode`.
- Menus, volets et infobulles prennent les surfaces du thème.
- Le bois et les cordes du manche gardent leurs couleurs de guitare.

### Options de lancement ajoutées (vérifications)

- `--full-screen` : avec `--open-song`, ouvre le mode en jeu.
- `--theme #RRVVBB` (avec `--light` pour le clair) : montre l'appli dans un autre thème sans le garder.
- **Builds Debug seulement**, pour vérifier sans guitare :
  - `--demo-results` : verdicts inventés sur les premières notes (juste, en retard, en avance, fausse, accord incomplet, oubliée), pour voir les annotations ;
  - `--demo-loop` : une boucle sur les mesures 1 à 2, non gardée ;
  - `--size 1280x720` : la fenêtre à cette taille ;
  - `--theme-later #RRVVBB` : change de thème 3 s après l'ouverture, pour voir le changement à chaud ;
  - `--show-appearance` : ouvre le sélecteur dans la fenêtre, pour qu'il figure sur une capture.

### 7. Aucun défilement, même dans une petite fenêtre (`0a3858e`)

- Le panneau de droite de l'écran Morceau est une grille : la carte des résultats prend la hauteur restante, son bouton « Terminer la séance » reste ancré en bas, les remarques se replient.
- Sous 800 px de haut, l'écran passe en compact : lignes d'interrupteurs, titre et marges resserrés. Les pastilles de l'en-tête restent sur une ligne et se coupent si besoin.

## Testé

- `.\build.ps1` (Debug) vert à chaque étape, `-Configuration Release` vert en fin de lot : moteur ctest 79/79, appli **516/516**. Il y avait 257 tests avant le lot.
  - `StageScreenTests` (8) : en-tête et pastilles, texte du bouton Jouer selon la boucle, passage en plein écran avec le manche, bornes du tempo, segments de précision. Ils couvrent aussi les décomptes et la phrase « corde k (note) non entendue » tirée du masque du moteur, les trois derniers verdicts (vidés au retour au début) et MAINTENANT / ENSUITE.
  - `ThemePaletteTests` (≈ 250 cas) :
    - pour 128 bases (les 8 pastilles, 12 couleurs extrêmes, 96 réparties sur le cercle) et **dans les deux modes** : texte, titres, libellés, secondaire et accent en texte à 4,5:1 au moins sur les trois fonds, encre sur l'accent à 4,5:1 ;
    - verdicts à 4,5:1 sur les fonds en clair, à 3:1 en sombre ;
    - la base ambre redonne le dessin validé (#14110E, #191510, #211C17 à 4 près) ;
    - le mode clair suit la maquette ; les deux modes partagent la teinte ;
    - repères fixes, sauf pour une base proche, y compris claire (menthe, corail pâle) ;
    - base grise, couleur illisible, réglage gardé.
  - `AppearanceViewModelTests` (6) : pastille choisie et gardée, couleur libre, couleur refusée, mode Sombre / Clair / Comme Windows gardé, autres réglages intacts.
- **Captures** (`tools\capture-window.ps1`, Debug) :
  - Morceau avec Driving Towards The Daylight, en avant / après et en plein écran ;
  - annotations vues **uniquement avec les verdicts inventés** (`--demo-results`) : l'essai `--simulate-input --play` n'a rien joué, l'interface audio ne s'ouvrant pas sur ce poste (Focusrite, erreur 0x54f) ;
  - cas le plus chargé (boucle, résultats) à 1440×900 et à 1280×720 : rien ne défile ;
  - changement de thème à chaud vers le violet puis vers le clair : rail, boutons, interrupteurs Fluent et encre de la partition suivent sans redémarrage ;
  - sélecteur ouvert (pastilles, modes, couleurs dérivées), en sombre et en clair ;
  - les six autres écrans à 1440×900 (Bibliothèque, Accordeur, Historique, Audio, Enregistrer, Éditeur) : pas de défilement de page.
- **Non vérifié** :
  - le clic sur les pastilles dans l'appli : il est couvert par les tests du modèle, pas cliqué à l'écran ;
  - « Comme Windows » qui bascule quand Windows change de mode : jamais déclenché ici.

## Reste à faire

- **« Corde mal jouée dans un accord »** : le moteur ne la détecte pas. Il dit quelles notes attendues manquent, pas quelle note fausse a été jouée à leur place. Rien n'est inventé à l'écran. Il faudra un résultat moteur dédié.
- **Doigtés** : le manche n'en montre pas, car `ExpectedNote` ne les porte pas. Ils ne pourront venir que d'un fichier qui les fournit.
- **Écrans Bibliothèque, Historique, Accordeur, Audio, Enregistrer, Éditeur** : ils ont pris le thème (sombre ou clair) et tiennent sans défiler à 1440×900, mais leur nouvelle mise en page (maquettes du canevas) n'est pas encore faite. L'utilisateur préférait l'ancien dessin de l'accordeur : son vumètre crème n'a pas été touché.
- **Écart à la règle « seule la partition bouge »** : le tableau des séances de l'Historique et la liste de la Bibliothèque défilent dans leur cadre quand ils sont longs. À reprendre avec les maquettes de ces écrans.
- **Petites fenêtres** : seul l'écran Morceau a un mode compact ; les autres n'ont été vus qu'à 1440×900.
- **Vumètre de l'accordeur** : couleurs propres, non dérivées du thème (cadran crème). C'est voulu pour l'instant.
- ~~Barlow~~ : retirée le 19/12 (polices et licence `OFL.txt`).
- **À la guitare** : voir `docs/a-tester-avec-la-guitare.md`, section « lot 18 ».

## Complément du 19/12 — texte du manche en plein écran

- « Maintenant » et « Ensuite » disent où jouer en clair : « G3 · corde 3 à vide », « A2 + D3 · corde 5 à vide, corde 4 à vide », « Accord x32010 (de la corde grave à l'aiguë) ».
- Une note liée dit si c'est un hammer-on (elle monte depuis la note d'avant sur la même corde) ou un pull-off (elle descend), « sans repiquer ».
- Tests : `StageScreenTests` (2 nouveaux). Police Barlow retirée (plus utilisée depuis le lot 18).

## Complément du 19/12 — l'accordage avant de jouer

Signalé par l'utilisateur : la vérification de l'accordage à l'ouverture d'un morceau (06/12) semblait avoir disparu. Elle existait toujours, mais « Jouer » passait en plein écran, qui ne montre pas le bandeau, et « Continuer » de la Bibliothèque (lot 19) aussi.

- « Jouer » et « Continuer » attendent la fin de la vérification : tant qu'elle est en cours, l'écran reste sur le bandeau « Avant de jouer, l'accordage du morceau… », avec « Accordeur » et « Passer ».
- La vérification démarre aussi quand l'interface audio s'ouvre après le morceau (au démarrage, le dernier morceau s'ouvre avant l'interface), une seule fois par morceau : faite ou passée, elle ne revient pas avant le morceau suivant.
- Tests : `SongTuningTests` (2 nouveaux). Pas vu à l'écran avec l'interface ouverte (à vérifier à la guitare).
