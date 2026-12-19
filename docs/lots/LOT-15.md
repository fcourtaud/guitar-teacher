# Lot 15 — Livraison sur clé USB pour le professeur

Hors spec, demandé le 17/12/2026 : « fournir une première version à mon prof de guitare, qui va pouvoir tester l'outil de manière extensive sans faire de faute de jeu ». Livrable : un zip pour une clé USB, avec un installateur, un mode opératoire (installation, paramétrage, tests, retours) et des morceaux de test.

La spec posait « usage strictement personnel, non distribué ». Cette remise à un tiers change cette hypothèse. JUCE (licence personnelle ou GPL), le SDK VST3 (Steinberg ou GPLv3) et l'API ASIO (Steinberg) sont utilisés pour un essai privé. Une diffusion plus large demanderait de revoir ces licences.

## Fait

- **`tools/package.ps1`** construit toute la livraison dans `dist/` (ignoré par git). Il ne lance pas les tests de l'appli : `build.ps1` reste la commande de référence.
  1. Moteur en Release : configure, build, ctest.
  2. Appli publiée en autonome pour `win-x64` (`dotnet publish --self-contained`) : le poste du prof n'a besoin ni de .NET, ni d'ASP.NET Core (serveur MCP).
     - La publication par RID écrit dans `bin\Release\…\win-x64` : une appli Release ouverte depuis `bin\Release` ne la bloque pas.
  3. Runtime Visual C++ copié à côté de l'exe (`msvcp140`, `vcruntime140`, `vcruntime140_1`, depuis `VCToolsRedistDir`) : `gt_engine.dll` en dépend, et aucun redistribuable n'est à installer.
  4. Dossier `premier-demarrage` à côté de l'exe :
     - les morceaux de `installer/morceaux` ;
     - les 18 notes FreePats (CC0) prises dans `%APPDATA%\GuitarTeacher\sons-freepats`.
  5. Installateur Inno Setup (`installer/GuitarTeacher.iss`) :
     - installation par utilisateur, sans droits administrateur, dans `%LOCALAPPDATA%\Programs\Guitar Teacher` ;
     - raccourcis Démarrer et Bureau, assistant en français, Windows 10 2004 au minimum, x64.
  6. Mode opératoire `docs/livraison/mode-operatoire.html` (captures dans `docs/livraison/images`), imprimé en PDF par Edge sans tête.
  7. Contrôles avant le zip :
     - aucun nom d'utilisateur ni nom de clé dans les fichiers texte ;
     - **les valeurs de la clé du routeur (`GT_ROUTER_API_KEY` depuis le 19/12) et `ANTHROPIC_API_KEY` ne sont dans aucun fichier livré, binaires compris** (valeurs comparées, jamais affichées). Demande de l'utilisateur : « ne publie pas ma clé d'API pour les LLM ».
  8. Zip `GuitarTeacher-<version>-cle-USB-<date>.zip` : `1 - LISEZ-MOI.txt`, `2 - Mode opératoire.pdf`, `3 - Installer Guitar Teacher <version>.exe`, `Morceaux de test\`.
- **Premier démarrage d'une copie installée** (`Core/History/FirstRunSeed.cs`, branché dans `App.axaml.cs`) :
  - si la base n'existait pas, les morceaux de `premier-demarrage\morceaux` entrent dans la bibliothèque, dans l'ordre des noms de fichier. Un morceau retiré plus tard ne revient donc pas ;
  - si `sons-freepats` est vide, les notes y sont copiées, ce qui évite le téléchargement de la banque (LOT-08) ;
  - en développement, le dossier n'existe pas : rien ne change.
- **Kontakt sans son mémorisé n'est plus chargé au démarrage** (`InstrumentViewModel.StartAsync`). Sur un poste où Kontakt est installé sans `instrument.state`, la partition aurait été muette ; les notes FreePats la jouent désormais. « Charger » puis « Choisir le son » restent possibles.
- **Morceaux de test** (`installer/morceaux`) :
  1. Notes simples ;
  2. Accords ouverts ;
  3. Exercice de démonstration ;
  4. Test détection ;
  5. Sweet Home Alabama (version allégée) ;
  6. Wish You Were Here ;
  7. Shaped Heart Box (drop C#) ;
  8. Driving Towards The Daylight (capo 1) ;
  9. Dig It (.gp4).

  Ce sont les versions jouées dans la bibliothèque. Pour « Driving Towards The Daylight », c'est la copie de la bibliothèque, retouchée le 05/12, et non le contenu plus ancien gardé en base. « Scénario de fautes » est écarté : c'est un fichier de test de la détection.
- **Mode opératoire** (11 pages A4), en vouvoiement :
  - prérequis, installation (avertissement SmartScreen), premier lancement ;
  - réglage audio : le piège « Appliquer avant de choisir le canal », gain, Direct Monitor, WASAPI exclusif à éviter ;
  - calibration, accordeur, écran Morceau, fautes signalées, historique, Guitar Rig 7 Player en option ;
  - plan de test par morceau, rapport des fausses fautes (prise « S'enregistrer », copie de `%APPDATA%\GuitarTeacher`), fiche de retour, dépannage, désinstallation.

## Testé

- `build.ps1` (Debug) : 77 tests moteur et 246 tests appli verts. Nouveaux tests :
  - `FirstRunSeedTests` (3) : morceaux ajoutés dans l'ordre, fichier illisible écarté, lecture depuis la copie de la bibliothèque, rien sans dossier ; notes copiées dans un dossier vide et jamais par-dessus ;
  - `InstrumentViewModelTests.Start_DoesNothing_WithoutAKeptSound`.
- `package.ps1` complet : installateur de 57 Mo, zip de 56,7 Mo, contrôle des clés passé.
- **Poste vierge (Windows Sandbox, sans .NET ni runtime VC++) :**
  - installation silencieuse réussie (code 0), sans droits administrateur ;
  - premier lancement : les 9 morceaux sont dans la bibliothèque (réécrits dans `bibliotheque\`) et les 18 notes copiées ;
  - le moteur se charge : le dump montre le fil principal dans `gt_list_devices`, donc dans le code natif.
  - **Mais la fenêtre ne s'ouvre pas dans la sandbox** : le recensement JUCE des périphériques attend indéfiniment (fil en `LpcReply`) devant la carte son redirigée de la sandbox. Sur un vrai poste, la même version publiée s'ouvre en 2 s. Les essais en sandbox perturbent aussi la carte son de la session principale : ne pas les relancer sans prévenir l'utilisateur.
- Version publiée lancée sur le poste de développement : fenêtre en 2 s, captures des écrans Audio, Accordeur, Bibliothèque, Morceau (Réglages ouverts) et Historique pour le mode opératoire.
- PDF relu page par page (rendu Poppler) : sauts de page ajustés.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| Inno Setup (outil de construction, `winget install JRSoftware.InnoSetup`, installé pour l'utilisateur) | 6.7.3 | Produire un installateur `.exe` classique, en français et sans droits administrateur. Aucun code livré avec l'appli, hormis le programme d'installation et de désinstallation qu'il génère. |
| Runtime Visual C++ (DLL de Visual Studio 2026, copiées à côté de l'exe) | 14.51 | Requis par `gt_engine.dll`. Le déploiement local de ces DLL est prévu par Microsoft. |
| dotnet-dump (outil global .NET, diagnostic seulement) | 10.0 | Analyser le dump de l'appli bloquée en sandbox. Rien n'est livré. |

## Reste à faire

- **Recensement des périphériques au démarrage :** fait au lot 16. Il passe en arrière-plan, et la fenêtre s'ouvre même si un pilote tarde.
- **Liste des canaux :** elle ne se met à jour qu'après « Appliquer », piège rencontré le 17/12 lors du passage à la Focusrite. Recenser les canaux du périphérique choisi avant de l'ouvrir rendrait le piège inutile ; le mode opératoire le signale en attendant.
- **Installateur non signé :** SmartScreen avertit ; le mode opératoire explique comment passer.
- **Icône :** c'est encore le logo Avalonia.
- **Retour du prof :** dossier `%APPDATA%\GuitarTeacher` copié sur la clé (base des séances et des fautes, prises), avec la fiche remplie. Les prises sont à rejouer avec `replay_wait`, et les fausses fautes à transformer en tests.

## Complément du 19/12 — chansons protégées retirées

Décision de l'utilisateur (19/12) : la distribution reste privée (lui et son prof, adresse non publiée, voir `docs/distribution.md`), et les chansons protégées ne sont plus livrées. `installer/morceaux` ne garde que les exercices maison : Notes simples, Accords ouverts, Exercice de démonstration, Test détection (sa section « Extrait du morceau » devient « Liaisons puis accord »).

- Retirés : Sweet Home Alabama, Wish You Were Here, Shaped Heart Box, Driving Towards The Daylight, Dig It. Ils restent dans la bibliothèque de l'utilisateur (`%APPDATA%\GuitarTeacher`), qui n'est pas touchée.
- Mode opératoire : le tableau des morceaux de test s'arrête aux 4 exercices ; les essais capo, accordage alternatif et formats Guitar Pro se font avec les fichiers du testeur.
- Licences (vérifiées dans les fichiers du build le 19/12) : le SDK VST3 embarqué par JUCE 8.0.17 est sous licence MIT, et non « Steinberg / GPLv3 » comme noté au lot 8. JUCE (AGPLv3 ou licence JUCE 8) et le SDK ASIO (licence Steinberg à faire signer, ou GPLv3) restent les deux points à régler avant toute diffusion publique.
- Le 19/12, avant la publication des sources : le mode opératoire et ses captures (`docs/livraison`) sortent du dépôt public, vers `prive/livraison` (non versionné). Il est propre à la livraison au prof, et l'aide du site le remplacera. `package.ps1` le prend désormais là.
