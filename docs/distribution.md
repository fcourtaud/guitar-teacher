# Distribution et mises à jour (19/12/2026)

État au 19/12 : hébergement prêt, dépôt public sur GitHub (AGPLv3). Lot 20 : Velopack dans l'appli, `tools/publier.ps1`, workflow `.github/workflows/release.yml` et site `site/` **faits** ; restent la clé de la CI, les secrets GitHub et la première étiquette (voir `docs/lots/LOT-20.md`).

Objectif : remplacer l'installateur Inno Setup du lot 15 (clé USB) par Velopack. L'appli se met à jour seule, avec des paquets de différences de quelques centaines de Ko.

## Hébergement

- Le site et le flux Velopack sont des fichiers statiques, servis en HTTPS à `https://guitar-teacher.cheapbutsmart.com` : le site à la racine, le flux sous `/maj/win/` (`releases.win.json` jamais mis en cache, paquets `.nupkg` immuables).
- Les fichiers se déposent par SFTP, avec un compte qui ne peut qu'écrire dans ce dossier.
- Le détail de l'exploitation du serveur n'est pas dans le dépôt public.
- Le serveur n'a pas de sauvegarde : les paquets publiés sont gardés aussi comme artefacts des publications GitHub.

## Dans l'appli

- Paquet NuGet `Velopack` (nouvelle dépendance, à justifier dans les notes du lot : installation, mises à jour delta, raccourcis, sans droits administrateur).
- `VelopackApp.Build().OnRestarted(...).Run()` en **première instruction** de `Main`, avant tout le reste.
- Un service de mise à jour derrière une interface, qui crée l'`UpdateManager` à la première interrogation (il lève hors installation), et rend Disponible / À jour / Échec / Indisponible.
- **Au lancement** : si l'appli est lancée sans argument, n'est pas déjà relancée par une mise à jour, n'a pas d'autre instance ouverte et est installée, vérification bornée à 5 s. Si une version existe, petite fenêtre de progression, installation puis redémarrage. Tout échec démarre la version installée.
  - Sans argument seulement : `ApplyUpdatesAndRestart` relance sans les arguments, et `--mcp-stdio` (serveur MCP lancé par Claude) ne doit jamais déclencher de mise à jour.
- **En cours de séance** : vérification silencieuse au démarrage puis toutes les heures ; un bouton « Mise à jour X.Y.Z » apparaît, jamais de redémarrage forcé (surtout pas pendant le jeu).
- Version courante toujours affichée (en bas de la colonne de gauche, et dans le panneau du logo).
- **Confidentialité** (exigence SignPath) : un bandeau au premier lancement d'une copie installée annonce la vérification des mises à jour ; aucune requête avant la réponse. « Vérifier les mises à jour » se coupe dans le panneau du logo (`settings.json`, section `Updates`). L'installateur Velopack n'a pas de page de texte (les options `--inst*` de `vpk` ne servent qu'au MSI) : d'où le bandeau.
- `packId` = `GuitarTeacher`, **irréversible** après la première publication. L'appli s'installe dans `%LOCALAPPDATA%\GuitarTeacher` ; les données restent dans `%APPDATA%\GuitarTeacher`, intactes.

## Publier une version (GitHub Actions, sur étiquette `vX.Y.Z`)

Les sources sont publiques (AGPLv3), ce qui ouvre la signature gratuite de SignPath Foundation, qui signe à partir d'une CI publique.

1. Déclenchement uniquement par une étiquette `vX.Y.Z` ; la version vient de l'étiquette.
2. Runner Windows : moteur et appli en Release, tous les tests ; un rouge arrête tout.
3. Lecture du flux distant (404 = première publication), `vpk download http` pour récupérer le dernier paquet complet, base des deltas.
4. `dotnet publish` autonome win-x64, avec `-p:Version=X.Y.Z`, **sans single-file** (les deltas se calculent fichier par fichier), plus ce que fait déjà `package.ps1` : runtime Visual C++, dossier `premier-demarrage`, contrôle qu'aucune clé d'API n'est livrée.
5. Signature par SignPath du dossier publié (configuration d'artefact `app`), puis `vpk pack --packId GuitarTeacher --packVersion X.Y.Z --runtime win-x64 --mainExe GuitarTeacher.App.exe --shortcuts Desktop,StartMenuRoot`, en excluant les `.pdb`, puis signature du `Setup.exe` (configuration `setup`). Étapes présentes mais coupées tant que la variable du dépôt `SIGNPATH_ENABLED` ne vaut pas `true`.
6. Contrôle du flux produit : il annonce bien `X.Y.Z`, aucune version supérieure, aucun autre paquet.
7. Envoi par SFTP (clé propre à la CI, dans les secrets du dépôt) : le site et les paquets d'abord, `releases.win.json` en dernier, sous un nom temporaire puis renommé.
8. Relecture de l'URL publique du flux : la version annoncée doit être `X.Y.Z`.
9. Une GitHub Release `vX.Y.Z` reçoit le Setup, le paquet complet, le delta et le flux : c'est aussi la sauvegarde des paquets.

Avant l'accord de SignPath, les versions partent non signées : Windows avertit au premier téléchargement de l'installateur, jamais pour les mises à jour.

Retour arrière : republier l'ancien code sous un numéro plus haut. Ne jamais réécrire un paquet déjà publié ni régénérer un flux publié par un nouveau pack.

## Mini-site (premier téléchargement)

Demande du 19/12 : une présentation, l'aide et un bouton de téléchargement. Maquettes sur le canevas de design (« Site — accueil et téléchargement », « Site — aide »).

- Site statique (HTML/CSS, sans framework ni JavaScript nécessaire), versionné dans le dépôt (`site/`), servi par le même caddy que le flux : le site à la racine, le flux Velopack sous `/maj/win/`. Un seul nom suffit alors, par exemple `guitar-teacher.cheapbutsmart.com`.
- L'aide reprend le mode opératoire du lot 15 (gardé hors du dépôt public depuis le 19/12), réécrit pour le site : une page par chapitre, navigation à gauche, captures des nouveaux écrans du lot 18.
- `publier.ps1` remplace `{{VERSION}}`, `{{SETUP_MB}}` et `{{DATE}}` dans les pages, et dépose le site avec le flux : paquets et Setup, puis le site, puis le flux en dernier.
- Le lien de téléchargement est fixe : `/maj/win/GuitarTeacher-win-Setup.exe`, remplacé à chaque version.
- Ni police, ni script, ni traceur venant d'un autre site : les polices sont servies par le site lui-même.

## Décisions

1. Nom : `guitar-teacher.cheapbutsmart.com`, pour le site et le flux.
2. Mise à jour installée d'office au lancement, comme décrit plus haut.
3. Sources publiques sur GitHub sous AGPLv3 (licence imposée par JUCE sans licence commerciale, compatible avec la GPLv3 du SDK ASIO). Dépôt neuf, sans l'historique privé. Aucune tablature de chanson du commerce n'est livrée (voir LOT-15, complément du 19/12).
4. Signature par SignPath Foundation, gratuite pour les projets open source, dès l'accord de leur part.
5. Le prof a la version Inno Setup du lot 15 : une désinstallation puis l'installation Velopack, une seule fois ; ses données dans `%APPDATA%` sont conservées.

## Signature : refus de SignPath Foundation (20/12/2026)

SignPath Foundation a refusé la demande : son programme gratuit est réservé aux projets déjà visibles (étoiles, forks, contributeurs, articles, discussions publiques). Une nouvelle demande reste possible plus tard ; sinon, abonnement payant.

- Les versions restent non signées. Le site ne mentionne plus SignPath ni de « Code signing policy », et ne promet plus de signature.
- Les étapes SignPath de `release.yml` restent en place, coupées tant que `vars.SIGNPATH_ENABLED` n'est pas `true`.
- Pistes si le cercle d'utilisateurs s'élargit : certificat « open source » pour développeur individuel, ou service de signature de Microsoft dans Azure (à vérifier pour un particulier en France). Une signature n'efface pas l'avertissement de SmartScreen tout de suite : la réputation s'acquiert avec les téléchargements.

