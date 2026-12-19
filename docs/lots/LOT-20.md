# Lot 20 — Distribution : Velopack, publication par GitHub Actions, site

Hors spec, demandé le 19/12/2026 après la publication des sources (AGPLv3) : distribuer l'appli par un installateur qui se met à jour seul, publié par une CI publique pour pouvoir demander la signature gratuite de SignPath Foundation. Plan de référence : `docs/distribution.md`.

## Fait

### 1. Velopack dans l'appli (`f02b058`)

- `VelopackApp.Build().OnRestarted(...).Run()` en première instruction de `Main` (vérifié par `vpk pack` : « Verified VelopackApp.Run() »).
- `IUpdateService` / `VelopackUpdateService` (`App/Services/UpdateService.cs`) : `UpdateManager` créé à la première question, nul hors d'une copie installée ; flux `https://guitar-teacher.cheapbutsmart.com/maj/win`, `packId` `GuitarTeacher`.
- **Au lancement** (`StartupUpdate`) : seulement sans argument, pas juste après une mise à jour, copie installée, vérification active et bandeau de confidentialité déjà lu ; la vérification attend 5 s au plus. Une version trouvée s'installe avant l'ouverture, dans une petite fenêtre de progression (`UpdateWindow`) ; tout échec, ou un téléchargement de plus de 3 minutes, ouvre la version installée.
- **En séance** (`UpdatesViewModel`) : une vérification une minute après l'ouverture, puis toutes les heures. Une version trouvée fait apparaître « Mise à jour X.Y.Z » en bas de la colonne de gauche ; elle ne s'installe qu'au clic.
- **Version affichée** en bas de la colonne de gauche et dans le panneau du logo. Version de développement : `0.20.0` (`GuitarTeacher.App.csproj`) ; la publication la remplace par celle de l'étiquette.
- **Confidentialité** : bandeau au premier lancement d'une copie installée (« D'accord » / « Ne pas vérifier ») ; réglage « Vérifier les mises à jour » dans le panneau du logo (`settings.json` › `Updates`).
- *Dépendance* : **Velopack 1.2.161** (NuGet, MIT) et l'outil **vpk 1.2.161** (outil local `.config/dotnet-tools.json`, non livré). Justification : installation par utilisateur sans droits administrateur, raccourcis, désinstallation propre (Paramètres Windows), mises à jour par différences de fichiers, flux statique servi par un simple serveur de fichiers. Remplace Inno Setup pour la distribution publique (`tools/package.ps1` reste pour une clé USB).

### 2. Publication (`0cbf124`)

- `tools/publier.ps1 -Version X.Y.Z [-Step Publish|Pack|Upload] [-Upload]` (PowerShell 7) :
  - **Publish** : version supérieure à celle du flux en ligne, arbre git propre (hors CI), `build.ps1 -Configuration Release` (moteur, appli, tous les tests), `dotnet publish` autonome win-x64 sans single-file, runtime Visual C++, `premier-demarrage` (exercices et notes FreePats), `LICENSE` et `THIRD-PARTY-NOTICES.md`, contrôle qu'aucune clé d'API n'est livrée (variables d'environnement **et** Gestionnaire d'identifiants, valeurs comparées jamais affichées).
  - **Pack** : `vpk download http` (base des deltas, sauf première publication), `vpk pack --runtime win-x64`, contrôle du flux (version, paquet étranger, fichiers annoncés), préparation du site avec la version, la taille du Setup et la date.
  - **Upload** : SFTP (client OpenSSH de Windows) : paquets et Setup de cette version, puis le site, puis `releases.win.json` sous un nom temporaire renommé en dernier ; relecture du flux public.
- `.github/workflows/release.yml`, déclenché par une étiquette `vX.Y.Z` sur `windows-2025` : Publish, signature SignPath de l'appli, Pack, signature SignPath du Setup, Upload (secrets `SFTP_PRIVATE_KEY`, `SFTP_KNOWN_HOSTS`), GitHub Release. Les deux signatures utilisent `signpath/github-action-submit-signing-request@v2` (entrées vérifiées sur son `action.yml`) et restent coupées tant que la variable `SIGNPATH_ENABLED` n'est pas `true`.
- Les 18 notes FreePats (CC0, 5 Mo) sont désormais dans le dépôt (`installer/sons-freepats`) : la CI n'a pas le `%APPDATA%` du développeur.

### 3. Site (`6df9789`)

- `site/` : accueil (présentation, capture de l'écran En jeu sur l'exercice « Test détection », téléchargement), aide en 16 pages d'après le mode opératoire du lot 15 mis à jour pour les écrans du lot 18 et la distribution, politique de confidentialité.
- Section **« Code signing policy »** sur l'accueil et lien dans le pied de chaque page : mention « Free code signing provided by SignPath.io, certificate by SignPath Foundation », rôles (auteur, relecteur, approbateur : Fabrice Courtaud), lien vers le dépôt, phrase de confidentialité.
- Aucune ressource d'un autre site : polices servies par le site (OFL), pas de script, pas de cookie.

### 4. Mode contributeur coupé par défaut (`6df9789`)

Il était actif d'office dans la copie du prof. Pour une diffusion publique, rien n'est enregistré sans le choix de la personne : le prof doit le réactiver dans l'écran Audio après être passé à la version Velopack.

## Testé

- Build et tests verts en Debug et en Release (moteur 79, appli 557 avec les 12 cas de `UpdatesTests` : conditions de la vérification au lancement, borne de 5 s, rien avant le bandeau, installation au clic seulement, refus gardé, copie de développement, échec réseau).
- `publier.ps1 -Step Publish` puis `-Step Pack` en local (version 0.20.0, flux encore vide) : Setup de 93 Mo, paquet complet, flux contrôlé, site préparé. Contrôle des clés : 1 valeur comparée, absente.
- Site servi en local et capturé avec Edge (accueil, une page d'aide).

## Pas vérifié

- **Le workflow GitHub** : jamais exécuté (aucune étiquette poussée). Points à surveiller au premier passage : Visual Studio 2022 du runner (`vswhere`, `VCToolsRedistDir`), téléchargement de JUCE et du SDK ASIO, tests qui ouvrent un PDF (`Windows.Data.Pdf`).
- **L'installation réelle** du Setup, la mise à jour par delta et la désinstallation : pas faites sur ce PC (raccourcis et installation dans le profil de l'utilisateur).
- **L'envoi SFTP** par `publier.ps1` : pas lancé (le serveur n'a pas encore la clé de la CI ; la clé du poste n'a pas été utilisée pour ne rien publier sans accord).
- **SignPath** : la signature du Setup après `vpk pack` (Setup qui embarque le paquet) n'a pas pu être essayée ; `Update.exe`, fourni par Velopack, reste non signé.

## Reste à faire (gestes à valider)

1. Clé de la CI, propre à cet usage, créée sur ce poste (Git Bash, ou `!` dans Claude Code) :
   `ssh-keygen -t ed25519 -N '' -C "guitar-teacher CI" -f ~/.ssh/id_guitarpub_ci`
2. L'autoriser sur le serveur, à côté de celle du poste (option `restrict`) :
   `ssh 2ndbrain "echo 'restrict $(cat ~/.ssh/id_guitarpub_ci.pub)' | sudo tee -a /etc/ssh/authorized_keys/guitarpub"`
3. Empreinte du serveur pour la CI, à comparer avec celle affichée par le serveur lui-même :
   `ssh-keyscan -t ed25519 152.228.236.56 > known_hosts_ci` puis `ssh-keygen -lf known_hosts_ci` et `ssh 2ndbrain ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`.
4. Secrets du dépôt :
   `gh secret set SFTP_PRIVATE_KEY -R fcourtaud/guitar-teacher < ~/.ssh/id_guitarpub_ci` et `gh secret set SFTP_KNOWN_HOSTS -R fcourtaud/guitar-teacher < known_hosts_ci`, puis effacer la copie locale de la clé privée (révocable sur le serveur).
5. Première version : fusionner sur `main`, puis `git tag v0.20.0` et `git push origin v0.20.0`.
6. SignPath (l'utilisateur, double authentification GitHub active) : candidature sur signpath.org avec le dépôt et le site ; une fois accepté, créer dans SignPath les configurations d'artefact `app` (dossier publié : `GuitarTeacher.App.exe`, `gt_engine.dll`, `GuitarTeacher.*.dll`) et `setup` (`GuitarTeacher-win-Setup.exe`), puis dans GitHub le secret `SIGNPATH_API_TOKEN` et les variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_POLICY_SLUG`, `SIGNPATH_ENABLED=true`.
7. Le prof : désinstaller la version Inno Setup du lot 15, installer depuis le site (ses données restent), réactiver le mode contributeur.
8. Captures de l'aide à refaire quand les écrans du lot 19 seront fusionnés (l'aide n'en contient qu'une, celle de l'accueil).
