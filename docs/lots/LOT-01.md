# Lot 1 — Entrées-sorties audio

Statut : livré le 28/11/2026. Reste un essai avec la guitare (voir `docs/a-tester-avec-la-guitare.md`).

## Fait

- **Moteur** (version 0.2.0) :
  - fil de messages JUCE propre au moteur : les pilotes ASIO et WASAPI en ont besoin, et l'appli .NET a sa propre boucle ;
  - liste des pilotes ASIO, WASAPI partagé, faible latence et exclusif (DirectSound écarté), ASIO en premier ;
  - ouverture d'une entrée et d'une sortie choisies séparément (une seule pour ASIO), canal de guitare au choix, fréquence et tampon au choix ou par défaut ;
  - un seul appel d'ouverture : JUCE n'ouvre pas d'abord les périphériques par défaut ;
  - passage direct entrée brute → toutes les sorties, coupable (« écoute au casque ») ;
  - vumètres d'entrée et de sortie envoyés environ 30 fois par seconde dans une file sans verrou (`juce::AbstractFifo`), sans allocation dans le fil audio ;
  - latences annoncées par le pilote ; panneau de réglage du pilote ASIO ouvert sans bloquer l'appli.
- **API C** : `gt_init`, `gt_shutdown`, `gt_last_error`, `gt_list_devices`, `gt_open_audio`, `gt_close_audio`, `gt_get_audio_state`, `gt_get_latency_ms`, `gt_show_driver_panel`, `gt_set_monitoring`, `gt_poll_events`.
  - Écart avec la spec : `gt_open_audio` prend en plus le type de pilote et le canal de la guitare. Sans eux, on ne peut pas choisir entre ASIO et WASAPI, ni le canal d'une interface ASIO à plusieurs entrées.
  - `GtEvent` est une structure plate de 40 octets, reproduite en C# et vérifiée des deux côtés.
- **Appli** : onglet « Audio » avec les listes, les boutons Appliquer, Fermer, Rafraîchir et Réglages du pilote, l'écoute au casque, la latence aller-retour annoncée, deux vumètres et l'horloge audio. Le choix est mémorisé dans `%APPDATA%\GuitarTeacher\settings.json` et rouvert au démarrage.

## Testé

- 15 tests C++ : vumètre, file d'événements, rappel audio (recopie, silence, cadence des niveaux, horloge), API (erreurs, liste des pilotes, cycles d'initialisation et d'arrêt).
- 20 tests C# : mémorisation des réglages, vumètre en dB, taille de `GtEvent`, liste réelle des pilotes par la DLL, écran audio avec un faux moteur (réouverture au démarrage, ASIO à périphérique unique, erreurs, enregistrement des valeurs réellement utilisées, panneau du pilote).
- Sur le PC, sans guitare :
  - WASAPI partagé (micro intégré → haut-parleurs Realtek) : ouvert, 48 kHz, tampon 480, aller-retour annoncé 20 ms, événements reçus.
  - ASIO4ALL : ouvert en 0,7 s, 48 kHz, tampon 256, aller-retour annoncé 12,5 ms, fermé proprement en 49 ms, sans blocage.
  - Premier démarrage sans réglages : ASIO4ALL proposé, rien d'ouvert.
- Le micro intégré (AMD) applique une annulation d'écho : il capte un son joué sur les haut-parleurs pendant environ 0,5 s (–29 dB), puis le supprime (–85 dB). Il ne peut donc pas servir à tester le niveau d'entrée ; le moteur, lui, reçoit bien le signal.
- Non testé exprès : le mode WASAPI exclusif. Deux écrans bleus sont survenus le 26/11 pendant des boucles de tests dans ce mode.

## Dépendances ajoutées

| Dépendance | Version | Pourquoi |
| --- | --- | --- |
| SDK ASIO Steinberg | 2.3.4 | En-têtes nécessaires à JUCE pour ASIO. Téléchargé par CMake avec contrôle SHA-256, non versionné. Double licence Steinberg / GPLv3 |
| Module JUCE `juce_audio_devices` | 8.0.17 | Pilotes ASIO et WASAPI (déjà dans JUCE) |

## Reste à faire

- Essai réel avec le câble Rocksmith (liste dédiée).
- La latence affichée est celle annoncée par le pilote ; la mesure réelle viendra avec la calibration (lot 5).

## Après les essais à la guitare (28/11/2026)

- **Configuration retenue** : ASIO4ALL (vue avancée), entrée « Rocksmith USB Guitar Adapter », seule sortie « Realtek HD Audio 2nd output » (casque), 48 kHz, tampon de 128. Aller-retour annoncé : 19 ms, son propre.
- **Piège du PC** : le pilote « AMD USB Audio Device » (installé le 3/11) s'interposait entre ASIO4ALL et le câble : son sale (souffle, craquements, distorsion). Désactivé dans le Gestionnaire de périphériques (réversible), câble rebranché. À revérifier après une mise à jour AMD.
- Le pilote « Windows Audio (Low Latency Mode) » impose un tampon de 10 ms (retard gênant) et une sortie réglée à 48 kHz dans Windows.
- **Corrigé dans l'appli** :
  - le tampon choisi revenait à 480 : le moteur redemande la taille choisie quand ASIO4ALL impose la sienne, et la relecture périodique ne remet plus les listes à zéro pendant le choix ;
  - « Réglages du pilote » ne reste plus grisé en passant à ASIO ;
  - l'erreur « no common sample rate » est expliquée en français ;
  - un seul exemplaire de l'appli à la fois (ASIO ne sert qu'un programme).
