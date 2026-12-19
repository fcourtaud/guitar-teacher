# Lot 21 — Les séances des contributeurs envoyées toutes seules

Hors spec, demandé le 19/12/2026 : « Il faut ajouter une option pour que les contributeurs puissent pousser automatiquement leur retour sur le site. »

Jusqu'ici (lot 17), le mode contributeur produisait un zip sur le Bureau, à remettre à la main. Désormais, un contributeur qui a reçu un **code contributeur** peut cocher « Envoyer automatiquement mes séances au développeur » : chaque séance part seule vers un petit service de dépôt sur le serveur du site.

## Fait

### Service de dépôt (`server/depot/`)
- Service ASP.NET Core .NET 10, en API minimale.
  - `POST /contrib/upload` reçoit le zip d'une séance (`application/zip`, `Authorization: Bearer <code>`).
  - `GET /contrib/ping` répond 204 si le code est connu, 401 sinon.
- **Codes** : `codes.txt`, une ligne `<sha256 du code> <nom>` par contributeur. Le serveur ne garde aucun code utilisable. Le fichier est relu quand il change.
  - `nouveau-code.ps1 <nom>` produit un code de 128 bits, à remettre au contributeur, et la ligne à ajouter.
  - Le nom ne peut contenir que des minuscules, des chiffres et des tirets, car il devient un nom de dossier.
- **Contrôles** :
  - le zip ne doit contenir que les fichiers du lot 17 (`prise.wav`, `attendus.csv`, `evenements.csv`, `rejeu.txt`, `seance.json`, `morceau.*`), à la racine de l'archive, `seance.json` compris ;
  - aucun chemin, et 2 Go au plus une fois décompressé.
- **Limites** : 300 Mo par envoi, 5 Go en attente par contributeur, 30 envois par heure.
- **Réponses** : 401 (code inconnu), 413 (envoi trop gros), 415 (pas un zip de séance), 429 (trop d'envois dans l'heure), 507 (quota atteint).
- **Écriture** : un fichier `.part` caché, vérifié, puis renommé `/recus/<nom>/<date-heure>-<n>.zip`. Les fichiers restent lisibles et supprimables par le groupe du compte SFTP de collecte (dossier en setgid, 2770).
- **Journal** : nom du contributeur, taille, raison d'un refus. Jamais un code, jamais un contenu.
- **Déploiement** : `deploy/compose.yml` et `deploy/Caddyfile`.
  - Le dépôt rejoint le projet Docker du site, sans aucun port publié. Caddy lui relaie `/contrib/*` sur le réseau du projet. HAProxy ne change pas.
  - Image non root : utilisateur `app`, uid 1654. Système de fichiers en lecture seule, sans capacités, 256 Mo de mémoire.
  - Choix par rapport au plan (port 127.0.0.1:3011) : le relais par le réseau du projet évite d'ouvrir un port de plus sur l'hôte.

### Appli
- **Écran Audio › Outils**, sous le mode contributeur :
  - champ « Code contributeur » avec « Enregistrer », « Tester » (demande au serveur si le code est connu, sans rien envoyer) et « Oublier » ;
  - case « Envoyer automatiquement mes séances au développeur », coupée par défaut, active seulement quand un code est enregistré.
- **Le code** va dans le Gestionnaire d'identifiants de Windows (`GuitarTeacher/contributor-code`), jamais dans `settings.json`.
- **Envoi** (`ContributorUploader`) :
  - une séance à la fois, sous forme de zip à plat, 10 s après la fin d'une séance, 30 s après le lancement, puis toutes les 10 minutes s'il en reste ;
  - jamais pendant la lecture : la lecture d'un morceau arrête l'envoi en cours, qui reprend plus tard. Jamais depuis le fil audio ;
  - le zip est préparé hors du fil de l'interface.
- **Après l'envoi** :
  - une séance reçue passe dans `contributeur\envoye`, comme après l'export ;
  - une séance refusée (413, 415) reste pour l'export manuel et n'est plus retentée pendant cette exécution ;
  - en cas d'erreur réseau, de 429, de 507 ou de 5xx, l'appli réessaie plus tard. Un code refusé (401) arrête l'envoi et le dit.
- **État affiché** : « Envoi automatique : 3 séances envoyées, 1 en attente », et la dernière erreur en clair.
- **Réglages** : `Contributor.AutoUpload` et `Contributor.Uploaded`. `Contributor.UploadUrl` sert à surcharger l'adresse du dépôt pour les tests, qui est par défaut `https://guitar-teacher.cheapbutsmart.com/contrib/`.

### Outil
- `tools\contributeur.ps1 -Recuperer` :
  - télécharge par SFTP les séances reçues, en ignorant les `.part` ;
  - les déballe dans `prive\contributions\<date>\<contributeur>-<reçu>\`, puis les retire du serveur ;
  - les analyse et les rejoue comme un zip.
- L'alias SSH et le dossier sont lus dans `prive\depot.json`, non versionné.

### Site
- **Politique de confidentialité** : ce qui part, à quelles conditions, vers où, comment l'arrêter et comment faire effacer ce qui a été envoyé.
- **Aide** : page « Envoyer un retour au développeur » mise à jour.

### Dépendances
Aucune nouvelle :
- le service n'utilise que le framework ASP.NET Core ;
- l'appli réutilise `ICredentialStore` et `HttpClient` ;
- les tests hébergent le service sur un port local, sans paquet de test supplémentaire.

## Testé

- **Build** : `.\build.ps1` vert, moteur 79/79, appli 616/616, dont 16 nouveaux tests.
- **`DepotTests` (11 tests, service réel sur 127.0.0.1)** :
  - ping avec un bon code, un mauvais code ou sans code ;
  - séance gardée sous le bon contributeur avec le bon nom, sans `.part` restant, numérotation ;
  - code inconnu : rien d'écrit ;
  - fichiers interdits (`../`, sous-dossier, `.exe`) ;
  - fichier qui n'est pas un zip, mauvais type, zip sans `seance.json` ;
  - envoi trop gros, quota atteint, limite horaire puis reprise une heure plus tard ;
  - lignes de `codes.txt` invalides.
- **`ContributorUploadTests` (5 tests)** :
  - zip à plat avec le code, chaque séance passée dans `envoye`, compteurs ;
  - aucun envoi sans l'option, sans code, ou pendant la lecture ;
  - code refusé : arrêt et message ; erreur serveur : nouvel essai plus tard ;
  - séance refusée gardée pour l'export, les autres envoyées ;
  - code dans le Gestionnaire d'identifiants et absent de `settings.json`, test du code, oubli.

## Pas vérifié

- **Le service sur le serveur** : rien n'est déployé, et l'image Docker n'a pas été construite.
- **Le relais caddy** et un envoi réel à travers HAProxy, en TLS.
- **Le panneau** (flyout « Outils ») n'a pas été ouvert à l'écran ; ses liaisons sont vérifiées à la compilation.
- **`contributeur.ps1 -Recuperer`** n'a jamais tourné, faute de séance sur le serveur.

## Reste à faire

1. **Déployer le service** (gestes serveur, à valider par l'utilisateur) :
   - copier `server/depot` sur le serveur ;
   - créer le dossier des séances reçues avec ses droits et `codes.txt` ;
   - remplacer `compose.yml` et `Caddyfile` par ceux de `deploy/`, après une copie de sauvegarde ;
   - construire l'image et relancer ;
   - vérifier : `/contrib/ping` répond 401, le site et le flux répondent comme avant.

   Les commandes exactes sont hors du dépôt public.
2. **Créer le code du prof** avec `nouveau-code.ps1 prof`, ajouter la ligne au serveur et lui remettre le code.
3. **Publier une version** de l'appli qui contient l'option.
