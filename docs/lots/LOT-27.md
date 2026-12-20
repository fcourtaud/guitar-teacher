# Lot 27 — Les tours de la boucle, l'accélération et l'annonce vocale

Demandé le 20/12/2026 : garder l'historique de chaque passage de la boucle (« tour 1, 50 %, tour 2, 60 %… »), puis monter le tempo quand la boucle est maîtrisée. Décisions de l'utilisateur pour la montée :
- jamais tant qu'il reste des fautes ;
- une hausse proportionnelle à la réussite ;
- un message explicite, vocal si possible, avant la boucle plus rapide.

Le lot corrige aussi le risque laissé par le lot 26 : des verdicts de l'écoute comptés dans la séance.

## Fait

### Les tours de la boucle (`app/Core/Evaluation/LoopLaps.cs`)
- **Un tour** est un passage complet de la boucle, de son début à sa fin. `LoopLapTracker` suit les positions et les verdicts du moteur. Pour chaque tour, il garde :
  - le numéro ;
  - le % de réussite, calculé comme le score de la séance (`SessionResults`, notes en trop comprises) ;
  - les fautes : fausses, hors temps, oubliées, en trop, accords incomplets ;
  - le tempo ;
  - la boucle : mesures, ou mesure et temps pour une boucle entre deux notes.
- **Début et fin d'un tour.**
  - Un tour commence quand la lecture passe au début de la boucle : départ, ou retour de boucle. Partir du milieu de la boucle (clic sur la partition) ne compte pas comme un tour.
  - Le retour de boucle se voit au saut de position en arrière. Le tour qui finit reste ouvert jusqu'à ce que toutes ses notes soient jugées, ou au plus tard jusqu'au milieu du tour suivant.
  - Le verdict de la dernière note arrive souvent après le retour de boucle (« oubliée » au bout de la fenêtre de tolérance). Il va au tour qui finit : une note de la deuxième moitié de la boucle, pas encore jugée dans ce tour, lui revient.
- **Tour interrompu.** Le tour est gardé, avec ses notes jugées, mais marqué incomplet et laissé hors de la courbe. C'est le cas pour :
  - un seek (« Revenir au début », clic sur la partition, décompte) ;
  - un changement de boucle ;
  - un tempo changé ou le mode attente basculé en cours de tour ;
  - une pause de plus de 10 s ;
  - la fin de séance.

  Un tour où rien n'a été joué n'est pas gardé, et son numéro resservira.
- **Pause courte (Espace).** Une pause reprise dans les 10 s garde le tour : il reprend là où le moteur s'était arrêté (lot 26). 10 s laissent le temps de souffler ou de remettre un doigt. Au-delà, le tour ne dit plus ce qu'on sait enchaîner.
  - La reprise passe par un Seek à l'endroit de la pause. Un Seek qui tombe à moins de 0,3 s de là où en était le morceau garde donc le tour ; tout autre Seek le coupe.
  - En mode attente, le morceau retenu sur une note n'est pas en pause : une hésitation de plus de 10 s sur une note ne coupe pas le tour.
- **Tempo changé après la dernière note.** Si toutes les notes du tour sont déjà jugées, le tour reste complet. C'est le cas de l'accélération, appliquée au retour de boucle.
- **Réussite en mode attente.** Un tour est réussi quand chaque note est juste **au premier essai**, comme le score de la séance du lot 9 : une fausse note avant la bonne reste une faute du tour. Sinon, un tour en mode attente finirait toujours à 100 %, puisque la partition ne repart que sur la bonne note.
- **Tour parfait** (ce qui fait monter le tempo) : un tour complet, toutes les notes justes au premier essai, aucune note en trop.

### À l'écran
- **En jeu** (plein écran) : une puce dans la bande du haut, « Tour 7 — 80 % (tour 6 : 70 %) ». Hors plein écran : la même ligne en tête de « Ce que l'appli a entendu ».
- **Bilan de séance** : la carte « Tours de la boucle ».
  - Une phrase résume les tours : « 8 tours complets : le premier à 25 %, le dernier à 100 % (meilleur : 100 %) ».
  - Une petite courbe montre une barre par tour : le score au-dessus, le numéro et le tempo en bpm dessous. Les tours interrompus sont en gris.
- **Historique** :
  - la section « Tes boucles » montre, pour les deux dernières boucles travaillées sur le morceau, la moyenne des tours complets jour par jour, avec le nombre de tours et le tempo, et l'écart depuis le premier jour (`LoopProgress`) ;
  - le détail de chaque séance se termine par « · tours : 50 → 60 → 75 % ».

### Stockage
- Nouvelle table `laps` dans `history.db`, reliée à `sessions` par `session_id`, avec un index.
- La migration se fait par `CREATE TABLE IF NOT EXISTS` à l'ouverture, comme les tables du lot 25. Une base d'avant s'ouvre telle quelle, ses séances sans tours. Test : `ADatabaseOfBefore_IsReadAsItWas_AndTakesLaps`.
- Les tours sont écrits dans la même transaction que la séance.
- Supprimer un morceau (lot 23) supprime ses tours. L'export de la bibliothèque (lot 23) n'emporte que les fichiers et les étiquettes, donc pas les tours.

### L'accélération (`app/Core/Evaluation/TempoRamp.cs`)
L'option « Accélérer quand c'est réussi » est dans les réglages de l'écran Morceau, **éteinte par défaut**. Ses valeurs sont dans un petit menu ⚙ à côté de l'interrupteur, car la colonne des réglages est pleine.

- **Jamais avec une faute.** Il faut 2 tours parfaits de suite au même tempo (réglable de 1 à 10). Une faute remet le compte à zéro.
- **Hausse proportionnelle.**
  - La hausse vaut `pas max × part des tours parfaits` parmi les 4 derniers tours complets à ce tempo, arrondie et bornée entre 2 et 5 points.
  - Exemples : 2 tours parfaits sur 2 donnent +5 ; une faute puis 2 parfaits, +3 ; 2 fautes puis 2 parfaits, +3.
  - Pourquoi 2 à 5 points : à 80 bpm, 5 % font 4 bpm, une marche qu'on sent sans être déstabilisé. En dessous de 2 %, la différence ne s'entend pas.
- **Plafond.** Le tempo du morceau (100 %) par défaut, réglable de 40 à 150 %.
- **Revenir au tempo précédent.**
  - Un bouton dans les réglages, et « ↶ 80 % » dans la bande du plein écran.
  - Chaque hausse est empilée : on redescend marche par marche.
  - Changer le tempo à la main ou changer de boucle repart de zéro.
- **Redescente automatique.**
  - Après 3 tours complets de suite sous 60 %, l'appli revient au tempo d'avant la dernière hausse, jamais sous le tempo choisi à la main.
  - 3 tours, parce qu'un tour raté arrive après chaque accélération, le temps de s'y faire. Deux, c'est encore de l'adaptation ; trois, c'est trop rapide.
  - 60 %, parce que c'est le seuil sous lequel le lot 10 conseille déjà de ralentir.
  - Le nombre de tours et le seuil sont gardés dans `settings.json` (`TempoRamp.FailedLaps`, `TempoRamp.FailedBelow`) sans être à l'écran.
- **Quand le tempo change.**
  - La décision tombe dès que le dernier tour est réglé, c'est-à-dire au verdict de sa dernière note, en général juste avant la fin du tour.
  - Le nouveau tempo s'applique au début du tour suivant. Le tour qui finit reste au même tempo et complet.

### L'annonce
- **À l'écran :** un bandeau en haut, au-dessus du jeu, pendant 4 s : « La prochaine boucle sera plus rapide : 84 → 88 », en bpm. Le bpm est celui du début de la boucle : dans un morceau qui change de tempo, c'est celui de la boucle, pas celui du début du morceau. En redescente : « Trop de tours ratés : la prochaine boucle sera plus lente : 88 → 84 ».
- **À la voix, au casque :** « Plus vite : 88. » ou « Moins vite : 84. », dans la langue de l'appli. Le nombre est simple à dire, d'où une phrase courte avec le tempo plutôt qu'une phrase fixe.
- **Synthèse.**
  - La voix vient de `Windows.Media.SpeechSynthesis` (WinRT), joignable depuis la cible `net10.0-windows10.0.19041.0` de l'appli. **Aucune dépendance nouvelle.**
  - Les phrases possibles (chaque hausse possible au tempo actuel, plus la redescente) sont synthétisées **à l'avance**, hors du fil audio, quand l'option est activée et à chaque changement de tempo.
  - Le WAV est lu en mémoire (16 bits ou flottant 32 bits, mis en mono), et le silence autour de la phrase est coupé. « Plus vite : 88 » dure 1,7 s au lieu de 2,7.
- **Lecture par le moteur.** Avec ASIO, le son de Windows n'arrive pas forcément au casque : c'est donc le moteur qui joue.
  - Le nouveau composant `engine/src/announcer.{h,cpp}` passe par une API C minimale :
    - `gt_set_voice_clips` remplace la liste des échantillons. Le moteur les copie et les ramène à une sonie de 1. La passation est celle du guide : on retire le pointeur, on attend deux callbacks, puis on libère.
    - `gt_play_voice_clip(k)` joue l'échantillon k tout de suite ; `-1` coupe.
  - Dans le fil audio : un échange atomique, un rééchantillonnage linéaire à la fréquence du périphérique, un mélange sur toutes les sorties. Pas d'allocation, pas de verrou.
  - Le volume suit celui de la guitare, comme l'accompagnement du lot 26 (`Guide::referenceLevel()`), à 70 %. La voix ne passe que par la sortie : la détection lit toujours l'entrée brute (règle 5).
- **La voix n'est pas coupée par la suivante.** Remplacer la liste des échantillons dans le moteur arrête celui qui joue. Or le nouveau tempo, appliqué au retour de boucle, fait préparer les phrases du tempo suivant pendant que la voix parle encore. La nouvelle liste attend donc la fin de l'annonce en cours.
- **Pas d'attente sans périphérique.** La passation attend deux callbacks audio. Sans périphérique ouvert, il n'en vient aucun, et chaque clic sur le tempo aurait figé l'écran 0,5 s. Le moteur saute maintenant l'attente quand le périphérique ne tourne pas (`AudioCallback::isRunning`). Le test d'API passe de 1,04 s à 0,008 s.
- **Sans voix pour la langue :** un signal de deux notes (la5 puis mi6, 0,42 s), différent du clic du métronome, plus le bandeau. Sur ce PC, seules des voix françaises sont installées (Hortense, Julie, Paul) : en anglais, allemand et espagnol, c'est le signal qui sonne.
- **Couper la voix :** la case « Annonce vocale » (menu ⚙) coupe la voix et le signal ; le bandeau reste.

### Le risque laissé par le lot 26
Quand une écoute s'arrête (« Jouer » pendant l'écoute, fin du morceau, Échap), le moteur peut encore envoyer des verdicts. Il les a donnés en jouant l'écoute, avant d'avoir reçu la pause.

`StopListening` arme maintenant un filtre. Les verdicts (Evaluation, NoteOn, Onset) sont ignorés jusqu'à l'écho `GT_EVENT_TRANSPORT` du `Seek(listenStart)` envoyé juste après la pause. Le moteur pousse cet écho au début du bloc qui applique la commande, avant les verdicts de ce bloc : tout ce qui suit vient d'après l'arrêt.

Le filtre ne peut pas rester bloqué. Il est levé au retour du moteur prêté à un autre écran, qui n'a pas vu l'écho, et au bout d'une seconde si l'écho ne vient pas (périphérique arrêté entre-temps).

Tests : `VerdictsOfTheListening_SentBeforeTheEngineObeyedItsStop_AreNotCounted` et `TheEngineLentDuringAListening_TheVerdictsCountWhenItComesBack`.

### Aide et textes
- 31 textes `Laps_*` en français, anglais, allemand et espagnol.
- Aide du site :
  - `aide/attente-boucle.html` : sections « Les tours de la boucle » et « Accélérer quand c'est réussi » ;
  - `aide/progression.html` : section « Tes boucles, jour après jour ».

  Traduites dans `tools/site-langues/tr_{en,de,es}.py` (ces deux pages seulement), puis régénérées.

## Testé
- `.\build.ps1` vert : moteur et appli : 94 tests moteur, 783 tests .NET.
- **Moteur** :
  - `announcer_tests.cpp` : silence tant qu'on ne demande rien, un seul passage, lecture à la bonne cadence (22,05 kHz sur 44,1), arrêt, relance, numéro inconnu, liste vide, `loudestRms` ;
  - `api_tests.cpp` : arguments refusés, copie des échantillons, liste vidée, appels avant `gt_init`.
- **.NET** (`app/Tests/Lot27Tests.cs`) :
  - découpage en tours : passages, verdict tardif de la dernière note, seek et changement de boucle, pause courte et longue, tempo en cours de tour et après la dernière note, départ du milieu, mode attente au premier essai ;
  - accélération : pas de hausse avec une faute, hausse proportionnelle, plafond, retour, redescente, jamais sous le tempo choisi, option éteinte ;
  - stockage : tours gardés avec la séance, base d'avant migrée, suppression du morceau, progression jour par jour ;
  - écran : indicateur, bilan, hausse annoncée à l'écran et à la voix puis appliquée au tour suivant (sans remplacer les échantillons pendant la voix), retour, signal sans voix, tempo changé à la main, bpm de la boucle dans un morceau qui change de tempo, pause et reprise à l'Espace au travers du ViewModel ;
  - risque du lot 26 corrigé ;
  - lecture du WAV, silence coupé, signal.
- **Voix Windows** essayée sur ce PC : français synthétisé (16 kHz, 1,7 s) ; anglais, allemand et espagnol absents, d'où le signal.
- **Captures hors écran** (Avalonia headless, sans moteur, données dans un dossier temporaire). L'appli de l'utilisateur tournait et n'a pas été touchée. En français et en anglais :
  - plein écran avec la puce du tour et le bandeau d'accélération ;
  - réglages avec l'option et « Revenir au tempo précédent » ;
  - bilan avec la courbe des tours ;
  - Historique avec « Tes boucles ».

## Non vérifié
- L'appli n'a pas tourné avec le vrai moteur dans ce lot. L'appli de l'utilisateur était ouverte, et la mienne aurait pris sa place (instance unique). Restent donc non essayés de bout en bout : l'annonce à travers P/Invoke, son volume au casque et la hausse au moment du retour de boucle. Les tests du moteur (lecteur seul, API) et du ViewModel (faux moteur) couvrent chaque moitié séparément.
- Le texte « · tours : … » des séances de l'Historique n'apparaît sur aucune capture.

## Reste à faire / à vérifier avec la guitare
- Tout ce qui s'entend, dans `docs/a-tester-avec-la-guitare.md` (section du lot 27) :
  - la voix au casque en ASIO et son volume par rapport à la guitare ;
  - l'enchaînement de la hausse au retour de boucle ;
  - les tours sur une vraie boucle jouée, dont le verdict tardif de la dernière note.
- La voix d'une phrase longue peut déborder sur le début du tour suivant à tempo rapide : 1,7 s pour « Plus vite : 88 ». À juger à l'oreille. On pourrait l'annoncer plus tôt (au début du dernier tour parfait) si c'est gênant.
- Les voix anglaises, allemandes et espagnoles s'installent dans Windows (Paramètres › Heure et langue › Voix). L'appli les prend dès qu'elles existent.
- La tablature n'est pas dessinée sur les captures hors écran (« Rendu de la tablature… »). Le manche est masqué : sa police n'est pas trouvée hors écran.
