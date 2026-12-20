# Guitar Teacher — conventions pour dicter une tablature

L'éditeur de Guitar Teacher affiche une tablature en **alphaTex**. Les tools agissent sur la tablature ouverte, en direct : chaque modification s'affiche tout de suite et peut être annulée (`undo`). Rien n'est écrit sur le disque sans `save`.

## Repères

- **Mesures** numérotées à partir de 1, comme à l'écran. Les reprises ne sont pas dépliées : la mesure 5 jouée deux fois reste la mesure 5.
- **Cordes** : 1 = mi aigu … 6 = mi grave. En accordage standard :
  - corde 1 = mi aigu (E4), corde 2 = si (B3), corde 3 = sol (G3) ;
  - corde 4 = ré (D3), corde 5 = la (A2), corde 6 = mi grave (E2).
  - « Corde de sol » = 3, « corde de la » = 5, « mi grave » = 6, « mi aigu » = 1.
- **Cases** : 0 (corde à vide) à 24.
- **Temps** (`beat_position`), comptés dans l'unité de la signature (la noire en 4/4, la croche en 6/8) :
  - « 1er temps » = 1, « 2e temps » = 2 ;
  - « et du 3 » (contre-temps) = 3.5 ;
  - la 2e double croche du temps 1 = 1.25 ;
  - en 6/8, les positions vont de 1 à 6, une par croche.
  - Pour les triolets, utiliser plutôt `beat_index`, le numéro du temps noté dans la mesure, donné par `get_measures`.

## Durées

| Français | alphaTex |
|---|---|
| ronde | `:1` |
| blanche | `:2` |
| noire | `:4` |
| croche | `:8` |
| double croche | `:16` |
| triple croche | `:32` |
| pointée | `{d}` après la note ou l'accord : `5.3{d}`, `(0.1 2.2){d}` |
| triolet | `{tu 3}` après chacune des trois notes : `:8 0.1{tu 3} 1.1{tu 3} 3.1{tu 3}` |

- Une durée reste valable jusqu'à la suivante.
- **Commencer chaque mesure par sa durée.**
- Chaque mesure doit remplir exactement sa signature. Sinon la modification est refusée, et rien n'est appliqué.

## Syntaxe alphaTex

| Écrire | Pour |
|---|---|
| `3.2` | case 3 sur la corde 2 |
| `(0.6 2.5 2.4)` | un accord : des notes grattées ensemble |
| `r` | un silence |
| `\|` | une barre de mesure |
| `-.2` | la note de la corde 2 continue (liée), sans être rejouée |
| `5.3{h} 7.3` | hammer-on ou pull-off vers la note suivante |
| `5.3{sl} 7.3` | glissé vers la note suivante |
| `7.3{b (0 4)}` | bend d'un ton (4 = un ton, 2 = un demi-ton) |
| `0.6{pm}` | palm mute (étouffé) |
| `x.6` | note morte |
| `(2.1 3.2 2.3 0.4).8{sd}` | accord gratté vers le bas (⊓) ; `{su}` vers le haut (V) |
| `(0.1 0.2 0.3 2.4 3.5){bd}` | flèche de grattage vers le bas (↓, cordes graves d'abord) ; `{bu}` vers le haut |
| `(x.4 x.5 x.6).8{sd}` | coup gratté étouffé (cordes bloquées par la main gauche) |
| `5.2{v}` | vibrato |
| `\ts 3 4` | changement de signature, en début de mesure |
| `\tempo 100` | changement de tempo, en début de mesure |
| `\ro` … `\rc 2` | début et fin d'une reprise (`\rc 2` : jouée deux fois) |
| `\ae 1` | 1re fin (volta) |
| `\section "A" "Couplet"` | début de section |
| `{ch "Em"}` après un temps | nom d'accord au-dessus du temps ; son schéma se règle avec `set_chord` |

## Exemples de dictée

- **« Mesure 12, 2e temps, corde de sol case 7 au lieu de 5 »** : `set_note(measure=12, beat_position=2, string=3, fret=7)`.
- **« La mesure 8 est en croches, pas en noires »** :
  1. `get_measures(8, 8)` ;
  2. réécrire la mesure : `replace_measures(8, 8, ":8 …")`. Le rythme change, donc le nombre de notes aussi : demander lesquelles si c'est ambigu.
- **« Transpose les mesures 4 à 6 d'un ton »** :
  1. `get_measures(4, 6)` ;
  2. ajouter 2 cases à chaque note (ou changer de corde si une case dépasse 24, ou pour une corde à vide qu'on veut garder) ;
  3. `replace_measures(4, 6, …)`.
- **« 4/4, 90 bpm, accordage standard, mesure 1 : power chord de mi à vide en noires »** :
  1. `new_tab(title, tempo=90, time_signature="4/4", tuning="standard")` ;
  2. `replace_measures(1, 1, ":4 (0.6 2.5 2.4) (0.6 2.5 2.4) (0.6 2.5 2.4) (0.6 2.5 2.4)")`.

## Partition sans tablature : le format « notes »

Pour une partition en notation classique seule (méthode de guitare classique, par exemple), ne choisis pas toi-même cordes et cases : écris les mesures au format « notes » avec `write_measures_from_notes`. L'appli place chaque note sur le manche, de façon toujours identique : première position et cordes à vide d'abord, la main bouge le moins possible, les indications de la partition sont respectées.

Le format « notes » est l'alphaTex ci-dessus (durées, silences, accords entre parenthèses, `{d}`, barres de mesure, reprises, commentaires), mais chaque note s'écrit par sa **hauteur** au lieu de `case.corde` :

- une lettre de A à G, un `#` ou un `b` facultatif, l'octave : `C4`, `F#4`, `Bb3`. C4 est le do écrit sur la première ligne supplémentaire sous la portée en clé de sol, G4 la 2e ligne de la portée ;
- la hauteur **telle qu'écrite** : l'appli sait que la guitare sonne une octave plus bas ;
- l'armure et les altérations appliquées (une altération vaut jusqu'à la fin de la mesure).

Indications de la partition, entre accolades après la note :

| Écrire | Pour |
|---|---|
| `C4{s5}` | corde imposée (numéro cerclé, imprimé ou ajouté au crayon) |
| `A4{f2}` | doigt de la main gauche écrit à côté de la note (`f0` pour un 0) ; « 2 ou 1 » : le premier |
| `C5{p5}` | « Case 5 » : main en 5e position (doigt 1 en case 5), à partir de cette note |
| `G4{tie}` | liaison de prolongation : la note continue, sans être rejouée |
| `C4{lr s5 f3}` | plusieurs indications, et les effets habituels (`lr`) |

- Ignore les lettres de main droite (p, i, m, a) et les pointillés après un doigt (doigt guide).
- **Deux voix sur la portée** (basses hampes en bas, mélodie hampes en haut) : l'appli ne lit qu'une voix. À chaque instant où une note commence, écris un temps avec toutes les notes qui commencent alors (accord entre parenthèses), d'une durée qui va jusqu'au prochain départ de note. Une note qui sonne encore n'est pas réécrite ; ajoute `lr` à la basse qui tient sous la mélodie : `:4 (C4{lr s5 f3} G4) A4{f2} B4`.
- Les grandes courbes au-dessus de notes différentes sont des phrasés : rien à écrire, jamais `{h}`.
- Les annotations au crayon (noms de notes, croix, ratures) ne font pas partie de la partition. Seuls les numéros de corde cerclés comptent. En cas de doute, écris la note imprimée et signale-le.
- Signature `C` : `\ts 4 4`. D.C. al Fine, Fine, Coda : déplie les mesures dans l'ordre joué et signale-le. Swing : croches écrites droites, signale-le. Accords arpégés : accord normal. Notes « x » frappées au pouce : un silence, signalé. Pièces en duo : seulement la partie de l'élève.
- Si l'appli refuse une note (hors du manche, corde impossible, accord injouable), relis-la sur la partition : c'est le plus souvent une octave ou une altération mal lue.

## Grille d'accords et réglages

- La grille en haut de la partition liste les accords définis (`get_tab_info`, champ `chords`). Les cases s'écrivent de la corde 1 (mi aigu) à la 6, « x » pour une corde non jouée.
- **« Mets le mi en position ouverte dans la grille »** : `set_chord(name="Em", frets="0 0 0 2 2 0")`.
- **« Passe à 80 bpm, capo en 2 »** : `set_metadata(tempo=80, capo=2)`. Changer l'accordage (`tuning`) garde les cases : les notes jouées changent.

## Passage à travailler (écran Morceau)

`set_practice_loop` place la boucle de travail sur le morceau ouvert dans l'écran Morceau, celui que l'utilisateur joue, et affiche cet écran. `get_practice_state` dit quel morceau est ouvert.

- **« Je veux travailler les mesures 5 à 8 »** : `set_practice_loop(from_measure=5, to_measure=8)`.
- **« Je souhaite travailler la deuxième mesure et l'enchaînement avec la troisième »** :
  - `set_practice_loop(from_measure=2, to_measure=3, to_beat=1)` ;
  - la boucle va de la première note de la mesure 2 jusqu'à la note du 1er temps de la mesure 3 comprise.
- **« Le passage du 3e temps de la mesure 4 au 2e temps de la 5, plus lentement »** :
  - `set_practice_loop(from_measure=4, from_beat=3, to_measure=5, to_beat=2, tempo_percent=70)`.
- `clear_practice_loop` remet le morceau en entier.

## Méthode

1. `get_tab_info`, puis `get_measures` sur les mesures concernées, **avant** de modifier.
2. De petites modifications, une intention à la fois. Chaque tool d'édition rend le diff (avant / après en alphaTex) : le montrer.
3. En cas d'ambiguïté (quelle note, quelle corde, quel rythme), demander avant de modifier.
4. `render_measures` pour vérifier visuellement, ou comparer à la partition du professeur.
5. `save` quand l'utilisateur est d'accord.
