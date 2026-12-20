# Lot 26 — Écouter le morceau, et le défaut de la première note

Demandé le 20/12/2026. En cours de lot, l'utilisateur a ajouté cinq demandes :
- la touche Espace ;
- le renommage de « Partition » ;
- le volume de l'accompagnement ;
- un bouton « Revenir au début » ;
- l'ordinateur qui ne se met pas en veille pendant le jeu.

## Fait

### Le défaut de la première note (commit `90b251c`)
L'utilisateur a précisé le symptôme : la première note est **comptée comme jouée** avant qu'il ait joué quoi que ce soit. Le son (cas a) a été vérifié en même temps.

Deux causes, reproduites hors ligne. Chacune a un test qui échouait avant la correction (`engine/tests/first_note_tests.cpp`).

1. **Ordre de traitement dans le bloc audio, en mode attente.** La barrière qui retient le morceau sur la note attendue était calculée *avant* d'appliquer les commandes du bloc (Seek, Play) et avant de prendre la nouvelle liste de notes. Trois cas en découlaient :
   - un Seek puis un Play dans le même bloc ;
   - un morceau chargé alors que le transport était déjà sur sa première note ;
   - le retour en début de boucle.

   Dans ces trois cas, le transport passait la note 0. L'évaluateur la sautait et le guide la jouait.
   - Avant la correction : position 1,0 au lieu de 0, crête du guide 0,2, retour de boucle à 0,00267 au lieu de 0.
   - Maintenant, le bloc fait dans l'ordre :
     1. appliquer les commandes du transport ;
     2. remettre à zéro l'activité du joueur sur Play ou Seek ;
     3. relancer l'évaluateur à la nouvelle position (ou lui faire prendre la nouvelle liste) ;
     4. poser la barrière ;
     5. faire avancer le morceau.
   - En mode attente, un retour de boucle tombe exactement sur le début de la boucle, où sa première note est attendue.
2. **Un accord qui résonne encore au moment de « Jouer ».** Cas réel : `assets/test-audio/real/accord-sol-qui-resonne.wav`, Play à 1,5 s, décompte de 3 s à 50 %.
   - Pendant le décompte, les heuristiques de spectre du mode attente déclaraient la note attendue (D4 ou D5) JUSTE à 2,06 s, sans aucune attaque. Les deux heuristiques en cause : la « reprise de corde » (creux puis remontée) et « l'octave au-dessus d'une note qui sonne ».
   - Correction : tant que le joueur n'a pas attaqué une note depuis le dernier Play ou Seek, la note attendue n'est jamais validée sur le seul spectre (`Evaluator::playerActed`). Une attaque non liée (`onOnset`, ou une NoteOn qui n'est pas legato) lève ce verrou.
   - Test avec et sans mode attente : seul MANQUÉ est permis.

Le mode sans attente n'avait pas de faux JUSTE : il ne juge que sur des attaques dans la fenêtre. Des cordes à vide de synthèse, justes puis désaccordées de quelques cents, n'ont donné aucun faux verdict.

### Écouter le morceau
Bouton « Écouter le morceau » / « Arrêter l'écoute » sous les réglages, avec la case « avec métronome ».
- L'appli joue le morceau tel qu'il doit être joué, de l'endroit où est le curseur jusqu'à la fin. Seul le tempo de travail compte :
  - pas de mode attente : l'évaluateur passe hors attente sans toucher au réglage ;
  - pas de boucle ;
  - pas de décompte ;
  - pas de session : les verdicts du moteur sont ignorés, rien n'est noté ni enregistré.
- La tablature et le curseur défilent comme en jeu. Le son va au casque uniquement, par la voix du guide (ou l'instrument du lot 13) et le métronome si la case est cochée.
- **Fin** : à la fin du morceau, sur « Arrêter l'écoute », sur « Jouer », si un autre morceau s'ouvre, sur un autre écran, et quand le moteur est prêté à l'écran Enregistrer.
  - Les réglages de jeu sont rendus au moteur : mode attente, boucle, métronome, accompagnement.
  - Le curseur revient là où l'écoute a commencé.
  - « Jouer » lance ensuite la séance depuis ce point.
- Pendant l'écoute, changer le mode attente, la boucle ou le métronome est enregistré mais n'est pas envoyé au moteur. `StopListening` l'applique à la fin.
- **La boucle A-B ne s'applique pas** à l'écoute. Écouter sert à entendre le morceau tel qu'il est, enchaîné. Une boucle répétée sans fin n'aurait pas de fin naturelle, et le point de départ (le curseur) suffit à écouter un passage. C'est le choix proposé par défaut.
- Une séance en cours est close et enregistrée au début d'une écoute, sans afficher son bilan : écouter, c'est faire une pause dans le jeu.
- Volume : celui de « Jouer accompagné ». À 0 %, l'écoute prend 80 %, sinon on n'entendrait rien.
- La case « avec métronome » est gardée d'une séance à l'autre (`PracticeSettings.ListenWithMetronome`).
- API C : rien de nouveau. L'écoute n'utilise que l'existant : `gt_transport`, `gt_set_loop`, `gt_set_wait_mode`, `gt_set_metronome`, `gt_set_guide`.

### La touche Espace
- Sur l'écran Morceau, plein écran ou non, Espace met en pause et reprend :
  - pendant le jeu (décompte compris) ;
  - quand une séance est en pause ;
  - pendant l'écoute.
- La pause est **mémorisée** (« mis en pause par le joueur ») au lieu de comparer des positions. Le moteur s'arrête un bloc ou plus après l'envoi de la pause.
  - La reprise repart là où le moteur s'est arrêté, **sans décompte**. Un décompte rejouerait les notes d'avant la pause et les jugerait deux fois.
  - Un clic sur la tablature, la boucle ou un retour au début effacent cette mémoire. Le départ suivant prend alors le décompte, s'il est activé.
- La touche est traitée dans le tunnel de la fenêtre (`e.Handled`). Un bouton qui a le focus ne la reçoit donc pas en plus comme un clic.
- Rien n'est intercepté quand le focus est dans une zone de texte.
- Quand rien ne tourne et qu'aucune séance n'est en cours (hors plein écran), Espace reste au contrôle qui a le focus.

### « Revenir au début »
- Il y a deux boutons :
  - le bouton ⏮ existant, sur la carte de la tablature ;
  - un nouveau bouton ⏮ dans la barre du plein écran.
- Raccourci : la touche **Début** (`Home`), sans modificateur et hors zone de texte. Elle n'était utilisée nulle part. Retour arrière a été écarté : il sert dans les champs.
- L'action ramène au début de la boucle si elle est active (mesures ou deux notes), sinon au début du morceau.
- Si le morceau tournait, il repart, avec le décompte s'il est activé, comme un nouveau « Jouer ».
- **Question** : elle n'apparaît que si la séance a déjà des notes jugées. Le morceau se met en pause pendant la question.
  - « Recommencer à zéro » :
    - la partie déjà jouée est **enregistrée** dans l'historique comme une séance, sans afficher son bilan ;
    - les compteurs repartent de zéro.

    C'est cohérent avec l'ancien retour au début et avec l'ouverture d'un autre morceau, qui closent et enregistrent la séance. Une séance jouée n'est jamais perdue.
  - « Garder les statistiques » : retour au début, la séance et ses compteurs continuent. Le départ suivant ne relance pas de séance.
  - « Annuler » ou Échap : rien ne bouge. Un morceau qui tournait reste en pause.
- Pas de « Ne plus demander » : il aurait fallu un réglage de plus et un moyen de revenir dessus. La question n'apparaît que quand il y a quelque chose à perdre.

### « Partition » devient « Jouer accompagné »
« Jouer accompagné », « Play along », « Mitspielen », « Tocar acompañado ».
- Changé partout où l'option apparaît :
  - l'interrupteur, son infobulle et son nom d'accessibilité ;
  - le libellé du volume (« Volume de l'accompagnement ») ;
  - l'écran Audio (« Instrument de l'accompagnement ») ;
  - les messages de l'instrument (« Accompagnement : notes FreePats ») ;
  - l'aide de l'Éditeur, qui renvoie maintenant à « Écouter le morceau » ;
  - l'aide du site.
- Le vocabulaire reste distinct d'« Écouter le morceau » : on *joue accompagné*, on *écoute* le morceau.
- L'interrupteur occupe maintenant une ligne entière au-dessus de son volume. « Jouer accompagné » était coupé dans la colonne de 350 px (vu sur la capture).

### Le volume de l'accompagnement
Le défaut signalé : le guide était bien trop fort, l'utilisateur devait jouer à 5 %. Le gain du moteur était absolu, en pleine échelle (`0,25 × gain` pour les cordes de synthèse, crête à 1 pour les notes enregistrées). Or une guitare sur l'entrée instrument d'une interface est autour de −20 à −30 dBFS.

- **Référence mesurée et stable : le niveau d'attaque des notes que le joueur pique.**
  - C'est la même mesure que la `level` des NoteOn du détecteur : la plus grande valeur efficace sur 16 ms, prise sur le signal brut. Elle est faite sur le thread audio, à chaque note non legato, accordeur compris.
  - Le moteur la lisse en dB (moyenne exponentielle, 10 %). Une note isolée plus forte de 20 dB ne déplace la référence que de 2 dB.
  - Avant toute note : −20 dBFS.
  - Le guide passe par le même chemin que la guitare brute : sommé avec elle, puis l'effet. La comparaison sur le signal brut est donc la bonne.
- **Les voix sont ramenées à un niveau d'attaque connu :**
  - cordes de synthèse : 0,224 à pleine ligne. Mesuré de E1 à C7 : écart de ±2,6 dB autour de cette valeur ;
  - notes enregistrées : ramenées à un niveau d'attaque de 1, au lieu d'une crête à 1 ;
  - accord de n cordes : chaque corde reçoit 1/√n (posé par `strum`), car la référence est l'attaque de l'accord entier.
- `gt_set_guide(on, gain)` : un gain de 1 donne au guide le niveau d'attaque du joueur.
- **Courbe de l'appli (`AccompanimentVolume`), en dB :**

  | Curseur | Niveau |
  |---|---|
  | 100 % | niveau de la guitare |
  | 75 % | −10 dB |
  | 50 % | −20 dB |
  | 1 % | ≈ −40 dB |
  | 0 % | coupé |

  À 0 %, le guide est éteint : ce qui sonne est fondu en 10 ms, puis les voix sont arrêtées. Plus aucun traitement n'est audible.
- Valeur par défaut : 80 % (−8 dB).
- L'ancien réglage `GuideVolume` n'est pas relu : ses pourcentages étaient d'une autre échelle. Il est remplacé par `AccompanimentVolume`. Les 5 % actuels de l'utilisateur deviennent donc 80 % au premier lancement.
- **Un instrument (VST3, lot 13)** est multiplié par le même gain, mais à partir de son propre niveau : rien ne relie le niveau d'un instrument échantillonné à la guitare du joueur. 0 % le coupe aussi.
- **Tests hors ligne :**
  - pour chaque note de E1 à C7, à deux niveaux de jeu (−34 et −20 dBFS), le guide à 100 % est à moins de 3,5 dB de l'attaque du joueur, et à 50 % à moins de 3,5 dB de −6 dB ;
  - une note enregistrée est à moins de 2 dB ;
  - la référence suit les attaques réelles de `accord-re-repete.wav` (21 attaques, écart 0,14 dB) ;
  - le même accord de ré joué par le guide : **−27,0 dB contre −26,6 dB** pour le joueur, crête 0,13, sans saturation ;
  - éteint, le guide est silencieux (< 1e-3) en moins de 50 ms.

### Pas de mise en veille pendant le jeu
- `IKeepAwake` (`app/App/Services/KeepAwake.cs`) appelle `SetThreadExecutionState`.
  - `ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED` tant que le morceau tourne, décompte, attente d'une note et écoute compris.
  - `ES_CONTINUOUS` seul sinon.
- Appel toujours depuis le thread de l'interface : la demande appartient au thread. Les événements du moteur arrivent par un `DispatcherTimer` sur ce thread.
- Recalculé à chaque changement de « joue » (événements du moteur), à la fin de l'écoute, quand l'écran Morceau est quitté et quand le moteur est prêté.
- Libéré :
  - à la pause ;
  - à la fin du morceau ;
  - quand on quitte l'écran ;
  - à la fermeture de l'appli. Windows la retire de toute façon avec le processus, y compris sur une exception.
- **Changement de comportement** : quitter l'écran Morceau met maintenant le morceau en pause, ou arrête l'écoute. Avant, il continuait de tourner hors de vue, ce qui aurait gardé l'ordinateur éveillé sans raison.
- Pendant la question de « Revenir au début », le morceau est en pause : la veille est permise.

### Aide et textes
- Ressources préfixées `Listen_` dans les 4 langues : Écouter / Arrêter, avec métronome, infobulle, question, Recommencer à zéro, Garder les statistiques. Les libellés renommés gardent leur clé.
- `site/aide/jouer.html` :
  - tableau des réglages : « Jouer accompagné » et ce que veulent dire 100 % et 0 % ;
  - nouvelle section « Écouter le morceau » (`#ecouter`) ;
  - section « En jeu » : Espace (reprise sans décompte, pas dans un champ), Début et la question, veille.
- Traduit dans `tr_en.py`, `tr_de.py`, `tr_es.py` (cette page seulement), puis `build.py`.

## Testé
- `.\build.ps1` (Debug) : moteur 89 cas de test, appli 701 tests, tous verts.
- Moteur :
  - 5 tests de la première note, dont l'accord réel qui résonne ;
  - 4 tests de niveau du guide ;
  - 1 test de bout en bout sur la prise réelle de l'accord de ré.
- Appli, `Lot26Tests` :
  - écoute : réglages envoyés, rien de jugé, fin du morceau, « Jouer » pendant l'écoute, écran quitté, réglages voisins sans effet ;
  - Espace : pause et reprise sans décompte à l'endroit où le moteur s'est arrêté, après un clic sur la tablature avec décompte, pendant l'écoute, en plein écran, rien à faire hors jeu ;
  - « Revenir au début » : sans statistiques (pas de question), début de boucle avec décompte rejoué, « Recommencer à zéro », « Garder les statistiques », « Annuler » ;
  - veille : jeu → demandée, pause → libérée, reprise → redemandée, retour au début en jeu → reste demandée, autre écran, fin du morceau et fermeture → libérée, écoute → demandée ;
  - courbe du volume en dB, 0 % qui éteint ;
  - réglage « avec métronome » gardé.
- Tests existants adaptés : retour au début avec question, volume par défaut et courbe, libellés « Accompagnement : … ».
- **Captures** : l'appli installée de l'utilisateur tournait. Lancer la mienne aurait touché son instance : verrou d'instance unique, puis mise au premier plan de sa fenêtre. L'écran Morceau seul (`SongView`) a donc été rendu hors écran (Avalonia headless), sans moteur, dans un projet jetable hors dépôt. Le ViewModel n'avait ni magasin de réglages ni historique : rien n'a été écrit dans les données de l'utilisateur. Vérifié en lecture : son `settings.json` ne contient ni `AccompanimentVolume` ni `ListenWithMetronome`. La tablature n'est pas dessinée sur ces captures (« Rendu de la tablature… »). Captures en FR, EN, DE et ES :
  - réglages ;
  - écoute en cours ;
  - question « Revenir au début ».

## Reste à faire
- **Verdicts en retard après une écoute** (risque relevé en relecture, non corrigé) : le moteur juge encore les notes pendant l'écoute ; les verdicts émis juste avant que la pause soit prise en compte peuvent arriver après `StopListening` et être comptés, notamment dans la séance lancée par « Jouer » pendant l'écoute. Effet attendu : un ou deux MANQUÉS au plus. Correction envisagée : ignorer les verdicts jusqu'à un événement de position qui montre que le moteur a obéi.
- La touche Début agit sur tout l'écran Morceau, même quand un curseur a le focus (hors zone de texte).
- À la guitare et au casque : voir `docs/a-tester-avec-la-guitare.md`, section du 20/12.
- La touche Espace et la touche Début n'ont pas été essayées dans la vraie fenêtre : les captures sont hors écran et les tests portent sur le ViewModel.
- Un instrument VST3 n'a pas de référence de niveau liée à la guitare : son 100 % est son propre niveau.
- Si la référence s'avère instable en jeu (joueur très irrégulier, accordeur à un autre niveau), on pourra la limiter aux notes jouées dans l'écran Morceau, ou la geler pendant le jeu.
- Release : le dossier de build du worktree a été configuré avec les sources déjà téléchargées (`FETCHCONTENT_SOURCE_DIR_*`). Une build Release dans un worktree neuf demande les mêmes variables.
