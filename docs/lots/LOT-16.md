# Lot 16 — Importer une partition PDF par Claude, sans clé d'API

Hors spec, demandé le 17/12/2026 : « à défaut d'avoir une clé d'API pour un LLM, on pourrait très bien exposer une méthode de MCP qui permet de convertir un PDF en élément de la bibliothèque », et le documenter pour le prof.

Le modèle de vision est le Claude connecté au serveur MCP, avec le compte de la personne qui l'utilise. L'appli lui sert les pages et range le résultat : aucune clé n'est nécessaire de son côté. L'écran Éditeur et son bouton « Convertir » (lot 10, clé du routeur) restent tels quels.

## Fait

- **Tool `read_pdf(path, page, width)`** (`Mcp/TabTools.cs`) : une page d'un PDF ou une photo PNG/JPEG, en image, avec le nombre de pages.
  - Rendu par `PdfPages.RenderPagePngAsync`, avec le moteur PDF de Windows. Une page par appel, de 800 à 2 400 px de large (1 600 par défaut).
  - Refuse en clair un fichier absent, un autre format ou une page hors du fichier.
- **Tool `add_to_library`** : le bouton « Jouer ce morceau » pour Claude (`ImportViewModel.PlayForCommandAsync`).
  - Revérifie le texte (la dernière modification peut attendre sa vérification différée), enregistre, puis passe le morceau à l'écran Morceau, qui l'ajoute à la bibliothèque et l'ouvre.
  - Refusé si le texte ne se lit pas comme un morceau.
- **Prompt `importer_pdf(path)`** et instructions du serveur : conventions, `read_pdf` page par page, `new_tab`, `replace_measures` par paquets de 4 à 8 mesures, `render_measures` pour comparer, `validate`, `save`, puis `add_to_library` avec l'accord de l'utilisateur.
- **Pont pour Claude Desktop : `GuitarTeacher.App.exe --mcp-stdio`** (`Mcp/McpStdioBridge.cs`). Claude Desktop ne lance que des serveurs locaux en ligne de commande, alors que le serveur vit dans l'appli, en HTTP.
  - Le pont relaie chaque ligne JSON-RPC vers `http://127.0.0.1:<port>/mcp` et renvoie les réponses, JSON ou événements SSE, une par ligne. Node.js et `mcp-remote` ne sont plus nécessaires.
  - Il reporte les en-têtes exigés par le transport HTTP du SDK 2.2 : `Mcp-Method`, `Mcp-Name` (tool, prompt ou resource) et `MCP-Protocol-Version`. La version vient de la réponse à `initialize`, ou de celle déclarée dans `_meta`.
  - Si l'appli ne tourne pas, il la lance (le même exe, sans le commutateur, sans hériter des flux) et attend son serveur 45 s au plus. Sinon, il répond par une erreur claire. Une notification ne reçoit jamais de réponse.
  - Il passe avant le verrou d'instance unique : il fonctionne pendant que l'appli tourne.
- **Installateur** : il écrit `Brancher Claude Desktop.txt`, avec le bloc de configuration et le chemin réel de l'exe sur ce poste. Un raccourci du menu Démarrer l'ouvre, et le fichier est supprimé à la désinstallation.
- **Démarrage : le recensement des périphériques passe en arrière-plan** (`AudioSetupViewModel.StartAsync`), suite au blocage vu en sandbox (LOT-15). La fenêtre s'affiche tout de suite, avec « Recherche des périphériques audio… » dans l'en-tête.
  - Le moteur fait déjà tout sur son propre fil de messages JUCE (`callSync`) : les pilotes ASIO ne voient pas de différence.
  - Les options de test (`--simulate-input`, `--calibrate`, `--verify`, `--play`) gardent le démarrage bloquant, puisqu'elles lisent l'audio ouvert tout de suite.
- **Documentation :**
  - `docs/mcp.md` : pont, nouveaux tools, prompt ; l'ancienne voie `mcp-remote` est notée inutile.
  - Mode opératoire, nouveau chapitre 9 « Importer une partition PDF avec Claude » (chapitres suivants renumérotés). Le bouton « Convertir » y est déconseillé, et la voie Claude Desktop marquée comme non testée dans Desktop.
  - LISEZ-MOI, et section lot 16 de `a-tester-avec-la-guitare.md`.
  - Descriptions des morceaux de test 4 à 6 corrigées d'après leur contenu réel.

## Testé

- 252 tests de l'appli et 77 tests du moteur, verts. Nouveaux tests :
  - `McpStdioBridgeTests` : un vrai client MCP du SDK, branché sur le pont par des flux comme sur stdin/stdout, liste les tools, crée une tablature et lit le prompt `importer_pdf` sur le serveur HTTP réel. Sans appli, une requête reçoit une erreur claire et une notification rien ;
  - `McpTests` : `read_pdf` (image PNG et « page 1 sur 1 » sur `exemple-prof.pdf`, refus d'un fichier absent, d'un `.tex` et d'une page 3) ; `add_to_library` (enregistrement puis remise à l'écran Morceau, refus d'un texte cassé) ;
  - `AudioSetupViewModelTests.StartAsync_…` : l'appelant n'est pas retenu par le recensement, puis le choix enregistré se rouvre.
- **De bout en bout, appli réelle, par le pont en ligne de commande** (Python qui joue le rôle de Claude Desktop) :
  - 17 tools listés ;
  - page 1 de `exemple-prof.pdf` lue en PNG de 1 600 px ;
  - transcription en 6 mesures (`new_tab`, `replace_measures`), `validate` sans problème ;
  - rendu `render_measures` identique à la page : reprise, hammer-on, glissé, palm mute, bend, changement de tempo ;
  - `add_to_library` : le morceau apparaît dans la bibliothèque (10 morceaux) et s'ouvre dans l'écran Morceau.
  - Le morceau d'essai a ensuite été retiré de la bibliothèque, et ses fichiers supprimés.
- **Copie installée** (installateur 0.15.0, dossier temporaire, sans raccourcis) :
  - `Brancher Claude Desktop.txt` porte le bon chemin, en JSON échappé ;
  - appli fermée, le pont l'a lancée et a répondu à `initialize` en 4 s, avec 17 tools ;
  - désinstallation propre, sans entrée restante.
- **Paquet** reconstruit : 56,8 Mo, contrôle des clés passé.

## Dépendances ajoutées

- Aucune. Le pont utilise `HttpClient` et `System.Text.Json` de .NET ; le test, le `StreamClientTransport` du SDK MCP déjà présent.

## Reste à faire

- **Essayer dans Claude Desktop lui-même** : voir `a-tester-avec-la-guitare.md`, lot 16. C'est la seule partie non vérifiée.
- **Fusion du fichier de configuration :** si `claude_desktop_config.json` contient déjà des réglages, le prof doit fusionner le bloc à la main ; le mode opératoire propose de demander à Claude.
- **Lancement automatique :** Claude Desktop démarre ses serveurs à son ouverture. Le pont lance l'appli à la première requête, donc à chaque ouverture de Claude Desktop, appli fermée. À revoir si c'est gênant, par exemple en répondant à `initialize` sans l'appli.
- **Partitions longues :** une page par appel. Une partition de plusieurs pages demande beaucoup d'allers-retours. À mesurer sur une vraie partition du prof.
