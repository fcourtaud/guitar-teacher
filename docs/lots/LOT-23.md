# Lot 23 — Bibliothèque : supprimer, exporter, importer

Hors spec, demandé le 19/12/2026 : « On pourrait ajouter une fonction d'export de la bibliothèque et d'import. Cela permettrait aux utilisateurs de s'échanger des tablatures facilement. Il faut aussi pouvoir supprimer des morceaux de la bibliothèque. » L'utilisateur a précisé : « la suppression doit supprimer l'historique de jeu sur le morceau. Mais on garde le fichier. »

## Fait

### Supprimer un morceau
- **Menu « … »** sur chaque carte, et le clic droit : *Supprimer…*, *Exporter…*, *Afficher le fichier*.
  - *Afficher le fichier* ouvre l'Explorateur sur le fichier d'origine s'il existe encore, sinon sur la copie de la bibliothèque.
- **Mode « Sélectionner »** dans l'en-tête de la Bibliothèque. Il remplace l'en-tête par une barre : « N morceaux cochés », « Toute la page », « Exporter (N) », « Supprimer (N) », « Annuler ».
  - Une case par carte ; un clic sur la carte la coche au lieu d'ouvrir le morceau.
  - Une carte cochée prend un bord accent. Les coches tiennent d'une page à l'autre.
- **Confirmation** dans une fenêtre posée sur l'écran, qui donne le nombre de séances. Par exemple : « Supprimer « X » de la bibliothèque ? Ses 5 séances et son historique seront effacés. Le fichier reste sur ton disque. »
- **`HistoryStore.Delete(id)`** efface en une transaction :
  - les fautes des séances du morceau ;
  - ses séances, avec leur `last_bar` ;
  - la ligne du morceau, avec son contenu gardé et son son mémorisé (`guitar_rig_preset`).
  - Aucun fichier n'est touché : ni le fichier d'origine, ni la copie dans `bibliotheque\`.
  - Ajouter à nouveau le fichier le remet, sans historique.
- **Morceau ouvert dans l'écran Morceau** : `SongViewModel.ForgetHistoryOf` met la lecture en pause et abandonne la séance en cours, qui n'est pas enregistrée dans un historique effacé. Le bilan et les verdicts affichés sont effacés aussi.
  - Le morceau reste ouvert, puisque son fichier existe toujours. Une nouvelle séance recrée un historique neuf.
  - L'écran Historique se rafraîchit.
- L'ancien « Retirer de la bibliothèque », qui gardait l'historique, disparaît de l'interface. `ISongLibrary.Remove` reste pour le code, sans bouton.

### Exporter
- Fichier `GuitarTeacher-bibliotheque-<aaaammjj-hhmm>.zip`, proposé dans le sélecteur d'enregistrement d'Avalonia.
- Contenu :
  - `morceaux/<Artiste - Titre>.<ext>` : les fichiers tels quels. Le nom est assaini (caractères interdits remplacés, 80 caractères au plus, « (2) » en cas de doublon) ;
  - `guitar-teacher-bibliotheque.json` : `format: 1`, `app`, `version`, et pour chaque morceau `file`, `title`, `artist`, `tuning`, `tempo`, `capo`. Le capo n'apparaît que s'il est écrit dans le fichier.
- Rien de personnel : ni historique, ni chemin du PC, ni réglage de son, ni identifiant (vérifié par un test).
- Un morceau sans fichier est signalé (« Sans fichier, donc pas exporté : « X » ») et laissé de côté.
- Le zip est écrit sous un nom `.part`, puis renommé : un export interrompu ne laisse pas de zip tronqué sous le nom choisi.

### Importer
- Bouton « Importer… » dans l'en-tête. Après le choix d'un zip, une liste à cocher s'affiche, page par page (8 lignes ; aucun écran ne défile) :
  - titre, artiste, format et accordage de chaque morceau ;
  - « Tout cocher », « Tout décocher », « Annuler », « Importer (N) ».
- Les morceaux **déjà dans la bibliothèque** sont signalés « déjà dans ta bibliothèque » et décochés. Le test : même titre et même artiste (sans tenir compte de la casse), ou même contenu (SHA-256 du fichier comparé à celui des fichiers gardés en base). Un artiste inconnu d'un côté ne distingue pas deux morceaux. C'est le cas des exercices livrés : ils sont en bibliothèque sans artiste, et leur fichier a pu changer depuis. Constaté sur la capture.
- Chaque tablature est **lue par le chargeur de morceaux dès l'ouverture du zip**, depuis une copie temporaire.
  - Un fichier illisible est affiché « illisible : <raison> » et ne peut pas être coché.
  - À l'import, il est relu après la copie ; un refus est signalé avec sa raison.
- Les fichiers cochés sont copiés dans `%APPDATA%\GuitarTeacher\partitions\importes\<aaaammjj-hhmmss>\`, puis ajoutés à la bibliothèque.
- **Zip sans manifeste** : il reste importable. Le titre et l'artiste viennent du fichier, sinon du nom du fichier.
- **Sécurité** (`LibraryArchive.Read`). Le zip est refusé en entier, avec la raison en clair, dans ces cas :
  - un chemin absolu, avec lecteur, ou contenant `..` / `.` (zip slip) ;
  - plus de 200 fichiers ;
  - plus de 100 Mo décompressés. Le total déclaré est vérifié, puis la lecture elle-même est plafonnée, car l'en-tête peut mentir ;
  - un fichier qui n'est pas un zip, ou un zip sans aucune tablature.
  - Seules les extensions de tablature (`SongLoader.Extensions`) sont lues ; les autres fichiers sont comptés « laissés de côté ».
  - À l'extraction, le chemin final est revérifié sous le dossier d'import.

### Textes
- Tous les nouveaux textes visibles sont dans `app/App/ViewModels/LibraryTexts.cs` (constantes et méthodes de format, en français), pour que le lot 22 les convertisse en ressources d'un coup.
- Les lignes existantes de `LibraryView.axaml` ne changent presque pas. Modifiés : la visibilité de l'en-tête, la classe de la carte, l'infobulle et le menu contextuel de la carte, une colonne de plus dans l'en-tête de carte. Tout le reste est ajouté.

### Aide du site
- `site/aide/jouer.html` : nouvelle section « Ta bibliothèque : supprimer, exporter, importer » (ancre `#bibliotheque`), avec un rappel sobre : partager une tablature reste de la responsabilité de chacun selon les droits du morceau.
- En français seulement : le lot 22 la traduira avec le reste de l'aide.
- Choix : une section dans la page qui présente déjà la Bibliothèque plutôt qu'une nouvelle page. Une nouvelle page aurait obligé à modifier le menu des 17 pages, que le lot 22 traduit en parallèle.

### Dépendances
- Aucune nouvelle : `System.IO.Compression` et `System.Text.Json` font partie de .NET.

## Testé
- `app/Tests/LibraryExchangeTests.cs`, sur des bases temporaires :
  - suppression : séances, fautes, son et ligne effacés, les autres morceaux intacts, fichiers d'origine et copie toujours présents ;
  - un morceau supprimé puis ajouté à nouveau repart sans historique ;
  - confirmation avec le nombre de séances, annulation, puis suppression qui prévient l'écran Morceau ;
  - mode Sélectionner : un clic coche, « Supprimer (2) » ;
  - aller-retour export → import dans une autre base, manifeste sans donnée personnelle ;
  - morceau sans fichier à l'export ;
  - doublons (même contenu, même titre + artiste, artiste inconnu dans la bibliothèque) signalés et décochés ;
  - zip sans manifeste ;
  - fichier illisible ;
  - zips piégés (`../`, `..\`, chemin absolu, lecteur) : refusés en entier, rien d'écrit ;
  - trop de fichiers, faux zip, zip sans tablature, zip trop gros une fois décompressé ;
  - noms de fichiers sûrs.
- Le test existant de l'écran Bibliothèque passe désormais par la confirmation de suppression.

## Reste à faire
- Traduire `LibraryTexts` et la section d'aide (lot 22).
- La copie d'un morceau supprimé reste dans `%APPDATA%\GuitarTeacher\bibliotheque\` : c'est le choix « le fichier n'est jamais touché ». Un ménage des copies orphelines pourra venir plus tard si le dossier grossit.
- Pas de glisser-déposer d'un zip sur la Bibliothèque.
