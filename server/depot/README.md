# Dépôt des séances des contributeurs (lot 21)

Petit service ASP.NET Core (aucun paquet hors du framework) qui reçoit les séances envoyées par l'appli quand un contributeur a coché « Envoyer automatiquement mes séances au développeur ».

- `POST /contrib/upload` : le zip d'une séance (`application/zip`), avec `Authorization: Bearer <code contributeur>`. Réponses : 201 reçu ; 401 code inconnu ; 413 plus de 300 Mo ; 415 pas un zip de séance ; 429 plus de 30 envois dans l'heure ; 507 plus de 5 Go en attente pour ce contributeur.
- `GET /contrib/ping` : 204 si le code est valable, 401 sinon (bouton « Tester » de l'appli).
- Un zip de séance ne contient que les fichiers écrits par l'appli (`prise.wav`, `attendus.csv`, `evenements.csv`, `rejeu.txt`, `seance.json`, `morceau.*`), à la racine, `seance.json` compris.
- Les codes : `codes.txt`, une ligne `<sha256 du code> <nom>` par contributeur (nom en minuscules, chiffres et tirets : il devient un nom de dossier). Le fichier est relu quand il change. `nouveau-code.ps1 <nom>` fabrique un code de 128 bits et sa ligne.
- Les séances reçues : `/recus/<nom>/<date-heure>-<n>.zip`, écrites d'abord en `.part` caché puis renommées une fois vérifiées. Le développeur les récupère par SFTP (`tools\contributeur.ps1 -Recuperer`).
- Le journal ne contient que le nom du contributeur, la taille et la raison d'un refus : jamais un code ni un contenu.

Déploiement : `deploy/compose.yml` (le service n'a aucun port publié : caddy le joint sur le réseau du projet) et `deploy/Caddyfile` (relais de `/contrib/*`). L'image tourne sous l'utilisateur `app` (uid 1654) de l'image aspnet, en lecture seule, sans capacités.
