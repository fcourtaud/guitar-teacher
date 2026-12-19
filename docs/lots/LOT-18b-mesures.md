# Lot 18b — Deux mesures de l'historique corrigées : durée et score en mode attente

Demandé le 19/12/2026 pendant la revue de l'écran Historique : deux mesures enregistrées par séance étaient fausses.

1. **Durée** : c'était l'heure de fin moins l'heure du premier « Lecture ». Tout le temps où l'appli restait ouverte comptait, d'où des séances de 890 et 1 116 minutes.
2. **Score en mode attente** : on gardait le dernier verdict de chaque note. Or le mode attente retient la partition jusqu'à la bonne note, donc presque toutes les séances en mode attente sortaient à 100 %.

## Fait

### Durée : le temps de jeu réel

Nouvelle classe `PlayTimeMeter` (`app/Core/Evaluation/PlayTimeMeter.cs`), avec une horloge injectée (`Func<double>` en secondes). Ses règles :

- **Ce qui compte** : le temps où la lecture tourne. Le décompte en fait partie, de même que les moments où le mode attente retient la partition, puisque le joueur cherche sa note.
- **Ce qui ne compte pas** : les pauses, et le temps avant le premier « Lecture ».
- **Mode attente, silence** : quand la partition attend et que rien n'a été entendu depuis 30 s (ni note, ni attaque), le compte s'arrête.
  - Les 30 s sont mesurées depuis le dernier signe du joueur : une note ou une attaque, l'appui sur Lecture, ou le début de l'attente si celle-ci arrive après un long passage sans note.
  - Ces 30 s de grâce sont comptées.
  - Le compte reprend dès qu'une note ou une attaque est entendue.
- **Hors mode attente**, il n'y a pas de règle de silence : la partition défile, ce temps est joué. Une boucle laissée tourner seule continue donc de compter.

Dans l'écran Morceau (`SongViewModel`), le branchement tient en quelques lignes :

- chaque événement Position donne l'état de lecture et d'attente ;
- NoteOn, Onset et toute évaluation (sauf « oubliée », qui vient du moteur et non du joueur) comptent comme « entendu » ;
- le compteur repart à zéro au début de la séance ;
- `EndSession` enregistre `PlayTime.Elapsed` au lieu de « maintenant − début ».

L'heure de début enregistrée (`StartedAt`) ne change pas.

### Score en mode attente : la réussite au premier essai

`SessionResults.Record(result, waitMode)` :

- **En mode attente**, une note n'est juste que si elle est validée sans essai faux (fausse note) ni accord incomplet avant, dans le même passage.
  - La première faute du passage reste le verdict de la note, même quand la bonne note la libère ensuite.
  - La bonne note qui libère la note fautive clôt le passage. Quand une boucle la rejoue, elle repart à zéro : le dernier passage compte, comme avant.
- **Hors mode attente**, le comportement ne change pas : le dernier verdict par note compte.

Le score et les compteurs restent tirés du même verdict par note, donc ils restent cohérents :

- **score** : justes ÷ (notes jugées + en trop), formule inchangée ;
- **justes** : les notes justes au premier essai ;
- **fautes, mesures les plus fautives, « accords incomplets »** : ils comprennent désormais les notes cherchées en mode attente ;
- **« fausses »** : il compte toujours tous les essais faux (`WrongAttempts`), comme avant.

Le score affiché en direct pendant le jeu suit la même règle.

## Testé

- **`.\build.ps1` (Debug)** vert : moteur 79/79 (ctest), appli 272/272 (tests .NET, dont 15 nouveaux).
- **Nouveaux tests** dans `app/Tests/SessionMeasuresTests.cs`, 15 au total : 7 sur le défaut, 7 sur le compteur de temps, 1 de non-régression hors mode attente.
- **Ordre de travail :** la correction a été écrite avant les tests. Le défaut a ensuite été montré en remettant temporairement l'ancien calcul derrière les nouveaux points d'entrée (durée prise sur l'horloge murale, dernier verdict gardé en mode attente) : les 7 tests sur le défaut échouaient. La correction remise, les 15 tests passent.
- Les 7 tests unitaires du compteur de temps portent sur une classe nouvelle : ils ne pouvaient pas échouer avant.
- La base `%APPDATA%\GuitarTeacher` n'a été ni ouverte ni modifiée, et l'appli n'a pas été lancée : tout est vérifié par les tests, avec une horloge simulée.
  - **`PlayTimeMeterTests`** : pause exclue ; rien avant le premier Lecture ; lecture sans note comptée en entier hors mode attente ; attente avec des notes entendues comptée ; 5 min de silence en attente → 30 s, puis reprise à la note suivante ; attente qui commence longtemps après la dernière note → 30 s pleines ; remise à zéro.
  - **`WaitModeScoreTests`** : fausse puis juste → faute ; accord incomplet puis juste → incomplet ; la première faute du passage est gardée ; d'un passage de boucle à l'autre, le dernier compte ; hors mode attente, inchangé.
  - **`SessionMeasuresViewModelTests`** (écran Morceau, horloge simulée) :
    - séance avec 15 min de pause → 90 s enregistrées ;
    - mode attente avec une heure d'absence → 50 s ;
    - 13 notes en mode attente dont 2 trouvées au deuxième essai → 85 % (11 justes, 2 fausses, 2 fautes dans le bilan), et non plus 100 %.

## Reste à faire

- **Anciennes séances non recalculées.** La base garde le score et les compteurs, pas le détail des essais ni des pauses : leurs durées et leurs scores en mode attente restent faux, et rien n'est modifié en base. Conséquence : le « meilleur score avant cette séance » du bilan compare souvent une séance en mode attente à un ancien 100 % gonflé. Cela durera jusqu'à ce que de nouvelles séances le dépassent, ou qu'on décide d'écarter les anciennes séances en mode attente de la comparaison.
- **Boucle laissée tourner hors mode attente** : c'est la dernière façon d'obtenir une durée de plusieurs heures, puisqu'il n'y a pas de règle de silence hors mode attente. Si cela arrive, on peut étendre la règle des 30 s, avec un seuil plus long, à toute lecture.
- **Interface audio fermée pendant la lecture** : le moteur n'envoie plus d'événement Position, donc le compteur reste « en lecture » jusqu'à la fin de la séance. L'écran Morceau a déjà ce défaut pour son état « en lecture ». Le corriger demande de toucher `App.axaml.cs`, ce qui n'a pas été fait ici.
- **« fausses » et « accords incomplets » ne comptent pas la même chose** : « fausses » compte les essais, « accords incomplets » compte les notes. Le comportement est inchangé, mais l'écart se voit davantage en mode attente.
- **Marques sur la tablature** : en mode attente, une note trouvée après une faute reste marquée en faute sur la partition. C'est voulu (même verdict que le score), mais à confirmer au ressenti.
- **Avec la guitare** : vérifier le score et la durée sur une vraie séance (voir `docs/a-tester-avec-la-guitare.md`, section du 19/12).
