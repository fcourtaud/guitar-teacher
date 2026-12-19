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
