# English pages of the site (lot 22).
CHROME = [
    ('Guitar Teacher <small>· Aide</small>', 'Guitar Teacher <small>· Help</small>'),
    ('<a href="/">Accueil</a><a href="/confidentialite.html">Confidentialité</a><a class="cta" href="/#telecharger">Télécharger</a>',
     '<a href="/">Home</a><a href="/confidentialite.html">Privacy</a><a class="cta" href="/#telecharger">Download</a>'),
    ('aria-label="Chapitres"', 'aria-label="Chapters"'),
    ('<span class="groupe">Bien démarrer</span>', '<span class="groupe">Getting started</span>'),
    ('<span class="groupe">Jouer</span>', '<span class="groupe">Playing</span>'),
    ('<span class="groupe">Aller plus loin</span>', '<span class="groupe">Going further</span>'),
    ('<span class="groupe">Dépannage</span>', '<span class="groupe">Troubleshooting</span>'),
    ('projet personnel, libre (AGPLv3)', 'personal project, free software (AGPLv3)'),
    ('<nav aria-label="Liens"><a href="/aide/">Aide</a><a href="/confidentialite.html">Confidentialité</a>',
     '<nav aria-label="Links"><a href="/aide/">Help</a><a href="/confidentialite.html">Privacy</a>'),
    ('>Code source</a>', '>Source code</a>'),
]
COMMON = []
CHAPTERS = [
    ('Ce qu&#x27;il te faut', 'What you need'),
    ('Installer', 'Installing'),
    ('Régler l&#x27;audio', 'Setting up the audio'),
    ('Caler le temps', 'Timing calibration'),
    ('Accorder la guitare', 'Tuning the guitar'),
    ('Jouer un morceau', 'Playing a song'),
    ('Lire les fautes', 'Reading the mistakes'),
    ('Le mode attente et la boucle', 'Wait mode and the loop'),
    ('Travailler le rythme', 'Working on the rhythm'),
    ('Ta progression', 'Your progress'),
    ('Le son de la guitare (Guitar Rig)', 'The guitar sound (Guitar Rig)'),
    ('Enregistrer une idée', 'Recording an idea'),
    ('Importer une partition PDF', 'Importing a PDF sheet'),
    ('Travailler avec Claude Desktop', 'Working with Claude Desktop'),
    ('Envoyer un retour au développeur', 'Sending feedback to the developer'),
    ('En cas de problème', 'If something goes wrong'),
    ('Mises à jour', 'Updates'),
    ('Nouveautés', 'What&#x27;s new'),
    ('Désinstaller', 'Uninstalling'),
]
T = ' — Guitar Teacher help'

MATERIEL = dict(
    title='What you need' + T, fil='Getting started › What you need', h1='What you need',
    chapo='An electric or electro-acoustic guitar, an audio interface and a Windows PC: nothing else.',
    body='''<ul>
<li>A PC running <b>Windows 10</b> (version 2004 or later) or <b>Windows 11</b>, 64-bit. Nothing else to install: .NET and the audio engine come with the app.</li>
<li>An <b>audio interface with an ASIO driver</b> (Focusrite Scarlett, Behringer UMC, Steinberg…), with the manufacturer's driver installed. The app is developed on a Focusrite Scarlett Solo.</li>
<li><b>Headphones</b> plugged into the interface: you hear the guitar in them, through the app.</li>
<li>The <b>guitar</b>, plugged into the interface's instrument (jack) input.</li>
<li>Optional: <b>Guitar Rig 7 Player</b> (free, Native Instruments) for amp sounds. See <a href="son.html">The guitar sound</a>.</li>
</ul>
<div class="encadre"><span><b>No audio interface?</b> A guitar-to-USB cable with the ASIO4ALL driver can do the job, but the delay and the signal quality are worse. The detection works on the raw guitar sound: the cleaner it is, the better it hears.</span></div>''')

PAGES = {
    'nouveautes.html': dict(
        title="What's new — Guitar Teacher help", fil="Troubleshooting › What's new", h1="What's new",
        chapo='What changes from one version to the next. Installed copies update themselves.',
        body=r'''<h2>Version 0.24.0</h2>
<ul>
<li><b>Playing in time is no longer judged “late” because of the hardware.</b> Until your interface is calibrated, the app allows for the latency its driver announces. The Song and “Work on the rhythm” screens tell you it still has to be calibrated. <a href="/aide/calage.html">Calibrate the timing</a></li>
<li><b>A constant delay is spotted.</b> If nearly all your notes arrive late by the same amount, the Song screen says so and suggests calibrating: that is probably the cause, not your playing.</li>
<li><b>A fairer calibration.</b> It no longer goes below the driver's latency, even if you play slightly ahead of the clicks. Calibrations already made are corrected too: your notes may be judged earlier than before.</li>
<li><b>A buffer changed in the driver's panel</b> gets its own calibration back, without reopening the interface.</li>
</ul>

<h2>Version 0.23.0</h2>
<ul>
<li><b>Working on the rhythm.</b> The ↓ ↑ arrows, the ⊓ V signs and the muted x strokes of a strummed sheet are read and shown on the tablature with the chord names, and strummed chords are judged. The new “Work on the rhythm” screen shows the pattern large: you listen to it at your tempo, then play it with muted strings, and each arrow turns green, orange or red depending on whether the stroke lands on time. The song needs written strumming. <a href="/aide/rythme.html">Working on the rhythm</a></li>
<li><b>Laps of the loop.</b> Each lap is scored: “Lap 7 — 80 % (lap 6: 70 %)” while you play, a chart of the laps in the session summary, and “Your loops”, day after day, in the History. <a href="/aide/attente-boucle.html">Wait mode and the loop</a> · <a href="/aide/progression.html">Your progress</a></li>
<li><b>Speed up when it's right.</b> As an option, the tempo goes up after two laps in a row without a mistake, never while a mistake remains, and more so the better you do. The rise is announced on screen and by a voice in the headphones.</li>
<li><b>Listen to the song.</b> Under the settings, the app plays the song as it should be played, at the chosen tempo, with the metronome if you like. Nothing is scored. <a href="/aide/jouer.html#ecouter">Listening to the song</a></li>
<li><b>While playing.</b> The setting that makes the app play along with you is now called “Play along”: at 100 % it sounds as loud as your guitar, at 0 % it is silent. <kbd>Space</kbd> pauses and resumes. “Back to the start” (<kbd>Home</kbd> key) starts again from the beginning of the loop or the song, with the count-in, and offers to reset the counters. The computer no longer goes to sleep while the song is running. <a href="/aide/jouer.html">Playing a song</a></li>
<li><b>Organising the library.</b> Tags (“blues”, “teacher”…) as chips to filter, including “Untagged” to find what is not sorted yet, and collections: numbered lists, in order, like a method book. Export and import keep them. <a href="/aide/jouer.html#ranger">Organising: tags and collections</a></li>
<li><b>Sheets without tablature.</b> A sheet in standard notation only can be imported: the notes are read, and the app picks the strings and frets, following the written fingerings. <a href="/aide/pdf.html">Importing a PDF sheet</a></li>
<li><b>Fixed.</b> The first note is no longer counted as played before you have played anything.</li>
</ul>'''),
    'index.html': MATERIEL,
    'materiel.html': MATERIEL,
    'accorder.html': dict(
        title='Tuning the guitar' + T, fil='Getting started › Tuning the guitar', h1='Tuning the guitar',
        chapo='A needle tuner, and a tuning check each time a song opens.',
        body='''<p><b>Tuner</b> screen: choose the tuning (standard, drop D, half a step down, drop C#…), then play each open string. The note, the offset in cents and the closest string show up; the needle settles in the centre when the string is in tune.</p>
<p>When a song opens, the app checks the tuning it needs: it asks you to play the strings one by one, from the 6<sup>th</sup> to the 1<sup>st</sup>. “Skip” leaves this step out.</p>'''),
    'rythme.html': dict(
        title='Working on the rhythm' + T, fil='Playing › Working on the rhythm', h1='Working on the rhythm',
        chapo='For a strummed song: listen to the pattern, play it with muted strings until every stroke lands on time, then play it on the tablature.',
        body='''<p>On a strummed sheet, each stroke has a direction: an arrow ↓ or ↑ along the chord, or the signs ⊓ (down) and V (up) above the staff. An x on the strings marks a muted stroke: the left hand rests on the strings without pressing, and the stroke clicks with no note. The app shows these arrows on the tablature, with the chord name.</p>
<h2>The song needs written strumming</h2>
<p>Rhythm work starts from the strokes written in the sheet. The <b>“Work on the rhythm”</b> button is always on the Song screen, but it stays greyed out as long as the song has no strummed stroke; its tooltip says why. A tablature of single notes (riff, arpeggio, melody) or a chord chart without arrows gives no pattern to work on.</p>
<p>To get a strummed song:</p>
<ul>
<li>import a sheet that carries the ↓ ↑ arrows or the ⊓ V signs: a Guitar Pro file, or a PDF read by Claude (see <a href="/aide/pdf.html">Importing a PDF sheet</a>). The strokes come in with the notes;</li>
<li>or write them yourself in the Editor, right after the chord: <code>{sd}</code> for ⊓ (down), <code>{su}</code> for V (up), <code>{bd}</code> and <code>{bu}</code> for the ↓ ↑ arrows, and <code>x</code> instead of the frets for a muted stroke, for example <code>(x.4 x.5 x.6).8{sd}</code>.</li>
</ul>
<p>The screen that opens takes the pattern of the passage: the loop's if it is on, otherwise the first strummed bars. If the loop holds only single notes, it also takes the first strummed bars: put the loop on a strummed passage to work on that one. When two or four bars repeat, it keeps one round of them.</p>

<h2>1. Listen to the pattern</h2>
<p>The arrows show up large, on the beats counted “1 & 2 &”. Set the tempo with the slider, without changing the song, then <b>“Listen to the pattern”</b>: the guide guitar plays it in a loop in the headphones, with the metronome if you leave it ticked. The box of the stroke being played lights up.</p>

<h2>2. Play with muted strings</h2>
<p><b>“Play with muted strings”</b>: after a bar of count-in, strum the pattern with the left hand resting on the strings. Only the moment of each stroke counts, not the notes. Each arrow takes a colour at its stroke:</p>
<table>
<tr><th>Colour</th><th>Meaning</th></tr>
<tr><td>Green</td><td>On time, within the tolerance chosen on the Song screen (80 ms in Normal).</td></tr>
<tr><td>Orange</td><td>A little early or late: up to twice the tolerance (80 to 160 ms in Normal). You can hear it drag or rush.</td></tr>
<tr><td>Red</td><td>Far off, missed, or an extra stroke.</td></tr>
</table>
<p>After each round, the app counts (“7 of 8 strokes on time”) and keeps the latest rounds. After three rounds in a row all green, it offers <b>“Play on the tablature”</b>. Changing the tempo starts the count again.</p>

<h2>3. Play on the tablature</h2>
<p>Back on the Song screen, play the passage for real. A strummed chord is right when its attack lands on time and most of its strings sound; when too many are missing, it is an “incomplete chord”, and when the notes heard belong to another chord, a “wrong chord”. A muted stroke has no pitch: only its attack is judged.</p>
<div class="encadre"><span><b>The direction of the strokes is not checked.</b> The arrows say how to play, but the app cannot reliably hear whether a stroke goes down or up: the strings of a strummed chord start a few milliseconds apart, too little to tell on a real guitar.</span></div>'''),
    'attente-boucle.html': dict(
        title='Wait mode and the loop' + T, fil='Playing › Wait mode and the loop', h1='Wait mode and the loop',
        chapo='Two tools to learn a hard passage: the score that waits for you, and the loop.',
        body='''<h2>Wait mode</h2>
<p>The score moves on to the next note and stops there. It starts again as soon as you play it right. A wrong note before the right one counts in the summary: the score reflects your attempts, not only the note you finally found.</p>
<h2>The loop</h2>
<p>Turn on “Loop” and choose the bars. For a finer loop: <kbd>Shift</kbd> + click on a note of the score, then <kbd>Shift</kbd> + click on another one. The loop also works in wait mode.</p>
<h2>Laps of the loop</h2>
<p>Each full pass of the loop, from its start to its end, is a <b>lap</b>. While you play, the top strip shows the lap being played and the one before, for example “Lap 7 — 80% (lap 6: 70%)”. The percentage is worked out like the session score: right notes over judged notes, extra notes counted as mistakes.</p>
<p>A cut lap is kept but left out of the curve: back to the start, a click on the score, the loop or the tempo changed during the lap, a pause over 10 seconds. A short pause with <kbd>Space</kbd>, resumed within 10 seconds, keeps the lap: it goes on where you left it.</p>
<p>In wait mode, a lap is right when each note is right at the first try: a wrong note before the right one stays a mistake of the lap, even though the score moved on in the end.</p>
<p>At the end of the session, the summary shows the laps as a small curve: one bar per lap, its score above, its number and tempo below. Interrupted laps are grey.</p>
<h2>Speed up when it's right</h2>
<p>The “Speed up when it's right” option is in the settings, off at first. The tempo goes up after <b>2 laps in a row without a single mistake</b>, never while a mistake remains. The rise follows your success: the more of your last 4 laps at this tempo are faultless, the larger it is, from 2 to 5 points. It stops at the song's tempo (100%).</p>
<p>The rise is announced near the end of the lap, on screen (“The next loop will be faster: 84 → 88”) and by a voice in the headphones (“Faster: 88”). The next lap starts at the new tempo. If Windows has no voice for the app's language, a short two-note chime replaces it. The “Spoken announcement” box turns the voice off.</p>
<p>“Back to the previous tempo” cancels the last rise. After <b>3 laps in a row under 60%</b>, the app goes back to the previous tempo by itself, never below the one you chose. Changing the tempo by hand starts over. The small settings button next to the option changes the number of faultless laps, the largest rise and the highest tempo.</p>'''),
    'audio.html': dict(
        title='Setting up the audio' + T, fil='Getting started › Setting up the audio', h1='Setting up the audio',
        chapo='A must on the first start: the app has to hear your guitar and send it back to your headphones. The setting is kept afterwards, and the interface opens again by itself.',
        body='''<ol class="pas">
<li><span><b>Open the Audio screen</b>, at the bottom of the left-hand column.</span></li>
<li><span><b>Choose your interface</b>: ASIO driver type, then your interface's driver, for example “Focusrite USB ASIO”, and “Apply”. Input and output go through the same interface.</span></li>
<li><span><b>Choose the guitar input</b>, then “Apply” again. On a Scarlett Solo, it is “2 · Input 2”; elsewhere, often input 1. Play: the guitar level should move.</span></li>
<li><span><b>Sample rate and buffer:</b> 48,000 Hz and 128 samples. If you hear crackles, go to 256; if everything is clean, 64 cuts the delay further.</span></li>
<li><span><b>Set the interface's gain</b> while playing hard: its light should stay green, never red. Turn off the interface's “Direct Monitor”, or you will hear yourself twice.</span></li>
<li><span><b>Turn on headphone monitoring</b>: your guitar goes through the app, and through Guitar Rig if it is loaded, before reaching the headphones.</span></li>
</ol>
<div class="encadre"><span><b>The channel list trap.</b> It shows the channels of the interface that is open. Choose the interface, open it with “Apply”, and only then choose the channel.</span></div>
<div class="encadre danger"><span><b>Avoid “Windows Audio (Exclusive Mode)”.</b> It caused blue screens on the development PC. Stay on ASIO; without an ASIO driver from the manufacturer, ASIO4ALL can help out.</span></div>'''),
    'calage.html': dict(
        title='Timing calibration' + T, fil='Getting started › Timing calibration', h1='Timing calibration',
        chapo='A few milliseconds pass between the moment the string is struck and the moment the app gets the sound. The calibration measures this delay, so that your notes are not wrongly judged “late”.',
        body='''<ol class="pas">
<li><span><b>Audio screen, timing calibration:</b> click “Calibrate now”.</span></li>
<li><span><b>Play on each click</b> of the metronome, strings muted with your fretting hand: a simple “chk” is enough. There are 4 count-in clicks, then 16 measured clicks.</span></li>
<li><span><b>Click “Check the calibration”</b> and play on the clicks again: the result should be green (average gap under 20 ms).</span></li>
</ol>
<p>The calibration holds for one setup: interface, sample rate and buffer. Do it again if any of the three changes. The app tells you when it is missing for the open interface.</p>'''),
    'contributeur.html': dict(
        title='Sending feedback to the developer' + T, fil='Going further › Sending feedback to the developer', h1='Sending feedback to the developer',
        chapo='Contributor mode records your sessions so that the developer can replay them exactly and improve the app.',
        body='''<p>It is <b>off by default</b>. Turn it on in the Audio screen if you want to help improve the detection.</p>
<h2>What is recorded</h2>
<ul>
<li>The guitar alone, as the app hears it, before any effect. No microphone.</li>
<li>What the app heard and judged, note by note, and the session's settings.</li>
<li>The file of the song played.</li>
</ul>
<h2>Sending your sessions</h2>
<p><b>By hand:</b> Audio screen › Tools › “Export for the developer…” writes a zip file to your Desktop, which you pass on yourself if you wish, for example by attaching it to an issue on <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>
<p><b>Automatically:</b> if the developer gave you a <b>contributor code</b>, paste it in Audio screen › Tools › “Contributor code”, click “Save” then “Test”, and tick “Send my sessions to the developer automatically”. To ask for a code, free of charge, write to <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> with a few words about your level, what you play and your gear.</p>
<ul>
<li>Each session goes by itself a few seconds after it ends, and never while you are playing. Without a connection, it goes later.</li>
<li>The code is kept in Windows Credential Manager, not in a file.</li>
<li>The panel shows how many sessions have gone and how many are waiting.</li>
<li>To stop: untick the option, or “Forget” the code. What is sent, and how to have it deleted: see the <a href="/confidentialite.html">privacy policy</a>.</li>
</ul>'''),
    'depannage.html': dict(
        title='If something goes wrong' + T, fil='Troubleshooting › If something goes wrong', h1='If something goes wrong',
        chapo='The most common problems, and what to do.',
        body='''<table>
<tr><th>Problem</th><th>What to do</th></tr>
<tr><td>No sound in the headphones</td><td>Audio screen: is the interface open (“Apply”)? Is headphone monitoring on? Is the interface's headphone volume up?</td></tr>
<tr><td>The guitar level does not move</td><td>Wrong channel: choose the other input, then “Apply”.</td></tr>
<tr><td>Crackles</td><td>Raise the buffer to 256 samples, then calibrate the timing again.</td></tr>
<tr><td>Right notes counted as late</td><td>The timing calibration is missing or no longer matches the setup: do it again.</td></tr>
<tr><td>The app does not close</td><td>A plugin or a driver no longer answers; the app closes by itself after 10 seconds.</td></tr>
</table>
<p>A problem that won't go away? Open an issue on <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>'''),
    'desinstaller.html': dict(
        title='Uninstalling' + T, fil='Troubleshooting › Uninstalling', h1='Uninstalling',
        chapo='Like any Windows app.',
        body='''<p><b>Settings → Apps → Installed apps</b>, “Guitar Teacher”, then “Uninstall”. The app, its shortcuts and its updates are removed.</p>
<p>Your sessions, your library and your settings stay in <code>%APPDATA%\\GuitarTeacher</code>, for a future reinstall. Delete this folder to erase everything. Any API keys are in Windows Credential Manager (“GuitarTeacher/…”): remove them from the “AI model” screen before uninstalling, or in Credential Manager.</p>'''),
    'enregistrer.html': dict(
        title='Recording an idea' + T, fil='Going further › Recording an idea', h1='Recording an idea',
        chapo='Play an idea along with the metronome: the app writes it as a tab, which you then correct in the Editor.',
        body='''<ol class="pas">
<li><span><b>Record screen:</b> choose the tempo and the time signature, then start recording.</span></li>
<li><span><b>Play</b> along with the metronome, then stop.</span></li>
<li><span><b>The draft opens in the Editor:</b> the tab's text on the left, its rendering on the right. Correct the notes, then “Play this song”.</span></li>
</ol>'''),
    'fautes.html': dict(
        title='Reading the mistakes' + T, fil='Playing › Reading the mistakes', h1='Reading the mistakes',
        chapo='Each note played is circled on the score and the tab: green if it is right, coral if it is wrong, grey if it was missed.',
        body='''<table>
<tr><th>Verdict</th><th>Meaning</th></tr>
<tr><td>Right</td><td>The right note, on time.</td></tr>
<tr><td>Wrong</td><td>A different note from the one written.</td></tr>
<tr><td>Off time</td><td>The right note, but too early or too late. A dot under the note shows the gap, in milliseconds beyond 40 ms.</td></tr>
<tr><td>Missed</td><td>A written note that was not heard.</td></tr>
<tr><td>Extra</td><td>A note heard that was not written.</td></tr>
<tr><td>Incomplete chord</td><td>A string of the chord did not ring: it shows dotted.</td></tr>
</table>
<p>The app does not check which string a note is played on: the same note played elsewhere on the neck is right.</p>
<h2>Strummed chords</h2>
<p>A strummed chord (↓ ↑ arrows or ⊓ V strokes on the sheet) is right when its attack lands on time and most of its strings sound: one string missed is not a mistake. “Wrong chord”: the notes heard are not the chord's. A muted stroke (x) has no pitch: only its attack is judged, and “muted stroke missed” says it was not heard. The direction of the strokes is shown, not checked. For the rhythm alone, see <a href="rythme.html">Working on the rhythm</a>.</p>'''),
    'installer.html': dict(
        title='Installing' + T, fil='Getting started › Installing', h1='Installing',
        chapo='The app installs into your Windows profile, without administrator rights, in a few seconds.',
        body='''<ol class="pas">
<li><span><b>Download</b> <code>GuitarTeacher-win-Setup.exe</code> from the <a href="/#telecharger">home page</a>.</span></li>
<li><span><b>Run it.</b> If Windows shows “Windows protected your PC”, click “More info”, then “Run anyway”. With Microsoft Edge, see <a href="#edge">below</a>.</span></li>
<li><span><b>That's it:</b> the app installs into <code>%LOCALAPPDATA%\\GuitarTeacher</code>, creates a shortcut on the Desktop and in the Start menu, then starts.</span></li>
</ol>
<!-- EDGE:BEGIN (Microsoft Edge labels in English: not checked on screen; remove once the installer is signed) -->
<h2 id="edge">Downloading with Microsoft Edge</h2>
<p>Edge may present the installer as a rare, even dangerous, file and offer to delete it. That is because it is not signed (“Publisher: Unknown”) and it is new, so rarely downloaded. It does come from this site, and its code is public on <a href="https://github.com/fcourtaud/guitar-teacher">GitHub</a>.</p>
<ol class="pas">
<li><span><b>The Downloads panel says</b> “GuitarTeacher-win-Setup.exe isn't commonly downloaded. Make sure you trust GuitarTeacher-win-Setup.exe before you open it.”</span></li>
<li><span><b>Keep the file:</b> hover over the download, click “…” (next to the bin), then “Keep”. Do not click “Delete”.</span></li>
<li><span><b>A window opens:</b> “Make sure you trust GuitarTeacher-win-Setup.exe before you open it”. It shows “Publisher: Unknown” and offers “Cancel” and “Delete”.</span></li>
<li><span><b>Click the small arrow ⌄ of the “Delete” button</b>, then “Keep anyway”. Careful: the big blue “Delete” button erases the file; only the arrow leads to “Keep anyway”.</span></li>
<li><span><b>Run the file.</b> If Windows shows “Windows protected your PC”: “More info”, then “Run anyway”.</span></li>
</ol>
<p>These warnings only concern the first install: automatic updates do not go through the browser.</p>
<!-- EDGE:END -->
<h2>First start</h2>
<p>The app lists the audio devices, which can take a few seconds. It puts the exercises that come with it into its library, along with the guitar sounds that play the score.</p>
<p>A banner explains what the app sends over the Internet: only the question “is there a newer version?”. You can turn this check off right away or later. See <a href="mises-a-jour.html">Updates</a> and the <a href="/confidentialite.html">privacy policy</a>.</p>
<p>You move from one screen to another with the left-hand column: Library, Song, Tuner, History, Record, Editor, and Audio at the bottom. “Help” (or <kbd>F1</kbd>) opens the help page of the current screen.</p>'''),
    'jouer.html': dict(
        title='Playing a song' + T, fil='Playing › Playing a song', h1='Playing a song',
        chapo='The Song screen prepares the session; “Play” switches to full screen, with only what there is to play.',
        body='''<h2>Opening a song</h2>
<p><b>Library</b> screen, then “Play” on the song. “Add a song…” accepts Guitar Pro files (<code>.gp</code>, <code>.gp3</code> to <code>.gp5</code>, <code>.gpx</code>), alphaTex (<code>.tex</code>) and MusicXML. The exercises that come with the app are there from the first start.</p>
<h2 id="bibliotheque">Your library: delete, export, import</h2>
<p>Each card of the library has a <b>“…”</b> menu (or a right-click): <i>Delete…</i>, <i>Export…</i> and <i>Show the file</i>. To act on several songs, “Select” at the top of the screen: check the cards (“Whole page” checks the page shown), then “Export (N)” or “Delete (N)”.</p>
<p><b>Delete</b> takes the song out of the library with its history: its sessions, its mistakes per bar, the place where you stopped and the sound remembered for it. The app asks for confirmation and says how many sessions will be erased. The file itself stays on your disk: adding it again brings it back, without history.</p>
<p><b>Export</b> writes a zip (<code>GuitarTeacher-library-&lt;date&gt;.zip</code>) where you choose. It holds the tab files as they are and a short description (title, artist, tuning, tempo, capo). Nothing personal is in it: not your history, not your settings, not the paths of your PC. A song whose file has disappeared is reported and left out.</p>
<p><b>Import…</b> opens a zip exported by Guitar Teacher, or simply a zip of tabs. The list of songs shows their title, artist, tuning and format: check the ones you want (“Check all”, “Uncheck all”). Those <i>already in your library</i> (same title and same artist, or same file) are flagged and unchecked; an unreadable file is flagged with the reason and cannot be checked. Imported songs are copied into <code>%APPDATA%\\GuitarTeacher\\partitions\\importes\\</code>.</p>
<p>To be safe, a whole zip is refused if it contains a path that would leave its folder, more than 200 files or more than 100 MB once unzipped. Only tabs are read; the other files are left out.</p>
<div class="encadre"><span><b>Sharing a tab</b> is your responsibility: depending on the song, its rights do not necessarily allow you to pass it on. Prefer to exchange your own transcriptions, exercises, or royalty-free songs.</span></div>
<h2 id="ranger">Organising: tags and collections</h2>
<p><b>Tags</b> group songs freely: “blues”, “teacher”, “to practise”… A song can have several. Menu “…” of a card, <i>Tags…</i>: type a tag (the app suggests the existing ones) or click a tag already used. In the “Select” mode, “Tag (N)” tags every song ticked at once. “Blues” and “blues” are the same tag.</p>
<p>Tags show as pills above the cards. A click on a pill shows only its songs; with several pills, a song must have them all. “All” clears the filter; “Untagged” shows only the songs that have none. The search also finds tags, and the app remembers the filter from one start to the next.</p>
<p><b>A collection</b> keeps its songs in an order, like a method book numbered from 1 to 24. Menu “…” of a card, <i>Add to a collection…</i> (or “To collection (N)” in the “Select” mode): choose a collection or give the name of a new one. The list on the left of the pills shows a collection: its songs numbered, in its order, with how many are mastered. In a collection, the “…” menu offers <i>Move up</i>, <i>Move down</i> and <i>Take out of the collection</i>. A song can be in several collections.</p>
<p>“Manage…” renames or deletes a tag or a collection; deleting asks for a second click and never deletes a song. “Export the collection” puts the whole collection in a zip: tags and the order of collections travel with the export, and an import brings them back, even for a song already in your library.</p>
<h2>Preparing the session</h2>
<table>
<tr><th>Setting</th><th>Effect</th></tr>
<tr><td>Tempo</td><td>From 40 to 150 % of the written tempo.</td></tr>
<tr><td>Precision</td><td>Beginner (±120 ms, ±45 cents), Normal or Demanding: how much timing and pitch can be off.</td></tr>
<tr><td>Wait mode</td><td>The score stops on each note until the right one is played.</td></tr>
<tr><td>Loop</td><td>Plays a passage again. See <a href="attente-boucle.html">Wait mode and the loop</a>.</td></tr>
<tr><td>Metronome, Count-in</td><td>Clicks in the headphones, and one bar of count-in before starting.</td></tr>
<tr><td>Play along</td><td>The app plays the song along with you, in the headphones. Its volume: at 100 %, as loud as your guitar (the app measures your attacks); each 25 % step takes 10 dB off; at 0 %, off.</td></tr>
<tr><td>No capo</td><td>For a song written with a capo, played without one: the expected notes are lowered accordingly.</td></tr>
</table>
<h2 id="ecouter">Listening to the song</h2>
<p>“Listen to the song”, under the settings, has the app play the song as it must be played, from where you are to the end, at the chosen tempo. Nothing is judged: no wait mode, no loop, no count-in, no session. Tick “with metronome” to hear the clicks as well. “Stop listening”, “Play” or another screen stops it, and the cursor goes back to where the listening started. The volume is that of “Play along”.</p>
<h2>Playing</h2>
<p>“Play” switches to full screen: the score and the tab scroll, the neck shows the note or chord to play (“Now”) and the next one (“Next”), and the bottom of the screen shows the latest verdicts.</p>
<p><kbd>Space</kbd> pauses, then goes on where the song stopped, without a count-in; it also works while listening, full screen or not, but not while you are typing in a field. <kbd>M</kbd> shows or hides the neck, <kbd>Esc</kbd> goes back to the Song screen, where “What the app heard” sums up the session.</p>
<p><kbd>Home</kbd>, or the “Back to the start” button, goes back to the start of the loop, or of the song if there is no loop; if the song was running, it starts again, with the count-in if it is on. When notes have already been played, the app asks: “Start from zero” resets the score and the counts (the part played stays in your history), “Keep the statistics” goes back to the start without erasing anything.</p>
<p>While the song runs, count-in and listening included, the computer does not go to sleep and the screen stays on. When paused, sleep is allowed again. Changing screens pauses the song.</p>'''),
    'mises-a-jour.html': dict(
        title='Updates' + T, fil='Troubleshooting › Updates', h1='Updates',
        chapo='The app updates itself, without administrator rights, and never forces you to restart while you are playing.',
        body='''<ul>
<li><b>At start-up</b>, the app asks the server <code>guitar-teacher.cheapbutsmart.com</code> whether a newer version exists. If so, it installs it before opening; the question never delays it by more than 5 seconds, and without a network it opens normally.</li>
<li><b>During a session</b>, it asks again every hour. A new version brings up an “Update X.Y.Z” button at the bottom of the left-hand column: it installs when you click it, never on its own.</li>
<li>Updates only download the differences: a few hundred KB most of the time.</li>
<li><b>After an update</b>, a banner offers “See what's new” once: it opens the <a href="/aide/nouveautes.html">What's new</a> page, which says what has changed.</li>
</ul>
<h2>Turning the check off</h2>
<p>Click the logo at the top left, then turn off “Check for updates”. The app then sends nothing at all. You can still download a new version from the website.</p>
<p>The installed version shows at the bottom of the left-hand column.</p>'''),
    'pdf.html': dict(
        title='Importing a PDF sheet' + T, fil='Going further › Importing a PDF sheet', h1='Importing a PDF sheet',
        chapo='A PDF sheet or a photo can be transcribed into a playable tab by an AI model, with your own key.',
        body='''<h2>With the Editor's “Convert” button</h2>
<ol class="pas">
<li><span><b>Editor → “AI model”:</b> choose the service (the Anthropic API, or an OpenAI-compatible router with its address), paste your API key and “Save”. “Test the connection” checks the key at no cost.</span></li>
<li><span><b>Editor → “Choose a PDF…”</b>, then “Convert”. A dense page takes one to two minutes.</span></li>
<li><span><b>Compare</b> the rendering with the original bar by bar, correct the text, then “Play this song”.</span></li>
</ol>
<div class="encadre"><span><b>Your key stays with you.</b> It is kept in Windows Credential Manager, never in a file of the app. The sheet is only sent to the chosen service when you click “Convert”, and each conversion is billed to you by that service.</span></div>
<h2>Sheets without tablature</h2>
<p>A sheet in standard notation only (a classical guitar method, for instance) is accepted too. The model reads the notes; the app itself chooses the string and fret of each note: first position and open strings first, following the fingers, circled strings and “Case 5” boxes written on the sheet.</p>
<ul>
<li><b>One voice only:</b> bass and melody are joined; a bass held under the melody rings freely.</li>
<li><b>Check the fingering</b> in the Editor: it is computed, not read. Change a note if your teacher plays it elsewhere.</li>
<li><b>Pencil annotations are ignored</b>, except circled string numbers.</li>
<li><b>Not kept as written:</b> D.C. al Fine and Coda (the bars are written in playing order), swing (straight eighths), “x” notes struck on the strings (rests), the second guitar of a duet.</li>
</ul>
<h2>With Claude Desktop</h2>
<p>The app is also a local MCP server: Claude Desktop, with your Claude account, can read a sheet, write it in the Editor, compare its rendering with the original and put the song in the library, without an API key. See <a href="/aide/claude.html">Working with Claude Desktop</a> to connect it.</p>'''),
        'claude.html': dict(
        title='Working with Claude Desktop' + T, fil='Going further › Working with Claude Desktop', h1='Working with Claude Desktop',
        chapo='With your Claude account, Claude Desktop transcribes your sheets, corrects your tabs and prepares the passages to practise, right in the app.',
        body=r'''<h2>What Claude can do with the app</h2>
<ul>
<li><b>Transcribe a PDF sheet or a photo</b> into a playable tab: it reads the sheet page by page, writes it in the Editor, compares its rendering with the original and puts the song in your library. No API key: your Claude account does the work.</li>
<li><b>Correct a tab</b> open in the Editor: a note, a bar, the tuning, the tempo, the capo, the chord diagrams. Each change shows at once and can be undone with “Undo”.</li>
<li><b>Write a tab</b> that you describe (“a riff in E minor, four bars, 90 to the quarter note”).</li>
<li><b>Prepare a passage to practise</b> in the Song screen: the loop on the right bars, at the right tempo.</li>
</ul>

<h2>What you need</h2>
<ul>
<li><b>Claude Desktop</b>, Claude's desktop app for Windows (<a href="https://claude.ai/download">claude.ai/download</a>), and your Claude account. Exchanges with Guitar Teacher count towards your Claude plan, like any conversation.</li>
<li><b>Guitar Teacher installed</b> on the same PC.</li>
</ul>

<h2>Connect Claude Desktop, once</h2>
<ol class="pas">
<li><span><b>Find the app's path.</b> In File Explorer, type <code>%LOCALAPPDATA%\GuitarTeacher\current</code> in the address bar. Shift + right-click <code>GuitarTeacher.App.exe</code>, then “Copy as path”. It is usually <code>C:\Users\<i>your name</i>\AppData\Local\GuitarTeacher\current\GuitarTeacher.App.exe</code>. This path does not change with updates.</span></li>
<li><span><b>Open Claude Desktop's configuration:</b> menu ☰ (or your name) → <b>Settings</b> → <b>Developer</b> → <b>Edit Config</b>. File Explorer opens on the file <code>claude_desktop_config.json</code>: open it with Notepad.</span></li>
<li><span><b>Add Guitar Teacher's server.</b> If the file is empty or only contains <code>{}</code>, replace everything with the block below, with your path. In this file, each <code>\</code> is written <code>\\</code>.</span></li>
</ol>
<pre><code>{
  "mcpServers": {
    "guitar-teacher": {
      "command": "C:\\Users\\<i>your name</i>\\AppData\\Local\\GuitarTeacher\\current\\GuitarTeacher.App.exe",
      "args": ["--mcp-stdio"]
    }
  }
}</code></pre>
<p>If the file already contains other settings, keep them: only add the <code>"mcpServers": { … }</code> part inside the outer braces, separated from the rest by a comma. If an <code>"mcpServers"</code> section already exists, add <code>"guitar-teacher": { … }</code> inside it, next to the other servers.</p>
<ol class="pas" style="counter-reset:pas 3">
<li><span><b>Save the file,</b> then <b>quit Claude Desktop completely</b>: right-click its icon near the clock → <b>Quit</b>. Closing the window is not enough.</span></li>
<li><span><b>Start Claude Desktop again</b> and open a new conversation. In the conversation's tools and connectors (icon below the input box), <b>guitar-teacher</b> appears, with its tools: read a sheet, write bars, set the loop…</span></li>
</ol>
<div class="encadre"><span><b>No need to start Guitar Teacher first:</b> if the app is not open, Claude starts it and waits until it is ready, up to 45 seconds. Keep it open: its screens are where you see Claude's work.</span></div>

<h2>A few requests to start with</h2>
<ul>
<li>“Transcribe the sheet <code>C:\Users\…\Documents\Blues in A.pdf</code> into a tab, then add it to my library.”</li>
<li>“In the open tab, bar 7 should start with an A on the open 5th string. Fix it.”</li>
<li>“Put the song in drop D and the tempo at 80.”</li>
<li>“I want to practise bars 12 to 14 at 70%.”</li>
<li>“Write me a four-bar exercise in eighth notes on the A minor pentatonic scale, in 5th position.”</li>
</ul>
<p>For a transcription, the app also provides a ready-made method, <b>importer_pdf</b>: depending on the version of Claude Desktop, it is in the <b>+</b> menu of the input box, under <b>guitar-teacher</b>. Otherwise, a request like the first one above is enough.</p>

<h2>How Claude transcribes a sheet</h2>
<ol class="pas">
<li><span>It reads the first page, then creates an empty tab with the title, tempo, time signature and tuning.</span></li>
<li><span>It writes the bars in batches of four to eight, then shows the rendering to compare it with the original and correct what differs.</span></li>
<li><span>It checks the whole tab, saves the file and <b>should ask for your agreement</b> before adding it to the library. The song then opens in the Song screen, ready to play.</span></li>
</ol>
<p><b>Sheet without tablature</b> (standard notation only): Claude reads the notes and the app chooses the string and fret of each one, first position first, following the fingers and strings written. The result has a single voice: check the fingering in the Editor.</p>
<p>A dense sheet of several pages can take several exchanges. Always check the result in the Editor: a transcription can contain errors, and the app would then report them as playing mistakes.</p>

<h2>What Claude sees and what it can change</h2>
<ul>
<li>It sees the tab open in the Editor, the song and the loop of the Song screen, and the PDFs or pictures on the disk whose path it is given. It has no access to your playing history or the rest of your PC.</li>
<li>All its changes go through the Editor: you see them and “Undo” undoes them. A tab it creates is saved at once in the app's sheets folder; its later changes are only written when the tab is saved.</li>
<li>The app's server only listens on your PC (<code>127.0.0.1</code>) and refuses requests coming from a web page.</li>
<li>The pages read and your exchanges go through your Claude account, under Anthropic's terms.</li>
</ul>

<h2>If it does not work</h2>
<ul>
<li><b>guitar-teacher does not appear in Claude Desktop:</b> most often the configuration file contains an error (a comma too many or missing, a <code>\</code> not doubled) or Claude Desktop was not quit completely. Reopen the file with <b>Edit Config</b> to be sure you correct the right one: Claude Desktop installed from the Microsoft Store does not keep its configuration in the same place as the downloaded version.</li>
<li><b>Claude says Guitar Teacher does not answer:</b> the app may be stuck or was closed during the exchange. Start it again, then ask again.</li>
<li><b>Port already in use:</b> the Editor's header says so. Another program uses port 7337; close it or restart the PC.</li>
<li><b>Logs:</b> Claude Desktop keeps them in the <code>logs</code> folder next to its configuration file (<code>mcp-server-guitar-teacher.log</code>). Attach them if you report a problem.</li>
<li><b>A Guitar Teacher update does not install:</b> quit Claude Desktop completely, as it can keep files of the app open, then start Guitar Teacher again.</li>
</ul>

<h2>With Claude Code</h2>
<p>If you use Claude Code, one command is enough, with Guitar Teacher running:</p>
<pre><code>claude mcp add --transport http --scope user guitar-teacher http://127.0.0.1:7337/mcp</code></pre>
<p>In Claude Code, <code>/mcp</code> shows the state of the connection.</p>'''),
    'progression.html': dict(
        title='Your progress' + T, fil='Playing › Your progress', h1='Your progress',
        chapo='Each session is kept on your PC: score, tempo, duration and the passages that resist.',
        body='''<p>The <b>History</b> screen shows your progress song by song: score and tempo session after session, the passages that keep coming back in the mistakes, and the details of each session. Pauses do not count in the time played.</p>
<p>This data stays in <code>%APPDATA%\\GuitarTeacher</code>: it is sent nowhere.</p>
<h2>Your loops, day after day</h2>
<p>The laps of each loop are kept with their session. On the History screen, “Your loops” shows, for the loops practised on the song, the mean score of the complete laps day by day, with the number of laps and the tempo, and the change since the first day. The details of each session also give the score of its laps.</p>
<p>Deleting a song from the library also deletes its laps. The library export does not take them along.</p>'''),
    'son.html': dict(
        title='The guitar sound (Guitar Rig)' + T, fil='Going further › The guitar sound (Guitar Rig)', h1='The guitar sound (Guitar Rig)',
        chapo='With nothing more, you hear the guitar\'s direct sound. Guitar Rig 7 Player, free, adds amp sounds.',
        body='''<ol class="pas">
<li><span><b>Install Native Access</b> (Native Instruments, free account), then <b>Guitar Rig 7 Player</b>.</span></li>
<li><span><b>Audio screen, Effect:</b> “Load”. It is loaded again at each start.</span></li>
<li><span><b>Song screen:</b> the sound is chosen among Clean, Crunch, Distorted and Lead, and stays attached to the song. A sound tweaked in Guitar Rig can be saved for the song.</span></li>
</ol>
<div class="encadre"><span><b>Volume.</b> The Lead sound is much louder than Clean: turn the headphones down before trying it.</span></div>
<p>The detection always reads the guitar <b>before</b> the effect: the chosen sound does not change the mistakes reported.</p>'''),
}

HEADER = '''<header class="top">
  <a class="brand" href="/"><img class="logo" src="/images/icone-96.png" width="48" height="48" alt="">Guitar Teacher{small}</a>
  <nav class="site" aria-label="Site">{nav}</nav>
</header>'''
FOOTER = '''<footer>
  <div class="wrap">
    <span>Guitar Teacher {{VERSION}} · personal project, free software (AGPLv3)</span>
    <nav aria-label="Links"><a href="/aide/">Help</a><a href="/confidentialite.html">Privacy</a><a href="https://github.com/fcourtaud/guitar-teacher">Source code</a></nav>
  </div>
</footer>'''

HOME = '''<div class="wrap">
''' + HEADER.format(small='', nav='''
    <a href="#fonctions">What it does</a><a href="#materiel">Gear</a><a href="/aide/">Help</a><a class="cta" href="#telecharger">Download</a>
  ''') + '''

<section class="hero">
  <div>
    <span class="pastille">For Windows 10 and 11</span>
    <h1>Play your real guitar. The app listens.</h1>
    <p>Guitar Teacher shows the score and the tab, listens to every note you play and tells you, note by note, what sounded right, what was wrong, early or late, and which string of a chord did not ring.</p>
    <div class="boutons">
      <a class="bouton" href="#telecharger"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Download for Windows</a>
      <a class="bouton second" href="/aide/">Read the help</a>
    </div>
    <span class="meta">Version {{VERSION}} · Windows 10 or 11, 64-bit · updates itself · free and open source</span>
  </div>
  <div class="visuel"><img class="capture" src="/images/en-jeu.png" alt="The play screen: the score marked note by note and the neck showing the chord to play" width="1920" height="1200"></div>
</section>
</div>

<div class="bande" id="fonctions"><div class="wrap"><section class="bloc">
  <h2>A teacher who hears everything, without judging you</h2>
  <div class="grille">
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 12h3l3-8 4 16 3-8h5"></path></svg></span><b>It listens to every note</b><span>Your guitar goes through your audio interface. The app recognises the note played, even within a chord, and compares it with the score.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 7v5l3 3M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z"></path></svg></span><b>It waits for you</b><span>In wait mode, the score stops on the note to play until you find it. Ideal for learning a passage.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 6h16M4 10h16M4 14h16M4 18h16"></path></svg></span><b>It shows where it goes wrong</b><span>A muted string in a chord, a note played 70 ms late: everything shows on the score, the tab and the neck.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20V10M10 20V4M16 20v-8M22 20H2"></path></svg></span><b>It tracks your progress</b><span>Every session is kept: score, tempo, passages that resist. It tells you when to speed up.</span></div>
  </div>
</section></div></div>

<div class="wrap">
<section class="bloc">
  <h2>Three steps</h2>
  <ol class="etapes">
<li><span class="n">1</span><span><b>Plug in your guitar</b><span>Into your audio interface, headphones included. The app sets up the rest and tunes your guitar.</span></span></li>
<li><span class="n">2</span><span><b>Open a song</b><span>A Guitar Pro file, a text tab, or a PDF sheet transcribed by an AI model.</span></span></li>
<li><span class="n">3</span><span><b>Play</b><span>Slowly at first, looping the hard passage, then at tempo.</span></span></li>
  </ol>
</section>

<section class="bloc" id="pourquoi">
  <h2>Why this app?</h2>
  <div class="genese">
<p>I was looking for a free tool to practise guitar at home: one that would make it easy to take up the pieces my teacher gives me, and to work on them again between two lessons, knowing what goes well and what doesn't. I didn't find one, so I built it.</p>
<p>Guitar Teacher is a modest tool. It grows with the needs I meet every day as I learn. It is free, is not meant to become paid, and has a single aim: to be useful to the guitar community. If you are a guitar teacher, I would be very glad to see you use it with your students.</p>
<h3>Contributing</h3>
<p>All feedback is welcome on the <a href="https://github.com/fcourtaud/guitar-teacher">project's GitHub page</a>: a bug, an idea, a song that doesn't come out right.</p>
<p>Above all, I am looking for highly skilled guitarists to improve the detection engine, the trickiest part of the project. While playing, they spot what the app hears wrong: a right note counted as wrong, or the other way round. Their sessions, sent with a contributor code, then help me fix the detection. The code is free, like everything else: to ask for one, write to <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> with a few words about your level, what you play and your gear.</p>
  </div>
</section>

<section id="telecharger" class="telecharger">
  <div id="materiel">
    <h2>What you need</h2>
    <ul>
      <li>A PC running Windows 10 (version 2004 or later) or Windows 11, 64-bit. Nothing else to install.</li>
      <li>An audio interface with an ASIO driver (Focusrite Scarlett, Behringer UMC, Steinberg…), with the manufacturer's driver.</li>
      <li>Your guitar in the interface's instrument input, and headphones plugged into it.</li>
      <li>Optional: Guitar Rig 7 Player (free) for amp sounds.</li>
    </ul>
  </div>
  <div>
    <a class="bouton" href="/maj/win/GuitarTeacher-win-Setup.exe"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Download Guitar Teacher {{VERSION}}</a>
    <span class="meta" style="text-align:center">GuitarTeacher-win-Setup.exe · {{SETUP_MB}} MB · released {{DATE}} · installs without administrator rights</span>
    <p class="note">If Windows shows “Windows protected your PC”: click “More info”, then “Run anyway”. After that, the app updates itself.</p>
<!-- EDGE:BEGIN (Microsoft Edge labels in English: not checked on screen; remove once the installer is signed) -->
    <details class="edge">
      <summary>Downloading with Microsoft Edge</summary>
      <p>Edge may say the file “isn't commonly downloaded” and offer to delete it: the installer is new and not signed. To keep it: “…” on the download, “Keep”, then the small arrow ⌄ of the “Delete” button and “Keep anyway” (the big blue button deletes the file). <a href="/aide/installer.html#edge">Step by step</a>.</p>
    </details>
<!-- EDGE:END -->
    <a href="/aide/installer.html" style="text-align:center">Step-by-step installation</a>
  </div>
</section>

</div>
''' + FOOTER

PRIVACY = '''<div class="wrap">
''' + HEADER.format(small=' <small>· Privacy</small>', nav='<a href="/">Home</a><a href="/aide/">Help</a><a class="cta" href="/#telecharger">Download</a>') + '''
<section class="politique">
  <h2>Privacy policy</h2>
  <p>Guitar Teacher is a desktop application. Your sessions, your history, your library, your settings and your recordings stay on your PC, in <code>%APPDATA%\\GuitarTeacher</code>. The app has no account, no advertising, no audience measurement.</p>
  <h3>What leaves your PC</h3>
  <ul>
    <li><b>The update check.</b> At start-up and then every hour, the app asks the server <code>guitar-teacher.cheapbutsmart.com</code> for the list of published versions, and downloads the new version when there is one. As with any request on the Internet, the server sees your IP address; it receives nothing else and only keeps the usual technical logs. This check is announced at the first start, and you can turn it off at any time: logo at the top left of the app, “Check for updates”.</li>
    <li><b>The conversion of a sheet, only when you ask for it.</b> When you click “Convert” in the Editor, the pages of the chosen sheet are sent to the AI service you set up yourself (the Anthropic API, or an OpenAI-compatible router of your choice), with your own key. That service applies its own privacy policy. With no key set, nothing is sent.</li>
    <li><b>Your sessions, only if you are a contributor and chose it.</b> With contributor mode on, the option “Send my sessions to the developer automatically” ticked and a contributor code given by the developer, each recorded session goes, when no song is playing, to the server <code>guitar-teacher.cheapbutsmart.com</code>. A session contains: the raw sound of your guitar during the session (no microphone; a session without mistakes goes without the sound), the expected notes and what the app heard and judged, the session's settings (tempo, tolerances, latency, name of the audio interface and of its inputs), the date and time of the session, the versions of the app and of the engine, and the file of the song played with its title and artist. Neither your name nor any path of your PC. Your contributor code comes with the upload: it lets the server know which contributor the session comes from. Only the developer has access to it, to replay the session and improve the detection. To stop: untick the option or “Forget” the code, in the Audio › Tools screen. To have what was sent deleted: ask the developer (GitHub issue or directly), who erases it from the server and from their PC.</li>
  </ul>
  <h3>What never leaves</h3>
  <ul>
    <li>The sound of your guitar, your sessions and your history, except the sending of sessions described above, which you choose yourself. Without it, contributor mode, off by default, produces a zip file on your Desktop: you decide whether or not to pass it on.</li>
    <li>Your contributor code: it is kept in Windows Credential Manager and is only sent to the developer's server.</li>
    <li>Your API keys: they are kept in Windows Credential Manager and are only sent to the service they belong to.</li>
  </ul>
  <p>The app's “Help” button (or the F1 key) opens a page of this website in your browser: it is a visit to the site like any other, made only when you click.</p>
  <p>The app's MCP server (for Claude Desktop or Claude Code) only listens on your PC (<code>127.0.0.1</code>): it cannot be reached from the network.</p>
  <p>This website itself uses no cookie, no tracker, and no font or script from another site.</p>
  <p class="meta">Questions: <a href="https://github.com/fcourtaud/guitar-teacher/issues">issues of the GitHub repository</a>.</p>
</section>
</div>
''' + FOOTER

TOP = {
    'index.html': dict(title='Guitar Teacher — learn the guitar on your real guitar',
                       desc='Guitar Teacher shows the tab, listens to every note you play on your guitar and tells you what was right, wrong, early or late.',
                       body=HOME),
    'confidentialite.html': dict(title='Privacy — Guitar Teacher',
                                 desc='What Guitar Teacher sends over the Internet, and what never leaves your PC.',
                                 body=PRIVACY),
}
