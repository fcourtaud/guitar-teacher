# Lot 19 — Les autres écrans redessinés d'après les maquettes

Hors spec, demandé le 19/12/2026 à la suite du lot 18. L'utilisateur a validé toutes les maquettes du canevas (Bibliothèque, Accordeur, Historique, Audio, Enregistrer, Éditeur). Le lot 18 n'avait donné à ces écrans que le thème ; ce lot refait leur mise en page.

Règles suivies :

- aucun écran ne défile (référence 1440 × 900, resserré en dessous) ; une liste longue passe par pages ;
- aucun chiffre inventé : ce que l'historique ne contient pas est masqué, ou l'écran dit « pas encore de séance » ;
- aucune fonction supprimée : ce que les maquettes n'affichent pas est rangé (menu « Outils », menu du clic droit, infobulles) ;
- toutes les couleurs passent par les ressources du thème dérivé (lot 18), en sombre comme en clair.

Ni le moteur ni la détection n'ont changé.

## Fait

### Commun

- **Styles partagés** (`App.axaml`) : titre d'écran, surtitre, section, bloc, tuile, conseil, pastilles, filtres en pilules, bouton « inverse » (fond couleur des titres, encre du fond : lisible en sombre comme en clair), flèches de page, carte cliquable.
- **`Pager<T>`** : une liste montrée page par page. La vue fixe la taille de la page d'après la place disponible ; un nouveau filtre ou une nouvelle recherche revient à la première page.
- **`Progress`** (Core, fonctions pures) : toutes les séances, chiffres d'une période, plus longue suite de jours, minutes par jour, durée en clair, conseil de tempo (règle des 90 %), fautes d'une mesure en trois groupes et décrites par la plus fréquente, phrase de tendance.
- **Où la séance s'est arrêtée** : chaque séance garde la mesure de la dernière note jugée (`SessionRecord.LastBar`, colonne `last_bar`, ajoutée sans perte à une base existante). Les séances d'avant n'en ont pas, et rien n'est dit pour elles.
- **Mode compact** sous 720 px de haut, sur la Bibliothèque, l'Accordeur, l'Historique et l'Audio : les éléments secondaires se replient (passages de la carte « Reprendre », notes des chiffres, légendes, aide des notes reconnues ; dans l'Audio, le chemin du plugin et les lignes d'état passent en infobulle). L'Enregistrer et l'Éditeur tiennent sans mode compact.

### Bibliothèque (`7ca5312`)

- **« Reprendre là où tu t'es arrêté »** :
  - le dernier morceau joué, sa dernière séance, « arrêtée mesure N » ou « en boucle sur les mesures a à b » ;
  - les deux mesures qui comptent le plus de fautes dans l'historique (« Mesure 2 · 61 fautes, surtout des notes oubliées ») ;
  - « Continuer » ouvre le morceau, remet la boucle de la dernière séance (bornée au morceau) et le joue en plein écran ; « Ouvrir sans jouer » l'ouvre seulement ;
  - les 8 dernières séances en barres, avec la phrase « De 53 % à 74 % en 8 séances, au tempo 80 % ».
- **Filtres en pilules**, avec leur nombre : Tous, En travail (déjà joués), Pas encore joués. La recherche (titre, artiste, fichier) reste.
- **Grille de cartes, page par page** : titre, artiste (ou fichier), étiquette Nouveau / En travail / Maîtrisé (85 % et plus), meilleure séance en barre, nombre de séances et date, « Jouer » ou « Commencer ».
  - Clic : ouvre le morceau.
  - Infobulle : fichier, format, date d'ajout.
  - Clic droit : « Jouer » et « Retirer de la bibliothèque » (l'historique est gardé).

### Accordeur (`5170a3d`)

- Le **vumètre à cadran crème** et la **vue Barre** sont gardés tels quels.
- **Les six cordes en grandes cases** : numéro, note, état. L'état n'existe qu'une fois la corde entendue (« Pas encore jouée » sinon), puis il reste : « Juste », « Trop haut, desserre », « Trop bas, serre ». La corde jouée s'encadre d'ambre.
- **La consigne en clair** sous l'écart : « Juste, passe à la corde suivante », « Un peu trop haut : desserre doucement » (jusqu'à 20 cents), « Trop bas : serre ». La consigne d'un ton ou d'un demi-ton (accordages descendus) reste en dessous.
- **Notes reconnues en colonne**, visibles par défaut (repliables) : note et écart en cents, vert quand c'est juste ; les 10 dernières, le détail en infobulle.
- Accordage en liste déroulante dans l'en-tête, pastille « La = 440 Hz » (le diapason de l'accordeur, fixe).

### Historique, « Ta progression » (`26ec0e6`)

- **Chiffres de la période** (7 jours, 30 jours, depuis le début) : temps de jeu, jours joués et plus longue suite, score moyen, morceaux travaillés. Pour 7 et 30 jours, comparaison avec la période d'avant, en vert quand c'est mieux. « Pas encore de séance » quand la période est vide.
  - Le score moyen remplace les « notes justes » de la maquette : l'historique ne garde pas le nombre exact de notes jugées par séance.
- **Calendrier des jours joués** : 4 semaines du lundi au dimanche, aujourd'hui encadré, l'intensité selon les minutes jouées (moins de 15, 15 à 40, 40 et plus), les jours à venir vides.
- **Par morceau**, page par page : séances, dernière date, meilleur score.
- **Le morceau choisi, séance après séance** : score en barres (vert plein à 90 % et plus), tempo en points, la ligne des 90 % « prêt à accélérer », et le conseil : « Dernière séance à 74 % au tempo 80 %. Reste à ce tempo jusqu'à dépasser 90 %, puis accélère de 10 %. »
- **Passages qui résistent** : les 3 mesures aux fautes les plus nombreuses, leur répartition en trois groupes (fausses ou en trop, hors du temps, non entendues) et la plus fréquente en clair. « Boucler » ouvre le morceau avec cette mesure en boucle.
- **Dernières séances**, page par page, de tous les morceaux ou du morceau choisi : date, morceau, tempo, mode (attente ou en rythme), score ; le détail complet de la séance en infobulle ; « Ouvrir » ouvre le morceau.
- L'ancienne courbe (`ScoreChart`) est retirée.

### Audio, « Ton matériel » (`4461865`)

- **Pastille d'état** (« Prête · interface, fréquence, tampon » ou « Audio fermée »), « Fermer l'audio » et **« Outils »**. Ce dernier range l'enregistrement de la guitare brute, le dossier des enregistrements, le WAV rejoué, le mode contributeur et son export, l'état des sons FreePats et l'horloge audio.
- **Le chemin du son en schéma** : guitare → entrée (interface et canal) → détection des notes « sur le son brut, avant l'effet » → effet (nom, coupé ou contourné) → casque (sortie).
- **Niveau de la guitare** :
  - barre de niveau sur une échelle de −60 à 0 dB ; un trait ambre garde l'attaque la plus forte des 5 dernières secondes ;
  - **conseil de gain** tiré de cette attaque : pas de son, faible, bon, un peu fort, trop fort (ça sature) ;
  - niveau au casque, et « T'entendre au casque ».
- **Interface audio** : pilote, canal, entrée, sortie, fréquence, tampon ; « Réglages du pilote » et « Rafraîchir » en icônes (nom en infobulle), « Appliquer » dans l'en-tête de la carte ; l'état ou l'erreur d'ouverture est affiché.
- **Sons** : l'effet (charger, ouvrir l'éditeur, son clair, retirer, chemin du plugin, état) et l'instrument de la partition (charger, choisir le son, retirer, état).
- **Calage du temps** : quand l'interface ouverte n'a jamais été calée, un encadré le dit (« Pas encore calé avec cette interface (…) ») et explique pourquoi. Sinon la latence calibrée est affichée. « Caler maintenant », « Vérifier le calage », progression et résultat.

### Enregistrer (`7782430`)

- **À gauche, « Prépare ta prise »** : titre, tempo par − / + (pas de 4, de 30 à 300) avec sa valeur exacte modifiable, mesure en segments (4/4, 3/4, 2/4, 6/8, 12/8), notes les plus courtes en segments, métronome au casque, et « Ce que l'appli écrit bien ».
- **À droite, la prise** :
  - grand bouton rond (anneau corail, plein pendant la prise), « Prêt à enregistrer » / « Prise en cours » / « L'appli écoute ta prise… » ;
  - **les temps de la mesure s'allument** au fil de la prise ; le compteur mesure.temps au centre ;
  - **« Corriger dans l'éditeur »** rouvre le brouillon de la dernière prise.
- La maquette montrait le brouillon s'écrire pendant le jeu. L'appli l'écrit à l'arrêt (transcription du WAV) : l'écran le dit, sans faux brouillon en direct.

### Éditeur (`0c34670`)

- **En-tête** : le nom du fichier en titre, ce que c'est (partition importée ou brouillon), puis toutes les actions sur une ligne. Choisir un PDF, Convertir (et Annuler pendant la conversion), Défaire, Refaire, Enregistrer, Jouer ce morceau.
- **Original une page à la fois**, ajustée à sa carte, avec « page 1 / 2 » et des flèches (plus de défilement).
- **Tablature en texte** : les codes en rappel au-dessus (3.2, (0.1 2.2), :8, r, -.2, |, leur sens en infobulle), l'erreur de lecture sous le texte, le résumé du morceau et l'adresse du pilotage par Claude.
- **Rendu** dessous : il suit chaque modification et défile dans son cadre, comme la partition de l'écran Morceau.
- Le brouillon d'une prise garde sa carte d'aide (les huit codes).

### Options de lancement

- `--demo-tuner` (Debug) : quelques cordes entendues, justes et fausses, et dix notes reconnues, pour voir l'accordeur sans guitare.
- `--open-draft fichier.tex` (Debug) : l'éditeur sur un brouillon sans partition, comme après une prise.

## Testé

- `.\build.ps1` (Debug) vert à chaque écran, et `-Configuration Release` vert en fin de lot : moteur ctest 79/79, appli **576/576**. Il y avait 533 tests avant le lot.
  - `LibraryScreenTests` (6) : pilules et leurs nombres, filtre et recherche, pagination et retour en première page, carte « Reprendre » (dernier morceau, mesure d'arrêt ou boucle, mesures à revoir, tendance), rien pour une séance d'avant le lot, « Continuer » qui ouvre le morceau sur sa boucle bornée et passe en plein écran.
  - `ProgressTests` (≈ 15 cas) : chiffres d'une période, plus longue suite, minutes par jour, durée en clair, conseil de tempo (4 cas), fautes en trois groupes, phrase de tendance.
  - `HistoryScreenTests` (≈ 10 cas) :
    - chiffres sur 30 jours, 7 jours et depuis le début, avec la comparaison, ou « pas encore de séance » ;
    - calendrier : lundi en premier, aujourd'hui marqué, intensités, jours à venir vides ;
    - graphique score et tempo, conseil, passage qui résiste et « Boucler » ;
    - dernières séances de tous les morceaux ou d'un seul, page par page ; la sélection gardée après rechargement.
  - Accordeur (5 nouveaux) : état des cordes gardé une fois entendues, consigne serre / desserre, notes reconnues et leur écart.
  - Audio (3 nouveaux, dont 5 cas de conseil de gain) : attaque gardée 5 s, conseil, calage manquant signalé, schéma du chemin du son.
  - Enregistrer (2 nouveaux) : tempo borné, temps qui suivent la mesure et s'allument pendant la prise, brouillon rouvert.
  - Éditeur (1) : pagination de l'original sans page, codes en rappel.
  - `HistoryTests` : la séance enregistrée garde sa dernière mesure jugée.
- **Captures** (`tools\capture-window.ps1`, Debug) de chaque écran au dernier commit : en sombre et en clair à 1440 × 900, et à 1100 × 700 (la taille minimale de la fenêtre). L'Éditeur est vu sur une partition importée et sur un brouillon. Rien ne défile. Les captures sont dans le dossier temporaire de la session (`scratchpad\shots`).
- **Non vérifié** :
  - les états « audio ouverte » de l'Audio, de l'Accordeur et de l'Enregistrer : l'interface Focusrite ne s'ouvrait pas pendant l'essai (erreur 0x54f, comme au lot 18). L'Accordeur a été vu avec les notes de démonstration ;
  - le menu « Outils » et le clic droit des cartes : jamais ouverts à l'écran. Les commandes qu'ils appellent sont couvertes par les tests du modèle ;
  - les flèches de page de l'original : le PDF d'exemple n'a qu'une page.

## Reste à faire

- **Maquette non suivie, faute de données** :
  - filtres « Du prof » et « Exercices » : l'origine d'un morceau (PDF du prof, enregistrement, exercice) n'est pas gardée ;
  - noms d'accords et de techniques dans les passages à revoir (« accord G, mi aigu muet ») : l'historique ne garde que la mesure et le genre de faute ;
  - « notes justes » de l'historique : remplacé par le score moyen ;
  - « dont 1 du prof » : retiré ;
  - volume au casque de l'Audio : l'appli n'a pas de réglage de volume.
- **Éditeur** :
  - mesure sélectionnée encadrée sur l'original, lignes en erreur ou devinées marquées dans le texte : rien ne relie aujourd'hui une mesure du texte à une zone du PDF ;
  - le bouton « Modèle d'IA » de la branche principale est à remettre dans l'en-tête à la fusion (emplacement marqué dans `ImportView.axaml`, juste avant « Convertir »).
- **Enregistrer** : pas de niveau d'entrée sur l'écran (il est dans Audio) ; pas de brouillon en direct.
- **À la guitare** : voir `docs/a-tester-avec-la-guitare.md`, section « lot 19 ».
