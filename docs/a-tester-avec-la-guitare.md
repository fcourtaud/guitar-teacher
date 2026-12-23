# À tester avec la guitare

Ce qui ne peut pas être vérifié sans la guitare branchée ou sans écouter au casque. Le reste est testé automatiquement ou par Claude. À faire quand c'est pratique : rien ici ne bloque les lots suivants.

## Lot 1 — Entrées-sorties audio

1. Brancher le câble Rocksmith et le casque, lancer l'appli, onglet « Audio ».
2. Choisir ASIO puis ASIO4ALL v2, cliquer « Appliquer », puis « Réglages du pilote ». Dans ASIO4ALL, activer l'entrée du câble Rocksmith et la sortie casque, puis fermer le panneau.
3. Choisir le canal de la guitare, puis « Appliquer ».
4. Jouer : le vumètre « Niveau guitare » doit bouger, et la guitare doit s'entendre au casque avec « Écoute au casque » activé.
5. Noter le chiffre « Aller-retour annoncé » et dire si le retard s'entend. Essayer un tampon de 128, puis de 64 échantillons, jusqu'au premier craquement.
6. Fermer puis relancer l'appli : le même réglage doit se rouvrir tout seul.

En cas de craquements avec ASIO4ALL : essayer « Windows Audio (Low Latency Mode) ». Le mode exclusif reste à essayer à la main, une fois, pas en boucle.

Résultat du 28/11/2026, avec l'utilisateur :
- Configuration retenue : ASIO4ALL, vue avancée, « Rocksmith USB Guitar Adapter » en entrée, seule la sortie « Realtek HD Audio 2nd output » (casque) activée, 48 kHz, tampon de 128 échantillons. Aller-retour annoncé : 19 ms, son propre, sans craquement.
- Piège rencontré : le pilote « AMD USB Audio Device » (AMD, installé le 3/11) s'interposait entre ASIO4ALL et le câble. Le câble apparaissait sous ce nom, avec un son sale (souffle, craquements, distorsion), dans l'appli comme dans Guitar Rig. Ce pilote est désactivé dans le Gestionnaire de périphériques (réversible) ; après avoir rebranché le câble, ASIO4ALL le voit sous son vrai nom.
- Le pilote « Windows Audio (Low Latency Mode) » donne un son propre mais impose un tampon de 10 ms : retard gênant.
- Avec ce pilote, la sortie casque doit être réglée à 48 kHz dans Windows (le câble ne fonctionne qu'à 48 kHz).
- Reste à essayer : un tampon de 64 échantillons.

## Lot 2 — Détection de notes

1. Onglet « Accordeur » : jouer chaque corde à vide. La note, l'écart en cents et la corde la plus proche doivent s'afficher, puis l'aiguille passer au vert une fois la corde accordée.
2. Comparer avec un autre accordeur (celui de Guitar Rig par exemple) : l'écart affiché doit être le même, à 2 ou 3 cents près.
3. Enregistrer quelques fichiers WAV pour le jeu de test réel, avec le bouton « Enregistrer la guitare » de l'onglet « Audio » (guitare brute, sans effet ; « Ouvrir le dossier » pour les retrouver, Claude les copie dans `assets/test-audio/real/`) :
   - les 6 cordes à vide, une toutes les 2 secondes ;
   - une gamme lente sur 2 octaves ;
   - la même note répétée 8 fois ;
   - quelques notes volontairement fausses ou décalées.
   Indiquer ce qui a été joué : Claude prépare les CSV et vérifie le critère des 95 %.

### 06/12 — accordages drop

1. Dans l'accordeur, choisir « Drop D », puis jouer la corde de mi grave encore en mi : « Corde 6 (D2) : descendre d'un ton » doit s'afficher. Descendre jusqu'au ré : la pastille « Juste » s'allume sur D2.
2. Si tu as une guitare en drop C ou plus bas : la corde grave doit être reconnue (C2, 65 Hz), à l'accordeur comme en jouant.
3. Rouvrir l'appli : l'accordage choisi est gardé.

## Lot 5 — Calibration et métronome

1. Onglet « Audio », avec la configuration définitive (pilote et tampon choisis au lot 1) : « Calibrer », puis jouer sur chaque clic, cordes étouffées de la main gauche (un simple « tchk » suffit). Il y a 4 clics de décompte, puis 16 clics mesurés.
2. Noter la latence affichée, puis lancer « Vérifier » et rejouer sur les clics : le résultat doit être vert (écart moyen < 20 ms).
3. Onglet « Morceau », avec l'exemple : le décompte et le métronome doivent s'entendre au casque, en mesure avec le curseur.

## Lot 6 — Évaluation et fautes

1. Ouvrir `assets/tabs/scenario-fautes.tex` et le jouer correctement : le score doit approcher 100 %, avec des marques vertes.
2. Le rejouer en faisant exprès une fausse note, une note en retard et une note oubliée : couleurs et flèches doivent correspondre.
3. Cocher « Mode attente » : la lecture doit s'arrêter sur chaque note jusqu'à la bonne.
4. **06/12 — mode attente corrigé** : rejouer le morceau « Test détection » (bibliothèque) en mode attente, comme le 06/12, en enregistrant la guitare (écran Audio).
   - Une note jouée pendant que la précédente sonne encore (sur une autre corde) doit être prise dès la première fois.
   - Une note qui sonne ne doit plus faire compter de fausses notes pendant qu'on attend la suivante.
   - La traîne d'un accord ne doit plus le valider tout seul, ni le compter « incomplet » à répétition.
   - Accord de G : si la corde de ré à vide est signalée en rouge, vérifier qu'aucun doigt ne l'effleure.

## Lot 7 — Accords

1. Ouvrir `assets/tabs/accords.tex` et gratter chaque accord : il doit être jugé juste (vert).
2. Gratter un accord en évitant une corde (par exemple sans la corde de Sol dans l'accord de Mi) : « accord incomplet », la corde manquante en rouge.
3. Signaler si une corde à vide non jouée est pourtant comptée présente (résonance) : le seuil serait à durcir.

## Lot 8 — Guitar Rig

1. Onglet « Audio », section « Effet (Guitar Rig) » : « Charger », puis « Ouvrir l'éditeur » et choisir un preset saturé.
2. Jouer : le son traité doit s'entendre au casque **sans craquement**. Sinon, augmenter la taille du tampon (lot 1) et réessayer.
3. Onglet « Accordeur » : la note affichée doit rester juste avec la saturation (la détection lit la guitare brute).
4. Ouvrir un morceau, régler un son, « Mémoriser ce son », ouvrir un autre morceau puis revenir : le son doit revenir.

## Lot 9 — Bilans et historique

1. Jouer un morceau jusqu'au bout : le bilan doit s'afficher seul, avec le score et les mesures les plus ratées.
2. Cliquer « Travailler en boucle » sur une mesure : la boucle doit se régler sur elle, et la reprendre doit sonner juste.
3. Onglet « Historique » : la séance doit y figurer, avec le bon tempo et le bon score.

## Lot 10 — Import PDF du prof

Pas besoin de la guitare pour la conversion elle-même. La clé du routeur est en place, et une conversion de « Driving Towards The Daylight » a réussi le 29/11 (voir `docs/lots/LOT-10.md`). Reste à juger si elle est fidèle.

1. Menu de la note, « Éditeur », « Choisir un PDF… », une partition du prof, puis « Convertir » (une à deux minutes).
2. Comparer les deux colonnes mesure par mesure, corriger le texte là où le rendu diffère de l'original.
3. « Jouer ce morceau » : le jouer à la guitare, et signaler les notes jugées fausses alors qu'elles sont jouées comme sur la partition (erreur de transcription restée).

## Design du 29/11

1. **Plein écran** : sur « Morceau », « Plein écran » (ou F11), puis jouer. La tablature doit suivre, le manche montrer les notes, et Espace, M et Échap doivent répondre.
2. **Vumètre** : sur « Accordeur », jouer chaque corde à vide. L'aiguille doit se poser sans trembler à l'excès et revenir au repos quand la corde s'éteint.
3. **Menu** : un clic sur la note de musique doit ouvrir les 7 écrans, et chacun doit s'ouvrir sans défilement de page.
4. **Boucle entre deux points** : Maj + clic sur la dernière note d'une mesure, puis Maj + clic sur la deuxième note de la suivante, puis jouer. La transition doit boucler proprement, et le mode attente doit marcher dans cette boucle.
5. **Bibliothèque** : menu, « Bibliothèque ». Les morceaux déjà joués doivent y être. « Ajouter un morceau… », puis « Jouer » : le morceau s'ouvre, et son historique suit.
6. **Entendre la partition** : cocher l'option sur « Morceau », lancer la lecture. Le morceau doit s'entendre au casque, juste et en place sur le métronome. Il doit suivre le tempo choisi (essayer 60 % puis 120 %) et la boucle.

## 04/12 — Guitar Rig depuis le morceau, partition en son de guitare

1. **Bouton « Guitar Rig »** (en-tête du morceau), Guitar Rig non chargé : il doit se charger, rétablir le son gardé pour ce morceau, puis ouvrir sa fenêtre. Déjà chargé : seulement la fenêtre.
2. **Partition à travers Guitar Rig** : Guitar Rig chargé, cocher « Entendre la partition », lancer la lecture. La partition doit avoir le son de l'ampli, comme une deuxième guitare. Dire si elle sonne enfin comme une guitare ou s'il faut aller plus loin (sons de vraie guitare enregistrée).
3. Avec un preset saturé, le « Volume de la partition » règle aussi la saturation : trouver le réglage confortable, et signaler si jouer en même temps devient brouillon.
4. Les accords doivent s'entendre grattés (corde grave d'abord), pas plaqués d'un bloc.
5. Sans effet (« Décharger » dans « Audio ») : la partition reste audible, en son de guitare sans ampli.

### 07/12 — la partition jouée avec la banque FreePats

1. Écran **Audio** : la ligne doit annoncer « Partition jouée avec 18 notes de guitare FreePats (C2 à C#6) » (banque FreePats, voir LOT-08).
2. Écran **Morceau** : cocher « Entendre la partition » et lancer la lecture, avec Guitar Rig. Dire si le son convient, et si certaines notes sonnent faux ou bizarre (trop transposées).

## Lot 11 — Enregistrer une partition en jouant

1. Menu, « Enregistrer ». Tempo 70, 4/4, croches. « Enregistrer », attendre le décompte, jouer quatre mesures d'un riff en notes seules, puis « Arrêter ».
2. Le brouillon s'ouvre dans l'éditeur. Les notes doivent être les bonnes et à la bonne place dans la mesure. Les cordes et les cases peuvent différer de ton doigté : le signaler si le choix est absurde (sauts inutiles le long du manche).
3. Même essai avec des accords ouverts (Ré, La, Mi, Sol, Do), une ronde chacun. Noter les notes qui manquent ou qui sont en trop.
4. Corriger une note dans le texte : le rendu doit suivre. « Jouer ce morceau », puis « Corriger » dans l'écran Morceau, changer une case, et « Jouer ce morceau » à nouveau : la bibliothèque doit avoir la correction.
5. Si un résultat est mauvais, garder la prise : `%APPDATA%\GuitarTeacher\partitions\enregistrement-<date>.wav`. Elle peut devenir un test.


## Lot 12 — Piloter l'éditeur et la boucle depuis Claude (MCP)

Voir `docs/mcp.md` pour la connexion. L'appli doit être lancée.

1. **Claude Code** : `claude mcp add --transport http guitar-teacher http://127.0.0.1:7337/mcp`. Puis `/mcp` doit montrer guitar-teacher connecté, avec 17 tools (13 au lot 12, puis `read_pdf` et `add_to_library` au lot 16, en plus des 3 de la boucle).
2. **Claude Desktop** : ajouter le bloc `--mcp-stdio` de `docs/mcp.md` (lot 16, sans Node.js ; l'ancien bloc `mcp-remote` n'est plus nécessaire) dans `%APPDATA%\Claude\claude_desktop_config.json`, puis relancer Desktop. Les tools de guitar-teacher doivent apparaître. Sinon, noter le message des journaux (`%APPDATA%\Claude\logs`).
3. **Dicter une correction** : ouvrir un brouillon dans l'éditeur, puis demander par exemple « mesure 2, 3e temps, corde de ré case 2 au lieu de 0 ». Le diff doit s'afficher, l'éditeur doit changer tout de suite, et « Défaire » doit revenir en arrière.
4. **Dicter une partition** : « nouvelle tablature, 4/4, 90 bpm, mesure 1 : power chord de mi à vide en noires… ». Elle doit s'ouvrir dans l'éditeur. La jouer (« Jouer ce morceau »).
5. **Boucle à la voix** : un morceau ouvert dans « Morceau », dire « je veux travailler la deuxième mesure et l'enchaînement avec la troisième, plus lentement ». La boucle doit aller de 2.1 à 3.1 et le tempo baisser. Jouer : l'enchaînement doit boucler proprement.
6. Signaler toute dictée mal comprise (corde, temps, durée). Les conventions données à Claude sont dans `app/App/Mcp/Conventions.md`.

## 06/12 (soir) — accordage du morceau, s'enregistrer, rendu de la tablature

- [ ] Ouvrir « Shaped Heart Box » : le panneau demande les cordes une à une, de la 6 à la 1. Guitare bien accordée : les pastilles passent au vert, puis le panneau disparaît. Une corde fausse : l'accordeur s'ouvre sur drop C#. Après l'avoir accordée, « Revérifier » sur l'écran Morceau.
- [ ] Écran Morceau, « S'enregistrer » pendant que tu joues, puis « Arrêter l'enregistrement », puis « Réécouter » : la prise s'entend au casque à travers Guitar Rig. « Arrêter l'écoute » la coupe.
- [ ] Ouvrir un morceau depuis la bibliothèque : la tablature s'affiche tout de suite, sans repasser par le plein écran.
- [ ] « Entendre la partition » sur « Shaped Heart Box » : le do# grave sonne avec ta guitare, pas en son synthétique.
- [ ] Mode attente, « Shaped Heart Box » : rejouer une corde qui sonne encore (cordes laissées sonner) valide la note du premier coup.
- [ ] Mode attente, « Shaped Heart Box » : le G#3 (3e note), joué pendant que le G#2 sonne, est validé du premier coup. Étouffer les cordes avant le E2 ne compte plus de fausse note.
- [ ] Mode attente, « Shaped Heart Box » : le E3 (7e note), joué pendant que le E2 sonne, est validé avant la note suivante.

## 12/12 — la partition jouée par Kontakt (Shreddage 3 Stratus)

- [ ] Écran Morceau, « Entendre la partition » coché : l'en-tête dit « Partition : Kontakt 8 ». Lancer la lecture : la partition sonne comme le rendu écouté (vraie guitare), au bon tempo.
- [ ] Le C#2 grave (début des mesures 2 et 4 de « Shaped Heart Box ») s'entend, une octave plus haut.
- [ ] Pause, boucle, mode attente : aucune note ne reste bloquée quand la lecture s'arrête.
- [ ] Écran Audio, « Choisir le son… » : la fenêtre de Kontakt s'ouvre ; changer de réglage, fermer : le nouveau son est gardé au redémarrage.

## 12/12 — sons tout prêts de Guitar Rig (lot 14)

Rendus de contrôle, une prise du 06/12 à travers chacun des quatre sons : `C:\temp\sons-guitar-rig\` (1-clair, 2-crunch, 3-sature, 4-solo).

- [ ] Écran Morceau, liste du son (à gauche de « Guitar Rig ») : Clair, Crunch, Saturé, Solo. En choisir un : la guitare change de son au casque en une seconde environ, sans ouvrir Guitar Rig.
- [ ] Les quatre sons sont jouables, sans grésillement. Attention au volume : Solo sonne environ 10 dB plus fort que Clair. Baisser le casque avant de l'essayer, et noter les écarts gênants.
- [ ] Le Crunch sature-t-il vraiment ? (au rendu, il compresse à peine)
- [ ] Le son choisi revient à la réouverture du morceau (il est gardé avec lui).
- [ ] « Guitar Rig » ouvre ses réglages complets sur le son choisi ; après une retouche, « Mémoriser » la garde : la liste affiche « Son mémorisé » si le préréglage a changé de nom, sinon le nom du son de départ.
- [ ] « Sans capo » (Réglages de l'écran Morceau, morceau avec capo) : sans capo sur la guitare, les notes jouées aux cases écrites sont reconnues ; « Entendre la partition » joue un demi-ton plus bas.

## 17/12 — lot 16 : importer une partition PDF par Claude, sans clé d'API

Pas besoin de la guitare, sauf pour jouer le résultat. Vérifié en automatique et par le pont en ligne de commande, **pas encore dans Claude Desktop**.

- [ ] Claude Desktop : ajouter le bloc `--mcp-stdio` de `docs/mcp.md` (chemin du build Release, ou de la copie installée), quitter complètement Claude Desktop puis le relancer. « guitar-teacher » doit apparaître dans ses connecteurs, avec 17 tools.
- [ ] Guitar Teacher fermé : demander « avec Guitar Teacher, lis la page 1 de C:\Projets\perso\guitar-teacher\assets\tabs\exemple-prof.pdf ». L'appli doit s'ouvrir toute seule, et Claude décrire la page.
- [ ] Une vraie partition du prof : « transcris-la et ajoute-la à ma bibliothèque ». Elle doit se remplir dans l'Éditeur, puis s'ouvrir dans l'écran Morceau. La jouer, et noter les erreurs de transcription.
- [ ] Le prompt « Importer une partition PDF » doit être proposé dans le menu « + » de Claude Desktop.

## 17/12 — lot 17 : mode contributeur

Vérifié par entrée simulée (le rejeu retrouve 17 verdicts sur 17 en mode normal, 9 sur 9 en mode attente). Reste à faire avec la guitare :

- [ ] Écran Audio, cocher « Mode contributeur » : la pastille « Contributeur » apparaît dans l'en-tête.
- [ ] Jouer un morceau à la guitare avec une ou deux fautes volontaires, jusqu'au bilan : « 1 séance à envoyer ». « Exporter pour le développeur… » écrit le zip sur le Bureau.
- [ ] Me le donner : `tools\contributeur.ps1 -Zip <zip>` doit trouver « rejeu identique au direct » sur une vraie prise, avec Guitar Rig chargé.
- [ ] Une séance sans faute : le zip ne contient que son journal (pas de `prise.wav`).
- [ ] Ressenti : le départ de la lecture, retardé de 0,3 s en mode contributeur, ne doit pas gêner.

## 19/12 — lot 18 : l'interface « scène »

Vérifié par captures et verdicts de démonstration ; l'entrée simulée n'a rien joué, l'interface audio ne s'ouvrant pas pendant l'essai. Reste à faire avec la guitare :

- [ ] Morceau : « Jouer » passe en plein écran et lance la lecture ; Échap revient à l'écran avant / après, où « Ce que l'appli a entendu » résume la séance.
- [ ] En jeu : MAINTENANT et le manche suivent la note à jouer, ENSUITE annonce la suivante ; « À l'instant » affiche les verdicts au fil du jeu, sans retard gênant.
- [ ] Partition : chaque note jouée s'entoure de vert ou de corail ; un accord avec une corde étouffée exprès la montre en pointillé ; un point décalé avec l'écart en ms apparaît quand on joue franchement en avance ou en retard.
- [ ] Mode attente : les notes attendues sont remplies d'ambre et la pilule « J'attends : … » pulse.
- [ ] Logo du rail → Apparence : choisir une autre couleur ; toute l'appli change sans redémarrer, la partition est redessinée ; la couleur est gardée au lancement suivant.
- [ ] Apparence : Clair, puis Comme Windows ; changer le mode de Windows (Paramètres → Personnalisation → Couleurs) : l'appli suit sans redémarrer.
- [ ] Ressenti : la fenêtre ne défile jamais, même plus petite (portable).

## 19/12 — lot 18b : durée et score des séances

Vérifié en automatique avec une horloge simulée. Reste à faire avec la guitare :

- [ ] Mode attente : jouer quelques notes dont une fausse avant la bonne, puis « Bilan ». Le score ne doit plus être à 100 %, et la note cherchée doit apparaître dans les fautes de sa mesure.
- [ ] Mode attente : laisser la partition attendre 2 minutes sans jouer, puis finir la séance. La durée du bilan ne doit compter qu'environ 30 s de cette attente.
- [ ] Une séance avec une longue pause au milieu : la durée affichée dans l'Historique ne compte pas la pause.

## 19/12 — lot 19 : Bibliothèque, Accordeur, Historique, Audio, Enregistrer, Éditeur redessinés

Vérifié par captures (sombre, clair, 1440 × 900 et 1100 × 700) et par les tests ; l'interface audio ne s'ouvrait pas pendant l'essai (Focusrite, erreur 0x54f). Reste à faire avec la guitare :

- [ ] Bibliothèque : après une séance, la carte « Reprendre » montre ce morceau, « arrêtée mesure N » (ou la boucle jouée) et les mesures à revoir ; « Continuer » ouvre le morceau en plein écran, sur la boucle de la dernière séance, et lance la lecture.
- [ ] Accordeur : jouer chaque corde à vide. La case de la corde s'encadre, dit « Juste », « Trop haut, desserre » ou « Trop bas, serre », et la consigne en clair suit le vumètre. Les cases gardent leur état quand la note s'arrête.
- [ ] Accordeur : « Notes reconnues » suit le jeu, avec l'écart en cents en vert quand il est juste.
- [ ] Historique : la séance jouée apparaît dans « Dernières séances », dans le calendrier (aujourd'hui) et dans le graphique du morceau ; « Boucler » sur une mesure qui résiste ouvre le morceau avec cette mesure en boucle.
- [ ] Audio : le niveau de la guitare bouge, le trait ambre garde l'attaque la plus forte quelques secondes, et le conseil de gain correspond au voyant de la Scarlett (vert, orange au plus fort, jamais rouge).
- [ ] Audio : sur une interface jamais calée, l'encadré « Pas encore calé avec cette interface » s'affiche ; après « Caler maintenant », il laisse place à la latence calibrée.
- [ ] Audio : « Outils » ouvre l'enregistrement brut, le WAV rejoué et le mode contributeur ; tout marche comme avant.
- [ ] Enregistrer : pendant la prise, les temps de la mesure s'allument l'un après l'autre au rythme du métronome ; à l'arrêt, le brouillon s'ouvre dans l'éditeur, et « Corriger dans l'éditeur » le rouvre.

## 19/12 — écran « Modèle d'IA » (sans la guitare)

- [ ] Éditeur → « Modèle d'IA » : choisir le service, coller la clé, « Enregistrer ». La clé disparaît du champ et « Clé enregistrée dans le Gestionnaire d'identifiants de Windows » s'affiche.
- [ ] « Tester la connexion » : la liste des modèles apparaît, le modèle choisi y figure.
- [ ] Une conversion de PDF passe par ce service. Ensuite, supprimer les anciennes variables d'environnement du routeur, devenues inutiles.

## 19/12 — lot 20 : installation et mises à jour (sans la guitare)

- [ ] Première version publiée : télécharger le Setup depuis https://guitar-teacher.cheapbutsmart.com, l'installer (avertissement SmartScreen tant qu'il n'est pas signé) ; raccourcis Bureau et menu Démarrer présents.
- [ ] Premier lancement : le bandeau de confidentialité s'affiche ; « D'accord » le fait disparaître et ne revient plus.
- [ ] Version suivante publiée : au lancement, la fenêtre « Mise à jour vers la version … » télécharge et relance l'appli ; en séance, le bouton « Mise à jour X.Y.Z » apparaît dans l'heure et n'installe qu'au clic.
- [ ] Panneau du logo : couper « Vérifier les mises à jour » ; plus aucun bouton ni mise à jour au lancement.
- [ ] Paramètres Windows › Applications : « Guitar Teacher » se désinstalle ; `%APPDATA%\GuitarTeacher` reste.

## 19/12 — lot 21 : séances envoyées automatiquement (après le déploiement du dépôt)

- [ ] Écran Audio › Outils : coller le code contributeur, « Enregistrer », « Tester » → « Code reconnu par le serveur. » ; cocher « Envoyer automatiquement mes séances au développeur ».
- [ ] Jouer une séance avec le mode contributeur actif, puis l'arrêter : une dizaine de secondes après, le panneau indique « 1 séance envoyée, 0 en attente ».
- [ ] Relancer un morceau pendant un envoi (séance longue) : l'envoi s'arrête, puis repart après la séance.
- [ ] Côté développeur : `tools\contributeur.ps1 -Recuperer` télécharge la séance, la retire du serveur et la rejoue à l'identique.


## 19/12 — l'accordage avant de jouer

- [ ] Au lancement de l'appli, le dernier morceau rouvert affiche le bandeau « Avant de jouer, l'accordage du morceau… » dès que l'interface est ouverte.
- [ ] « Jouer » (ou « Continuer » dans la Bibliothèque) pendant la vérification : l'écran reste sur le bandeau ; après les six cordes, ou « Passer », « Jouer » passe en plein écran.

## 19/12 — lot 22 : les langues (sans la guitare, sauf la dernière ligne)

- [ ] Logo en haut à gauche › « Langue » : choisir English. « La nouvelle langue s'affiche au prochain lancement » et « Relancer maintenant » apparaissent ; le bouton relance l'appli en anglais (une seule fenêtre, pas de message d'instance déjà ouverte).
- [ ] Faire le tour des écrans en English, Deutsch et Español : rien de coupé ni de français oublié (le noter avec l'écran s'il en reste).
- [ ] « Comme Windows » : l'appli revient au français (Windows est en français).
- [ ] « Aide » en bas du rail, puis F1 sur un autre écran : la bonne page du site s'ouvre, dans la langue de l'appli (après publication du site).
- [ ] Site publié : le sélecteur FR · EN · DE · ES mène à la même page dans l'autre langue ; la date sous le bouton de téléchargement est dans la langue de la page.
- [ ] Edge en anglais, allemand ou espagnol (si possible) : comparer les libellés de l'avertissement à ceux de la section « Downloading with Microsoft Edge » et me signaler les écarts.
- [ ] En allemand, jouer un morceau avec quelques fautes : les verdicts (« richtig, im Takt », « Saite 2 (B3) nicht gehört », « 40 ms zu spät ») se lisent bien dans le pied de l'écran En jeu.

## 19/12 — lot 23 : bibliothèque, supprimer, exporter, importer (sans la guitare)

- [ ] Bibliothèque : le « … » d'une carte ouvre *Supprimer…*, *Exporter…*, *Afficher le fichier* ; le clic droit aussi.
- [ ] *Supprimer…* sur un morceau joué : la confirmation donne le bon nombre de séances ; après « Supprimer », le morceau disparaît de la Bibliothèque et de l'Historique, et son fichier est toujours sur le disque.
- [ ] Supprimer le morceau ouvert dans l'écran Morceau pendant une séance : la lecture s'arrête, aucune séance n'est enregistrée ; le morceau reste ouvert et une nouvelle séance repart de zéro.
- [ ] « Sélectionner », cocher trois cartes sur deux pages, « Exporter (3) » : le zip proposé s'appelle `GuitarTeacher-bibliotheque-<date>.zip` et contient les trois fichiers.
- [ ] « Importer… » ce zip sur un autre PC (ou après avoir supprimé un des morceaux) : les morceaux encore présents sont « déjà dans ta bibliothèque » et décochés ; l'import ajoute les autres, jouables.
- [ ] Importer un zip de tablatures téléchargé ailleurs (sans manifeste) : titres et artistes lus dans les fichiers.
- [ ] En English, Deutsch et Español : le « … », la confirmation de suppression (nombre de séances, « le fichier reste sur ton disque »), « Sélectionner » et la liste d'import se lisent bien, sans texte coupé ; le zip exporté prend le nom de la langue (`GuitarTeacher-library-<date>.zip`, `GuitarTeacher-Bibliothek-…`, `GuitarTeacher-biblioteca-…`).

## 20/12 — lot 24 : partitions sans tablature

- [ ] Éditeur → « Choisir un PDF… » sur une photo d'une page de ta méthode de guitare classique, puis « Convertir » : la tablature arrive sans erreur, les notes sont celles de la partition, la basse et la mélodie sont réunies.
- [ ] Les doigts et les cordes cerclées de la page se retrouvent dans la tablature (corde et case attendues) ; les annotations au crayon n'ont rien ajouté.
- [ ] « Jouer ce morceau » puis jouer la pièce à la guitare : la détection suit, y compris sur les basses qui tiennent sous la mélodie.
- [ ] Avec Claude Desktop : « Transcris cette page de ma méthode et ajoute-la à ma bibliothèque » ; Claude utilise `write_measures_from_notes` et le doigté obtenu est le bon.
- [ ] Les trois pièces déjà transcrites (dossier privé `prive/partitions-classiques/`, fichiers `.tex`) : les ajouter à la bibliothèque et les jouer.

## 20/12 — lot 25 : étiquettes et recueils (sans la guitare)

- [ ] Bibliothèque, « … » d'une carte › *Étiquettes…* : taper « blues » puis Entrée ; la carte affiche « · blues » après l'artiste et une pastille « blues » apparaît sous les filtres.
- [ ] « Sélectionner », cocher trois cartes, « Étiqueter (3) » : ajouter « prof » ; les trois cartes le portent. Taper « PROF » sur un autre morceau : c'est la même étiquette (« prof »).
- [ ] Pastilles : un clic sur « blues » ne montre que ses morceaux ; « blues » + « prof » : seulement ceux qui ont les deux ; « Tout » remet tout. Taper « blu » dans la recherche trouve aussi les morceaux étiquetés.
- [ ] Fermer et relancer l'appli : le filtre (étiquettes et recueil) est toujours là.
- [ ] « … » › *Ajouter à un recueil…* : créer « Ma méthode », puis y ranger quatre autres morceaux. Choisir le recueil dans la liste à gauche des pastilles : les cartes sont numérotées (« 1. … »), « N sur M maîtrisés » s'affiche à droite.
- [ ] Dans le recueil : *Monter d'un rang*, *Descendre d'un rang*, *Retirer du recueil* ; le morceau retiré reste dans « Tous les morceaux ».
- [ ] « Gérer… » : renommer une étiquette (en une qui existe déjà : elles fusionnent), renommer un recueil, supprimer (le premier clic affiche « Confirmer ? », le second supprime ; aucun morceau ne disparaît).
- [ ] « Exporter le recueil », puis l'importer sur un autre PC (ou après avoir supprimé deux de ses morceaux) : le recueil revient dans le même ordre, avec ses étiquettes ; les morceaux déjà là gagnent leurs étiquettes et leur place.
- [ ] Supprimer un morceau d'un recueil (« … » › *Supprimer…*) : les suivants remontent d'un numéro.
- [ ] Claude Desktop : transcrire une page puis demander de l'ajouter « dans le recueil Ma méthode, n° 7, avec l'étiquette prof » ; la carte apparaît à sa place. « Range les morceaux de la méthode dans l'ordre des pages » utilise `set_collection`.
- [ ] En English, Deutsch et Español, en 1280 × 720 : la liste des recueils, les pastilles, la barre « Sélectionner » (six boutons) et les trois boîtes se lisent sans texte coupé.

## 20/12 — lot 26 : écouter le morceau, première note, volume, Espace, revenir au début, veille

- [ ] Mode attente avec décompte, en laissant sonner un accord juste avant « Jouer » : la première note n'est pas comptée juste tant qu'elle n'est pas jouée.
- [ ] Sans mode attente, même essai : la première note n'est pas jouée toute seule par l'accompagnement avant le départ, et n'est pas comptée juste.
- [ ] « Jouer accompagné » à 100 % : l'accompagnement sonne à peu près aussi fort que ta guitare (après quelques notes jouées) ; à 75 % nettement plus bas ; à 0 % plus rien du tout, même le bruit de fond de l'accompagnement.
- [ ] Même essai avec un accord : l'accord de l'accompagnement n'est pas plus fort qu'un accord gratté.
- [ ] « Écouter le morceau » au milieu du morceau : il part de là, au tempo choisi, sans décompte ni attente ni boucle ; « avec métronome » ajoute les clics ; à la fin, le curseur revient là où l'écoute a commencé ; aucune séance n'apparaît dans l'Historique.
- [ ] Pendant l'écoute, « Jouer » : l'écoute s'arrête et la séance part du point de départ de l'écoute, avec le décompte.
- [ ] Espace en jeu (plein écran et écran Morceau) : pause, puis reprise exactement à l'endroit de la pause, sans décompte ; Espace pendant l'écoute : pause et reprise. Espace dans un numéro de mesure de la boucle ne lance pas le morceau.
- [ ] Touche Début (ou ⏮) en jeu après quelques notes : la question s'affiche ; « Recommencer à zéro » repart du début de la boucle (ou du morceau) avec le décompte et des compteurs à zéro, la partie jouée est dans l'Historique ; « Garder les statistiques » garde le score.
- [ ] Veille : pendant le jeu, `powercfg /requests` (invite de commandes administrateur) montre GuitarTeacher.App.exe sous DISPLAY et SYSTEM ; en pause, sur un autre écran ou après la fin du morceau, il n'y est plus.

## 20/12 — lot 28 : le grattage

- [ ] Ouvrir `assets/tabs/grattage.tex` : la tablature montre les ⊓ et V au-dessus des accords, les croix des coups étouffés et les noms G, C, D ; le bouton « Travailler le rythme » est là.
- [ ] « Travailler le rythme » : le motif d'une mesure s'affiche (1, 2 &, 3 & avec un x sous le 3, 4 &). « Écouter le motif » : on entend le motif en boucle au casque (coups vers le haut égrenés de l'aigu au grave, coup étouffé en clic sec), le métronome suit la case cochée, la case jouée s'encadre au bon moment.
- [ ] Changer le tempo pendant l'écoute (curseur et − / +) : le motif accélère ou ralentit tout de suite.
- [ ] « Jouer cordes étouffées », main gauche posée sur les cordes : les flèches passent au vert quand le coup est à temps, à l'orange un peu à côté, au rouge très à côté ; un coup ajouté entre deux flèches compte « en trop ». Le bilan « Dernier tour : x coups sur y » correspond à ce que tu as joué.
- [ ] Un coup étouffé joué fort puis doucement : il est entendu dans les deux cas ; un grattage aller-retour rapide n'est pas compté comme deux coups en trop.
- [ ] Trois tours tout verts : l'encadré « Rythme acquis » propose « Jouer sur la tablature », qui ramène à l'écran Morceau.
- [ ] Jouer le morceau pour de vrai : un accord gratté avec une corde ratée reste juste ; un accord dont la moitié des cordes ne sonne pas n'est pas juste (« accord incomplet », ou « mauvais accord » s'il en manque plus de la moitié) ; un tout autre accord (par exemple un ré à la place d'un mi mineur) est « mauvais accord » ; un accord voisin qui partage ses notes (un mi à la place d'un do) passe pour juste, c'est une limite connue ; les coups étouffés oubliés sont signalés.
- [ ] Le sens n'est pas jugé : gratter tout vers le bas ne donne aucune faute de sens (c'est voulu).
- [ ] *Sweet Home Alabama* : avec Claude, « Convertir » la partition (dossier privé `prive/strumming/`), puis comparer avec `sweet-home-alabama-intro.tex` (deux premières mesures transcrites à la main) ; les ⊓ V et les accords doivent être les mêmes.
- [ ] En English, Deutsch et Español, en 1280 × 720 : l'écran Rythme se lit sans texte coupé (boutons, légende, bilan).

## 20/12 — lot 27 : tours de boucle, accélération, annonce vocale

- [ ] Boucle sur 2 à 4 mesures, plein écran : la puce en haut affiche « Tour 1 », puis « Tour 1 — 75 % » au fil des notes, et à partir du 2ᵉ tour « Tour 2 — … (tour 1 : …) ». Le pourcentage d'un tour correspond à ce que tu as joué.
- [ ] Une fausse note sur la **dernière** note de la boucle : elle compte dans le tour qui se termine, pas dans le suivant.
- [ ] Espace au milieu d'un tour, reprise au bout de 3 s : le tour continue (pas de « tour interrompu » dans le bilan). Pause de plus de 10 s : ce tour est gris dans le bilan.
- [ ] Touche Début ou changement de boucle au milieu d'un tour : ce tour est gris dans le bilan, la numérotation continue.
- [ ] Mode attente en boucle : une fausse note puis la bonne compte comme une faute du tour (le tour n'est pas à 100 %).
- [ ] « Terminer la séance » : le bilan montre « Tours de la boucle », une barre par tour avec le score au-dessus, le numéro et le tempo (bpm) dessous ; l'Historique montre « Tes boucles » avec les jours joués.
- [ ] « Accélérer quand c'est réussi » activé, tempo 70 % : deux tours sans faute, puis vers la fin du 2ᵉ tour le bandeau « La prochaine boucle sera plus rapide : … → … » et la voix « Plus vite : … » **au casque** (Focusrite, ASIO) ; le 3ᵉ tour part au nouveau tempo, sans à-coup au moment du retour de boucle.
- [ ] La voix est à un volume voisin de celui de ta guitare, ni couverte ni assourdissante, et ne déclenche pas de fausse note détectée (elle ne passe que dans la sortie).
- [ ] Une faute dans un tour : pas d'accélération après le tour suivant sans faute ; il en faut deux de suite.
- [ ] Trois tours ratés de suite (sous 60 %) après une accélération : annonce « Trop de tours ratés… » et « Moins vite : … », retour au tempo d'avant.
- [ ] « Revenir au tempo précédent » (dans les réglages, ou « ↶ 70 % » en plein écran) : retour immédiat au tempo d'avant.
- [ ] Interface en English puis en Deutsch : la voix parle la langue de l'appli. Sur une langue sans voix Windows installée : un petit signal de deux notes à la place.
- [ ] Case « Annonce vocale » décochée (bouton de réglages à côté de l'option) : plus de voix ni de signal, le bandeau reste.

## 23/12 — lot 29 : calage signalé, retard constant

- [ ] Audio : choisir un tampon jamais calé, puis ouvrir un morceau. Après la vérification de l'accordage, le bandeau « Cette interface audio n'est pas encore calée » s'affiche ; « Calage du temps » mène à l'écran Audio ; une fois calé, le bandeau disparaît.
- [ ] Changer le tampon depuis le panneau du pilote Focusrite, appli ouverte : en 2 s environ, l'écran Audio affiche le calage de ce tampon, ou signale qu'il manque.
- [ ] Rouvrir l'appli avec la Focusrite à 64 échantillons : l'écran Audio affiche la latence du pilote et non plus −72 ms. Jouer un morceau connu et dire si les notes jugées « en avance » le sont vraiment.
- [ ] Jouer une vingtaine de notes franchement en retard (environ 100 ms), puis mettre en pause : le bandeau annonce un retard proche. Jouer normalement : pas de bandeau.
