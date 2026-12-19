# Lot 10 — Import PDF du prof

Statut : en cours. Tout est construit et testé. Une vraie conversion par le routeur a réussi le 29/11 ; reste à vérifier, en la jouant, que la transcription est fidèle (voir « Reste à faire »).

## Décision : API Claude plutôt qu'un modèle local

La spec laissait le choix ouvert. J'ai retenu l'API Claude (modèle `claude-opus-5-5`) pour trois raisons :
- **Matériel** : le PC n'a qu'un GPU intégré (Radeon 860M). Un modèle de vision local y serait lent.
- **Qualité** : les modèles locaux de cette taille lisent mal une tablature (chiffres petits, cordes à compter, rythme à déduire de la portée).
- **Coût** : quelques centimes par page, payés une seule fois, car la transcription est enregistrée.

Le modèle est derrière une interface (`ITabTranscriber`), qu'on peut remplacer plus tard sans toucher à l'écran.

## Mise à jour du 29/11/2026 : passage par un routeur compatible OpenAI

L'utilisateur a choisi de passer par un **routeur compatible OpenAI** plutôt que par une clé Anthropic. Son adresse n'est pas dans le code : elle se règle par variable d'environnement. L'appli suit les conventions de ce type de façade :
- appel `POST chat/completions` en flux, clé en `Authorization: Bearer` ;
- modèle désigné par son nom Anthropic, sans préfixe (`claude-opus-5-5` par défaut) ;
- codes d'erreur du routeur traduits en clair (`invalid_api_key`, `model_not_found`, `budget_exceeded`).

Réglages, par variables d'environnement de l'utilisateur (`setx`) :

| Variable | Rôle | Par défaut |
| --- | --- | --- |
| `GT_ROUTER_API_KEY` | Clé du routeur, propre à Guitar Teacher (distincte des autres clés du routeur, pour garder des forfaits séparés) | aucune |
| `GT_ROUTER_URL` | Adresse du routeur, par exemple `https://router.example.com/api/v1/` | aucune (obligatoire) |
| `GT_ROUTER_MODEL` | Modèle demandé au routeur | `claude-opus-5-5` |

Si `GT_ROUTER_API_KEY` et `GT_ROUTER_URL` existent, l'appli passe par le routeur ; sinon par l'API Anthropic si `ANTHROPIC_API_KEY` existe.

**Différences avec l'appel Anthropic direct :**
- la façade ne prend pas de document PDF : les pages sont envoyées en **images PNG** de 2 400 pixels de large, rendues par Windows. Le texte contenu dans le PDF (les numéros de case d'un export Guitar Pro) n'est donc **pas** transmis : le modèle ne lit que l'image ;
- pas de mise en cache de la partition entre les essais de correction, pas de repli automatique sur un autre modèle, pas de réglage d'effort : ce sont des options de l'API Anthropic.

**Non vérifié faute de clé** : que le routeur accepte les images (format `image_url` en `data:`), et quel nom de modèle il sert. Testé avec un faux serveur : forme de la requête, assemblage du flux, réponse coupée, clé refusée, PDF sans images.

## Fait

- **Onglet « Éditeur »** : choix d'un PDF ou d'une photo (PNG, JPEG), puis « Convertir », avec une barre d'attente et un bouton « Annuler ».
- **Écran de correction côte à côte** :
  - à gauche, les pages d'origine, rendues par le moteur PDF de Windows (`Windows.Data.Pdf`) ;
  - à droite, le texte alphaTex modifiable et, dessous, son rendu en partition et tablature, recalculé 0,6 s après chaque frappe ;
  - les erreurs de syntaxe s'affichent en rouge avec leur position, et le dernier rendu correct reste affiché.
- **Conversion** (`app/Core/Import`) :
  - le PDF est envoyé tel quel à l'API, qui lit les images des pages et le texte qu'il contient : dans un PDF exporté de Guitar Pro, les numéros de case sont du vrai texte ;
  - un guide de syntaxe alphaTex adapté à alphaTab 1.9 est envoyé au modèle (`TranscriptionPrompt.md`). Son exemple est vérifié par un test ;
  - la réponse est relue par alphaTab. Si elle est illisible, elle repart au modèle avec les erreurs d'alphaTab, jusqu'à 3 essais. Ensuite, l'écran de correction prend le relais ;
  - réglages de l'appel : effort élevé, mise en cache de la partition pour les essais de correction, et **repli automatique** sur un autre modèle si le premier refuse ;
  - une réponse coupée ou un refus est expliqué en clair.
- **Rien n'est payé deux fois** : la transcription est enregistrée à côté du PDF, sous le même nom (`partition.tex`), dès la fin de la conversion. Rouvrir le PDF recharge ce texte sans appeler l'API.
- **Rien n'est perdu** : reconvertir une partition déjà transcrite garde l'ancien texte, avec ses corrections à la main, dans `partition.avant-conversion.tex`.
- **Correction d'une réponse illisible** : elle part dans un nouveau message unique, qui contient la partition, la réponse rejetée et les erreurs d'alphaTab. Aucun tour de l'assistant n'est reconstruit : l'API lie ses réponses, raisonnement compris, à la conversation qui les a produites.
- La réponse coupée ou le refus sont repérés sur la valeur brute renvoyée par l'API (`stop_reason`).
- **« Jouer ce morceau »** enregistre le texte, ouvre le morceau dans l'onglet « Morceau » et bascule dessus. Historique et son Guitar Rig suivent le fichier `.tex`, comme pour tout morceau.
- **Clé d'API** : lue dans la variable d'environnement `ANTHROPIC_API_KEY`, de l'utilisateur ou du processus. Elle est relue à chaque conversion, donc une clé définie pendant que l'appli tourne est prise en compte. Sans clé, un message dit quoi faire.
- **Ligne de commande** : `--import fichier.pdf` ouvre la partition dans l'onglet d'import ; `--convert` lance en plus la conversion.
- **Constat sur le PDF du prof** (« Empty Promises ») : ses polices (GPBravura) et son pied de page montrent qu'il a été **exporté de Guitar Pro**. Le prof a donc les fichiers `.gp` d'origine, que l'appli ouvre directement, sans conversion ni erreur possible. Les lui demander reste la meilleure solution, comme le prévoyait la spec.

## Testé

- Tests C# :
  - boucle de conversion avec un modèle simulé : réponse valide du premier coup ; réponse illisible renvoyée avec les diagnostics d'alphaTab puis corrigée ; abandon après 3 essais en gardant le dernier texte ; extraction du bloc de code ;
  - l'exemple du guide de syntaxe est lu par alphaTab (reprise ×4, liaisons non comptées comme attaques) ; les fins alternatives aussi ;
  - rendu d'une page PDF en PNG par Windows (`assets/tabs/exemple-prof.pdf`, une page fabriquée à partir de l'exemple du dépôt) ;
  - écran : conversion puis enregistrement à côté du PDF ; rechargement sans appel ; reconversion qui garde le texte corrigé ; absence de clé ; correction d'une erreur de syntaxe puis d'une case à la main ; « Jouer ce morceau » ;
  - message de correction : dernière réponse rejetée et diagnostics, dans un seul message utilisateur.
- **Vu dans l'appli avec la vraie page du prof** :
  - la page « Empty Promises » s'affiche à gauche ;
  - à droite, une transcription que j'ai faite moi-même en lisant la page. Elle est rangée hors du dépôt, à côté du PDF dans Téléchargements, sous le nom que l'appli utilise ;
  - le rendu correspond à l'original : 10 mesures, sections A et B, reprises ×4, hammer-ons, accords liés, diagrammes ;
  - « Jouer ce morceau » ouvre un morceau jouable : 100 attaques, 69 s.
  - En relisant, j'ai trouvé un décalage d'une corde sur les accords de la section A et je l'ai corrigé dans le texte. C'est exactement l'usage prévu de l'écran.
- Test réel facultatif, désactivé par défaut car payant : `GT_LIVE_TRANSCRIPTION=1` (et `GT_LIVE_PDF=chemin` pour une autre partition), puis `dotnet test --filter LiveTranscription`. Sur `exemple-prof.pdf`, il compare le résultat note par note à `exemple.tex` et exige 90 % d'identique : cases, cordes et temps.
- Tests : 40 C++ et 101 C#.

## Reste à faire

- **Vérifier la fidélité de la conversion**, en jouant le morceau converti (voir « Première vraie conversion » plus bas).
- Si la qualité déçoit, plusieurs pistes :
  - envoyer en plus les pages en image haute résolution ;
  - découper les longues partitions page par page ;
  - essayer `claude-fable-5-2`, plus cher mais plus précis.
- Les partitions à deux guitares : seule la première guitare avec tablature est transcrite. Un choix de piste pourra être ajouté.

## Critères d'acceptation

- Une page partition + tablature est convertie : oui, le 29/11, par le routeur. Le texte obtenu est valide, mais sa fidélité à la partition reste à vérifier.
- Corrigée : oui, l'écran de correction a été vérifié sur la vraie page.
- Jouable : oui, le texte corrigé s'ouvre et se joue dans l'onglet « Morceau ».

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| Anthropic (SDK C# officiel) | 13.14.0 | Appel au modèle de vision, prévu par la spec |
| Windows.Data.Pdf (API de Windows, cible `net10.0-windows10.0.19041.0`) | intégrée | Rendu des pages PDF sans bibliothèque externe. L'appli et les tests passent sur la cible Windows ; le Core et l'Interop restent en `net10.0`. |

## Première vraie conversion (29/11/2026)

- La clé du routeur a été créée par l'utilisateur ; je ne l'ai jamais lue en clair. La liste des modèles du routeur, obtenue sans frais, confirme qu'il sert `claude-opus-5-5`.
- Partition : « Driving Towards The Daylight » (Joe Bonamassa), une page, fournie par l'utilisateur. Elle n'est pas versionnée.
  - Lancement : `GT_LIVE_TRANSCRIPTION=1`, `GT_LIVE_PDF=<le PDF>`, puis `dotnet test --filter LiveTranscription`. Un seul lancement.
- Résultat :
  - **réussi du premier essai, en 39 s**, sans aucune nouvelle tentative ;
  - le routeur **accepte les pages envoyées en images** ;
  - l'alphaTex obtenu est valide : titre, artiste, tempo 73, capo 1, 4 diagrammes d'accords, 3 sections (« Grille son clair », « Grille son saturé », « Riff pont »), reprises, glissés, hammer-ons, étouffées et fins alternatives.
- **Non vérifié** : la fidélité note par note, faute de texte de référence pour cette partition. À juger en jouant le morceau dans l'appli : onglet « Éditeur », le même PDF, « Convertir », puis « Jouer ce morceau ».

## Complément du 19/12 — routeur paramétrable

Avant la publication des sources, l'adresse du routeur sort du code : `GT_ROUTER_URL` est obligatoire, sans valeur par défaut. Les variables s'appellent désormais `GT_ROUTER_API_KEY`, `GT_ROUTER_URL` et `GT_ROUTER_MODEL` (classe `RouterTabTranscriber`). Les tests utilisent une adresse fictive.

## Complément du 19/12 — écran « Modèle d'IA »

Demande de l'utilisateur : le service, les clés et le modèle se règlent dans un écran à part, ouvert depuis l'Éditeur (bouton « Modèle d'IA » de l'en-tête ; retour par « ‹ Éditeur »).

- **Service** : routeur compatible OpenAI (adresse obligatoire, `https://…`) ou API Anthropic. Tant qu'aucun n'est choisi, le routeur s'il est prêt, sinon l'API Anthropic, comme avant.
- **Clé** : rangée dans le **Gestionnaire d'identifiants de Windows** (identifiants génériques `GuitarTeacher/router-api-key` et `GuitarTeacher/anthropic-api-key`), jamais dans `settings.json`. Elle n'est plus affichée une fois enregistrée ; « Oublier la clé » la retire. Les variables `GT_ROUTER_API_KEY`, `GT_ROUTER_URL`, `GT_ROUTER_MODEL` et `ANTHROPIC_API_KEY` restent lues quand l'écran n'a rien enregistré.
- **Modèle** : un par service, gardé dans `settings.json` (`Ai`). « Tester la connexion » demande la liste des modèles au service (gratuit, aucune conversion) : vérifie adresse et clé, et propose les modèles servis.
- Chaque conversion relit ces réglages : un changement s'applique sans relancer l'appli.
- *Dépendance* : aucune. Le Gestionnaire d'identifiants est appelé directement dans `advapi32` (`WindowsCredentialStore`).
- Tests : `AiSetupTests` (11) — priorité clé enregistrée / variable, routeur sans adresse, modèle choisi, adresses refusées, test de connexion (en-têtes, liste, clé refusée), clé absente du fichier de réglages, oubli de la clé, liste des modèles.
- Vu à l'écran : capture de l'écran en sombre. Non vérifié : un vrai test de connexion et une vraie conversion avec une clé enregistrée (appel réel, à faire par l'utilisateur).
