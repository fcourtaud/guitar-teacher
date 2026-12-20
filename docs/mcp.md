# Piloter Guitar Teacher depuis Claude (serveur MCP)

Quand l'appli tourne, elle ouvre un serveur MCP : `http://127.0.0.1:7337/mcp` (Streamable HTTP). Claude peut alors :

- lire, corriger ou écrire la tablature ouverte dans l'**Éditeur** ;
- placer la boucle de travail dans l'écran **Morceau**.

L'adresse est rappelée dans l'en-tête de l'éditeur, à côté du nom du fichier.

## Connecter Claude Code

```
claude mcp add --transport http guitar-teacher http://127.0.0.1:7337/mcp
```

- `--scope user` le rend disponible dans tous les projets. Par défaut, il ne l'est que dans le dossier courant.
- `/mcp` dans Claude Code montre l'état de la connexion.
- L'appli doit être lancée avant : sans elle, pas de serveur.

## Connecter Claude Desktop

Claude Desktop ne se connecte pas directement à un serveur HTTP local :

- les « connecteurs personnalisés » passent par les serveurs d'Anthropic, qui ne voient pas `127.0.0.1` ;
- son fichier de configuration ne lance que des serveurs en ligne de commande, qui parlent sur leur entrée et leur sortie standard.

**Lot 16 : l'appli fait elle-même le pont.** `GuitarTeacher.App.exe --mcp-stdio` ne s'ouvre pas en fenêtre. Il relaie chaque message JSON-RPC lu sur son entrée standard vers le serveur de l'appli qui tourne, puis écrit les réponses sur sa sortie standard (`App/Mcp/McpStdioBridge.cs`).

- Pas de Node.js ni de `mcp-remote`.
- Il reprend le port et le réglage `Enabled` de `settings.json`.
- Il reporte les en-têtes que le transport HTTP exige : `Mcp-Method`, `Mcp-Name`, et `MCP-Protocol-Version` une fois la version négociée.
- Si l'appli n'est pas lancée, il la lance et attend son serveur (45 s au plus). Sinon, il répond par une erreur claire.

Dans Claude Desktop, menu **Paramètres → Développeur → Modifier la config**, ajouter :

```json
{
  "mcpServers": {
    "guitar-teacher": {
      "command": "C:\\Users\\<vous>\\AppData\\Local\\GuitarTeacher\\current\\GuitarTeacher.App.exe",
      "args": ["--mcp-stdio"]
    }
  }
}
```

- **Copie installée (Velopack, depuis le lot 20) :** l'exe est dans `%LOCALAPPDATA%\GuitarTeacher\current\`, chemin stable d'une mise à jour à l'autre. Viser cet exe et non le lanceur `Guitar Teacher.exe` de la racine, qui n'a pas été essayé comme pont. Le fichier `Brancher Claude Desktop.txt` n'existe qu'avec l'installateur Inno Setup ; la version distribuée passe par Velopack.
- **Mode d'emploi pour l'utilisateur :** page d'aide du site `aide/claude.html` (quatre langues).
- **Build de développement :** mettre le chemin de `app\App\bin\Release\…\GuitarTeacher.App.exe`.
- Puis quitter complètement Claude Desktop (icône de la barre des tâches → Quitter) et le relancer.
- Ses journaux sont dans le dossier `logs`, à côté du fichier de configuration (`mcp-server-guitar-teacher.log`).
- Sur ce PC, Claude Desktop est la version du Microsoft Store : son vrai fichier est `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc\claude_desktop_config.json`, et non `%APPDATA%\Claude\…`. Il contient déjà les préférences : ajouter la clé `mcpServers` sans toucher au reste.

**Vérifié (17/12/2026) :**

- par un vrai client MCP en test automatique (`McpStdioBridgeTests`) ;
- à la main, sur l'exe et l'appli réels : 17 tools listés, une page de PDF lue, une partition transcrite puis ajoutée à la bibliothèque.

**Pas encore essayé dans Claude Desktop lui-même** : voir `a-tester-avec-la-guitare.md`, lot 16.

L'ancienne voie par `mcp-remote` (`"command": "npx"`, `"args": ["-y", "mcp-remote", "http://127.0.0.1:7337/mcp", "--allow-http"]`) n'est plus nécessaire.

## Ce que Claude peut faire

**Lire**

| Tool | Rôle |
|---|---|
| `get_tab_info` | Titre, tempo, signature, accordage, capo, accords de la grille, nombre de mesures, sections, fichier, problèmes. |
| `get_measures(from, to)` | Pour chaque mesure : son alphaTex (une ligne) et sa structure (temps, notes, corde, case, durée, effets). |
| `render_measures(from, to)` | Image PNG des mesures, pour vérifier une correction ou comparer au PDF du prof. |
| `validate` | Rapport des incohérences, sans rien modifier. |

**Modifier**

Chaque modification rend le diff avant/après et peut être défaite.

| Tool | Rôle |
|---|---|
| `set_note(measure, string, fret, beat_position \| beat_index)` | Change la case d'une note, ou en ajoute une à un temps existant. |
| `replace_measures(from, to, alphatex)` | Réécrit un passage ou décrit une partition entière. Peut aussi insérer ou ajouter des mesures. |
| `write_measures_from_notes(from, to, notes)` | Pour une partition sans tablature (lot 24) : les mesures au format « notes », chaque note donnée par sa hauteur écrite (`C4`, `F#4`), avec au besoin `s5` (corde), `f3` (doigt), `p5` (« Case 5 »), `tie`. L'appli choisit corde et case (première position et cordes à vide d'abord), puis écrit comme `replace_measures`. |
| `set_chord(name, frets, first_fret)` | Change le schéma d'un accord de la grille en haut de la partition, ou en ajoute un : `set_chord("Em", "0 0 0 2 2 0")`. |
| `set_metadata(title, artist, tempo, capo, tuning)` | Change le titre, l'artiste, le tempo de départ, le capo ou l'accordage. Seuls les réglages donnés changent. |
| `new_tab(title, tempo, time_signature, tuning, …)` | Nouvelle tablature dans `%APPDATA%\GuitarTeacher\partitions`, ouverte dans l'éditeur. |
| `undo` / `redo` | Défaire et refaire. L'historique est le même que celui des boutons « Défaire » et « Refaire ». |
| `save` | Enregistre le fichier. Sans cet appel, rien n'est écrit sur le disque. |

**Importer une partition PDF (lot 16)**

Le modèle de vision est le Claude connecté : l'appli n'a besoin d'aucune clé d'API.

| Tool | Rôle |
|---|---|
| `read_pdf(path, page, width)` | Une page d'un PDF (ou une photo PNG ou JPEG) du disque, en image (1 600 px de large par défaut, 800 à 2 400), avec le nombre de pages. Une page par appel. |
| `add_to_library` | Enregistre la tablature de l'éditeur, l'ajoute à la bibliothèque et l'ouvre dans l'écran Morceau (comme « Jouer ce morceau »). Refusé si le texte ne se lit pas comme un morceau. |

Méthode, donnée par le prompt `importer_pdf(path)` :

1. Lire les conventions, puis `read_pdf` page 1.
2. `new_tab` avec titre, tempo, signature et accordage, puis `replace_measures` par paquets de 4 à 8 mesures.
3. Après chaque paquet, `render_measures` pour comparer à la page.
4. `validate`, puis `save`, puis `add_to_library` avec l'accord de l'utilisateur.

Sans tablature (notation classique seule, lot 24), Claude lit les hauteurs et écrit avec `write_measures_from_notes` : le format est décrit dans la resource `conventions`, et le doigté dans `docs/lots/LOT-24.md`.

**Travailler un passage**

| Tool | Rôle |
|---|---|
| `get_practice_state` | Morceau ouvert dans l'écran Morceau, boucle en cours, tempo de travail. |
| `set_practice_loop(from_measure, to_measure, from_beat, to_beat, tempo_percent)` | Place la boucle et affiche l'écran Morceau. |
| `clear_practice_loop` | Enlève la boucle. |

Exemple : « je veux travailler la 2e mesure et l'enchaînement avec la 3e » donne une boucle de la mesure 2 jusqu'à la note du 1er temps de la mesure 3.

**Aides pour Claude**

- La resource `guitar-teacher://conventions` donne les conventions de dictée : cordes, temps, durées en français, syntaxe alphaTex.
- Le prompt `corriger_tablature` rappelle la méthode : lire avant d'éditer, de petites modifications, montrer le diff, demander en cas de doute.
- Le prompt `importer_pdf` donne la méthode de transcription d'une partition (lot 16).

**Ranger la bibliothèque (lot 25)**

| Tool | Rôle |
|---|---|
| `add_to_library(tags, collection, position)` | Les trois paramètres sont facultatifs : des étiquettes, et un recueil (créé s'il n'existe pas) où le morceau prend la place `position` (à partir de 1 ; sans : à la fin). |
| `list_library` | Les morceaux (id, titre, artiste, étiquettes, recueils avec leur place), les étiquettes avec leur nombre de morceaux, les recueils avec leurs morceaux dans l'ordre. |
| `set_song_tags(song_id, tags)` | Les étiquettes du morceau deviennent exactement celles données. « Blues » et « blues » sont la même. |
| `set_collection(name, song_ids)` | Le recueil contient exactement ces morceaux, dans cet ordre : pour ranger une méthode dans l'ordre de ses pages. |

## Règles

- Une modification qui casse une mesure est refusée en entier, avec la raison : mesure incomplète ou trop longue, case hors de 0–24, corde inexistante, texte illisible.
- La première modification par Claude réécrit le texte sous une forme compacte : une ligne par mesure. Le morceau reste identique, c'est vérifié à chaque écriture, mais les commentaires `//` disparaissent.
- Les mesures sont numérotées comme à l'écran, et les reprises ne sont pas dépliées.

## Réglages et sécurité

- Le serveur n'écoute que sur `127.0.0.1`.
- Il refuse les requêtes venues d'une page web, ce qui empêche un site ouvert dans le navigateur de piloter l'appli.
- Pas de clé : tout programme local peut s'y connecter tant que l'appli tourne.
- Dans `%APPDATA%\GuitarTeacher\settings.json`, la section `"Mcp"` règle le serveur : `"Enabled"` (`true`/`false`) et `"Port"` (7337 par défaut).
- Si le port est pris, l'en-tête de l'éditeur le dit et l'appli marche sans pilotage.
