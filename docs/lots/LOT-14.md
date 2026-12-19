# Lot 14 — Des sons de guitare tout prêts, Guitar Rig pour aller plus loin

Hors spec, demandé en séance le 12/12/2026 : « des sons préfaits relativement simples qui pourraient correspondre au style de la partition que l'on joue, et pouvoir éventuellement ouvrir un Guitar Rig si on souhaite faire des choses beaucoup plus poussées ».

Kontakt ne peut pas remplacer Guitar Rig pour la guitare : son VST3 n'a aucune entrée audio (0 entrée, 64 sorties ; Guitar Rig 7 : 4 entrées, 2 sorties, vérifié avec `render_instrument`). Les sons tout prêts sont donc des préréglages d'usine de Guitar Rig, chargés par l'appli.

## Fait

- **Écran Morceau :** une liste « Clair / Crunch / Saturé / Solo » à gauche du bouton « Guitar Rig ».
  - Choisir un son le met dans Guitar Rig (chargé au besoin) sans ouvrir sa fenêtre, et le garde avec le morceau.
  - Exception : un son retouché et mémorisé à la main (« Son mémorisé ») n'est jamais remplacé par la liste. Seul « Mémoriser » le remplace ; essayer un son tout prêt ne le perd pas.
  - À l'ouverture d'un morceau : le son gardé avec lui, sinon celui que demande sa partition (voir plus bas).
  - Si Guitar Rig finit de charger après l'ouverture du morceau (au démarrage), le son est appliqué dès qu'il est prêt.
  - « Guitar Rig » ouvre toujours ses réglages complets ; « Mémoriser » (ex-« Mémoriser ce son ») garde la retouche avec le morceau. Un son retouché dont le préréglage a changé de nom apparaît comme « Son mémorisé ».
  - Libellés raccourcis pour que la barre tienne : « Partition : Kontakt 8 », le nom du préréglage seul.
- **Les quatre sons**, des préréglages d'usine de Guitar Rig 7 Player (`Rack Presets\LE\Factory Selection`) :

  | Son | Préréglage | Contenu |
  |---|---|---|
  | Clair | Simple Guitar Tone | ampli Jump clair, compresseur, reverb |
  | Crunch | Rockin' Jump (HB) | Jump en crunch, reverb |
  | Saturé | Massive Wall Of Rock | Skreamer devant deux Jump, reverb |
  | Solo | Solo Seeker | ampli Fire Seeker, délai |

- **Choix d'après la partition :** programme MIDI de la piste (29 overdrive → Crunch, 30-31 distorsion → Saturé, « lead » ou « solo » dans le nom → Solo), puis mots du nom de piste (« dist », « heavy », « crunch »…), sinon Clair.
  - Les tablatures .tex de la bibliothèque ne précisent pas d'instrument : elles partent sur Clair. Le son choisi une fois étant gardé avec le morceau, ce choix n'est à faire qu'une fois par morceau.
  - Pas de classement par genre ou par artiste : rien de fiable dans les fichiers pour le fonder.
- **Charger un préréglage dans Guitar Rig** (`GuitarRigState`, format relevé sur l'installation, non documenté par Native Instruments) :
  - L'état VST3 que le moteur lit et écrit est celui de JUCE : `VC2!`, une longueur, puis un XML dont `<IComponent>` contient l'état du plugin en base64 JUCE (taille, point, 6 bits par caractère, bits de poids faible d'abord).
  - L'état de Guitar Rig : un en-tête puis des blocs `atad` + version + étiquette + `bilz` + tailles compressée et brute + données zlib. `tsrp` est le rack (bloc ` LMX` : version, longueur, XML `gr-instrument-chunk`), `ofni` le nom et les étiquettes du préréglage, `siug` l'état du navigateur.
  - Un fichier `.ngrr` contient les mêmes blocs ` LMX`, non compressés : le premier pour les informations, le second pour le rack.
  - L'appli prend l'état courant de Guitar Rig, y remplace `tsrp` et `ofni` par ceux du `.ngrr`, et le lui renvoie. Le reste de l'état est gardé tel quel.
- **Outil `render_instrument --effect`** : fait passer un enregistrement par un effet réglé sur un état, hors ligne, et écrit l'état que l'effet renvoie ensuite (pour vérifier qu'il l'a pris).

## Testé

- **Hors ligne, dans le vrai Guitar Rig 7 :** pour chaque son, l'état renvoyé porte le nom du préréglage et tous ses composants. Une prise de l'utilisateur rendue à travers chacun des quatre sons :

  | Rendu | Facteur de crête | Part des aigus |
  |---|---|---|
  | Prise brute | 23,3 dB | 0,027 |
  | Clair | 18,7 dB | 0,027 |
  | Crunch | 22,0 dB | 0,047 |
  | Saturé | 15,9 dB | 0,063 |
  | Solo | 14,3 dB | 0,079 |

  - Saturé et Solo sont bien compressés et brillants.
  - Le Crunch est plus brillant que le Clair mais presque pas compressé (22,0 dB) : sur le niveau faible du câble, « Rockin' Jump (HB) » sature peut-être à peine. C'est `2-crunch.wav` qu'il faut juger à l'écoute.
  - **Volumes :** d'après les crêtes, Saturé sonne environ 7 dB plus fort que Clair, et Solo environ 10 dB. Les WAV de `C:\temp\sons-guitar-rig` sont normalisés et le cachent ; au casque, baisser avant de passer au Solo.

- **Ce que la version Player accepte :** l'installation est Guitar Rig 7 Player, pas Pro.
  - Un préréglage Pro chargé perd silencieusement ses composants Pro : « 60s Crunch » perd son ampli AC Box XV, son EQ, son compresseur et sa reverb, et il ne reste qu'un baffle.
  - Les composants ont été relevés par essais. Gardés : Jump, Supercharger, Fire Seeker, Matched Cabinet (et Pro), Skreamer, Red Fuzz, Tube Compressor, Limiter, Noise Gate et Noise Reduction, EQ paramétrique et Shelving, Delay Man, Twin Delay, Studio Reverb, Flanger, Pro-Filter, Volume Pedal, séquenceurs et répartiteurs.
  - Sur 1 425 préréglages d'usine, aucun n'est entièrement jouable en Player. Ceux du dossier `LE\Factory Selection` le sont tous, sauf « HiGain Fuzz ».
- **Appli :** 237 tests (build Release), dont :
  - base64 JUCE vérifié sur le début d'un état réel ;
  - remplacement du rack et du nom seulement, sur un état et un `.ngrr` fabriqués au même format (aucun fichier de Native Instruments dans le dépôt) ;
  - refus de ce qui n'est pas du Guitar Rig ;
  - choix d'après la piste ;
  - son appliqué puis gardé avec le morceau, puis rétabli ;
  - « Son mémorisé » pour un réglage retouché, jamais écrasé par la liste ;
  - son appliqué une seule fois quand Guitar Rig finit de charger après l'ouverture.
- **Moteur :** 77 tests.
- **Vu dans l'appli (captures) :**
  - À l'ouverture de « Shaped Heart Box », la liste affiche « Clair » et Guitar Rig reçoit « Simple Guitar Tone » ; la barre tient dans 1 216 px.
  - Sur l'exercice de démonstration, « Saturé » choisi par l'automatisation d'interface : l'état dit « « Massive Wall Of Rock » gardé pour ce morceau ».
  - La fenêtre de Guitar Rig, ouverte ensuite, montre bien ce rack : Skreamer, Jump et Matched Cabinet en A, Jump en B, Studio Reverb.
- **Reste à entendre à la guitare :** voir `a-tester-avec-la-guitare.md` (12/12, lot 14).

## Dépendances ajoutées

- Aucune. La compression zlib vient de .NET (`System.IO.Compression.ZLibStream`).
- Les préréglages sont ceux installés avec Guitar Rig 7 : rien n'est copié dans le dépôt.

## Reste à faire

- **Format non documenté :** une mise à jour de Guitar Rig peut le changer. En cas d'échec, l'écran Morceau affiche « Son non appliqué : … » et Guitar Rig reste sur son réglage.
- **Avec Guitar Rig Pro**, d'autres préréglages deviendraient possibles (AC Box, Plex, Lead 800…). La liste ne change pas d'elle-même.
- **Volumes :** les quatre préréglages ne sont pas égalisés (Solo environ 10 dB au-dessus de Clair) ; à ajuster si l'écoute le demande.
- **Choix automatique :** il ne sert pas encore, aucune tablature de la bibliothèque n'indiquant d'instrument (toutes partent sur Clair). Ce qui sert, c'est le son choisi une fois et gardé avec le morceau.
- **Fermeture de l'appli :** le 12/12, une instance (Kontakt et Guitar Rig chargés) est restée bloquée à la fermeture, impossible à arrêter jusqu'au redémarrage (comme `render_instrument --edit` avec Kontakt). Elle verrouille les binaires Debug : seul le build Release a pu tourner. Cause inconnue : pas de trace de sortie (`GT_EXIT_TRACE` non défini). Les instances suivantes se sont fermées normalement.
- **Le lot 14 n'est pas dans la table des lots** du Claude Doc : proposer de l'y ajouter (avec les lots 11 à 13).

## Complément du 12/12 — jouer sans capo

- **Demande :** l'utilisateur joue sans capo un morceau écrit avec `\capo 1` (« Driving Towards The Daylight »). Sa prise de 19:17 donnait un G2 juste là où l'appli attendait G#2 : `replay_wait` le jugeait WRONG, ce qui était exact.
- **Fait :** l'option « Sans capo » est ajoutée dans les « Réglages » de l'écran Morceau. Elle n'apparaît que si le morceau a un capo.
  - Cochée, l'appli attend chaque note plus bas d'autant de demi-tons que la case du capo, sur les mêmes cordes et les mêmes cases. Elle la joue aussi plus bas avec « Entendre la partition », qui lit les mêmes notes attendues.
  - L'option est gardée d'une session à l'autre (`Practice.WithoutCapo`). Le résumé des réglages affiche « · sans capo ».
  - Changer l'option en cours de route clôt la session en cours, puisque les notes jugées jusque-là l'étaient à l'autre hauteur.
  - Code : `Song.Capo`, `Song.WithoutCapo()` et `SongViewModel.WithoutCapo`.
- **Testé :** `CapoTests` couvre 5 cas : le capo lu dans le fichier, les notes abaissées sur les mêmes cordes et cases, les notes envoyées au moteur dans les deux sens, l'option gardée, et un morceau sans capo laissé intact. Build Release vert, 242 tests de l'appli verts.
- **Reste :** la tablature dessinée indique toujours le capo, puisque c'est le fichier tel qu'écrit.
- **Remarque :** pendant l'analyse, un accord à deux notes décalé d'un demi-ton a été jugé juste (D3 + A2 joués à la place de D#3 + A#2). C'est à corriger, avec une prise réelle de l'accord joué avec et sans capo.
