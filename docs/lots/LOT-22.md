# Lot 22 — L'appli, le site et le README en quatre langues

Hors spec, demandé le 19/12/2026 : « On fait la traduction en anglais, français, allemand, espagnol de l'outil. Le choix de la langue se fera dans le menu qui permet de choisir les couleurs. Même chose pour le site de présentation et pour la documentation. »

Ajouts demandés en cours de lot :
- une aide dans l'appli : une entrée « Aide » dans le rail, et la touche F1 ;
- une section « Télécharger avec Microsoft Edge » sur le site, à cause de l'avertissement d'Edge sur l'installateur non signé.

## Fait

### Appli : les textes dans des ressources
- **Ressources `.resx`** avec une classe typée, générée au build par le SDK. Aucun paquet NuGet n'a été ajouté.
  - `app/App/Resources/Ui.resx` : 801 textes de l'interface.
  - `app/Core/Resources/CoreText.resx` : 65 textes du cœur, ceux que l'utilisateur voit (erreurs d'import et du service d'IA, bilan de progression, noms des sons et des tolérances, accordages).
  - La culture neutre est le français ; `en`, `de` et `es` sont à côté.
- **AXAML** : `{x:Static r:Ui.Clé}` pour les attributs (`Text`, `Content`, `ToolTip.Tip`, `Watermark`…) et pour les `StringFormat`. Les clés sont propres à chaque vue (`Song_…`, `Audio_…`) : « Enregistrer » veut dire « Save » à un endroit et « Record » à un autre.
- **C#** :
  - `Ui.Clé` pour un texte fixe ;
  - `Lang.F(Ui.Clé, valeurs)` pour un texte avec des valeurs, formaté dans la culture courante ;
  - les pluriels ont deux clés (« 1 séance », « 3 séances ») ;
  - les phrases autrefois découpées (« trop {haute|basse} », « Enregistré, mais il manque {la clé|l'adresse} ») ont une clé par cas, pour que chaque langue fasse sa phrase entière.
- **Formats** : les `CultureInfo.GetCultureInfo("fr-FR")` codés en dur suivent maintenant la culture courante. Les motifs de date (« dddd d MMMM », « ddd d MMM, HH:mm », « d MMM ») sont des ressources par langue (`Format_…`).
- **Noms de notes** : E2, C#3 ne changent pas. Le solfège (« Mi », « Ré ») de l'accordeur n'est montré qu'en français et en espagnol (« Re » sans accent) ; en anglais et en allemand, on nomme les notes par leur lettre.
- **Accordages** : les noms internes restent les clés françaises des outils MCP (« un demi-ton plus bas »). `Tunings.Display` les traduit à l'écran.
- **Restés en français, volontairement** :
  - les textes lus par Claude dans le serveur MCP (descriptions d'outils, réponses de `TabEditor`, `TabHeader`, `TabDocument`, `TabValidator`) et le prompt de transcription ;
  - les messages internes (exceptions de `GuitarRigState`, `PdfPages`) et le journal du mode contributeur (`seance.json`, pour le développeur).
  - Les messages de l'Éditeur qui répondent aux commandes MCP passent, eux, par les ressources : Claude les lit dans n'importe quelle langue.

### Appli : le choix de la langue
- **`Core/Localization/Lang`** :
  - `Resolve` : le choix de l'utilisateur, sinon la langue d'affichage de Windows si c'est l'une des quatre, sinon l'anglais. La langue d'affichage est lue au démarrage du processus (`CurrentUICulture`, avant que l'appli la change) : elle suit un module linguistique installé, ce que `InstalledUICulture` ne ferait pas ;
  - `FormatCulture` : le format régional de Windows s'il est dans cette langue (un Belge garde le sien), sinon fr-FR, en-US, de-DE ou es-ES ;
  - `Apply` règle `CurrentCulture` et `CurrentUICulture`, pour tout le processus ;
  - `F` formate un texte traduit.
- **Réglage** `Language` dans `settings.json`. Valeurs : `system` (par défaut), `fr`, `en`, `de` ou `es`. Il est appliqué dans `Program.Main`, juste après Velopack, avant toute fenêtre.
- **Panneau du logo** (celui des couleurs) : une liste « Comme Windows (Français) », Français, English, Deutsch, Español, à droite du titre « Apparence ». Placée là, elle n'allonge pas le panneau, qui tient en 1280 × 720 sans défiler.
  - **La nouvelle langue s'applique au prochain lancement**, car les textes de l'AXAML sont lus une fois.
  - Un bouton « Relancer maintenant » ferme l'appli et la relance. Le nouveau processus reçoit `--restart-wait` : il attend, 20 secondes au plus, que l'ancien ait libéré le verrou d'instance unique, au lieu de réveiller l'ancienne fenêtre.
- **Option `--lang fr|en|de|es`** : montre l'appli dans une langue sans toucher au réglage. Elle a servi aux captures.
- Les noms des couleurs du sélecteur sont traduits (Ambre → Amber, Bernstein, Ámbar…).
- L'interrupteur « Vérifier les mises à jour » affichait « On » en toutes lettres : son texte est vidé, comme les autres interrupteurs de l'appli.
- L'accordage choisi dans l'accordeur est gardé dans les réglages sous son nom interne, et non sous son libellé traduit : il survit à un changement de langue.
- Typographie : guillemets « » en français et en espagnol, „ “ en allemand, “ ” en anglais.

### Appli : l'aide
- Une entrée **« Aide »** en bas du rail, au-dessus d'Audio, avec un « ? » dans un cercle. La touche **F1** fait la même chose.
- Elle ouvre dans le navigateur la page d'aide de l'écran affiché, dans la langue de l'appli. `Core/Localization/HelpLinks` fait la correspondance :

  | Écran | Page |
  |---|---|
  | Morceau, En jeu | `jouer.html` |
  | Bibliothèque | `index.html` |
  | Accordeur | `accorder.html` |
  | Historique | `progression.html` |
  | Audio | `audio.html` |
  | Enregistrer | `enregistrer.html` |
  | Éditeur, Modèle d'IA | `pdf.html` |

  L'adresse de base est `https://guitar-teacher.cheapbutsmart.com`, avec `/en/`, `/de/` ou `/es/` devant `aide/…`. Les pages gardent leur nom français dans toutes les langues : une seule table suffit.

### Site
- **Une version par langue** : `/` pour le français, `/en/`, `/de/` et `/es/`, avec les 17 pages d'aide et la politique de confidentialité.
  - Sélecteur FR · EN · DE · ES dans l'en-tête de chaque page, vers la même page dans l'autre langue.
  - Balises `hreflang` (et `x-default` vers le français). Pas de redirection automatique.
- **`tools/site-langues/build.py`** produit les trois versions à partir des pages françaises et des traductions `tr_en.py`, `tr_de.py` et `tr_es.py`. Il ajoute aussi le sélecteur et les `hreflang` partout.
  - C'est un outil de développement en Python. Il ne sert ni au build ni à la CI : les pages produites sont commitées.
  - Pour changer le site : modifier la page française et `tr_<langue>.py`, lancer `python tools/site-langues/build.py .`, commiter.
- **Code signing policy** : la même section dans chaque langue. Le titre et la phrase SignPath restent en anglais, à l'identique. Les rôles et l'explication sont traduits ; la version anglaise est entièrement en anglais.
- **Politique de confidentialité, revue face au code** (`ContributorRecorder`, `ContributorUploader`). Ajouts dans les quatre langues :
  - une séance envoyée contient aussi la date et l'heure, les versions de l'appli et du moteur, le titre et l'artiste du morceau, le nom de l'interface et de ses entrées ;
  - une séance sans faute part sans le son ;
  - le code contributeur accompagne l'envoi ;
  - le bouton « Aide » ouvre une page du site dans le navigateur.
- **Télécharger avec Microsoft Edge** :
  - un encart repliable près du bouton de téléchargement de l'accueil ;
  - une section complète dans l'aide « Installer » (`#edge`).
  - Ces textes sont isolés entre `<!-- EDGE:BEGIN -->` et `<!-- EDGE:END -->` dans chaque langue, pour les retirer quand l'installateur sera signé.
- **Publication** : `publier.ps1` copie déjà tout `site/` récursivement, remplace `{{VERSION}}`, `{{SETUP_MB}}` et `{{DATE}}` dans toutes les pages et envoie tous les dossiers. `release.yml` appelle ce script : il n'a pas changé.
  - Seule correction : `{{DATE}}` était toujours formaté en français. Il suit maintenant la langue du dossier (« December 19, 2026 », « 19. Dezember 2026 », « 19 de diciembre de 2026 »).
  - Le lien du Setup (`/maj/win/GuitarTeacher-win-Setup.exe`) est absolu : il est le même dans toutes les langues.

### README
- **README en anglais, avec un court résumé en français à la fin.**
- Pourquoi : le dépôt est public. Ses lecteurs probables (relecteurs SignPath, contributeurs GitHub, joueurs non francophones) lisent l'anglais, et l'appli existe maintenant en quatre langues. Le résumé français garde l'essentiel pour l'utilisateur et ses proches.
- La documentation de développement (`docs/`) reste en français, comme le veut CLAUDE.md.

## Testé
- `.\build.ps1` vert : 79 tests moteur, 654 tests appli (618 avant ce lot).
- Les tests sont lancés en culture fr-FR, quelle que soit la langue de la machine (`app/Tests/TestCulture.cs`, un `ModuleInitializer`) : le runner de la CI est en anglais.
- Nouveaux tests (`LocalizationTests`) :
  - chaque clé existe dans les quatre langues, sans valeur vide, pour `Ui` et `CoreText` ;
  - les paramètres (`{0}`, `{1}`…) sont les mêmes que dans le français, et chaque texte se formate sans erreur ;
  - le changement de langue change les textes, les formats de nombres (1.5 / 1,5) et le solfège ;
  - le choix de la langue (`Resolve`) et le format régional (`FormatCulture`) ;
  - la correspondance écran → page d'aide, et langue → préfixe ;
  - chaque écran a sa page d'aide dans les quatre versions du site ;
  - chaque page du site existe dans les quatre langues, avec les mêmes `{{…}}`, le bon `lang` et `hreflang="x-default"` ;
  - le lien du Setup est le même partout ;
  - le choix de la langue est gardé dans les réglages.
- Vérifié à l'écran en 1280 × 720, en lançant l'exe de ce lot (build Debug) avec `--lang`. Aucune autre instance ne tournait.
  - En anglais et en allemand : Morceau, En jeu, Bibliothèque, Audio, panneau des couleurs.
  - En allemand : Accordeur et Historique. En espagnol : Morceau. En français : Morceau et panneau des couleurs.
  - Trois libellés allemands et un espagnol étaient coupés ; ils ont été raccourcis (« Streng », « Timing », « lückenhaft », « desfasadas »).
- **Relance** : une instance lancée avec `--restart-wait` attend que la première se ferme, puis s'ouvre ; un lancement ordinaire laisse toujours la place à l'instance déjà ouverte. Le clic sur « Relancer maintenant » lui-même n'a pas été essayé, car il aurait changé `settings.json`.
- Les assemblys satellites `en`, `de` et `es` de l'App et du Core sont dans la sortie du build. `dotnet publish` (Release, Velopack) n'a pas été lancé : aucun réglage ne les exclut (`SatelliteResourceLanguages`, trimming), mais c'est à confirmer sur la prochaine version publiée.
- Pages du site produites et relues : aucun mot français restant dans les pages anglaises, allemandes et espagnoles, liens internes vers la bonne langue.

## Reste à faire
- **Libellés de Microsoft Edge** : en français, ils sont relevés sur les captures de l'utilisateur. **En anglais, en allemand et en espagnol, ils n'ont pas été relevés à l'écran.** Les textes ont été écrits de mémoire ; à vérifier sur un Edge dans ces langues :
  - « isn't commonly downloaded », « Keep », « Keep anyway », « Publisher: Unknown » ;
  - « wird nicht häufig heruntergeladen », « Beibehalten », « Trotzdem beibehalten », « Herausgeber: Unbekannt » ;
  - « Conservar », « Conservar de todos modos », « Editor: Desconocido ».
  - Même réserve pour SmartScreen : « Windows protected your PC / More info / Run anyway », « Der Computer wurde durch Windows geschützt / Weitere Informationen / Trotzdem ausführen », « Windows protegió su PC / Más información / Ejecutar de todas formas ».
- **Traductions dont je ne suis pas sûr** :
  - « Session » est gardé en allemand pour « séance ». « Übungseinheit » est plus allemand, mais trop long pour l'interface.
  - « Wartemodus » (mode attente), « Einzähler » (décompte) et « Zeitabgleich » (calage du temps) : compréhensibles, mais pas des termes établis.
  - Espagnol : « cejilla » pour capo (usuel en Espagne ; « capo » en Amérique latine). « Modo espera » et « cuenta previa » sont des choix.
  - Allemand : « Noten » sert à la fois pour « partition » et pour « notes », selon le contexte. Dans le bilan, « Ton für Ton » évite « Noten, Note für Note ».
  - Anglais : « wrong / off time / missed / extra » pour les verdicts. « Off time » pourrait devenir « off the beat ».
  - Une relecture par un germanophone et un hispanophone serait utile, surtout pour l'aide du site.
- **À 1280 × 720, déjà avant ce lot** : la deuxième ligne de compteurs de « Ce que l'appli a entendu » est rognée en bas, dans toutes les langues, français compris. Pas de changement de mise en page dans ce lot.
- **Code signing policy** : j'ai compris « reste identique » comme « même section dans chaque langue, avec la phrase SignPath à l'identique en anglais » ; le reste est traduit. Si tu préfères la section entière en anglais partout, c'est un remplacement dans `tr_de.py`, `tr_es.py` et la page française.
- La capture de l'écran En jeu en tête de l'accueil (`/images/en-jeu.png`) montre l'appli en français dans toutes les langues ; à refaire par langue si besoin.
- Pages du site non affichées dans un navigateur : le sélecteur de langue et l'encart Edge (`<details>`) n'ont été vérifiés que dans le HTML. L'étape Pack de `publier.ps1` n'a pas été lancée (seuls le format des dates et la syntaxe du script ont été vérifiés).
- La langue ne s'applique pas à chaud. Il faudrait remplacer chaque `x:Static` par une liaison qui se rafraîchit ; c'est trop invasif pour un gain faible.
- Les morceaux d'exemple (titres « Exercice de démonstration », « Notes simples ») restent en français : ce sont des données, pas l'interface.
