# Lot 12 — Piloter l'éditeur et la boucle depuis Claude (serveur MCP), V1

Statut : V1 livrée côté code, build et tests verts. Reste à essayer avec Claude Desktop et Claude Code en vrai (voir « Reste à faire »).

## Demande du 05/12/2026

Un serveur MCP pour que Claude pilote le module de tablatures :
- dicter des corrections en langage naturel ;
- décrire une partition de A à Z.

Demandé en cours de lot : déterminer la partie du morceau à travailler (« la deuxième mesure et l'enchaînement avec la troisième ») et y placer la boucle.

Choix de l'utilisateur :
- passer par l'exporteur alphaTex d'alphaTab ;
- `new_tab` et `save` dès la V1 ;
- Claude Desktop si possible, sinon Claude Code.

## Ce qui manquait (analyse de l'étape 0)

- L'éditeur n'était qu'une zone de texte reliée à une chaîne alphaTex.
- Pas de commandes d'édition, pas d'historique annulable : seul le Ctrl+Z natif de la zone de texte existait.
- Pas de contrôle de la durée des mesures (alphaTab accepte une mesure incomplète).
- Pas d'hébergement HTTP.

## Fait

### Cœur de l'édition (`Core/Editing`), partagé par l'éditeur et le MCP

- **Texte canonique** (`TabText`). L'exporteur d'alphaTab réécrit la tablature sans perte, mais avec un temps par ligne et tous les réglages par défaut.
  - Le texte est compacté : une ligne par mesure, durées regroupées comme on les écrit (`:4 0.6 2.6 3.6 0.5`), réglages par défaut retirés.
  - Le compactage n'est gardé que si alphaTab relit exactement la même partition. Sinon, une forme moins compacte est utilisée.
  - Vérifié sur les 9 tablatures existantes : les 4 de test, tes 2 brouillons d'enregistrement et tes 3 conversions de PDF. Toutes passent en forme la plus compacte, et les notes, temps et techniques restent identiques.
- **Lecture** (`TabDocument`) : infos de la tablature, et pour chaque mesure ses temps (position dans la mesure, durée en français), ses notes (corde 1 = mi aigu, case, effets) et ses problèmes.
- **Validation** (`TabValidator`) :
  - mesures qui ne remplissent pas leur signature (« il manque une noire », « une blanche de trop ») ;
  - cases hors de 0–24 ;
  - cordes inexistantes.
- **Opérations** (`TabEditor`) : `SetNote`, `ReplaceMeasures` (remplacer, insérer, ajouter), `NewTab`.
  - Tout problème dans les mesures touchées refuse la modification entière, avec la raison. Les erreurs d'alphaTab sont rapportées à leur mesure.
  - Un problème déjà présent ailleurs est seulement signalé.
  - Le tempo et la signature en vigueur autour d'un passage réécrit sont gardés : réécrire la mesure 1 garde `\tempo 80` ; une mesure passée en 3/4 ne fait pas passer la suite en 3/4.
  - Chaque opération rend le diff avant/après des mesures touchées.
- **Historique** (`EditHistory`) : un seul historique pour la frappe à la main et les commandes.

### Ajouts après les premiers essais réels (05/12)

- `set_chord` : change ou ajoute le schéma d'un accord de la grille en haut de la partition. Premier besoin rencontré : passer le mi barré en 7e position en mi ouvert.
  - Le schéma est vérifié : une case par corde, de 0 à 24 ou « x », et les cases doivent tenir dans la grille.
  - Si l'accord n'est sur aucun temps, le message le dit.
- `set_metadata` : titre, artiste, tempo de départ, capo, accordage (même nombre de cordes).
- `get_tab_info` liste les accords de la grille (`chords`).
- Écran Morceau : « Ouvrir un morceau… » mène à la bibliothèque et n'ouvre plus le sélecteur de fichiers. Un fichier du disque s'ajoute par « Ajouter un morceau… » dans la bibliothèque. Demandé par l'utilisateur.
- Tests : 8 de plus (en-tête et bouton), 197 tests appli au total.

### Appli

- Éditeur :
  - boutons **Défaire** et **Refaire** ;
  - un message dit ce qu'une commande a modifié ;
  - l'adresse du serveur est rappelée dans l'en-tête.
- Une modification par Claude amène l'éditeur à l'écran, sauf pendant un enregistrement ou une lecture.
- Écran Morceau : `SetPracticeLoop` place la boucle avec les mécanismes existants. Des mesures entières utilisent la boucle par mesures ; avec des temps, c'est la boucle entre deux notes (comme Maj + clic). La note du dernier temps est comprise, et le tempo de travail est en option.

### Serveur MCP (`App/Mcp`)

- Intégré au process, en Streamable HTTP sur `127.0.0.1:7337/mcp` (port réglable dans `settings.json`, section `Mcp`).
- Les requêtes venues d'une page web sont refusées (contrôle des en-têtes Host et Origin).
- Les tools ne contiennent aucune logique métier : chacun appelle l'éditeur ou l'écran Morceau sur le thread de l'interface.
- **Tools** :
  - lecture et contrôle : `get_tab_info`, `get_measures`, `render_measures` (PNG), `validate` ;
  - édition : `set_note`, `replace_measures`, `undo`, `redo`, `new_tab`, `save` ;
  - boucle : `get_practice_state`, `set_practice_loop`, `clear_practice_loop`.
- **Resource** `guitar-teacher://conventions` : cordes, temps, durées en français, syntaxe alphaTex et exemples de dictée.
- **Prompt** `corriger_tablature`.
- Connexion : voir [docs/mcp.md](../mcp.md). Claude Desktop passe par le pont `mcp-remote`, car il ne joint pas un serveur HTTP local directement.

### Dépendances nouvelles

- `ModelContextProtocol.AspNetCore` 2.2.0 : le SDK officiel C# du MCP, demandé par l'utilisateur.
- Le framework partagé ASP.NET Core (`Microsoft.AspNetCore.App`), pour Kestrel, le serveur HTTP du SDK. Il est installé avec le SDK .NET : rien à télécharger.

## Testé

- **Cœur** (23 tests) :
  - forme canonique des 4 tablatures de test (identique à l'original, stable) ;
  - lecture des mesures ;
  - `set_note` : changer une case, remplir un silence, ajouter à un accord, refus avec raison ;
  - mesure incomplète ou illisible refusée et localisée ;
  - réglage de toute la tablature refusé dans une mesure ;
  - tempo et signature gardés ;
  - insertion et ajout ;
  - `new_tab` et accordages ;
  - validateur ;
  - historique.
- **Tools** (14 tests) :
  - lecture ;
  - `set_note` jusque dans le texte de l'éditeur, puis défaire et refaire ;
  - refus sans effet ;
  - frappe et commandes dans le même historique ;
  - `validate` ;
  - éditeur vide ;
  - `new_tab` puis `save` ;
  - image PNG ;
  - exemples des conventions valides ;
  - boucle sur des mesures, boucle d'enchaînement (2.1 → 3.1 sur un passage avec reprise), refus.
  - **De bout en bout par le vrai client HTTP du SDK** : liste des tools, resource, prompt, puis la dictée d'une partition de 4 mesures (`new_tab` et `replace_measures`) relue par `get_measures` exactement comme attendu, et une erreur rendue comme erreur de tool. Une requête avec `Origin: https://example.com` est refusée (403).
- **Dans l'appli lancée**, par un client MCP :
  - `set_note` s'affiche aussitôt dans l'éditeur ;
  - une mesure incomplète est refusée avec sa raison ;
  - `render_measures` rend l'image ;
  - `set_practice_loop(2, 3, to_beat 1, tempo 80 %)` pose la boucle 2.1 → 3.1 et affiche l'écran Morceau ;
  - `undo` ramène le texte ;
  - le fichier reste intact sans `save`.
- Au passage : le test du lot 11 « quitter l'écran Enregistrer arrête la prise » échouait parfois au ménage. La prise arrêtée ouvre son brouillon en arrière-plan pendant que le test efface le dossier. Le ménage du test réessaie maintenant.
- Totaux : 59 tests moteur, 188 tests appli (151 avant ce lot).

## Limites (V1)

- Une seule piste et une seule portée. Les fichiers Guitar Pro à plusieurs pistes ne sont pas éditables par commande ; ils restent lisibles et jouables.
- Quand le texte ne se lit pas, Claude ne peut pas le corriger : les modifications sont refusées avec l'erreur d'alphaTab, à corriger à la main.
- La première modification par Claude réécrit le texte sous forme canonique. Les commentaires `//` disparaissent.
- `set_note` agit sur un temps existant. Changer le rythme passe par `replace_measures`.
- `new_tab` est refusé tant que la tablature ouverte a des modifications non enregistrées : rien ne se perd.
- La boucle agit sur le morceau ouvert dans l'écran Morceau. Après une correction et `save`, cet écran garde l'ancienne version jusqu'à « Jouer ce morceau ». Elle est refusée pendant un enregistrement, et un refus ne change rien, pas même le tempo.
- Le pont `mcp-remote` pour Claude Desktop n'a pas pu être essayé ici : lancer un paquet npm tiers a été bloqué par la protection de la session. Il reste à essayer.

## Reste à faire

- Essais réels : Claude Code, Claude Desktop par `mcp-remote`, dictée de corrections, boucle à la voix. Voir `a-tester-avec-la-guitare.md`, section « Lot 12 ».
- V2 :
  - `delete_note`, `set_duration`, `add_effect` / `remove_effect` ;
  - `insert_measures`, `delete_measures`, `copy_measures` ;
  - `transpose` ; la signature de toute la tablature (`set_metadata` gère déjà titre, artiste, tempo, capo, accordage).
