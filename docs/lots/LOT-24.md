# Lot 24 — Importer une partition classique, sans tablature

Hors spec, demandé le 20/12/2026 : faire évoluer la transcription pour traiter « non pas seulement des tablatures, mais aussi des partitions standards ». Principe validé avec l'utilisateur : l'IA lit les notes, l'appli choisit cordes et cases. Précision de l'utilisateur : « On est sur des exercices simples » (méthode de guitare classique pour débutants : première position, cordes à vide, basse et mélodie, accords de deux ou trois notes).

## Fait

### Le format « notes » (`Core/Import/NotesText.cs`)
- C'est l'alphaTex habituel (en-tête, durées, silences, accords entre parenthèses, `{d}`, barres de mesure, reprises, commentaires), avec chaque note écrite par sa **hauteur telle qu'écrite en clé de sol** : `C4`, `F#4`, `Bb3`, armure et altérations appliquées. L'appli retire l'octave de la guitare.
- Indications entre accolades après la note, retirées de l'alphaTex produit :
  - `s5` : corde imposée (numéro cerclé) ;
  - `f3` : doigt de la main gauche (`f0` : corde à vide) ;
  - `p5` : « Case 5 », main en 5e position à partir de cette note ;
  - `tie` : liaison de prolongation, écrite `-.corde` sur la corde de la note liée.
  - Les autres effets (`lr`, `d`…) restent.
- Le reste du texte est recopié tel quel. Une note déjà écrite `case.corde` reste telle quelle. Les chaînes, commentaires et arguments de balise (`\tuning (…)`, `\chord (…)`, `\ae (1)`) ne sont jamais lus comme des notes.
- Accordage et capo : ceux du texte (`\tuning`, `\capo`), ou ceux de la tablature ouverte pour l'outil MCP.
- Erreurs en clair, avec la mesure et la note, dans les quatre langues (`CoreText`, clés `NotesText_*`) : note hors du manche, corde impossible, accord injouable, liaison sans note, indication non comprise.
- **Choix : un format maison plutôt que les notes par hauteur d'alphaTex.** Même si alphaTab sait lire une hauteur, il ne choisit ni la corde ni la case d'une piste de guitare, et il faut de toute façon porter les doigts et les cordes cerclées. Garder la syntaxe alphaTex autour évite à l'IA d'apprendre un second langage.

### Le calcul du doigté (`Core/Import/Fingering.cs`)
- Programmation dynamique sur les temps. L'état est une façon de jouer le temps (une note par corde) et une position de main (le doigt 1 sur la case p, quatre cases couvertes).
- Coûts, dans l'ordre d'importance pour un débutant :
  - 2 par case de déplacement de la main ;
  - 1 par case au-dessus de la première position ;
  - 3 pour un écart de cinq cases ;
  - 0,25 par note frettée, contre la même note à vide ;
  - un départage minuscule vers la corde la plus aiguë, pour un résultat stable.
- Contraintes :
  - corde cerclée imposée ;
  - doigt écrit : position = case − doigt + 1, **ou une case plus bas** (la méthode met souvent l'auriculaire en case 3 en première position) ;
  - `f0` interdit une case, un doigt 1 à 4 interdit la corde à vide ;
  - « Case 5 » : position imposée.
- Si les doigts écrits d'un temps ne peuvent pas tous être respectés (une lecture fausse), ils sont ignorés pour ce temps ; la corde imposée reste.
- Déterministe : les mêmes notes donnent toujours la même tablature. Cases 0 à 19.

### « Convertir » dans l'Éditeur
- Le prompt de transcription (`TranscriptionPrompt.md`) distingue les deux cas : avec tablature, alphaTex comme avant ; sans tablature, une réponse en bloc ```` ```notes ````. Il décrit les deux voix aplaties, les phrasés (jamais `{h}`), les annotations au crayon, et les replis ci-dessous.
- `TabImporter` convertit un bloc `notes` (ou un bloc sans étiquette qui contient des hauteurs), puis vérifie l'alphaTex avec alphaTab comme avant.
- Des notes injouables repartent au modèle **au format « notes »**, avec la raison donnée par l'appli (`TranscriptionAttempt.Format`), dans la limite habituelle de trois essais.

### Claude Desktop (MCP)
- Nouvel outil `write_measures_from_notes(from, to, notes)` : il convertit avec l'accordage et le capo de la tablature ouverte, puis écrit comme `replace_measures` (diff, annulation, refus en bloc).
- Le prompt `importer_pdf` et la resource `guitar-teacher://conventions` (section « Partition sans tablature : le format « notes » ») expliquent quand et comment s'en servir.

### Aide du site
- `aide/pdf.html` : section « Partitions sans tablature », avec les limites ; `aide/claude.html` : un paragraphe. Dans les quatre langues, via `tools/site-langues`.

## Ce que contient la méthode, et les replis choisis

L'utilisateur a envoyé la méthode entière (privée, dans `prive/partitions-classiques/pages/`). Ce qu'elle contient et comment c'est traité :
- **Armures** (sol, ré, la, mi majeur) : l'IA applique l'armure sur chaque note.
- **Mesures** 2/4, 3/4, 4/4, 6/8 et C : `\ts`, C = `\ts 4 4`.
- **Reprises avec 1re et 2e fins** : `\ro`, `\rc`, `\ae`, déjà gérés.
- **D.C. al Fine, Fine, Coda** : non écrits par alphaTex dans l'appli ; repli : mesures dépliées dans l'ordre joué, avec un commentaire.
- **Swing** (« ♫ = noire-croche en triolet ») : repli, croches droites et un commentaire `// swing`. La détection attend donc des croches droites.
- **Accords arpégés** : joués comme un accord normal.
- **« Case 5 / Case 7 »** : indication `p5`, prise en charge.
- **Cordes cerclées** : `s5`, prises en charge.
- **Notes « x » frappées au pouce** : repli, un silence et un commentaire.
- **Liaisons de prolongation** : `tie`, prises en charge.
- **Pièces en duo** : seule la partie de l'élève est transcrite.

## Testé

- `.\build.ps1` vert : 79 tests moteur, 711 tests appli, dont 32 nouveaux (`FingeringTests`, `NotesTextTests`, trois tests d'import, un test MCP de bout en bout).
- Les tests n'utilisent que des exemples inventés : gamme de do, basses à vide, basse et mélodie, corde cerclée, doigt écrit, auriculaire en case 3, « Case 5 », drop D, capo, note hors du manche, corde impossible, accord injouable, liaison, en-tête et commentaires intouchés, reprises, résultat chargé par l'appli.
- **Essai réel sur trois pièces de la méthode**, sans clé d'API : la fork a lu elle-même les photos au format « notes », l'appli a calculé le doigté.
  - 230 notes, dont 100 avec un doigt ou une corde indiqués.
  - Premier passage : 89 sur 100 conformes. Les 11 écarts venaient tous de l'auriculaire en case 3, qui poussait la main en position haute ; d'où la tolérance d'une case.
  - Après correction : 100 sur 100. Les 130 autres notes tombent en première position, cordes à vide comprises.
  - Les trois tablatures s'ouvrent sans erreur avec le chargeur de l'appli et forment le début du « pack » personnel de l'utilisateur. Détail privé dans `prive/partitions-classiques/essai-lot24.md`.

## Reste à faire

- **Plusieurs voix** : l'appli ne lit que la voix 0 (`TabDocument`, `EventListBuilder`). Basse et mélodie sont aplaties en une voix, la basse tenue avec `lr`. Une vraie deuxième voix demanderait de revoir l'édition mesure par mesure, la liste d'événements et la détection.
- **Essai réel du bouton « Convertir »** sur une partition classique, avec une clé : à faire par l'utilisateur (voir `a-tester-avec-la-guitare.md`). Ni la fork ni les tests n'appellent de service d'IA.
- Le doigté ne connaît pas le barré ni les démanchés de la main au milieu d'un temps ; il vise les exercices de débutant.
- Swing, D.C./Coda et notes « x » : seulement les replis ci-dessus.

## À éviter

- Laisser l'IA choisir cordes et cases sur une partition classique : c'est là qu'elle se trompe le plus, et le résultat change d'une conversion à l'autre.
- Lire les doigts comme une contrainte exacte : « doigt 4 en case 3 » est courant dans les méthodes et enverrait la main en case 7.

## Dépendances

Aucune nouvelle.
