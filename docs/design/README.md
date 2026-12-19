# Design de l'appli : l'interface « scène » (lot 18, 19/12/2026)

L'histoire détaillée est dans `docs/lots/LOT-18.md`. Ce fichier résume les règles à suivre pour tout nouvel écran.

## Principes

- **Une appli d'apprentissage, pas un jeu** : la partition et la tablature restent visibles pendant le jeu.
- **Deux temps** :
  - **en jeu**, plein écran, seulement ce qui est à jouer : partition, manche (« Maintenant », « Ensuite »), derniers verdicts ;
  - **avant / après**, pour préparer la séance suivante et voir ce que l'appli a entendu.
- **Chaque note est annotée** : juste ou fausse, à temps ou non (écart en ms au-delà de 40 ms), cordes non entendues d'un accord en pointillé.
- **Aucun écran ne défile** (référence 1440 × 900, resserré en dessous). Seule la partition avance dans son cadre ; une liste longue passe par pages.

## Couleurs

- **Tout dérive d'une couleur de base** choisie par l'utilisateur (Apparence, par le logo du rail). Par défaut, l'ambre #F2A541, comme le voyant d'un ampli.
- **Deux modes**, plus « Comme Windows » qui suit le système :
  - sombre : fonds brun-noir teintés de la base, textes crème ;
  - clair : blancs teintés de la base, textes presque noirs ; tout texte ou trait d'accent passe par une variante foncée de la base.
- **Repères fixes**, indépendants de la base : vert « juste », corail « faux ou manquant » (versions foncées en mode clair). Ils changent de ton si la base s'en approche trop.
- **Contraste** : 4,5:1 au moins pour tout texte, vérifié par les tests sur 128 couleurs de base dans les deux modes.

## Typographie

- **Inter** pour le texte (paquet `Avalonia.Fonts.Inter`).
- **Bricolage Grotesque** pour les titres, **JetBrains Mono** pour les chiffres (tempo, mesures, écarts en ms) : fichiers TTF sous licence SIL OFL 1.1 dans `app/App/Assets/Fonts`.

## Composants

- **Rail de navigation** à gauche : Bibliothèque, Morceau, Accordeur, Historique, Enregistrer, Éditeur ; Audio et son état en bas.
- **Cartes** à angles de 12 à 20 px, bordure fine ; un seul bouton plein (accent) par zone.
- **Interrupteurs** pour les réglages tout/rien, **segments** pour les choix exclusifs (précision, mode d'affichage).
- **Accordeur** : le vumètre à cadran crème est gardé, à la demande de l'utilisateur.

## Écrans redessinés au lot 19

Bibliothèque, Accordeur, Historique, Audio, Enregistrer et Éditeur suivent leurs maquettes (`docs/lots/LOT-19.md`) :

- **Listes par pages** (`Pager<T>`) : la vue règle la taille de la page sur la place disponible ; jamais de barre de défilement.
- **Mode compact** sous 720 px de haut : les éléments secondaires se replient.
- **Styles partagés** dans `App.axaml` : `ecran-titre`, `surtitre`, `section`, `bloc`, `tuile`, `conseil`, `puce`, `filtre`, `inverse`, `page`, `carte-bouton`.
- **Rien d'inventé** : ce que l'historique ne contient pas est masqué ou dit « pas encore de séance ».
