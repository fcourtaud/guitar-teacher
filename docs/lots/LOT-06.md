# Lot 6 — Évaluation et fautes

Statut : livré le 28/11/2026.

## Fait

- **Évaluation dans le moteur** (version 0.6.0, `engine/src/evaluator.*`), comme le prévoit la spec : `gt_load_expected`, `gt_set_tolerances`, `gt_set_wait_mode` et un événement `Evaluation` (événement attendu, résultat, écart en ms et en cents, note jouée). `GtEvent` passe à 64 octets, `GtExpectedEvent` fait 56 octets.
- **Règles du dossier** :

| Faute | Règle appliquée |
| --- | --- |
| Juste | Bonne hauteur (±30 cents par défaut) dans la fenêtre (±80 ms) |
| Fausse note | Attaque dans la fenêtre, autre hauteur |
| Décalage | Bonne hauteur, écart entre la tolérance et 250 ms (avance ou retard) |
| Oubliée | Rien d'apparié à la fin de la fenêtre élargie (250 ms, plus le temps de détection et la latence) |
| En trop | Attaque sans note attendue à moins de 250 ms |

  - Octave exacte sur une note isolée : comptée juste (erreur de détection). Unisson : toute corde acceptée.
  - Fenêtres en temps réel, converties selon le tempo : à 50 %, 80 ms réelles valent 40 ms de morceau.
  - Un déplacement ou un tour de boucle rouvre les notes à partir de la nouvelle position.
- **Profils** : débutant (±120 ms, ±45 cents), normal (±80 ms, ±30 cents), exigeant (±50 ms, ±20 cents).
- **Mode attente** : le moteur arrête la lecture sur chaque note jusqu'à la bonne hauteur (barrière dans le transport). Les fausses notes jouées entre-temps sont comptées ; aucune note n'est déclarée oubliée.
- **Écran de jeu** :
  - choix du profil, case « Mode attente », score (`64 % · justes 9 · fausses 1 · décalées 2 · oubliées 1 · en trop 1`) ;
  - sur le manche, pendant une seconde : vert si juste, rouge avec la note jouée en contour si fausse, orange avec ← / → et l'écart en ms si décalée, gris barré si oubliée, point rouge à droite du manche si en trop ;
  - sous chaque note de la tablature, une marque de la même couleur ; les notes en trop y apparaissent en point rouge ;
  - « En attente : jouer E4 » en mode attente.
- **Scénario de fautes** : `assets/tabs/scenario-fautes.tex` et `assets/test-audio/synth/scenario_faults.wav` (une fausse note, un retard de 150 ms, une avance de 130 ms, un oubli, une note en trop, une octave), avec les résultats attendus (`scenario_faults.results.csv`).
- Option `--wait-mode` pour les vérifications automatiques.

## Testé

- C++ : chaque règle sur des notes construites (juste, décalage avant et après, fausse note, désaccord au-delà de la tolérance, oubli, note en trop, octave, unisson d'accord, fenêtres au tempo 50 %, mode attente et barrière du transport) ; **scénario WAV passé dans le moteur avec la vraie détection : les cinq types de fautes sont trouvés, aux écarts joués (±20 ms)**.
- C# : cumul de séance (score, dernier résultat par note, essais faux), profils, écran de jeu (envoi des notes attendues, tolérances, mode attente, retours du manche, note en trop, attente affichée, nouvelle séance au retour au début).
- **Vu dans l'appli**, scénario rejoué comme entrée : score `64 % · justes 9 · fausses 1 · décalées 2 · oubliées 1 · en trop 1`, marques dans l'ordre exact du scénario. En mode attente : lecture arrêtée sur le Mi 4, fausses notes comptées, note jouée en contour sur le manche.
- Tests : 36 C++ et 67 C#.

## Critères d'acceptation

- Les cinq types de fautes sont détectés sur des WAV scénarisés : oui, dans le moteur et dans l'appli.
- Le mode attente bloque jusqu'à la bonne note : oui (barrière du transport, testée dans le moteur et vue à l'écran).

## Limites connues

- Quand la note précédente sonne encore (autre corde) ou en legato, la hauteur mesurée au début de la note est un mélange des deux : elle peut s'écarter de 20 à 30 cents. Le détecteur signale ces notes (`GT_NOTE_PITCH_APPROXIMATE`) et l'évaluateur les juge alors sur le demi-ton (±50 cents). Dans un passage lié, la justesse fine n'est donc pas contrôlée.
- Un accord est jugé sur une seule de ses notes en attendant la détection polyphonique (lot 7).

## Dépendances ajoutées

Aucune.

## Après les essais à la guitare (28-29/11/2026)

- **Mode attente aléatoire en boucle, corrigé** : au retour de la boucle, la lecture repart une fraction de bloc après la première note ; le transport ne s'arrêtait que sur les notes encore devant lui. Il s'arrête maintenant aussi juste après la note attendue. Une note juste avant le début de la boucle n'est plus attendue.
- **Une fausse note qui sonne encore ne compte plus qu'une fois** sur la note attendue (le détecteur la signalait en boucle).
- À tempo très lent (une note toutes les 6 s), on joue 100 à 150 ms en avance : ce n'est pas un défaut.

## Mode attente, après la séance « Test détection » (06/12/2026)

L'utilisateur a joué en mode attente un morceau de 14 mesures écrit pour le test (notes seules, même note répétée, hammer-on et pull-off, note après un accord, accords, cases hautes, extrait de *Driving Towards The Daylight*), en enregistrant la guitare brute. Plaintes : des notes non détectées, d'autres surdétectées, l'accord de G le pire.

**Outil de diagnostic** : `engine/tools/replay_wait.cpp` (cible `replay_wait`) rejoue un enregistrement dans le vrai moteur, en mode attente et hors temps réel (7 min de jeu en 45 s). Il affiche :
- chaque attaque, note et verdict ;
- pour chaque attaque, la marge de chaque note attendue dans le spectre et, pour une note seule, ce que l'attaque lui a ajouté.

L'option `--follow` suit la progression réelle du joueur : sans elle, un verdict qui change décale toute la suite de la séance. La liste des notes attendues est un CSV (id, temps, technique, mesure, hauteurs). Il n'y a pas encore d'export intégré : quelques lignes de C# qui chargent le `.tex` avec `SongLoader.Load` et écrivent `Song.Events` suffisent.

**Ce que le rejeu a montré, et les corrections** :

1. **Une note jouée pendant qu'une autre corde sonne était manquée ou lue fausse.** Exemple : le la à vide pendant que le sol de la corde de mi grave sonne encore. Deux notes ensemble ne donnent pas de période nette au détecteur monophonique. Il ne lisait rien pendant 2 s, ou lisait le milieu des deux notes (sol# entre sol et la).
   - **Correction :** en mode attente, chaque attaque sur une note seule est aussi vérifiée dans le spectre, avec l'analyseur des accords. La note attendue est jouée si elle sonne après l'attaque et que ses propres harmoniques ont gagné au moins 6 dB sur la fenêtre juste avant.
   - **Fondamentale seule :** le contrôle ne regarde que la fondamentale de la note attendue. Les harmoniques supérieurs sont partagés : le 2e du mi (E3, 330 Hz) est le 3e du la (A2). En les comptant, un la joué validait un mi attendu (vérifié sur l'extrait, puis testé).
   - **Garde-fou :** ce contrôle ne sert que quand le détecteur n'a rien lu de net pour l'attaque. Une note aiguë peut sembler présente parce qu'elle est un harmonique d'une note plus grave (le mi aigu dans un la grave). Une lecture nette fait donc toujours foi.
   - **Fausse note lue pendant qu'une autre corde sonne :** elle n'est comptée qu'après ce contrôle, et seulement s'il ne trouve pas la bonne note.
2. **Une note qui sonne sautait d'un demi-ton à l'autre toutes les 20 ms**, quand sa hauteur était près de la frontière (la −45 cents lu tour à tour sol# et la). Chaque saut comptait comme une fausse note.
   - **Hystérésis :** sans nouvelle attaque, la hauteur doit s'éloigner d'au moins 0,7 demi-ton de celle du début de la note.
   - **Drapeau :** ces notes sans attaque portent maintenant le drapeau `GT_NOTE_LEGATO`.
   - **En mode attente :** une note legato ne valide que ce qui est écrit lié (hammer-on, pull-off, glissé), sans tolérance d'octave, et ne compte jamais comme fausse note.
   - **Correction de la première lecture :** dans les 0,4 s qui suivent une attaque, un changement de hauteur corrige la lecture de l'attaque, prise pendant que la corde précédente sonnait. Il est permis sans hystérésis mais doit tenir 32 ms au lieu de 16.
3. **Un accord qui s'éteint inventait des attaques.**
   - **Cause :** le sol grave (98 Hz) et le si (123 Hz) de l'accord de G battent à 25 Hz. Le niveau varie de 6 à 8 dB toutes les 40 ms, ce qui donnait environ 30 attaques dans la traîne d'un seul accord. Chacune relançait l'analyse : environ 25 « accord incomplet ». Ces fausses attaques ont aussi validé des accords que l'utilisateur ne venait pas de gratter (mesure 13, double croches de mi mineur).
   - **Correction :** sur des cordes qui sonnent déjà, une attaque doit aussi dépasser la crête des 150 ms précédentes. Il faut +1,2 dB en bande aiguë ou +1,5 dB en niveau global.
   - **Mesures :** le battement ne dépasse jamais sa crête de plus de 0,3 dB, alors que les 19 regrattages de `accord-re-repete.wav` la dépassent d'au moins 2,2 dB.
4. **Le même accord incomplet était compté à chaque battement.** En mode attente, un même verdict sur un même accord ne compte plus qu'une fois. Une deuxième attaque (grattage lent, ou accord rejoué avant le premier verdict) a maintenant sa propre analyse.

**L'accord de G** : dans les grattages refusés, c'est presque toujours **la corde de ré à vide qui ne sonne pas** (−15 à −28 dB sous le seuil), plus rarement le si (case 2 de la corde de la, −5 à −8 dB). Le ré à vide joué seul sonne normalement. C'est très probablement le doigt de la case 2 de la corde de la qui l'effleure. L'accord de D montrait la même chose le 29/11. Le refus est juste, et le manche montre la corde manquante en rouge.

**Mesures sur la séance** (progression réelle suivie, mêmes notes attendues) :

| | Avant | Après |
|---|---|---|
| Fausses notes comptées | 45 | 32 (presque toutes des notes différentes, nettes, pendant les essais aux cases hautes) |
| « Accord incomplet » | 32 | 8 |
| Attaques détectées | 191 | 118 |
| Notes legato (sans attaque) émises | 279 | 69 |

Les notes validées plus tôt sont celles jouées pendant qu'une autre corde sonnait (la, ré, si : 2 à 8 s plus tôt). Cinq notes ne seraient plus validées comme pendant la séance :
- un glissé de la case 1 à la case 2 sans regratter, qui n'est plus pris pour la note puisqu'elle n'est pas écrite liée ;
- quatre accords que l'ancienne version validait sur une fausse attaque.

**Tests** (`engine/tests/wait_mode_real_tests.cpp`, extraits de la séance dans `assets/test-audio/real/`) : la sur sol qui sonne, la qui sonne puis si, ré sur si qui sonne, traîne d'un accord de G (une seule attaque), G sans le ré à vide (incomplet, dit une fois). Les cinq échouent avec l'ancien moteur. Un sixième vérifie qu'un la joué sur le sol ne valide ni un mi (E3) ni un mi grave (E2) attendus. Tous les tests existants passent, dont les 19 regrattages réels de l'accord de ré.

**Reste à faire** :
- Le contrôle par spectre ne sert qu'en mode attente. En lecture normale, une note jouée pendant qu'une autre corde sonne peut encore être manquée.
- Une note legato fausse n'est pas comptée en mode attente.
- Build, corrigé le même jour : Ninja ne lisait pas les dépendances d'en-têtes, si bien qu'un en-tête modifié ne recompilait pas les `.cpp` qui l'incluent.
  - Cause : `cl` écrit les espaces insécables de « Remarque : inclusion du fichier : » dans la page de code de la console (850 : octet `FF`), alors que le préfixe détecté par CMake est en UTF-8 (`C2 A0`).
  - Correction : `tools/enter-dev-shell.ps1` passe la console en UTF-8 (65001). Le compilateur a été redétecté et le moteur reconstruit à neuf.
  - `VSLANG=1033` ne marche pas ici : Visual Studio n'a que le pack de langue français.
  - Vérifié : toucher `note_detector.h` recompile les 18 fichiers qui l'incluent.

Dépendance ajoutée : aucune.

## Corde rejouée pendant qu'elle sonne (06/12/2026, soir)

- **Constaté** sur la prise de 17 h 47 (« Shaped Heart Box », drop C#, cordes laissées sonner) :
  - **Ce qui s'est passé :** le D#3 (corde de ré, case 2) est rejoué alors qu'il sonne encore depuis la 2e note, avec le G#2 et le G#3. Le niveau ne monte que de 3,9 dB, et le seuil d'attaque était de 6 dB. Le moteur n'a donc vu aucune attaque.
  - **Conséquence :** le mode attente est resté bloqué 20 s sur ce D#3, pendant que tu jouais la suite.
  - **Même défaut sur la séance « Test détection » :** les notes aiguës jouées sur des basses qui sonnent montent peu le niveau général. Le mi5 joué à 238 s n'a été reconnu qu'à 292 s.
- **Correction (détecteur) :** au-dessus de cordes qui sonnent, une montée de 3 dB suffit, à condition que le niveau dépasse aussi son pic des 150 ms précédentes, comme avant.
  - Pas dans les 0,2 s qui suivent une attaque : un accord gratté continue de monter pendant environ 120 ms, et l'accord de sol qui s'éteint redonnait sinon 3 fausses attaques.
- **Mesuré :**
  - **Prise de 17 h 47 :** le D#3 rejoué est validé, puis le E2, le B2 et le E2 suivants.
  - **Séance « Test détection » (rejeu suivi) :** 129 attaques au lieu de 118, 72 notes justes au lieu de 69. Les attaques ajoutées sont des notes réellement jouées, vérifiées au spectre (mi5, si4, mi4, sol4, accords regrattés).
- **Testé :**
  - nouvel extrait réel `re-diese-rejoue-qui-sonne.wav` : le test échoue avec l'ancien seuil et passe avec le nouveau ;
  - les 6 autres tests réels passent toujours.
- **Reste, vu dans les mêmes prises :**
  - **Mi grave touché avant une note aiguë :** sur la séance « Test détection », la corde de mi grave est souvent touchée 130 à 200 ms avant une note aiguë, sans doute par le médiator. Elle compte alors une fausse note, et la note aiguë qui suit (dans les 0,2 s) ne bénéficie pas du seuil abaissé.
  - **Semi-ton voisin d'une harmonique :** au contrôle du spectre, un D#3 attendu paraît présent quand on joue un E2, parce que l'harmonique E3 de ce E2 déborde sur la fréquence du D#3, un demi-ton plus bas. Ce contrôle n'est utilisé que si le détecteur n'a rien lu de net, et c'est ce qui le protège ici.
  - `replay_wait` vérifie maintenant une note seule sur sa fondamentale, comme l'évaluateur.
- **Suite le même soir (prise de 18 h 42) :** le même D#3 rejoué, mais cette fois sous un G#3 qui sonne plus fort. Le niveau général ne bouge que de 1 dB : aucun seuil d'attaque ne peut le voir.
  - **Correction (évaluateur, mode attente, note seule) :** la bande de la note attendue est suivie toutes les 10 ms. Il s'agit de sa fondamentale, mesurée sur au moins 6 périodes, entre 50 et 100 ms.
    - **Signature d'une corde rejouée :** sa bande chute d'au moins 15 dB, parce que le médiator arrête la corde, puis remonte d'au moins 15 dB à son niveau d'avant (à 8 dB près).
    - Il faut que la note sonnait avant et sonne après, au-dessus de −50 dBFS : le bruit d'un silence fait varier une bande de 20 dB.
    - La note est ensuite confirmée au spectre (170 ms), sauf si une autre note a été lue nettement autour.
  - **Contrôle du spectre d'une note seule :** son maximum ne doit plus s'appuyer sur le bord de la plage de ±35 cents. Sinon, c'est la pente d'une harmonique voisine. Exemple : un E3 joué faisait valider le D#3 attendu.
  - **Mesuré :**
    - prise de 18 h 42 : 7 notes justes sur 7, aucune fausse (avant : bloqué sur le D#3, puis un D#3 validé à tort sur un E3) ;
    - prise de 17 h 47 : inchangée ;
    - séance « Test détection » : 73 justes au lieu de 72. Un G4 joué sans attaque visible (vérifié au spectre) est maintenant validé.
  - **Testé :**
    - 2 nouveaux extraits réels, `re-diese-rejoue-sous-sol-diese.wav` et `silence-bruit.wav` ;
    - chacun des deux tests échoue sans la partie de la correction qu'il couvre.
- **Prise de 20 h 19 (« ce n'est pas mieux ») :** le moteur restait bloqué sur la 3e note du riff, le G#3.
  - **Octave lue de travers :** le G#3 est joué pendant que le G#2 et le D#3 sonnent. La bande du G#3 contient déjà la 2e harmonique du G#2 et ne monte que de 5 dB. Le détecteur a lu G#2 +33 cents, alors que les deux cordes sont justes (+4 et +6 cents au spectre). La tolérance d'octave s'appliquait, mais 33 cents dépassent les 30 du profil Normal : le moteur comptait une fausse note.
  - **Correction (évaluateur, note seule) :** une lecture à l'octave de la note attendue est une erreur de détection. Ses cents mesurent le mélange des deux octaves, pas la corde jouée. Elle est donc jugée au demi-ton près (50 cents), et validée sans écart affiché.
  - **Corde qui résonne pendant qu'on étouffe :** en mode attente, une note lue sans attaque (hauteur approximative, aucun contrôle d'attaque en cours) ne compte plus comme fausse note. C'était un A2 lu pendant que les cordes étaient étouffées avant un E2. Une telle lecture valide toujours la note attendue si c'est la bonne.
  - **Mesuré :**
    - prise de 20 h 19 : 7 justes, 2 fausses, contre 2 justes et 5 fausses avant. Les deux fausses restantes sont réelles : le G#2 rejoué pour recommencer le riff, et le C#2 joué alors que le E2 de fin de mesure était attendu (au spectre, la corde de G#2, case 3, a sonné à sa place) ;
    - prises de 17 h 07, 17 h 47 et 18 h 42 : mêmes notes justes. À 18 h 41, une fausse note de moins : un C#2 lu à très bas niveau, sans attaque ;
    - séance « Test détection » : 73 justes, 32 fausses au lieu de 34. Les deux fausses retirées étaient un E2 d'accord qui résonnait, lu sans attaque pendant qu'un C5 et un A3 étaient attendus.
  - **Testé :** 2 nouveaux extraits réels, `sol-diese-sur-son-octave.wav` et `cordes-etouffees-avant-mi.wav`. Chacun des deux tests échoue sans la partie de la correction qu'il couvre.
  - **Limite connue :** jouer le G#2 au lieu du G#3 valide aussi la note. C'était déjà le cas avec la tolérance d'octave.
- **Prises de 20 h 46 et 21 h 17 :** toujours bloquées en fin de mesure 1, pour deux raisons.
  - **L'octave au-dessus d'une note qui sonne :** le E3 (7e note) est joué pendant que le E2 sonne. Sa fondamentale est la 2e harmonique du E2 et ne bouge presque pas. Le détecteur ne voit ni attaque ni hauteur, et le contrôle du spectre ne voit pas monter la note.
    - **Correction (évaluateur, mode attente, note seule) :** le suivi de bande mesure aussi la 2e harmonique de la note attendue, ainsi que la fondamentale et la 3e harmonique de l'octave du dessous. Sur la corde nouvelle, la 2e harmonique monte de 6 à 15 dB et le reste 30 ms, par rapport au plus fort des 80 à 150 ms d'avant (battements). Pendant ce temps, la note du dessous ne monte pas et ne creuse pas, sinon c'est elle qui est rejouée.
    - Il faut que l'octave du dessous sonne et que la 2e harmonique dépasse −50 dBFS. Sans cette porte, un G5 dans le bruit, à −60 dBFS, validait un G4 dans la séance « Test détection ».
    - La note est validée 100 ms après, si aucune autre note n'a été lue nettement autour. Le contrôle du spectre (170 ms) n'apprend rien ici, et il retardait trop la note suivante.
    - Le suivi de bande d'une nouvelle note attendue part de 150 ms en arrière. Avec une tablature qui attend un B2 en 8e note, c'est ce qui fait trouver le B2 rejoué 300 ms après le E3 dans la prise de 21 h 17 (15 notes justes au lieu de 14). Le test réel passe aussi sans ce recul.
    - Risque non testé : un A2 joué pendant que le E2 sonne, quand le E3 est attendu. La 3e harmonique de l'A2 est la 2e du E3 : sans lecture nette de l'A2, le E3 serait validé à tort.
  - **La 8e note de la mesure 1 :** la tablature demande un E2 (case 3, corde 6). Dans les 4 prises de 17 h 47 à 21 h 17, c'est la case 3 de la corde 5 (B2) qui est rejouée, et le E2 ne sonne jamais. Avec un B2 à la place, la prise de 21 h 17 passe entièrement : 15 notes justes, aucune fausse. La décision sur la tablature revient à l'utilisateur.
  - **Mesuré** (tablature actuelle) : prise de 20 h 19, 9 justes et 1 fausse (7 et 2 avant) ; prise de 21 h 17, le E3 est validé ; autres prises et séance « Test détection » inchangées.
  - **Testé :** extrait réel `riff-mi-aigu-sur-mi-grave.wav`, la mesure entière. Le test échoue sans la nouvelle règle.
