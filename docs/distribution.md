# Distribution et mises à jour (19/12/2026)

État au 19/12 : hébergement prêt ; dépôt public sur GitHub (AGPLv3), intégration de Velopack, workflow de publication et site **à faire**.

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
- Version courante toujours affichée (écran Audio ou À propos).
- `packId` = `GuitarTeacher`, **irréversible** après la première publication. L'appli s'installe dans `%LOCALAPPDATA%\GuitarTeacher` ; les données restent dans `%APPDATA%\GuitarTeacher`, intactes.

## Publier une version (GitHub Actions, sur étiquette `vX.Y.Z`)

Les sources sont publiques (AGPLv3), ce qui ouvre la signature gratuite de SignPath Foundation, qui signe à partir d'une CI publique.

1. Déclenchement uniquement par une étiquette `vX.Y.Z` ; la version vient de l'étiquette.
2. Runner Windows : moteur et appli en Release, tous les tests ; un rouge arrête tout.
3. Lecture du flux distant (404 = première publication), `vpk download http` pour récupérer le dernier paquet complet, base des deltas.
4. `dotnet publish` autonome win-x64, avec `-p:Version=X.Y.Z`, **sans single-file** (les deltas se calculent fichier par fichier), plus ce que fait déjà `package.ps1` : runtime Visual C++, dossier `premier-demarrage`, contrôle qu'aucune clé d'API n'est livrée.
5. Signature par SignPath de l'exe et de `gt_engine.dll`, puis `vpk pack --packId GuitarTeacher --packVersion X.Y.Z --mainExe GuitarTeacher.App.exe --shortcuts Desktop,StartMenu`, en excluant les `.pdb`, puis signature du `Setup.exe`.
6. Contrôle du flux produit : il annonce bien `X.Y.Z`, aucune version supérieure, aucun autre paquet.
7. Envoi par SFTP (clé propre à la CI, dans les secrets du dépôt) : le site et les paquets d'abord, `releases.win.json` en dernier, sous un nom temporaire puis renommé.
8. Relecture de l'URL publique du flux : la version annoncée doit être `X.Y.Z`.
9. Les paquets sont gardés comme artefacts de la publication GitHub.

Avant l'accord de SignPath, les versions partent non signées : Windows avertit au premier téléchargement de l'installateur, jamais pour les mises à jour.

Retour arrière : republier l'ancien code sous un numéro plus haut. Ne jamais réécrire un paquet déjà publié ni régénérer un flux publié par un nouveau pack.

## Mini-site (premier téléchargement)

Demande du 19/12 : une présentation, l'aide et un bouton de téléchargement. Maquettes sur le canevas de design (« Site — accueil et téléchargement », « Site — aide »).

- Site statique (HTML/CSS, sans framework ni JavaScript nécessaire), versionné dans le dépôt (`site/`), servi par le même caddy que le flux : le site à la racine, le flux Velopack sous `/maj/win/`. Un seul nom suffit alors, par exemple `guitar-teacher.cheapbutsmart.com`.
- L'aide reprend le mode opératoire du lot 15 (gardé hors du dépôt public depuis le 19/12), réécrit pour le site : une page par chapitre, navigation à gauche, captures des nouveaux écrans du lot 18.
- `publier.ps1` met à jour la version, la taille et le lien du Setup sur la page d'accueil, et dépose le site avec le flux (le site d'abord, le flux en dernier).

## Décisions

1. Nom : `guitar-teacher.cheapbutsmart.com`, pour le site et le flux.
2. Mise à jour installée d'office au lancement, comme décrit plus haut.
3. Sources publiques sur GitHub sous AGPLv3 (licence imposée par JUCE sans licence commerciale, compatible avec la GPLv3 du SDK ASIO). Dépôt neuf, sans l'historique privé. Aucune tablature de chanson du commerce n'est livrée (voir LOT-15, complément du 19/12).
4. Signature par SignPath Foundation, gratuite pour les projets open source, dès l'accord de leur part.
5. Le prof a la version Inno Setup du lot 15 : une désinstallation puis l'installation Velopack, une seule fois ; ses données dans `%APPDATA%` sont conservées.
