# Lot 25 — Organiser la bibliothèque : étiquettes et recueils

Hors spec, demandé le 20/12/2026 : « il manque dans la bibliothèque une manière d'organiser les morceaux. Il faudrait que l'on puisse avoir des systèmes de tags et éventuellement des dossiers d'organisation des morceaux. »

Approche validée par l'utilisateur : des **étiquettes** libres et des **recueils** ordonnés, **sans dossiers**. Un morceau appartient souvent à plusieurs groupes à la fois, ce que des dossiers ne permettent pas. Une méthode a un ordre, de 1 à 24, que les étiquettes seules ne gardent pas.

## Fait

### Base de données (`HistoryStore.Shelves.cs`)
- **Quatre tables neuves**, créées si elles manquent : `tags`, `song_tags`, `collections`, `collection_songs` (avec `position`, de 1 sans trou).
  - Les tables existantes ne changent pas : une base des lots précédents s'ouvre telle quelle, avec ses morceaux et ses séances (vérifié par un test sur une base construite à l'ancienne).
- **`ILibraryShelves`**, implémentée par `HistoryStore` :
  - étiquettes : ajouter, retirer, fixer celles d'un morceau, renommer (vers une étiquette existante, les deux fusionnent), supprimer ;
  - recueils : créer, renommer (refusé si le nom est pris), supprimer, ajouter à une place (un morceau déjà présent garde la sienne, sauf `move`), retirer, fixer le contenu et l'ordre ;
  - retrouver un morceau par son fichier (`LibrarySongId`) ou par l'empreinte de son contenu.
- **Noms** (`ShelfNames`) : espaces superflus retirés, 40 caractères au plus. « Blues », « blues » et « BLUES  » ont la même clé ; le nom affiché est celui de la première saisie. Les listes sont triées dans l'ordre alphabétique de la langue (« à travailler » avant « blues »).
- Une étiquette que plus aucun morceau ne porte est oubliée.
- **`LibrarySong.Tags`** : `Library()` rend les étiquettes de chaque morceau.
- **Suppression d'un morceau (lot 23)** : dans la même transaction, ses étiquettes et ses places dans les recueils partent aussi ; les morceaux suivants remontent d'un numéro.

### Écran Bibliothèque
- **Liste des recueils** à gauche des pastilles « Tous / En travail / Pas encore joués » : « Tous les morceaux », puis chaque recueil avec son nombre de morceaux. À côté, « Gérer… ».
- **Pastilles d'étiquettes** sur une deuxième ligne, avec « Tout ». Plusieurs étiquettes choisies forment un ET. Le nombre de chaque pastille compte les morceaux affichés (recherche et recueil compris).
- **Recherche** : elle trouve aussi les étiquettes.
- **Cartes** : les étiquettes suivent l'artiste (ou le fichier), en couleur d'accent, sur la même ligne. Une ligne de plus aurait obligé à agrandir les cartes et à en montrer moins par page.
- **Recueil affiché** :
  - ses morceaux dans son ordre, numérotés (« 7. Valse lente ») ;
  - « N sur M maîtrisés » (même seuil que la carte, 85 %) et « Exporter le recueil » à droite de la ligne des étiquettes ;
  - « Dans l'ordre du recueil » remplace « Trié par dernière séance » ;
  - un recueil vide affiche comment le remplir.
- **Menu « … » et clic droit** d'une carte : *Étiquettes…*, *Ajouter à un recueil…* ; dans un recueil, *Monter d'un rang*, *Descendre d'un rang*, *Retirer du recueil*. Le glisser-déposer n'est pas fait : « monter / descendre » suffit pour une méthode, et `set_collection` range tout d'un coup depuis Claude.
- **Mode « Sélectionner »** : « Étiqueter (N) » et « Au recueil (N) » s'ajoutent à la barre.
- **Trois boîtes**, posées sur l'écran comme celles du lot 23 :
  - *Étiquettes* : celles du ou des morceaux (avec « 2 sur 3 » quand seuls certains les ont), un champ avec autocomplétion (Entrée ajoute), et les autres étiquettes de la bibliothèque en un clic ;
  - *Ranger dans un recueil* : les recueils existants, ou un nom pour en créer un ;
  - *Étiquettes et recueils* (« Gérer… ») : renommer en place, supprimer en deux clics (« Confirmer ? »). Supprimer ne supprime aucun morceau. Liste page par page (7 lignes), rien ne défile.
- **Filtre mémorisé** : `settings.json`, section `Library` (`Tags`, `Collection`), relu au lancement. Une étiquette qui n'existe plus est oubliée.

### Export et import (lot 23)
- **Format 2** du manifeste `guitar-teacher-bibliotheque.json` :
  - `tags` sur chaque morceau (absent s'il n'en a pas) ;
  - `collections` : `[{ name, songs: [{ file, position }] }]`, les places d'origine des morceaux exportés.
- **Format 1** : toujours lu, sans étiquettes ni recueils (test).
- **Import** :
  - les étiquettes sont ajoutées, les recueils créés ou complétés (même nom sans tenir compte de la casse : le nom existant est gardé) ;
  - chaque morceau est inséré à sa place d'origine, dans l'ordre des places : un recueil complété sur un autre PC retrouve son ordre ;
  - un morceau **déjà dans la bibliothèque**, laissé décoché, gagne quand même ses étiquettes et sa place (s'il était déjà dans le recueil, il garde la sienne).
- **« Exporter le recueil »** : tout le recueil en un clic, dans son ordre, zip nommé d'après le recueil (`Ma méthode-<date>.zip`).

### MCP
- **`add_to_library(tags, collection, position)`** : trois paramètres facultatifs ajoutés, le reste de l'outil inchangé. Le morceau ajouté reçoit ses étiquettes et sa place, par exemple « Ma méthode », n° 7 ; la réponse le dit. `TabTools` reçoit pour cela `Shelves` et `LibraryChanged` (propriétés `init`, le constructeur ne change pas).
- **`LibraryTools`** (nouveau, `App/Mcp/LibraryTools.cs`) : `list_library`, `set_song_tags`, `set_collection`. `McpServerHost.StartAsync` prend un paramètre facultatif `library`.
- L'écran Bibliothèque se rafraîchit après chaque outil.
- `docs/mcp.md` complété.

### Textes et aide
- 58 clés `Tags_…` et `Collection_…` dans `Ui.resx`, `Ui.en.resx`, `Ui.de.resx` et `Ui.es.resx`, avec le tutoiement, « du » et « tú » du lot 22. Les nombres de morceaux reprennent `LibraryVm_UnMorceau` / `LibraryVm_NMorceaux`.
- Aide du site : section « Ranger : étiquettes et recueils » (ancre `#ranger`) dans `aide/jouer.html`, traduite dans `tools/site-langues/tr_en.py`, `tr_de.py` et `tr_es.py`, puis pages régénérées par `build.py`.

### Option de développement : `GUITAR_TEACHER_DATA`
- Pour vérifier l'écran sans toucher aux données de l'utilisateur, alors que son appli installée tournait : la variable d'environnement `GUITAR_TEACHER_DATA` désigne un autre dossier pour la base et `settings.json` (`Core/Settings/AppDataFolder`).
- Une copie lancée ainsi prend un verrou d'instance à elle (nom dérivé du dossier) : elle s'ouvre à côté de l'appli de l'utilisateur au lieu de la mettre au premier plan.
- Sans la variable, rien ne change. Les autres dossiers (enregistrements, contributeur, sons) restent dans `%APPDATA%\GuitarTeacher` : la variable ne sert qu'aux vérifications d'écran.
- Précautions :
  - la copie n'ouvre pas l'audio tant que ses réglages ne nomment pas d'interface ;
  - son serveur MCP prend le port réglé (7337) s'il est libre. Si l'appli de l'utilisateur le tient déjà, la copie l'indique et continue sans MCP (comportement existant). Pendant les vérifications, Claude Desktop peut donc parler à la copie le temps de son lancement.

### Dépendances
- Aucune nouvelle.

## Testé
- `app/Tests/LibraryShelvesTests.cs` (19 tests, bases temporaires) :
  - base de l'ancien format : morceaux et séances gardés, étiquettes et recueils ajoutés ;
  - casse et espaces, première orthographe, 40 caractères ;
  - renommer (et fusionner), retirer, supprimer, oublier une étiquette sans morceau ;
  - ordre d'un recueil, insertion à une place, déplacement, retrait, contenu fixé ;
  - un morceau dans deux recueils, nom de recueil déjà pris, suppression d'un recueil sans perte de morceau ;
  - suppression d'un morceau : étiquettes et places retirées, numéros resserrés ;
  - écran : pastilles en ET, recherche par étiquette, recueil numéroté et « 1 sur 2 maîtrisés », monter / descendre / retirer, filtre retrouvé au lancement suivant, boîtes d'étiquettes (un morceau ou plusieurs) et de recueil, « Gérer » (renommer, suppression en deux clics) ;
  - export d'un recueil et import ailleurs dans le même ordre avec les étiquettes ; doublon décoché qui gagne étiquettes et place dans un recueil existant ; zip de format 1 ;
  - MCP : les outils appelés directement, puis par le client MCP de test sur le serveur HTTP (`list_library`, `set_song_tags`, `set_collection`, `add_to_library` avec étiquettes, recueil et place).
- Tests existants : le manifeste du lot 23 suit `LibraryArchive.FormatVersion` (2). Les tests du lot 22 (mêmes clés et paramètres dans les quatre langues, aucun texte en dur dans l'AXAML) couvrent les nouvelles clés.
- `.\build.ps1` : 79 tests moteur et 698 tests de l'appli passent.

### Vérifié à l'écran
Sur une bibliothèque de démonstration (10 morceaux, 4 étiquettes, 2 recueils) dans un dossier temporaire, avec `GUITAR_TEACHER_DATA`. Les instances ont été lancées et fermées par leur PID. L'appli installée de l'utilisateur, ouverte pendant ce temps, n'a pas été pilotée. Sa base, relue en lecture seule, n'a pas les nouvelles tables : aucune copie de ce lot ne l'a ouverte.
- En français, 1440 × 900 : bibliothèque filtrée par une étiquette, recueil affiché, menu « … » d'une carte dans un recueil, boîte des étiquettes, boîte « Ranger dans un recueil », « Gérer… ».
- En anglais : étiquette choisie, recueil, boîte des étiquettes. En allemand : barre « Auswählen ».
- En 1280 × 720 : recueil en français, barre de sélection en allemand.
- Corrigé grâce aux captures :
  - une ligne d'étiquettes ajoutée sous l'artiste débordait de la carte : les étiquettes passent sur la ligne de l'artiste ;
  - en 1280 × 720, « Exporter le recueil » recouvrait les pastilles : la progression et l'export passent sur la ligne des étiquettes ;
  - en allemand, les six boutons de la barre « Sélectionner » recouvraient « Kein Stück ausgewählt » : le texte se coupe désormais avec « … ».

## Reste à faire
- Glisser-déposer pour réordonner un recueil.
- Les étiquettes d'un morceau ne s'affichent pas dans l'écran Morceau ni dans l'Historique.
- Pas de couleur par étiquette ni de recueils imbriqués (écartés volontairement).
- Les captures n'ont pas été faites en espagnol.
- En 1280 × 720, la ligne des étiquettes ne laisse de place qu'à une rangée de cartes : 4 par page au lieu de 8 (cartes plus hautes, plus de pages). À revoir, par exemple en plaçant les pastilles dans la ligne des filtres quand il y en a peu.
