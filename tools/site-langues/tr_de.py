# German pages of the site (lot 22).
CHROME = [
    ('Guitar Teacher <small>· Aide</small>', 'Guitar Teacher <small>· Hilfe</small>'),
    ('<a href="/">Accueil</a><a href="/confidentialite.html">Confidentialité</a><a class="cta" href="/#telecharger">Télécharger</a>',
     '<a href="/">Startseite</a><a href="/confidentialite.html">Datenschutz</a><a class="cta" href="/#telecharger">Herunterladen</a>'),
    ('aria-label="Chapitres"', 'aria-label="Kapitel"'),
    ('<span class="groupe">Bien démarrer</span>', '<span class="groupe">Erste Schritte</span>'),
    ('<span class="groupe">Jouer</span>', '<span class="groupe">Spielen</span>'),
    ('<span class="groupe">Aller plus loin</span>', '<span class="groupe">Weitere Funktionen</span>'),
    ('<span class="groupe">Dépannage</span>', '<span class="groupe">Fehlerbehebung</span>'),
    ('projet personnel, libre (AGPLv3)', 'privates Projekt, freie Software (AGPLv3)'),
    ('<nav aria-label="Liens"><a href="/aide/">Aide</a><a href="/confidentialite.html">Confidentialité</a>',
     '<nav aria-label="Links"><a href="/aide/">Hilfe</a><a href="/confidentialite.html">Datenschutz</a>'),
    ('>Code source</a>', '>Quellcode</a>'),
]
COMMON = []
CHAPTERS = [
    ('Ce qu&#x27;il te faut', 'Was du brauchst'),
    ('Installer', 'Installieren'),
    ('Régler l&#x27;audio', 'Audio einrichten'),
    ('Caler le temps', 'Zeitabgleich'),
    ('Accorder la guitare', 'Gitarre stimmen'),
    ('Jouer un morceau', 'Ein Stück spielen'),
    ('Lire les fautes', 'Die Fehler lesen'),
    ('Le mode attente et la boucle', 'Wartemodus und Schleife'),
    ('Travailler le rythme', 'Den Rhythmus üben'),
    ('Ta progression', 'Dein Fortschritt'),
    ('Le son de la guitare (Guitar Rig)', 'Der Gitarrenklang (Guitar Rig)'),
    ('Enregistrer une idée', 'Eine Idee aufnehmen'),
    ('Importer une partition PDF', 'PDF-Noten importieren'),
    ('Travailler avec Claude Desktop', 'Mit Claude Desktop arbeiten'),
    ('Envoyer un retour au développeur', 'Feedback an den Entwickler'),
    ('En cas de problème', 'Bei Problemen'),
    ('Mises à jour', 'Updates'),
    ('Nouveautés', 'Neuigkeiten'),
    ('Désinstaller', 'Deinstallieren'),
]
T = ' — Hilfe zu Guitar Teacher'

MATERIEL = dict(
    title='Was du brauchst' + T, fil='Erste Schritte › Was du brauchst', h1='Was du brauchst',
    chapo='Eine E-Gitarre oder elektroakustische Gitarre, ein Audio-Interface und einen Windows-PC: sonst nichts.',
    body='''<ul>
<li>Einen PC mit <b>Windows 10</b> (Version 2004 oder neuer) oder <b>Windows 11</b>, 64 Bit. Sonst musst du nichts installieren: .NET und die Audio-Engine sind dabei.</li>
<li>Ein <b>Audio-Interface mit ASIO-Treiber</b> (Focusrite Scarlett, Behringer UMC, Steinberg…) mit installiertem Herstellertreiber. Entwickelt wird auf einem Focusrite Scarlett Solo.</li>
<li>Einen <b>Kopfhörer</b> am Interface: Darin hörst du die Gitarre, über die App.</li>
<li>Die <b>Gitarre</b>, am Instrumenteneingang (Klinke) des Interface.</li>
<li>Optional: <b>Guitar Rig 7 Player</b> (kostenlos, Native Instruments) für Verstärkerklänge. Siehe <a href="son.html">Der Gitarrenklang</a>.</li>
</ul>
<div class="encadre"><span><b>Kein Audio-Interface?</b> Ein Gitarre-USB-Kabel mit dem Treiber ASIO4ALL kann aushelfen, aber Verzögerung und Signalqualität sind schlechter. Die Erkennung arbeitet mit dem rohen Gitarrenklang: Je sauberer er ist, desto besser hört sie.</span></div>''')

PAGES = {
    'nouveautes.html': dict(
        title='Neuigkeiten — Hilfe zu Guitar Teacher', fil='Fehlerbehebung › Neuigkeiten', h1='Neuigkeiten',
        chapo='Was sich von Version zu Version ändert. Installierte Kopien aktualisieren sich selbst.',
        body=r'''<h2>Version 0.24.0</h2>
<ul>
<li><b>Im Takt gespielt gilt nicht mehr wegen der Hardware als „zu spät“.</b> Solange dein Interface nicht abgeglichen ist, berücksichtigt die App die Latenz, die sein Treiber meldet. Die Bildschirme Stück und Rhythmus weisen darauf hin, dass der Abgleich noch fehlt. <a href="/aide/calage.html">Zeitabgleich</a></li>
<li><b>Eine konstante Verzögerung wird erkannt.</b> Kommen fast alle deine Noten um dieselbe Zeit zu spät, sagt dir das der Bildschirm Stück und schlägt den Abgleich vor: Wahrscheinlich liegt es daran, nicht an deinem Spiel.</li>
<li><b>Ein gerechterer Abgleich.</b> Er fällt nicht mehr unter die Latenz des Treibers, auch wenn du etwas vor den Klicks spielst. Frühere Abgleiche werden ebenfalls korrigiert: Deine Noten können als früher bewertet werden als bisher.</li>
<li><b>Ein im Treiberfenster geänderter Puffer</b> bekommt wieder den passenden Abgleich, ohne das Interface neu zu öffnen.</li>
</ul>

<h2>Version 0.23.0</h2>
<ul>
<li><b>Rhythmus üben.</b> Die Pfeile ↓ ↑, die Zeichen ⊓ V und die gedämpften Schläge x geschlagener Noten werden gelesen und mit den Akkordnamen auf der Tabulatur angezeigt, und geschlagene Akkorde werden bewertet. Der neue Bildschirm „Rhythmus üben“ zeigt das Muster groß: Du hörst es in deinem Tempo an, spielst es dann mit gedämpften Saiten, und jeder Pfeil wird grün, orange oder rot, je nachdem, ob der Schlag im Takt kommt. Das Stück braucht notierte Anschläge. <a href="/aide/rythme.html">Rhythmus üben</a></li>
<li><b>Die Runden der Schleife.</b> Jede Runde wird bewertet: „Runde 7 — 80 % (Runde 6: 70 %)“ während du spielst, eine Kurve der Runden in der Bilanz der Session und „Deine Schleifen“ Tag für Tag im Verlauf. <a href="/aide/attente-boucle.html">Wartemodus und Schleife</a> · <a href="/aide/progression.html">Dein Fortschritt</a></li>
<li><b>Schneller, wenn es sitzt.</b> Als Option steigt das Tempo nach zwei fehlerfreien Runden hintereinander, nie solange ein Fehler bleibt, und umso mehr, je besser du spielst. Die Erhöhung wird auf dem Bildschirm und von einer Stimme im Kopfhörer angesagt.</li>
<li><b>Stück anhören.</b> Unter den Einstellungen spielt die App das Stück so, wie es gespielt werden soll, im gewählten Tempo, auf Wunsch mit Metronom. Nichts wird bewertet. <a href="/aide/jouer.html#ecouter">Das Stück anhören</a></li>
<li><b>Beim Spielen.</b> Die Einstellung, mit der die App mit dir spielt, heißt jetzt „Mitspielen“: Bei 100 % klingt sie so laut wie deine Gitarre, bei 0 % schweigt sie. <kbd>Leertaste</kbd> pausiert und setzt fort. „Zurück zum Anfang“ (Taste <kbd>Pos1</kbd>) beginnt wieder am Anfang der Schleife oder des Stücks, mit Einzählen, und bietet an, die Zähler zurückzusetzen. Der Computer geht nicht mehr in den Ruhezustand, solange das Stück läuft. <a href="/aide/jouer.html">Ein Stück spielen</a></li>
<li><b>Die Bibliothek ordnen.</b> Schlagwörter („Blues“, „Lehrer“…) als Filter-Chips, darunter „Ohne Schlagwort“ für das, was noch nicht eingeordnet ist, und Sammlungen: nummerierte Listen in fester Reihenfolge, wie eine Gitarrenschule. Export und Import behalten sie. <a href="/aide/jouer.html#ranger">Ordnen: Schlagwörter und Sammlungen</a></li>
<li><b>Noten ohne Tabulatur.</b> Noten nur in klassischer Notation lassen sich importieren: Die Töne werden gelesen, und die App wählt Saiten und Bünde, unter Beachtung der notierten Fingersätze. <a href="/aide/pdf.html">PDF-Noten importieren</a></li>
<li><b>Behoben.</b> Die erste Note wird nicht mehr als gespielt gezählt, bevor du überhaupt etwas gespielt hast.</li>
</ul>'''),
    'index.html': MATERIEL,
    'materiel.html': MATERIEL,
    'accorder.html': dict(
        title='Gitarre stimmen' + T, fil='Erste Schritte › Gitarre stimmen', h1='Gitarre stimmen',
        chapo='Ein Nadel-Stimmgerät und eine Stimmungsprüfung beim Öffnen jedes Stücks.',
        body='''<p>Bildschirm <b>Stimmgerät</b>: Wähl die Stimmung (Standard, Drop D, einen Halbton tiefer, Drop C#…) und spiel dann jede leere Saite. Note, Abweichung in Cent und nächstliegende Saite werden angezeigt; die Nadel steht in der Mitte, wenn die Saite stimmt.</p>
<p>Beim Öffnen eines Stücks prüft die App die Stimmung, die es verlangt: Sie lässt dich die Saiten einzeln spielen, von der 6. bis zur 1. „Überspringen“ lässt diesen Schritt aus.</p>'''),
    'rythme.html': dict(
        title='Den Rhythmus üben' + T, fil='Spielen › Den Rhythmus üben', h1='Den Rhythmus üben',
        chapo='Für ein geschlagenes Stück: das Muster anhören, es mit abgedämpften Saiten spielen, bis jeder Anschlag im Timing sitzt, und es dann auf der Tabulatur spielen.',
        body='''<p>In geschlagenen Noten hat jeder Anschlag eine Richtung: ein Pfeil ↓ oder ↑ neben dem Akkord, oder die Zeichen ⊓ (abwärts) und V (aufwärts) über dem System. Ein x auf den Saiten bezeichnet einen gedämpften Anschlag: Die linke Hand liegt auf den Saiten, ohne zu drücken, und der Anschlag klickt ohne Ton. Die App zeigt diese Pfeile auf der Tabulatur, mit dem Akkordnamen.</p>
<h2>Das Stück braucht notierte Anschläge</h2>
<p>Die Rhythmusarbeit geht von den Anschlägen aus, die in den Noten stehen. Die Schaltfläche <b>„Rhythmus üben“</b> ist immer auf dem Bildschirm Stück, bleibt aber ausgegraut, solange das Stück keinen geschlagenen Anschlag enthält; ihr Tooltip sagt, warum. Eine Tabulatur mit Einzeltönen (Riff, Arpeggio, Melodie) oder ein Akkordschema ohne Pfeile ergibt kein Muster zum Üben.</p>
<p>So bekommst du ein geschlagenes Stück:</p>
<ul>
<li>importiere Noten mit den Pfeilen ↓ ↑ oder den Zeichen ⊓ V: eine Guitar-Pro-Datei oder ein PDF, das Claude liest (siehe <a href="/aide/pdf.html">PDF-Noten importieren</a>). Die Anschläge werden mit den Noten übernommen;</li>
<li>oder schreibe sie selbst im Editor, direkt nach dem Akkord: <code>{sd}</code> für ⊓ (abwärts), <code>{su}</code> für V (aufwärts), <code>{bd}</code> und <code>{bu}</code> für die Pfeile ↓ ↑, und <code>x</code> statt der Bünde für einen gedämpften Schlag, zum Beispiel <code>(x.4 x.5 x.6).8{sd}</code>.</li>
</ul>
<p>Der Bildschirm, der sich öffnet, nimmt das Muster der Stelle: das der Schleife, wenn sie aktiv ist, sonst die ersten geschlagenen Takte. Enthält die Schleife nur Einzeltöne, nimmt er ebenfalls die ersten geschlagenen Takte: Lege die Schleife auf eine geschlagene Stelle, um genau diese zu üben. Wiederholen sich zwei oder vier Takte, behält er einen Durchgang davon.</p>

<h2>1. Das Muster anhören</h2>
<p>Die Pfeile erscheinen groß, auf den gezählten Schlägen „1 & 2 &“. Stell das Tempo mit dem Schieberegler ein, ohne das Stück zu ändern, dann <b>„Muster anhören“</b>: Die Führungsgitarre spielt es in einer Schleife im Kopfhörer, mit dem Metronom, wenn es angehakt bleibt. Das Feld des gespielten Anschlags leuchtet auf.</p>

<h2>2. Abgedämpft spielen</h2>
<p><b>„Abgedämpft spielen“</b>: Nach einem Takt Vorzähler schlägst du das Muster mit der linken Hand auf den Saiten. Nur der Zeitpunkt jedes Anschlags zählt, nicht die Töne. Jeder Pfeil färbt sich bei seinem Anschlag:</p>
<table>
<tr><th>Farbe</th><th>Bedeutung</th></tr>
<tr><td>Grün</td><td>Im Timing, innerhalb der auf dem Bildschirm Stück gewählten Toleranz (80 ms bei Normal).</td></tr>
<tr><td>Orange</td><td>Etwas zu früh oder zu spät: bis zum Doppelten der Toleranz (80 bis 160 ms bei Normal). Man hört, dass es schleppt oder eilt.</td></tr>
<tr><td>Rot</td><td>Weit daneben, vergessen oder ein Anschlag zu viel.</td></tr>
</table>
<p>Nach jedem Durchgang zählt die App („7 von 8 Anschlägen im Timing“) und behält die letzten Durchgänge. Nach drei Durchgängen hintereinander ganz in Grün bietet sie <b>„Auf der Tabulatur spielen“</b> an. Ein anderes Tempo setzt die Zählung zurück.</p>

<h2>3. Auf der Tabulatur spielen</h2>
<p>Zurück auf dem Bildschirm Stück spielst du die Stelle richtig. Ein geschlagener Akkord ist richtig, wenn sein Anschlag im Timing liegt und die meisten seiner Saiten klingen; fehlen zu viele, ist es ein „unvollständiger Akkord“, und gehören die gehörten Töne zu einem anderen Akkord, ein „falscher Akkord“. Ein gedämpfter Anschlag hat keine Tonhöhe: Nur sein Anschlag wird bewertet.</p>
<div class="encadre"><span><b>Die Anschlagrichtung wird nicht geprüft.</b> Die Pfeile sagen, wie man spielt, aber die App hört nicht zuverlässig, ob ein Anschlag ab- oder aufwärts geht: Die Saiten eines geschlagenen Akkords setzen wenige Millisekunden versetzt ein, zu wenig, um es auf einer echten Gitarre zu entscheiden.</span></div>'''),
    'attente-boucle.html': dict(
        title='Wartemodus und Schleife' + T, fil='Spielen › Wartemodus und Schleife', h1='Wartemodus und Schleife',
        chapo='Zwei Werkzeuge, um eine schwierige Stelle zu lernen: Noten, die auf dich warten, und die Schleife.',
        body='''<h2>Der Wartemodus</h2>
<p>Die Noten laufen bis zur nächsten Note und halten dort an. Sie laufen weiter, sobald du sie richtig spielst. Eine falsche Note vor der richtigen zählt in der Auswertung: Das Ergebnis spiegelt deine Versuche wider, nicht nur die schließlich gefundene Note.</p>
<h2>Die Schleife</h2>
<p>Schalte „Schleife“ ein und wähl die Takte. Für eine feinere Schleife: <kbd>Umschalt</kbd> + Klick auf eine Note in den Noten, dann <kbd>Umschalt</kbd> + Klick auf eine andere. Die Schleife funktioniert auch im Wartemodus.</p>
<h2>Die Runden der Schleife</h2>
<p>Jeder vollständige Durchgang der Schleife, von ihrem Anfang bis zu ihrem Ende, ist eine <b>Runde</b>. Während du spielst, zeigt die obere Leiste die laufende und die vorige Runde, zum Beispiel „Runde 7 – 80 % (Runde 6: 70 %)“. Der Prozentsatz wird wie das Ergebnis der Session berechnet: richtige Noten geteilt durch bewertete Noten, überzählige Noten zählen als Fehler.</p>
<p>Eine abgebrochene Runde wird behalten, aber nicht in die Kurve aufgenommen: zurück zum Anfang, Klick in die Noten, Schleife oder Tempo mitten in der Runde geändert, Pause über 10 Sekunden. Eine kurze Pause mit der <kbd>Leertaste</kbd>, innerhalb von 10 Sekunden fortgesetzt, behält die Runde: Sie geht dort weiter, wo du aufgehört hast.</p>
<p>Im Wartemodus gelingt eine Runde, wenn jede Note beim ersten Versuch richtig ist: Eine falsche Note vor der richtigen bleibt ein Fehler der Runde, auch wenn die Noten am Ende weiterlaufen.</p>
<p>Am Ende der Session zeigt die Bilanz die Runden als kleine Kurve: ein Balken pro Runde, darüber das Ergebnis, darunter Nummer und Tempo. Unterbrochene Runden sind grau.</p>
<h2>Schneller, wenn es sitzt</h2>
<p>Die Option „Schneller, wenn es sitzt“ findest du in den Einstellungen, anfangs ausgeschaltet. Das Tempo steigt nach <b>2 Runden hintereinander ganz ohne Fehler</b>, nie solange noch ein Fehler bleibt. Die Erhöhung folgt deinem Erfolg: Je mehr deiner letzten 4 Runden bei diesem Tempo fehlerfrei sind, desto größer ist sie, von 2 bis 5 Punkten. Sie endet beim Tempo des Stücks (100 %).</p>
<p>Die Erhöhung wird gegen Ende der Runde angekündigt, auf dem Bildschirm („Die nächste Schleife wird schneller: 84 → 88“) und von einer Stimme im Kopfhörer („Schneller: 88“). Die nächste Runde beginnt im neuen Tempo. Hat Windows keine Stimme für die Sprache der App, ersetzt sie ein kurzes Signal aus zwei Tönen. Das Kästchen „Ansage per Stimme“ schaltet die Stimme aus.</p>
<p>„Zurück zum vorigen Tempo“ macht die letzte Erhöhung rückgängig. Nach <b>3 Runden hintereinander unter 60 %</b> geht die App von selbst auf das vorige Tempo zurück, nie unter das von dir gewählte. Wenn du das Tempo von Hand änderst, beginnt alles von vorn. Der kleine Einstellungsknopf neben der Option ändert die Zahl der fehlerfreien Runden, die größte Erhöhung und das Höchsttempo.</p>'''),
    'audio.html': dict(
        title='Audio einrichten' + T, fil='Erste Schritte › Audio einrichten', h1='Audio einrichten',
        chapo='Beim ersten Start unverzichtbar: Die App muss deine Gitarre hören und sie dir in den Kopfhörer zurückschicken. Die Einstellung bleibt danach erhalten, das Interface öffnet sich von selbst wieder.',
        body='''<ol class="pas">
<li><span><b>Öffne den Bildschirm Audio</b>, unten in der linken Spalte.</span></li>
<li><span><b>Wähl dein Interface</b>: Treibertyp ASIO, dann den Treiber deines Interface, zum Beispiel „Focusrite USB ASIO“, und „Übernehmen“. Eingang und Ausgang laufen über dasselbe Interface.</span></li>
<li><span><b>Wähl den Gitarreneingang</b> und dann erneut „Übernehmen“. Bei einem Scarlett Solo ist das „2 · Input 2“, anderswo oft Eingang 1. Spiel: Der Gitarrenpegel sollte sich bewegen.</span></li>
<li><span><b>Abtastrate und Puffer:</b> 48.000 Hz und 128 Samples. Bei Knacksern auf 256 gehen; ist alles sauber, verringert 64 die Verzögerung weiter.</span></li>
<li><span><b>Stell den Gain des Interface ein</b>, während du kräftig spielst: Seine Anzeige soll grün bleiben, nie rot. Schalte das „Direct Monitor“ des Interface aus, sonst hörst du dich doppelt.</span></li>
<li><span><b>Schalte das Mithören im Kopfhörer ein</b>: Deine Gitarre läuft durch die App, und durch Guitar Rig, falls es geladen ist, bevor sie im Kopfhörer ankommt.</span></li>
</ol>
<div class="encadre"><span><b>Die Falle der Kanalliste.</b> Sie zeigt die Kanäle des geöffneten Interface. Wähl das Interface, öffne es mit „Übernehmen“ und wähl erst dann den Kanal.</span></div>
<div class="encadre danger"><span><b>Vermeiden: „Windows Audio (Exclusive Mode)“.</b> Er hat auf dem Entwicklungs-PC Bluescreens verursacht. Bleib bei ASIO; ohne ASIO-Treiber des Herstellers kann ASIO4ALL aushelfen.</span></div>'''),
    'calage.html': dict(
        title='Zeitabgleich' + T, fil='Erste Schritte › Zeitabgleich', h1='Zeitabgleich',
        chapo='Zwischen dem Anschlag der Saite und dem Moment, in dem die App den Klang erhält, vergehen einige Millisekunden. Der Abgleich misst diese Verzögerung, damit deine Noten nicht zu Unrecht als „zu spät“ gelten.',
        body='''<ol class="pas">
<li><span><b>Bildschirm Audio, Zeitabgleich:</b> Klick auf „Jetzt abgleichen“.</span></li>
<li><span><b>Spiel auf jeden Klick</b> des Metronoms, die Saiten mit der Greifhand gedämpft: Ein einfaches „tschk“ genügt. Es gibt 4 Einzähl-Klicks, dann 16 gemessene Klicks.</span></li>
<li><span><b>Klick auf „Abgleich prüfen“</b> und spiel noch einmal auf die Klicks: Das Ergebnis sollte grün sein (mittlere Abweichung unter 20 ms).</span></li>
</ol>
<p>Der Abgleich gilt für eine Konfiguration: Interface, Abtastrate und Puffer. Wiederhol ihn, wenn sich eins davon ändert. Die App meldet, wenn er für das geöffnete Interface fehlt.</p>'''),
    'contributeur.html': dict(
        title='Feedback an den Entwickler' + T, fil='Weitere Funktionen › Feedback an den Entwickler', h1='Feedback an den Entwickler',
        chapo='Der Mitwirkendenmodus nimmt deine Sessions auf, damit der Entwickler sie genau nachspielen und die App verbessern kann.',
        body='''<p>Er ist <b>standardmäßig aus</b>. Schalte ihn im Bildschirm Audio ein, wenn du helfen willst, die Erkennung zu verbessern.</p>
<h2>Was aufgenommen wird</h2>
<ul>
<li>Nur die Gitarre, so wie die App sie hört, vor jedem Effekt. Kein Mikrofon.</li>
<li>Was die App Note für Note gehört und bewertet hat, und die Einstellungen der Session.</li>
<li>Die Datei des gespielten Stücks.</li>
</ul>
<h2>Deine Sessions übermitteln</h2>
<p><b>Von Hand:</b> Bildschirm Audio › Werkzeuge › „Für den Entwickler exportieren…“ legt eine ZIP-Datei auf deinem Desktop an, die du selbst weitergibst, wenn du möchtest, zum Beispiel als Anhang an einem Issue auf <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>
<p><b>Automatisch:</b> Wenn dir der Entwickler einen <b>Mitwirkenden-Code</b> gegeben hat, füg ihn unter Bildschirm Audio › Werkzeuge › „Mitwirkenden-Code“ ein, klick auf „Speichern“ und dann „Testen“, und kreuz „Meine Sessions automatisch an den Entwickler senden“ an. Um einen Code zu bekommen (kostenlos), schreib an <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> und sag in ein paar Worten, wie gut du spielst, was du spielst und welches Material du hast.</p>
<ul>
<li>Jede Session geht ein paar Sekunden nach ihrem Ende von selbst los, nie während du spielst. Ohne Verbindung geht sie später.</li>
<li>Der Code liegt in der Windows-Anmeldeinformationsverwaltung, nicht in einer Datei.</li>
<li>Das Fenster zeigt, wie viele Sessions gesendet wurden und wie viele warten.</li>
<li>Zum Beenden: Option abwählen oder den Code „Vergessen“. Was gesendet wird und wie du es löschen lassen kannst: siehe <a href="/confidentialite.html">Datenschutzerklärung</a>.</li>
</ul>'''),
    'depannage.html': dict(
        title='Bei Problemen' + T, fil='Fehlerbehebung › Bei Problemen', h1='Bei Problemen',
        chapo='Die häufigsten Probleme und was zu tun ist.',
        body='''<table>
<tr><th>Problem</th><th>Was tun</th></tr>
<tr><td>Kein Ton im Kopfhörer</td><td>Bildschirm Audio: Ist das Interface geöffnet („Übernehmen“)? Ist das Mithören im Kopfhörer an? Ist die Kopfhörerlautstärke am Interface aufgedreht?</td></tr>
<tr><td>Der Gitarrenpegel bewegt sich nicht</td><td>Falscher Kanal: Wähl den anderen Eingang und dann „Übernehmen“.</td></tr>
<tr><td>Knackser</td><td>Erhöh den Puffer auf 256 Samples und mach dann den Zeitabgleich neu.</td></tr>
<tr><td>Richtige Noten als zu spät gewertet</td><td>Der Zeitabgleich fehlt oder passt nicht mehr zur Konfiguration: Mach ihn neu.</td></tr>
<tr><td>Die App schließt sich nicht</td><td>Ein Plugin oder Treiber reagiert nicht mehr; sie schließt sich nach 10 Sekunden von selbst.</td></tr>
</table>
<p>Ein Problem bleibt? Eröffne ein Issue auf <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>'''),
    'desinstaller.html': dict(
        title='Deinstallieren' + T, fil='Fehlerbehebung › Deinstallieren', h1='Deinstallieren',
        chapo='Wie jede Windows-App.',
        body='''<p><b>Einstellungen → Apps → Installierte Apps</b>, „Guitar Teacher“, dann „Deinstallieren“. Die App, ihre Verknüpfungen und ihre Updates werden entfernt.</p>
<p>Deine Sessions, deine Bibliothek und deine Einstellungen bleiben in <code>%APPDATA%\\GuitarTeacher</code>, für eine spätere Neuinstallation. Lösch diesen Ordner, um alles zu entfernen. Eventuelle API-Schlüssel liegen in der Windows-Anmeldeinformationsverwaltung („GuitarTeacher/…“): Entferne sie vor dem Deinstallieren im Bildschirm „KI-Modell“ oder in der Anmeldeinformationsverwaltung.</p>'''),
    'enregistrer.html': dict(
        title='Eine Idee aufnehmen' + T, fil='Weitere Funktionen › Eine Idee aufnehmen', h1='Eine Idee aufnehmen',
        chapo='Spiel eine Idee zum Metronom: Die App schreibt sie als Tabulatur, die du danach im Editor korrigierst.',
        body='''<ol class="pas">
<li><span><b>Bildschirm Aufnehmen:</b> Wähl Tempo und Taktart und starte dann die Aufnahme.</span></li>
<li><span><b>Spiel</b> zum Metronom und stopp dann.</span></li>
<li><span><b>Der Entwurf öffnet sich im Editor:</b> links der Text der Tabulatur, rechts ihre Darstellung. Korrigier die Noten, dann „Dieses Stück spielen“.</span></li>
</ol>'''),
    'fautes.html': dict(
        title='Die Fehler lesen' + T, fil='Spielen › Die Fehler lesen', h1='Die Fehler lesen',
        chapo='Jede gespielte Note wird in Noten und Tabulatur eingekreist: grün, wenn sie richtig ist, korallrot, wenn sie falsch ist, grau, wenn sie ausgelassen wurde.',
        body='''<table>
<tr><th>Bewertung</th><th>Bedeutung</th></tr>
<tr><td>Richtig</td><td>Die richtige Note, im Takt.</td></tr>
<tr><td>Falsch</td><td>Eine andere Note als die notierte.</td></tr>
<tr><td>Nicht im Takt</td><td>Die richtige Note, aber zu früh oder zu spät. Ein Punkt unter der Note zeigt die Abweichung, ab 40 ms in Millisekunden.</td></tr>
<tr><td>Ausgelassen</td><td>Eine notierte Note, die nicht gehört wurde.</td></tr>
<tr><td>Zu viel</td><td>Eine gehörte Note, die nicht notiert war.</td></tr>
<tr><td>Unvollständiger Akkord</td><td>Eine Saite des Akkords hat nicht geklungen: Sie erscheint gestrichelt.</td></tr>
</table>
<p>Die App prüft nicht, auf welcher Saite die Note gespielt wird: Dieselbe Note an einer anderen Stelle des Griffbretts ist richtig.</p>
<h2>Geschlagene Akkorde</h2>
<p>Ein geschlagener Akkord (Pfeile ↓ ↑ oder Anschläge ⊓ V in den Noten) ist richtig, wenn sein Anschlag im Timing liegt und die meisten seiner Saiten klingen: Eine verfehlte Saite ist kein Fehler. „Falscher Akkord“: Die gehörten Töne sind nicht die des Akkords. Ein gedämpfter Anschlag (x) hat keine Tonhöhe: Nur sein Anschlag wird bewertet, und „gedämpfter Anschlag vergessen“ sagt, dass er nicht gehört wurde. Die Anschlagrichtung wird gezeigt, nicht geprüft. Für den Rhythmus allein siehe <a href="rythme.html">Den Rhythmus üben</a>.</p>'''),
    'installer.html': dict(
        title='Installieren' + T, fil='Erste Schritte › Installieren', h1='Installieren',
        chapo='Die Installation erfolgt in deinem Windows-Profil, ohne Administratorrechte, in wenigen Sekunden.',
        body='''<ol class="pas">
<li><span><b>Lade</b> <code>GuitarTeacher-win-Setup.exe</code> von der <a href="/#telecharger">Startseite</a> herunter.</span></li>
<li><span><b>Starte die Datei.</b> Zeigt Windows „Der Computer wurde durch Windows geschützt“, klick auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“. Mit Microsoft Edge: siehe <a href="#edge">weiter unten</a>.</span></li>
<li><span><b>Das war's:</b> Die App installiert sich in <code>%LOCALAPPDATA%\\GuitarTeacher</code>, legt eine Verknüpfung auf dem Desktop und im Startmenü an und startet.</span></li>
</ol>
<!-- EDGE:BEGIN (Microsoft-Edge-Beschriftungen auf Deutsch: nicht am Bildschirm geprüft; entfernen, sobald das Installationsprogramm signiert ist) -->
<h2 id="edge">Mit Microsoft Edge herunterladen</h2>
<p>Edge kann das Installationsprogramm als seltene oder sogar gefährliche Datei darstellen und anbieten, sie zu löschen. Das liegt daran, dass es nicht signiert ist („Herausgeber: Unbekannt“) und neu ist, also selten heruntergeladen wird. Es stammt wirklich von dieser Website, und sein Code ist öffentlich auf <a href="https://github.com/fcourtaud/guitar-teacher">GitHub</a>.</p>
<ol class="pas">
<li><span><b>Der Downloadbereich zeigt</b> „GuitarTeacher-win-Setup.exe wird nicht häufig heruntergeladen. Stellen Sie sicher, dass Sie GuitarTeacher-win-Setup.exe vertrauen, bevor Sie die Datei öffnen.“</span></li>
<li><span><b>Behalte die Datei:</b> Fahr mit der Maus über den Download, klick auf „…“ (neben dem Papierkorb) und dann auf „Beibehalten“. Klick nicht auf „Löschen“.</span></li>
<li><span><b>Ein Fenster öffnet sich:</b> Es fragt, ob du GuitarTeacher-win-Setup.exe vertraust, zeigt „Herausgeber: Unbekannt“ und bietet „Abbrechen“ und „Löschen“ an.</span></li>
<li><span><b>Klick auf den kleinen Pfeil ⌄ der Schaltfläche „Löschen“</b> und dann auf „Trotzdem beibehalten“. Achtung: Die große blaue Schaltfläche „Löschen“ entfernt die Datei; nur der Pfeil führt zu „Trotzdem beibehalten“.</span></li>
<li><span><b>Starte die Datei.</b> Zeigt Windows „Der Computer wurde durch Windows geschützt“: „Weitere Informationen“, dann „Trotzdem ausführen“.</span></li>
</ol>
<p>Diese Warnungen betreffen nur die erste Installation: Automatische Updates laufen nicht über den Browser.</p>
<!-- EDGE:END -->
<h2>Erster Start</h2>
<p>Die App ermittelt die Audiogeräte, was einige Sekunden dauern kann. Sie legt die mitgelieferten Übungen in ihre Bibliothek, dazu die Gitarrenklänge, mit denen sie die Noten spielt.</p>
<p>Ein Hinweis erklärt, was die App ins Internet sendet: nur die Frage „Gibt es eine neuere Version?“. Du kannst diese Prüfung sofort oder später abschalten. Siehe <a href="mises-a-jour.html">Updates</a> und die <a href="/confidentialite.html">Datenschutzerklärung</a>.</p>
<p>Zwischen den Bildschirmen wechselst du über die linke Spalte: Bibliothek, Stück, Stimmgerät, Verlauf, Aufnehmen, Editor und unten Audio. „Hilfe“ (oder <kbd>F1</kbd>) öffnet die Hilfeseite des angezeigten Bildschirms.</p>'''),
    'jouer.html': dict(
        title='Ein Stück spielen' + T, fil='Spielen › Ein Stück spielen', h1='Ein Stück spielen',
        chapo='Der Bildschirm Stück bereitet die Session vor; „Spielen“ wechselt ins Vollbild, nur mit dem, was zu spielen ist.',
        body='''<h2>Ein Stück öffnen</h2>
<p>Bildschirm <b>Bibliothek</b>, dann „Spielen“ beim Stück. „Stück hinzufügen…“ nimmt Guitar-Pro-Dateien (<code>.gp</code>, <code>.gp3</code> bis <code>.gp5</code>, <code>.gpx</code>), alphaTex (<code>.tex</code>) und MusicXML an. Die mitgelieferten Übungen sind ab dem ersten Start da.</p>
<h2 id="bibliotheque">Deine Bibliothek: löschen, exportieren, importieren</h2>
<p>Jede Karte der Bibliothek hat ein Menü <b>„…“</b> (oder einen Rechtsklick): <i>Löschen…</i>, <i>Exportieren…</i> und <i>Datei anzeigen</i>. Für mehrere Stücke auf einmal: „Auswählen“ oben auf dem Bildschirm, dann die Karten ankreuzen („Ganze Seite“ kreuzt die angezeigte Seite an), dann „Exportieren (N)“ oder „Löschen (N)“.</p>
<p><b>Löschen</b> nimmt das Stück mit seinem Verlauf aus der Bibliothek: seine Sessions, seine Fehler pro Takt, die Stelle, an der du aufgehört hast, und den dafür gemerkten Sound. Die App fragt nach einer Bestätigung und sagt, wie viele Sessions gelöscht werden. Die Datei selbst bleibt auf deiner Festplatte: Fügst du sie erneut hinzu, ist das Stück wieder da, ohne Verlauf.</p>
<p><b>Exportieren</b> schreibt ein Zip (<code>GuitarTeacher-Bibliothek-&lt;Datum&gt;.zip</code>) an den Ort deiner Wahl. Es enthält die Tabulaturdateien unverändert und eine kurze Beschreibung (Titel, Künstler, Stimmung, Tempo, Kapo). Nichts Persönliches steht darin: weder dein Verlauf noch deine Einstellungen noch die Pfade deines PCs. Ein Stück, dessen Datei verschwunden ist, wird gemeldet und ausgelassen.</p>
<p><b>Importieren…</b> öffnet ein von Guitar Teacher exportiertes Zip oder einfach ein Zip mit Tabulaturen. Die Liste der Stücke zeigt Titel, Künstler, Stimmung und Format: Kreuze die gewünschten an („Alle ankreuzen“, „Alle abwählen“). Stücke, die <i>schon in deiner Bibliothek</i> sind (gleicher Titel und gleicher Künstler oder gleiche Datei), werden markiert und abgewählt; eine unlesbare Datei wird mit dem Grund gemeldet und kann nicht angekreuzt werden. Importierte Stücke werden nach <code>%APPDATA%\\GuitarTeacher\\partitions\\importes\\</code> kopiert.</p>
<p>Zur Sicherheit wird ein Zip ganz abgelehnt, wenn es einen Pfad enthält, der seinen Ordner verlassen würde, mehr als 200 Dateien oder entpackt mehr als 100 MB. Nur Tabulaturen werden gelesen; die anderen Dateien werden ausgelassen.</p>
<div class="encadre"><span><b>Eine Tabulatur weiterzugeben</b> liegt in deiner Verantwortung: Je nach Stück erlauben die Rechte nicht unbedingt, sie zu verbreiten. Tausche am besten eigene Transkriptionen, Übungen oder lizenzfreie Stücke.</span></div>
<h2 id="ranger">Ordnen: Schlagwörter und Sammlungen</h2>
<p><b>Schlagwörter</b> fassen Stücke frei zusammen: „Blues“, „Lehrer“, „zum Üben“… Ein Stück kann mehrere haben. Menü „…“ einer Karte, <i>Schlagwörter…</i>: Tippe ein Schlagwort (die App schlägt die vorhandenen vor) oder klicke auf ein schon verwendetes. Im Modus „Auswählen“ verschlagwortet „Verschlagworten (N)“ alle angehakten Stücke auf einmal. „Blues“ und „blues“ sind dasselbe Schlagwort.</p>
<p>Die Schlagwörter erscheinen als Pillen über den Karten. Ein Klick auf eine Pille zeigt nur ihre Stücke; bei mehreren Pillen muss ein Stück alle haben. „Alle“ hebt den Filter auf; „Ohne Schlagwort“ zeigt nur die Stücke, die keines haben. Die Suche findet auch Schlagwörter, und die App merkt sich den Filter von einem Start zum nächsten.</p>
<p><b>Eine Sammlung</b> hält ihre Stücke in einer Reihenfolge, wie ein Lehrbuch mit den Nummern 1 bis 24. Menü „…“ einer Karte, <i>Zu einer Sammlung hinzufügen…</i> (oder „In Sammlung (N)“ im Modus „Auswählen“): Wähle eine Sammlung oder gib den Namen einer neuen ein. Die Liste links neben den Pillen zeigt eine Sammlung: ihre Stücke nummeriert, in ihrer Reihenfolge, und wie viele sicher sitzen. In einer Sammlung bietet das Menü „…“ <i>Nach oben</i>, <i>Nach unten</i> und <i>Aus der Sammlung nehmen</i>. Ein Stück kann in mehreren Sammlungen sein.</p>
<p>„Verwalten…“ benennt ein Schlagwort oder eine Sammlung um oder löscht sie; Löschen verlangt einen zweiten Klick und löscht nie ein Stück. „Sammlung exportieren“ legt die ganze Sammlung in eine ZIP-Datei: Schlagwörter und die Reihenfolge der Sammlungen reisen mit dem Export, und ein Import stellt sie wieder her, auch für ein Stück, das schon in deiner Bibliothek ist.</p>
<h2>Die Session vorbereiten</h2>
<table>
<tr><th>Einstellung</th><th>Wirkung</th></tr>
<tr><td>Tempo</td><td>Von 40 bis 150 % des notierten Tempos.</td></tr>
<tr><td>Genauigkeit</td><td>Anfänger (±120 ms, ±45 Cent), Normal oder Streng: die erlaubte Abweichung bei Rhythmus und Tonhöhe.</td></tr>
<tr><td>Wartemodus</td><td>Die Noten halten bei jeder Note an, bis die richtige gespielt wird.</td></tr>
<tr><td>Schleife</td><td>Spielt eine Stelle erneut. Siehe <a href="attente-boucle.html">Wartemodus und Schleife</a>.</td></tr>
<tr><td>Metronom, Einzähler</td><td>Klicks im Kopfhörer und ein Takt Einzähler vor dem Start.</td></tr>
<tr><td>Mitspielen</td><td>Die App spielt das Stück mit dir, im Kopfhörer. Ihre Lautstärke: bei 100 % so laut wie deine Gitarre (die App misst deine Anschläge); jede Stufe von 25 % nimmt 10 dB weg; bei 0 % aus.</td></tr>
<tr><td>Ohne Kapodaster</td><td>Für ein Stück mit Kapodaster, ohne gespielt: Die erwarteten Noten werden entsprechend tiefer.</td></tr>
</table>
<h2 id="ecouter">Das Stück anhören</h2>
<p>„Stück anhören“, unter den Einstellungen, lässt die App das Stück so spielen, wie es gespielt werden soll, von deiner Stelle bis zum Ende, im gewählten Tempo. Nichts wird bewertet: kein Wartemodus, keine Schleife, kein Einzählen, keine Session. Kreuze „mit Metronom“ an, um die Klicks mitzuhören. „Anhören beenden“, „Spielen“ oder ein anderer Bildschirm beendet es, und der Cursor kehrt dorthin zurück, wo das Anhören begann. Die Lautstärke ist die von „Mitspielen“.</p>
<h2>Beim Spielen</h2>
<p>„Spielen“ wechselt ins Vollbild: Noten und Tabulatur laufen mit, das Griffbrett zeigt die zu spielende Note oder den Akkord („Jetzt“) und den nächsten („Danach“), und unten erscheinen die letzten Bewertungen.</p>
<p><kbd>Leertaste</kbd> pausiert und spielt dann dort weiter, wo das Stück angehalten hat, ohne Einzählen; sie wirkt auch beim Anhören, im Vollbild oder nicht, aber nicht, während du in ein Feld schreibst. <kbd>M</kbd> blendet das Griffbrett ein oder aus, <kbd>Esc</kbd> führt zurück zum Bildschirm Stück, wo „Was die App gehört hat“ die Session zusammenfasst.</p>
<p><kbd>Pos1</kbd> oder die Schaltfläche „Zurück zum Anfang“ springt an den Anfang der Schleife oder, ohne Schleife, des Stücks; lief das Stück, startet es neu, mit Einzählen, falls eingeschaltet. Wurden schon Noten gespielt, fragt die App: „Von vorn anfangen“ setzt Punktzahl und Zähler auf null (der gespielte Teil bleibt in deinem Verlauf), „Statistik behalten“ springt an den Anfang, ohne etwas zu löschen.</p>
<p>Solange das Stück läuft, Einzählen und Anhören eingeschlossen, geht der Computer nicht in den Ruhezustand und der Bildschirm bleibt an. In der Pause ist der Ruhezustand wieder erlaubt. Ein Wechsel des Bildschirms pausiert das Stück.</p>'''),
    'mises-a-jour.html': dict(
        title='Updates' + T, fil='Fehlerbehebung › Updates', h1='Updates',
        chapo='Die App aktualisiert sich selbst, ohne Administratorrechte, und zwingt dich nie zu einem Neustart, während du spielst.',
        body='''<ul>
<li><b>Beim Start</b> fragt die App beim Server <code>guitar-teacher.cheapbutsmart.com</code>, ob es eine neuere Version gibt. Wenn ja, installiert sie sie vor dem Öffnen; die Frage verzögert sie nie um mehr als 5 Sekunden, und ohne Netz öffnet sie sich normal.</li>
<li><b>Während einer Session</b> fragt sie stündlich erneut. Eine neue Version lässt unten in der linken Spalte eine Schaltfläche „Update X.Y.Z“ erscheinen: Sie wird installiert, wenn du darauf klickst, nie von selbst.</li>
<li>Updates laden nur die Unterschiede herunter: meist ein paar hundert KB.</li>
<li><b>Nach einem Update</b> bietet ein Banner einmal „Neuigkeiten ansehen“ an: Es öffnet die Seite <a href="/aide/nouveautes.html">Neuigkeiten</a>, die sagt, was sich geändert hat.</li>
</ul>
<h2>Die Prüfung abschalten</h2>
<p>Klick oben links auf das Logo und schalte „Nach Updates suchen“ aus. Die App sendet dann gar nichts mehr. Eine neue Version kannst du jederzeit auf der Website herunterladen.</p>
<p>Die installierte Version steht unten in der linken Spalte.</p>'''),
    'pdf.html': dict(
        title='PDF-Noten importieren' + T, fil='Weitere Funktionen › PDF-Noten importieren', h1='PDF-Noten importieren',
        chapo='PDF-Noten oder ein Foto können von einem KI-Modell in eine spielbare Tabulatur übertragen werden, mit deinem eigenen Schlüssel.',
        body='''<h2>Mit der Schaltfläche „Umwandeln“ im Editor</h2>
<ol class="pas">
<li><span><b>Editor → „KI-Modell“:</b> Wähl den Dienst (die Anthropic-API oder einen OpenAI-kompatiblen Router mit seiner Adresse), füg deinen API-Schlüssel ein und „Speichern“. „Verbindung testen“ prüft den Schlüssel kostenlos.</span></li>
<li><span><b>Editor → „PDF wählen…“</b> und dann „Umwandeln“. Eine dichte Seite dauert ein bis zwei Minuten.</span></li>
<li><span><b>Vergleich</b> die Darstellung Takt für Takt mit dem Original, korrigier den Text und dann „Dieses Stück spielen“.</span></li>
</ol>
<div class="encadre"><span><b>Dein Schlüssel bleibt bei dir.</b> Er liegt in der Windows-Anmeldeinformationsverwaltung, nie in einer Datei der App. Die Noten werden nur an den gewählten Dienst gesendet, wenn du auf „Umwandeln“ klickst, und jede Umwandlung wird dir von diesem Dienst berechnet.</span></div>
<h2>Noten ohne Tabulatur</h2>
<p>Noten nur in klassischer Notation (zum Beispiel eine Schule für klassische Gitarre) werden ebenfalls angenommen. Das Modell liest die Noten; die App wählt selbst Saite und Bund jeder Note: zuerst erste Lage und leere Saiten, unter Beachtung der Finger, der eingekreisten Saiten und der „Lage 5“-Kästen in den Noten.</p>
<ul>
<li><b>Nur eine Stimme:</b> Bass und Melodie werden zusammengeführt; ein Bass, der unter der Melodie liegt, klingt frei weiter.</li>
<li><b>Prüfe den Fingersatz</b> im Editor: Er wird berechnet, nicht gelesen. Ändere eine Note, wenn dein Lehrer sie anders spielt.</li>
<li><b>Bleistiftnotizen werden ignoriert</b>, außer eingekreisten Saitennummern.</li>
<li><b>Nicht wörtlich übernommen:</b> D.C. al Fine und Coda (die Takte stehen in Spielreihenfolge), Swing (gerade Achtel), angeschlagene „x“-Noten (Pausen), die zweite Gitarre eines Duetts.</li>
</ul>
<h2>Mit Claude Desktop</h2>
<p>Die App ist auch ein lokaler MCP-Server: Claude Desktop kann mit deinem Claude-Konto Noten lesen, sie in den Editor schreiben, die Darstellung mit dem Original vergleichen und das Stück in der Bibliothek ablegen, ohne API-Schlüssel. Wie du es verbindest, steht unter <a href="/aide/claude.html">Mit Claude Desktop arbeiten</a>.</p>'''),
        'claude.html': dict(
        title='Mit Claude Desktop arbeiten' + T, fil='Weitere Funktionen › Mit Claude Desktop arbeiten', h1='Mit Claude Desktop arbeiten',
        chapo='Mit deinem Claude-Konto überträgt Claude Desktop deine Noten, korrigiert deine Tabulaturen und bereitet die Stellen zum Üben vor, direkt in der App.',
        body=r'''<h2>Was Claude mit der App machen kann</h2>
<ul>
<li><b>Ein PDF-Notenblatt oder ein Foto</b> in eine spielbare Tabulatur übertragen: Claude liest die Noten Seite für Seite, schreibt sie in den Editor, vergleicht die Darstellung mit dem Original und legt das Stück in deiner Bibliothek ab. Kein API-Schlüssel: Dein Claude-Konto erledigt die Arbeit.</li>
<li><b>Eine Tabulatur korrigieren,</b> die im Editor geöffnet ist: eine Note, einen Takt, die Stimmung, das Tempo, den Kapodaster, die Akkorddiagramme. Jede Änderung erscheint sofort und lässt sich mit „Rückgängig“ zurücknehmen.</li>
<li><b>Eine Tabulatur schreiben,</b> die du beschreibst („ein Riff in e-Moll, vier Takte, Viertel = 90“).</li>
<li><b>Eine Stelle zum Üben vorbereiten</b> im Bildschirm Stück: die Schleife über die richtigen Takte, im richtigen Tempo.</li>
</ul>

<h2>Was du brauchst</h2>
<ul>
<li><b>Claude Desktop</b>, die Desktop-App von Claude für Windows (<a href="https://claude.ai/download">claude.ai/download</a>), und dein Claude-Konto. Der Austausch mit Guitar Teacher zählt wie jedes Gespräch zu deinem Claude-Tarif.</li>
<li><b>Guitar Teacher installiert</b> auf demselben PC.</li>
</ul>

<h2>Claude Desktop einmalig verbinden</h2>
<ol class="pas">
<li><span><b>Finde den Pfad der App.</b> Gib im Explorer <code>%LOCALAPPDATA%\GuitarTeacher\current</code> in die Adressleiste ein. Umschalt + Rechtsklick auf <code>GuitarTeacher.App.exe</code>, dann „Als Pfad kopieren“. Meist ist es <code>C:\Users\<i>dein Name</i>\AppData\Local\GuitarTeacher\current\GuitarTeacher.App.exe</code>. Dieser Pfad ändert sich bei Updates nicht.</span></li>
<li><span><b>Öffne die Konfiguration von Claude Desktop:</b> Menü ☰ (oder dein Name) → <b>Einstellungen</b> → <b>Entwickler</b> → <b>Konfiguration bearbeiten</b> (auf Englisch: Settings → Developer → Edit Config). Der Explorer öffnet sich bei der Datei <code>claude_desktop_config.json</code>: Öffne sie mit dem Editor (Notepad).</span></li>
<li><span><b>Füge den Server von Guitar Teacher hinzu.</b> Ist die Datei leer oder enthält sie nur <code>{}</code>, ersetze alles durch den Block unten, mit deinem Pfad. In dieser Datei wird jedes <code>\</code> als <code>\\</code> geschrieben.</span></li>
</ol>
<pre><code>{
  "mcpServers": {
    "guitar-teacher": {
      "command": "C:\\Users\\<i>dein Name</i>\\AppData\\Local\\GuitarTeacher\\current\\GuitarTeacher.App.exe",
      "args": ["--mcp-stdio"]
    }
  }
}</code></pre>
<p>Enthält die Datei schon andere Einstellungen, behalte sie: Füge nur den Teil <code>"mcpServers": { … }</code> innerhalb der äußeren geschweiften Klammern hinzu, durch ein Komma vom Rest getrennt. Gibt es schon einen Abschnitt <code>"mcpServers"</code>, füge <code>"guitar-teacher": { … }</code> darin hinzu, neben den anderen Servern.</p>
<ol class="pas" style="counter-reset:pas 3">
<li><span><b>Speichere die Datei</b> und <b>beende Claude Desktop vollständig</b>: Rechtsklick auf sein Symbol neben der Uhr → <b>Beenden</b>. Das Fenster zu schließen reicht nicht.</span></li>
<li><span><b>Starte Claude Desktop neu</b> und öffne ein neues Gespräch. Unter den Werkzeugen und Konnektoren des Gesprächs (Symbol unter dem Eingabefeld) erscheint <b>guitar-teacher</b>, mit seinen Werkzeugen: Noten lesen, Takte schreiben, Schleife setzen…</span></li>
</ol>
<div class="encadre"><span><b>Guitar Teacher muss vorher nicht laufen:</b> Ist die App nicht geöffnet, startet Claude sie und wartet bis zu 45 Sekunden, bis sie bereit ist. Lass sie offen: In ihren Bildschirmen siehst du, was Claude tut.</span></div>

<h2>Ein paar Anfragen für den Anfang</h2>
<ul>
<li>„Übertrage die Noten <code>C:\Users\…\Documents\Blues in A.pdf</code> in eine Tabulatur und füge sie meiner Bibliothek hinzu.“</li>
<li>„In der offenen Tabulatur sollte Takt 7 mit einem A auf der leeren 5. Saite beginnen. Korrigiere das.“</li>
<li>„Stell das Stück auf Drop D und das Tempo auf 80.“</li>
<li>„Ich will die Takte 12 bis 14 bei 70 % üben.“</li>
<li>„Schreib mir eine Übung über vier Takte in Achteln auf der a-Moll-Pentatonik, in der 5. Lage.“</li>
</ul>
<p>Für eine Übertragung liefert die App auch eine fertige Methode, <b>importer_pdf</b>: Je nach Version von Claude Desktop findest du sie im Menü <b>+</b> des Eingabefelds unter <b>guitar-teacher</b>. Sonst genügt eine Anfrage wie die erste oben.</p>

<h2>Wie Claude Noten überträgt</h2>
<ol class="pas">
<li><span>Claude liest die erste Seite und legt eine leere Tabulatur mit Titel, Tempo, Taktart und Stimmung an.</span></li>
<li><span>Claude schreibt die Takte in Paketen von vier bis acht und zeigt dann die Darstellung, um sie mit dem Original zu vergleichen und Abweichungen zu korrigieren.</span></li>
<li><span>Claude prüft das Ganze, speichert die Datei und <b>soll dich um Erlaubnis fragen</b>, bevor das Stück in die Bibliothek kommt. Es öffnet sich dann im Bildschirm Stück, bereit zum Spielen.</span></li>
</ol>
<p><b>Noten ohne Tabulatur</b> (nur klassische Notation): Claude liest die Noten, und die App wählt Saite und Bund jeder Note, zuerst in der ersten Lage und unter Beachtung der angegebenen Finger und Saiten. Das Ergebnis hat nur eine Stimme: Prüfe den Fingersatz im Editor.</p>
<p>Ein dichtes Notenblatt mit mehreren Seiten kann mehrere Durchgänge brauchen. Prüfe das Ergebnis immer im Editor: Eine Übertragung kann Fehler enthalten, und die App würde sie dann als Spielfehler melden.</p>

<h2>Was Claude sieht und was es ändern kann</h2>
<ul>
<li>Claude sieht die im Editor geöffnete Tabulatur, das Stück und die Schleife im Bildschirm Stück sowie die PDFs oder Bilder auf der Festplatte, deren Pfad es bekommt. Es hat keinen Zugriff auf deinen Spielverlauf oder den Rest deines PCs.</li>
<li>Alle Änderungen laufen über den Editor: Du siehst sie, und „Rückgängig“ nimmt sie zurück. Eine Tabulatur, die Claude anlegt, wird sofort im Notenordner der App gespeichert; spätere Änderungen werden erst beim Speichern geschrieben.</li>
<li>Der Server der App lauscht nur auf deinem PC (<code>127.0.0.1</code>) und lehnt Anfragen von Webseiten ab.</li>
<li>Die gelesenen Seiten und eure Gespräche laufen über dein Claude-Konto, nach den Bedingungen von Anthropic.</li>
</ul>

<h2>Wenn es nicht klappt</h2>
<ul>
<li><b>guitar-teacher erscheint nicht in Claude Desktop:</b> Meist enthält die Konfigurationsdatei einen Fehler (ein Komma zu viel oder zu wenig, ein nicht verdoppeltes <code>\</code>) oder Claude Desktop wurde nicht vollständig beendet. Öffne die Datei erneut über <b>Konfiguration bearbeiten</b>, um sicher die richtige zu korrigieren: Claude Desktop aus dem Microsoft Store legt seine Konfiguration nicht am selben Ort ab wie die heruntergeladene Version.</li>
<li><b>Claude sagt, Guitar Teacher antworte nicht:</b> Die App hängt vielleicht oder wurde während des Gesprächs geschlossen. Starte sie neu und frag noch einmal.</li>
<li><b>Port schon belegt:</b> Die Kopfzeile des Editors zeigt es an. Ein anderes Programm nutzt den Port 7337; schließe es oder starte den PC neu.</li>
<li><b>Protokolle:</b> Claude Desktop legt sie im Ordner <code>logs</code> neben seiner Konfigurationsdatei ab (<code>mcp-server-guitar-teacher.log</code>). Häng sie an, wenn du ein Problem meldest.</li>
<li><b>Ein Update von Guitar Teacher installiert sich nicht:</b> Beende Claude Desktop vollständig, weil es Dateien der App offen halten kann, und starte Guitar Teacher neu.</li>
</ul>

<h2>Mit Claude Code</h2>
<p>Wenn du Claude Code nutzt, genügt ein Befehl, während Guitar Teacher läuft:</p>
<pre><code>claude mcp add --transport http --scope user guitar-teacher http://127.0.0.1:7337/mcp</code></pre>
<p>In Claude Code zeigt <code>/mcp</code> den Zustand der Verbindung.</p>'''),
    'progression.html': dict(
        title='Dein Fortschritt' + T, fil='Spielen › Dein Fortschritt', h1='Dein Fortschritt',
        chapo='Jede Session bleibt auf deinem PC: Ergebnis, Tempo, Dauer und hartnäckige Stellen.',
        body='''<p>Der Bildschirm <b>Verlauf</b> zeigt deinen Fortschritt pro Stück: Ergebnis und Tempo Session für Session, die Stellen, die immer wieder in den Fehlern auftauchen, und die Details jeder Session. Pausen zählen nicht zur Spielzeit.</p>
<p>Diese Daten bleiben in <code>%APPDATA%\\GuitarTeacher</code>: Sie werden nirgendwohin gesendet.</p>
<h2>Deine Schleifen, Tag für Tag</h2>
<p>Die Runden jeder Schleife werden mit ihrer Session gespeichert. Im Bildschirm Verlauf zeigt „Deine Schleifen“ für die am Stück geübten Schleifen den Durchschnitt der vollständigen Runden Tag für Tag, mit der Zahl der Runden und dem Tempo, und die Veränderung seit dem ersten Tag. Die Details jeder Session nennen auch das Ergebnis ihrer Runden.</p>
<p>Wenn du ein Stück aus der Bibliothek löschst, werden auch seine Runden gelöscht. Der Export der Bibliothek nimmt sie nicht mit.</p>'''),
    'son.html': dict(
        title='Der Gitarrenklang (Guitar Rig)' + T, fil='Weitere Funktionen › Der Gitarrenklang (Guitar Rig)', h1='Der Gitarrenklang (Guitar Rig)',
        chapo='Ohne weiteres hörst du die Gitarre direkt. Guitar Rig 7 Player, kostenlos, fügt Verstärkerklänge hinzu.',
        body='''<ol class="pas">
<li><span><b>Installier Native Access</b> (Native Instruments, kostenloses Konto) und dann <b>Guitar Rig 7 Player</b>.</span></li>
<li><span><b>Bildschirm Audio, Effekt:</b> „Laden“. Er wird bei jedem Start neu geladen.</span></li>
<li><span><b>Bildschirm Stück:</b> Der Klang wird aus Clean, Crunch, Verzerrt und Solo gewählt und bleibt mit dem Stück verbunden. Einen in Guitar Rig angepassten Klang kannst du für das Stück speichern.</span></li>
</ol>
<div class="encadre"><span><b>Lautstärke.</b> Der Solo-Klang ist deutlich lauter als Clean: Dreh den Kopfhörer leiser, bevor du ihn ausprobierst.</span></div>
<p>Die Erkennung liest die Gitarre immer <b>vor</b> dem Effekt: Der gewählte Klang ändert nichts an den gemeldeten Fehlern.</p>'''),
}

HEADER = '''<header class="top">
  <a class="brand" href="/"><img class="logo" src="/images/icone-96.png" width="48" height="48" alt="">Guitar Teacher{small}</a>
  <nav class="site" aria-label="Site">{nav}</nav>
</header>'''
FOOTER = '''<footer>
  <div class="wrap">
    <span>Guitar Teacher {{VERSION}} · privates Projekt, freie Software (AGPLv3)</span>
    <nav aria-label="Links"><a href="/aide/">Hilfe</a><a href="/confidentialite.html">Datenschutz</a><a href="https://github.com/fcourtaud/guitar-teacher">Quellcode</a></nav>
  </div>
</footer>'''

HOME = '''<div class="wrap">
''' + HEADER.format(small='', nav='''
    <a href="#fonctions">Was sie kann</a><a href="#materiel">Ausrüstung</a><a href="/aide/">Hilfe</a><a class="cta" href="#telecharger">Herunterladen</a>
  ''') + '''

<section class="hero">
  <div>
    <span class="pastille">Für Windows 10 und 11</span>
    <h1>Spiel auf deiner echten Gitarre. Die App hört zu.</h1>
    <p>Guitar Teacher zeigt Noten und Tabulatur, hört jede Note, die du spielst, und sagt dir Note für Note, was richtig klang, was falsch, zu früh oder zu spät war und welche Saite eines Akkords nicht geklungen hat.</p>
    <div class="boutons">
      <a class="bouton" href="#telecharger"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Für Windows herunterladen</a>
      <a class="bouton second" href="/aide/">Hilfe lesen</a>
    </div>
    <span class="meta">Version {{VERSION}} · Windows 10 oder 11, 64 Bit · aktualisiert sich selbst · frei und kostenlos</span>
  </div>
  <div class="visuel"><img class="capture" src="/images/en-jeu.png" alt="Der Spielbildschirm: die Noten Note für Note markiert und das Griffbrett mit dem zu spielenden Akkord" width="1920" height="1200"></div>
</section>
</div>

<div class="bande" id="fonctions"><div class="wrap"><section class="bloc">
  <h2>Ein Lehrer, der alles hört, ohne dich zu bewerten</h2>
  <div class="grille">
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 12h3l3-8 4 16 3-8h5"></path></svg></span><b>Er hört jede Note</b><span>Deine Gitarre läuft über dein Audio-Interface. Die App erkennt die gespielte Note, auch im Akkord, und vergleicht sie mit den Noten.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 7v5l3 3M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z"></path></svg></span><b>Er wartet auf dich</b><span>Im Wartemodus halten die Noten bei der zu spielenden Note an, bis du sie findest. Ideal, um eine Stelle zu lernen.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 6h16M4 10h16M4 14h16M4 18h16"></path></svg></span><b>Er zeigt, wo es hakt</b><span>Eine stumme Saite im Akkord, eine Note 70 ms zu spät: Alles erscheint in Noten, Tabulatur und auf dem Griffbrett.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20V10M10 20V4M16 20v-8M22 20H2"></path></svg></span><b>Er verfolgt deinen Fortschritt</b><span>Jede Session bleibt erhalten: Ergebnis, Tempo, hartnäckige Stellen. Er sagt dir, wann du schneller werden kannst.</span></div>
  </div>
</section></div></div>

<div class="wrap">
<section class="bloc">
  <h2>Drei Schritte</h2>
  <ol class="etapes">
<li><span class="n">1</span><span><b>Schließ deine Gitarre an</b><span>An dein Audio-Interface, Kopfhörer inklusive. Den Rest richtet die App ein, und sie stimmt deine Gitarre.</span></span></li>
<li><span class="n">2</span><span><b>Öffne ein Stück</b><span>Eine Guitar-Pro-Datei, eine Tabulatur als Text oder PDF-Noten, die ein KI-Modell überträgt.</span></span></li>
<li><span class="n">3</span><span><b>Spiel</b><span>Erst langsam, mit der schwierigen Stelle als Schleife, dann im Tempo.</span></span></li>
  </ol>
</section>

<section class="bloc" id="pourquoi">
  <h2>Warum diese App?</h2>
  <div class="genese">
<p>Ich suchte ein kostenloses Werkzeug, um zu Hause Gitarre zu üben: eines, mit dem ich die Stücke meines Lehrers leicht übernehmen und zwischen zwei Stunden weiter üben kann, mit dem Wissen, was klappt und wo es hakt. Ich habe keines gefunden, also habe ich es gebaut.</p>
<p>Guitar Teacher ist ein bescheidenes Werkzeug. Es wächst mit den Bedürfnissen, die mir beim Lernen jeden Tag begegnen. Es ist kostenlos, soll nicht kostenpflichtig werden und hat nur ein Ziel: der Gitarren-Community zu nützen. Wenn du Gitarrenlehrer bist, freue ich mich sehr, wenn du es mit deinen Schülern nutzt.</p>
<h3>Mitmachen</h3>
<p>Jede Rückmeldung ist willkommen, auf der <a href="https://github.com/fcourtaud/guitar-teacher">GitHub-Seite des Projekts</a>: ein Fehler, eine Idee, ein Stück, das nicht richtig läuft.</p>
<p>Vor allem suche ich sehr gute Gitarristen, um die Erkennung weiterzubringen, den schwierigsten Teil des Projekts. Beim Spielen bemerken sie, was die App falsch hört: einen richtigen Ton, der als falsch gezählt wird, oder umgekehrt. Ihre Sessions, mit einem Mitwirkenden-Code gesendet, helfen mir dann, die Erkennung zu verbessern. Der Code ist kostenlos, wie alles andere: Um einen zu bekommen, schreib an <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> und sag in ein paar Worten, wie gut du spielst, was du spielst und welches Material du hast.</p>
  </div>
</section>

<section id="telecharger" class="telecharger">
  <div id="materiel">
    <h2>Was du brauchst</h2>
    <ul>
      <li>Einen PC mit Windows 10 (Version 2004 oder neuer) oder Windows 11, 64 Bit. Sonst nichts zu installieren.</li>
      <li>Ein Audio-Interface mit ASIO-Treiber (Focusrite Scarlett, Behringer UMC, Steinberg…) mit dem Treiber des Herstellers.</li>
      <li>Deine Gitarre am Instrumenteneingang des Interface und einen Kopfhörer daran.</li>
      <li>Optional: Guitar Rig 7 Player (kostenlos) für Verstärkerklänge.</li>
    </ul>
  </div>
  <div>
    <a class="bouton" href="/maj/win/GuitarTeacher-win-Setup.exe"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Guitar Teacher {{VERSION}} herunterladen</a>
    <span class="meta" style="text-align:center">GuitarTeacher-win-Setup.exe · {{SETUP_MB}} MB · veröffentlicht am {{DATE}} · installiert sich ohne Administratorrechte</span>
    <p class="note">Zeigt Windows „Der Computer wurde durch Windows geschützt“: Klick auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“. Danach aktualisiert sich die App selbst.</p>
<!-- EDGE:BEGIN (Microsoft-Edge-Beschriftungen auf Deutsch: nicht am Bildschirm geprüft; entfernen, sobald das Installationsprogramm signiert ist) -->
    <details class="edge">
      <summary>Mit Microsoft Edge herunterladen</summary>
      <p>Edge kann melden, dass die Datei „nicht häufig heruntergeladen“ wird, und anbieten, sie zu löschen: Das Installationsprogramm ist neu und nicht signiert. Zum Behalten: „…“ beim Download, „Beibehalten“, dann der kleine Pfeil ⌄ der Schaltfläche „Löschen“ und „Trotzdem beibehalten“ (die große blaue Schaltfläche löscht die Datei). <a href="/aide/installer.html#edge">Schritt für Schritt</a>.</p>
    </details>
<!-- EDGE:END -->
    <a href="/aide/installer.html" style="text-align:center">Installation Schritt für Schritt</a>
  </div>
</section>

</div>
''' + FOOTER

PRIVACY = '''<div class="wrap">
''' + HEADER.format(small=' <small>· Datenschutz</small>', nav='<a href="/">Startseite</a><a href="/aide/">Hilfe</a><a class="cta" href="/#telecharger">Herunterladen</a>') + '''
<section class="politique">
  <h2>Datenschutzerklärung</h2>
  <p>Guitar Teacher ist eine Desktop-Anwendung. Deine Sessions, dein Verlauf, deine Bibliothek, deine Einstellungen und deine Aufnahmen bleiben auf deinem PC, in <code>%APPDATA%\\GuitarTeacher</code>. Die App hat kein Konto, keine Werbung, keine Reichweitenmessung.</p>
  <h3>Was deinen PC verlässt</h3>
  <ul>
    <li><b>Die Suche nach Updates.</b> Beim Start und dann stündlich fragt die App beim Server <code>guitar-teacher.cheapbutsmart.com</code> die Liste der veröffentlichten Versionen ab und lädt die neue Version herunter, wenn es eine gibt. Wie bei jeder Anfrage im Internet sieht der Server deine IP-Adresse; er erhält sonst nichts und behält nur die üblichen technischen Protokolle. Diese Prüfung wird beim ersten Start angekündigt, und du kannst sie jederzeit abschalten: Logo oben links in der App, „Nach Updates suchen“.</li>
    <li><b>Die Umwandlung von Noten, nur wenn du sie verlangst.</b> Wenn du im Editor auf „Umwandeln“ klickst, werden die Seiten der gewählten Noten an den KI-Dienst gesendet, den du selbst eingerichtet hast (die Anthropic-API oder einen OpenAI-kompatiblen Router deiner Wahl), mit deinem eigenen Schlüssel. Dieser Dienst wendet seine eigene Datenschutzerklärung an. Ohne eingerichteten Schlüssel wird nichts gesendet.</li>
    <li><b>Deine Sessions, nur wenn du Mitwirkender bist und es gewählt hast.</b> Mit eingeschaltetem Mitwirkendenmodus, angekreuzter Option „Meine Sessions automatisch an den Entwickler senden“ und einem Mitwirkenden-Code vom Entwickler geht jede aufgenommene Session, wenn kein Stück läuft, an den Server <code>guitar-teacher.cheapbutsmart.com</code>. Eine Session enthält: den rohen Klang deiner Gitarre während der Session (kein Mikrofon; eine fehlerfreie Session geht ohne Klang), die erwarteten Noten und was die App gehört und bewertet hat, die Einstellungen der Session (Tempo, Toleranzen, Latenz, Name des Audio-Interface und seiner Eingänge), Datum und Uhrzeit der Session, die Versionen der App und der Engine sowie die Datei des gespielten Stücks mit Titel und Künstler. Weder dein Name noch irgendein Pfad deines PCs. Dein Mitwirkenden-Code begleitet die Übertragung: Daran erkennt der Server, von welchem Mitwirkenden die Session kommt. Nur der Entwickler hat Zugriff darauf, um die Session nachzuspielen und die Erkennung zu verbessern. Zum Beenden: Option abwählen oder den Code „Vergessen“, im Bildschirm Audio › Werkzeuge. Um Gesendetes löschen zu lassen: den Entwickler fragen (GitHub-Issue oder direkt), der es vom Server und von seinem PC löscht.</li>
  </ul>
  <h3>Was nie hinausgeht</h3>
  <ul>
    <li>Der Klang deiner Gitarre, deine Sessions und dein Verlauf, außer dem oben beschriebenen Senden der Sessions, das du selbst wählst. Ohne es erzeugt der standardmäßig ausgeschaltete Mitwirkendenmodus eine ZIP-Datei auf deinem Desktop: Du entscheidest, ob du sie weitergibst.</li>
    <li>Dein Mitwirkenden-Code: Er liegt in der Windows-Anmeldeinformationsverwaltung und wird nur an den Server des Entwicklers gesendet.</li>
    <li>Deine API-Schlüssel: Sie liegen in der Windows-Anmeldeinformationsverwaltung und werden nur an den Dienst gesendet, zu dem sie gehören.</li>
  </ul>
  <p>Die Schaltfläche „Hilfe“ der App (oder die Taste F1) öffnet eine Seite dieser Website in deinem Browser: ein Besuch der Website wie jeder andere, nur wenn du klickst.</p>
  <p>Der MCP-Server der App (für Claude Desktop oder Claude Code) hört nur auf deinem PC (<code>127.0.0.1</code>): Er ist aus dem Netz nicht erreichbar.</p>
  <p>Diese Website selbst verwendet weder Cookies noch Tracker noch Schriften oder Skripte von anderen Websites.</p>
  <p class="meta">Fragen: <a href="https://github.com/fcourtaud/guitar-teacher/issues">Issues des GitHub-Repositorys</a>.</p>
</section>
</div>
''' + FOOTER

TOP = {
    'index.html': dict(title='Guitar Teacher — Gitarre lernen auf deiner echten Gitarre',
                       desc='Guitar Teacher zeigt die Tabulatur, hört jede Note, die du auf deiner Gitarre spielst, und sagt dir, was richtig, falsch, zu früh oder zu spät war.',
                       body=HOME),
    'confidentialite.html': dict(title='Datenschutz — Guitar Teacher',
                                 desc='Was Guitar Teacher ins Internet sendet und was deinen PC nie verlässt.',
                                 body=PRIVACY),
}
