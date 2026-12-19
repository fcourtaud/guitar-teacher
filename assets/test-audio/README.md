# Audio de test

Chaque fichier `.wav` accompagné d'un `.csv` du même nom est rejoué par les tests du moteur (`[wav]`), sans matériel. Le test vérifie que chaque note attendue est reconnue à la bonne hauteur et au bon moment.

## Format du CSV

```csv
onset_s,midi,kind,cents
0.3,40,pluck,6
```

| Colonne | Contenu |
| --- | --- |
| `onset_s` | Instant de l'attaque, en secondes depuis le début du fichier |
| `midi` | Note jouée (40 = E2, corde de Mi grave à vide ; 64 = E4, Mi aigu à vide) |
| `kind` | `pluck` (note attaquée) ou `legato` (hammer-on, pull-off, glissé : pas de nouvelle attaque) |
| `cents` | Facultatif : désaccord de la note jouée, en cents. Laisser vide pour une vraie guitare |

## Dossiers

- `synth/` : notes de guitare synthétiques, générées par `engine/tools/make_test_audio.cpp` (même résultat à chaque exécution). Elles couvrent la gamme de E2 à E6, les graves à fondamentale faible, la même note répétée, une gamme rapide, le legato et un bruit seul.
- `real/` : enregistrements de la vraie guitare, à ajouter (WAV mono ou stéréo, 16, 24 ou 32 bits). Le CSV peut être préparé par Claude à partir de la consigne de l'exercice.

## Enregistrements réels (`real/`)

Prises de l'utilisateur faites avec l'enregistreur de l'appli (onglet Audio). C'est la guitare brute, câble Rocksmith, en 48 kHz.

| Fichier | Contenu | Test |
| --- | --- | --- |
| `accord-re-repete.wav` | Accord de Ré ouvert gratté 10 fois lentement, puis 9 fois au tempo du morceau pendant qu'il sonne encore (29/11/2026). La corde de Ré à vide n'y sonne pas, environ 35 dB sous les autres. | `accord-re-repete.attacks.csv` : les 19 attaques. Le détecteur doit les trouver toutes, à 30 ms près, sans en compter deux fois. |
| `la-sur-sol-qui-sonne.wav` | Séance du 06/12 en mode attente : sol (corde de mi grave, case 3), puis la à vide pendant que le sol sonne encore. | `wait_mode_real_tests.cpp` : les deux notes prises, aucune fausse note (avant : sol# lu). |
| `la-qui-sonne-puis-si.wav` | Même séance : la à vide qui sonne (lu à la frontière la / sol#), puis si. | Aucune fausse note pendant que le la sonne. |
| `re-sur-si-qui-sonne.wav` | Même séance : ré à vide joué pendant que le si sonne (aucune hauteur lue par le détecteur). | Le ré est pris par le contrôle du spectre. |
| `re-diese-rejoue-qui-sonne.wav` | « Shaped Heart Box » en drop C#, cordes laissées sonner (06/12, 17 h 47) : G#3, puis D#3 rejoué sur la corde de ré qui sonne déjà. Le niveau ne monte que de 3,9 dB. | Le D#3 rejoué est une attaque, et la note est validée. |
| `re-diese-rejoue-sous-sol-diese.wav` | Même riff, prise de 18 h 42 : D#3 rejoué pendant que le G#3 sonne plus fort. Le niveau général ne bouge que de 1 dB, et le moteur ne voit aucune attaque. | Le D#3 est trouvé par sa propre bande de fréquence, qui chute de 40 dB puis revient. |
| `silence-bruit.wav` | 1,5 s de silence du câble, avant la prise de 17 h 47. | Aucune note validée : le bruit de fond fait varier une bande de 20 dB, mais reste sous le seuil. |
| `sol-diese-sur-son-octave.wav` | Même riff, prise de 20 h 19 : G#2, D#3, puis G#3 pendant que les deux sonnent. Le détecteur lit le G#3 un octave plus bas, à +33 cents. | Les trois notes sont validées, sans aucune fausse note. |
| `cordes-etouffees-avant-mi.wav` | Même prise : les cordes sont étouffées avant le E2, et une corde qui résonne est lue A2, sans attaque. | Le E2 est validé, et l'A2 n'est pas compté comme fausse note. |
| `riff-mi-aigu-sur-mi-grave.wav` | Même riff, prise de 21 h 17, la mesure entière telle que jouée : G#2 D#3 G#3 D#3 E2 B2 E3 B2, puis le C#2 de la mesure 2. Le E3 tombe sur la 2e harmonique du E2 qui sonne : ni attaque, ni hauteur lue. | Les 9 notes validées, sans fausse note : le E3 par sa propre 2e harmonique, puis le B2 rejoué. |
| `accord-sol-qui-resonne.wav` | Même séance : un accord de G gratté à 0,72 s, sans la corde de ré à vide, puis 9 s de traîne où sol et si battent à 25 Hz. | Une seule attaque ; en mode attente, « incomplet » (ré manquant) dit une fois. |
