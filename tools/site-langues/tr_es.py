# Spanish pages of the site (lot 22).
CHROME = [
    ('Guitar Teacher <small>· Aide</small>', 'Guitar Teacher <small>· Ayuda</small>'),
    ('<a href="/">Accueil</a><a href="/confidentialite.html">Confidentialité</a><a class="cta" href="/#telecharger">Télécharger</a>',
     '<a href="/">Inicio</a><a href="/confidentialite.html">Privacidad</a><a class="cta" href="/#telecharger">Descargar</a>'),
    ('aria-label="Chapitres"', 'aria-label="Capítulos"'),
    ('<span class="groupe">Bien démarrer</span>', '<span class="groupe">Primeros pasos</span>'),
    ('<span class="groupe">Jouer</span>', '<span class="groupe">Tocar</span>'),
    ('<span class="groupe">Aller plus loin</span>', '<span class="groupe">Más funciones</span>'),
    ('<span class="groupe">Dépannage</span>', '<span class="groupe">Solución de problemas</span>'),
    ('projet personnel, libre (AGPLv3)', 'proyecto personal, software libre (AGPLv3)'),
    ('<nav aria-label="Liens"><a href="/aide/">Aide</a><a href="/confidentialite.html">Confidentialité</a>',
     '<nav aria-label="Enlaces"><a href="/aide/">Ayuda</a><a href="/confidentialite.html">Privacidad</a>'),
    ('>Code source</a>', '>Código fuente</a>'),
]
COMMON = []
CHAPTERS = [
    ('Ce qu&#x27;il te faut', 'Lo que necesitas'),
    ('Installer', 'Instalar'),
    ('Régler l&#x27;audio', 'Configurar el audio'),
    ('Caler le temps', 'Calibrar el tiempo'),
    ('Accorder la guitare', 'Afinar la guitarra'),
    ('Jouer un morceau', 'Tocar una canción'),
    ('Lire les fautes', 'Leer los fallos'),
    ('Le mode attente et la boucle', 'El modo espera y el bucle'),
    ('Travailler le rythme', 'Trabajar el ritmo'),
    ('Ta progression', 'Tu progreso'),
    ('Le son de la guitare (Guitar Rig)', 'El sonido de la guitarra (Guitar Rig)'),
    ('Enregistrer une idée', 'Grabar una idea'),
    ('Importer une partition PDF', 'Importar una partitura PDF'),
    ('Travailler avec Claude Desktop', 'Trabajar con Claude Desktop'),
    ('Envoyer un retour au développeur', 'Enviar comentarios al desarrollador'),
    ('En cas de problème', 'Si algo falla'),
    ('Mises à jour', 'Actualizaciones'),
    ('Nouveautés', 'Novedades'),
    ('Désinstaller', 'Desinstalar'),
]
T = ' — ayuda de Guitar Teacher'

MATERIEL = dict(
    title='Lo que necesitas' + T, fil='Primeros pasos › Lo que necesitas', h1='Lo que necesitas',
    chapo='Una guitarra eléctrica o electroacústica, una interfaz de audio y un PC con Windows: nada más.',
    body='''<ul>
<li>Un PC con <b>Windows 10</b> (versión 2004 o posterior) o <b>Windows 11</b>, de 64 bits. No hay que instalar nada más: .NET y el motor de audio vienen incluidos.</li>
<li>Una <b>interfaz de audio con controlador ASIO</b> (Focusrite Scarlett, Behringer UMC, Steinberg…), con el controlador del fabricante instalado. La app se desarrolla con una Focusrite Scarlett Solo.</li>
<li>Unos <b>auriculares</b> conectados a la interfaz: en ellos oyes la guitarra, a través de la app.</li>
<li>La <b>guitarra</b>, conectada a la entrada de instrumento (jack) de la interfaz.</li>
<li>Opcional: <b>Guitar Rig 7 Player</b> (gratuito, Native Instruments) para los sonidos de amplificador. Ver <a href="son.html">El sonido de la guitarra</a>.</li>
</ul>
<div class="encadre"><span><b>¿Sin interfaz de audio?</b> Un cable guitarra-USB con el controlador ASIO4ALL puede servir, pero el retraso y la calidad de la señal son peores. La detección trabaja con el sonido sin procesar de la guitarra: cuanto más limpio, mejor oye.</span></div>''')

PAGES = {
    'nouveautes.html': dict(
        title='Novedades — ayuda de Guitar Teacher', fil='Solución de problemas › Novedades', h1='Novedades',
        chapo='Lo que cambia de una versión a otra. Las copias instaladas se actualizan solas.',
        body=r'''<h2>Versión 0.24.0</h2>
<ul>
<li><b>Tocar a tiempo ya no se juzga «tarde» por culpa del equipo.</b> Mientras tu interfaz no esté calibrada, la app tiene en cuenta la latencia que anuncia su controlador. Las pantallas de la canción y del ritmo avisan de que falta calibrarla. <a href="/aide/calage.html">Calibrar el tiempo</a></li>
<li><b>Se detecta un retraso constante.</b> Si casi todas tus notas llegan tarde con el mismo retraso, la pantalla de la canción te lo dice y propone calibrar: seguramente es eso, no tu forma de tocar.</li>
<li><b>Una calibración más justa.</b> Ya no baja de la latencia del controlador, aunque toques un poco antes de los clics. Las calibraciones ya hechas también se corrigen: tus notas pueden juzgarse más adelantadas que antes.</li>
<li><b>El búfer cambiado desde el panel del controlador</b> recupera la calibración que le corresponde, sin volver a abrir la interfaz.</li>
</ul>

<h2>Versión 0.23.0</h2>
<ul>
<li><b>Trabajar el ritmo.</b> Las flechas ↓ ↑, los signos ⊓ V y los golpes apagados x de una partitura rasgueada se leen y se muestran en la tablatura con el nombre de los acordes, y los acordes rasgueados se evalúan. La nueva pantalla «Trabajar el ritmo» muestra el patrón en grande: lo escuchas a tu tempo, luego lo tocas con las cuerdas apagadas, y cada flecha se pone verde, naranja o roja según el golpe caiga a tiempo o no. La canción necesita rasgueo escrito. <a href="/aide/rythme.html">Trabajar el ritmo</a></li>
<li><b>Las vueltas del bucle.</b> Cada vuelta se puntúa: «Vuelta 7 — 80 % (vuelta 6: 70 %)» mientras tocas, una curva de las vueltas en el balance de la sesión y «Tus bucles», día tras día, en el Historial. <a href="/aide/attente-boucle.html">El modo espera y el bucle</a> · <a href="/aide/progression.html">Tu progreso</a></li>
<li><b>Acelerar cuando sale bien.</b> Como opción, el tempo sube tras dos vueltas seguidas sin fallos, nunca mientras quede un fallo, y más cuanto mejor te sale. La subida se anuncia en pantalla y con una voz en los auriculares.</li>
<li><b>Escuchar la canción.</b> Bajo los ajustes, la app toca la canción tal como debe tocarse, al tempo elegido, con metrónomo si quieres. No se puntúa nada. <a href="/aide/jouer.html#ecouter">Escuchar la canción</a></li>
<li><b>Al tocar.</b> El ajuste con el que la app toca contigo se llama ahora «Tocar acompañado»: al 100 % suena tan fuerte como tu guitarra, al 0 % se calla. <kbd>Espacio</kbd> pausa y reanuda. «Volver al principio» (tecla <kbd>Inicio</kbd>) vuelve a empezar desde el principio del bucle o de la canción, con la cuenta previa, y propone poner los contadores a cero. El ordenador ya no entra en suspensión mientras la canción está sonando. <a href="/aide/jouer.html">Tocar una canción</a></li>
<li><b>Ordenar la biblioteca.</b> Etiquetas («blues», «profe»…) en chips para filtrar, entre ellas «Sin etiqueta» para encontrar lo que aún no está ordenado, y colecciones: listas numeradas, en orden, como un método. La exportación y la importación las conservan. <a href="/aide/jouer.html#ranger">Ordenar: etiquetas y colecciones</a></li>
<li><b>Partituras sin tablatura.</b> Se puede importar una partitura solo en notación clásica: se leen las notas y la app elige las cuerdas y los trastes, respetando las digitaciones escritas. <a href="/aide/pdf.html">Importar una partitura PDF</a></li>
<li><b>Corregido.</b> La primera nota ya no se cuenta como tocada antes de que hayas tocado nada.</li>
</ul>'''),
    'index.html': MATERIEL,
    'materiel.html': MATERIEL,
    'accorder.html': dict(
        title='Afinar la guitarra' + T, fil='Primeros pasos › Afinar la guitarra', h1='Afinar la guitarra',
        chapo='Un afinador de aguja, y una comprobación de la afinación al abrir cada canción.',
        body='''<p>Pantalla <b>Afinador</b>: elige la afinación (estándar, drop D, medio tono más baja, drop C#…) y toca cada cuerda al aire. Se muestran la nota, la desviación en cents y la cuerda más cercana; la aguja se queda en el centro cuando la cuerda está afinada.</p>
<p>Al abrir una canción, la app comprueba la afinación que pide: te propone tocar las cuerdas una a una, de la 6.ª a la 1.ª. «Omitir» se salta este paso.</p>'''),
    'rythme.html': dict(
        title='Trabajar el ritmo' + T, fil='Tocar › Trabajar el ritmo', h1='Trabajar el ritmo',
        chapo='Para una canción rasgueada: escuchar el patrón, tocarlo con las cuerdas apagadas hasta que cada golpe caiga a tiempo, y luego tocarlo en la tablatura.',
        body='''<p>En una partitura rasgueada, cada golpe tiene un sentido: una flecha ↓ o ↑ junto al acorde, o los signos ⊓ (hacia abajo) y V (hacia arriba) sobre el pentagrama. Una x en las cuerdas marca un golpe apagado: la mano izquierda se apoya en las cuerdas sin apretar y el golpe chasquea sin nota. La app muestra estas flechas en la tablatura, con el nombre del acorde.</p>
<h2>La canción necesita rasgueo escrito</h2>
<p>El trabajo del ritmo parte de los golpes escritos en la partitura. El botón <b>«Trabajar el ritmo»</b> está siempre en la pantalla Canción, pero queda en gris mientras la canción no tenga ningún golpe rasgueado; su información emergente dice por qué. Una tablatura de notas sueltas (riff, arpegio, melodía) o una tabla de acordes sin flechas no da ningún patrón que trabajar.</p>
<p>Para tener una canción rasgueada:</p>
<ul>
<li>importa una partitura con las flechas ↓ ↑ o los signos ⊓ V: un archivo Guitar Pro, o un PDF leído por Claude (ver <a href="/aide/pdf.html">Importar una partitura PDF</a>). Los golpes entran con las notas;</li>
<li>o escríbelos tú mismo en el Editor, justo después del acorde: <code>{sd}</code> para ⊓ (hacia abajo), <code>{su}</code> para V (hacia arriba), <code>{bd}</code> y <code>{bu}</code> para las flechas ↓ ↑, y <code>x</code> en lugar de los trastes para un golpe apagado, por ejemplo <code>(x.4 x.5 x.6).8{sd}</code>.</li>
</ul>
<p>La pantalla que se abre toma el patrón del pasaje: el del bucle si está activo, si no los primeros compases rasgueados. Si el bucle solo contiene notas sueltas, toma también los primeros compases rasgueados: pon el bucle sobre un pasaje rasgueado para trabajar ese. Si se repiten dos o cuatro compases, guarda una sola vuelta.</p>

<h2>1. Escuchar el patrón</h2>
<p>Las flechas aparecen en grande, sobre los tiempos contados «1 & 2 &». Ajusta el tempo con el control deslizante, sin cambiar la canción, y luego <b>«Escuchar el patrón»</b>: la guitarra guía lo toca en bucle en los auriculares, con el metrónomo si lo dejas marcado. La casilla del golpe que suena se ilumina.</p>

<h2>2. Tocar con cuerdas apagadas</h2>
<p><b>«Tocar con cuerdas apagadas»</b>: tras un compás de cuenta atrás, rasguea el patrón con la mano izquierda apoyada en las cuerdas. Solo cuenta el momento de cada golpe, no las notas. Cada flecha se colorea en su golpe:</p>
<table>
<tr><th>Color</th><th>Significado</th></tr>
<tr><td>Verde</td><td>A tiempo, dentro de la tolerancia elegida en la pantalla Canción (80 ms en Normal).</td></tr>
<tr><td>Naranja</td><td>Un poco adelantado o atrasado: hasta el doble de la tolerancia (de 80 a 160 ms en Normal). Se oye que arrastra o que corre.</td></tr>
<tr><td>Rojo</td><td>Muy desfasado, olvidado o un golpe de más.</td></tr>
</table>
<p>En cada vuelta, la app hace la cuenta («7 de 8 golpes a tiempo») y guarda las últimas vueltas. Tras tres vueltas seguidas todo en verde, propone <b>«Tocar en la tablatura»</b>. Cambiar el tempo pone la cuenta a cero.</p>

<h2>3. Tocar en la tablatura</h2>
<p>De vuelta en la pantalla Canción, toca el pasaje de verdad. Un acorde rasgueado es correcto cuando su ataque cae a tiempo y suenan la mayoría de sus cuerdas; si faltan demasiadas, es un «acorde incompleto», y si las notas oídas son las de otro acorde, un «acorde equivocado». Un golpe apagado no tiene altura: solo se juzga su ataque.</p>
<div class="encadre"><span><b>El sentido de los golpes no se comprueba.</b> Las flechas dicen cómo tocar, pero la app no oye de forma fiable si un golpe va hacia abajo o hacia arriba: las cuerdas de un acorde rasgueado empiezan con pocos milisegundos de diferencia, demasiado poco para decidirlo en una guitarra real.</span></div>'''),
    'attente-boucle.html': dict(
        title='El modo espera y el bucle' + T, fil='Tocar › El modo espera y el bucle', h1='El modo espera y el bucle',
        chapo='Dos herramientas para aprender un pasaje difícil: la partitura que te espera y el bucle.',
        body='''<h2>El modo espera</h2>
<p>La partitura avanza hasta la nota siguiente y se detiene en ella. Vuelve a avanzar en cuanto la tocas bien. Una nota falsa antes de la buena cuenta en el resumen: la puntuación refleja tus intentos, no solo la nota que al final encontraste.</p>
<h2>El bucle</h2>
<p>Activa «Bucle» y elige los compases. Para un bucle más preciso: <kbd>Mayús</kbd> + clic en una nota de la partitura y luego <kbd>Mayús</kbd> + clic en otra. El bucle también funciona en modo espera.</p>
<h2>Las vueltas del bucle</h2>
<p>Cada pasada completa del bucle, de su inicio a su final, es una <b>vuelta</b>. Mientras tocas, la franja de arriba muestra la vuelta en curso y la anterior, por ejemplo «Vuelta 7 — 80 % (vuelta 6: 70 %)». El porcentaje se calcula como la puntuación de la sesión: notas correctas sobre notas juzgadas, y las notas de más cuentan como fallos.</p>
<p>Una vuelta cortada se guarda pero queda fuera de la curva: volver al inicio, un clic en la partitura, el bucle o el tempo cambiados a mitad de vuelta, una pausa de más de 10 segundos. Una pausa corta con <kbd>Espacio</kbd>, retomada antes de 10 segundos, conserva la vuelta: sigue donde la dejaste.</p>
<p>En modo espera, una vuelta sale bien cuando cada nota es correcta al primer intento: una nota falsa antes de la buena sigue siendo un fallo de la vuelta, aunque la partitura acabe avanzando.</p>
<p>Al final de la sesión, el balance muestra las vueltas en una pequeña curva: una barra por vuelta, su puntuación encima, su número y su tempo debajo. Las vueltas interrumpidas aparecen en gris.</p>
<h2>Acelerar cuando sale bien</h2>
<p>La opción «Acelerar cuando sale bien» está en los ajustes, apagada al principio. El tempo sube tras <b>2 vueltas seguidas sin ningún fallo</b>, nunca mientras quede un fallo. La subida sigue a tu acierto: cuantas más de tus últimas 4 vueltas a ese tempo salen sin fallos, mayor es, de 2 a 5 puntos. Se detiene en el tempo de la canción (100 %).</p>
<p>La subida se anuncia hacia el final de la vuelta, en pantalla («La próxima vuelta será más rápida: 84 → 88») y con una voz en los auriculares («Más rápido: 88»). La vuelta siguiente empieza al nuevo tempo. Si Windows no tiene voz para el idioma de la aplicación, la sustituye una señal breve de dos notas. La casilla «Aviso por voz» quita la voz.</p>
<p>«Volver al tempo anterior» anula la última subida. Tras <b>3 vueltas seguidas por debajo del 60 %</b>, la aplicación vuelve sola al tempo anterior, nunca por debajo del que elegiste. Cambiar el tempo a mano empieza de cero. El pequeño botón de ajustes junto a la opción cambia el número de vueltas sin fallos, la mayor subida y el tempo máximo.</p>'''),
    'audio.html': dict(
        title='Configurar el audio' + T, fil='Primeros pasos › Configurar el audio', h1='Configurar el audio',
        chapo='Imprescindible en el primer inicio: la app tiene que oír tu guitarra y devolvértela a los auriculares. El ajuste se guarda y la interfaz se vuelve a abrir sola.',
        body='''<ol class="pas">
<li><span><b>Abre la pantalla Audio</b>, abajo en la columna de la izquierda.</span></li>
<li><span><b>Elige tu interfaz</b>: tipo de controlador ASIO, luego el controlador de tu interfaz, por ejemplo «Focusrite USB ASIO», y «Aplicar». La entrada y la salida pasan por la misma interfaz.</span></li>
<li><span><b>Elige la entrada de la guitarra</b> y vuelve a pulsar «Aplicar». En una Scarlett Solo es «2 · Input 2»; en otras, a menudo la entrada 1. Toca: el nivel de la guitarra debe moverse.</span></li>
<li><span><b>Frecuencia y búfer:</b> 48 000 Hz y 128 muestras. Si oyes chasquidos, pasa a 256; si todo suena limpio, 64 reduce aún más el retraso.</span></li>
<li><span><b>Ajusta la ganancia de la interfaz</b> tocando fuerte: su piloto debe quedarse en verde, nunca en rojo. Desactiva el «Direct Monitor» de la interfaz; si no, te oirás dos veces.</span></li>
<li><span><b>Activa la escucha en auriculares</b>: tu guitarra pasa por la app, y por Guitar Rig si está cargado, antes de llegar a los auriculares.</span></li>
</ol>
<div class="encadre"><span><b>La trampa de la lista de canales.</b> Muestra los canales de la interfaz abierta. Elige la interfaz, ábrela con «Aplicar» y solo entonces elige el canal.</span></div>
<div class="encadre danger"><span><b>Evita «Windows Audio (Exclusive Mode)».</b> Provocó pantallazos azules en el PC de desarrollo. Quédate con ASIO; sin controlador ASIO del fabricante, ASIO4ALL puede servir.</span></div>'''),
    'calage.html': dict(
        title='Calibrar el tiempo' + T, fil='Primeros pasos › Calibrar el tiempo', h1='Calibrar el tiempo',
        chapo='Entre el momento en que se pulsa la cuerda y el momento en que la app recibe el sonido pasan unos milisegundos. La calibración mide ese retraso para no juzgar tus notas «retrasadas» por error.',
        body='''<ol class="pas">
<li><span><b>Pantalla Audio, calibración del tiempo:</b> haz clic en «Calibrar ahora».</span></li>
<li><span><b>Toca en cada clic</b> del metrónomo, con las cuerdas apagadas con la mano izquierda: basta un simple «chk». Hay 4 clics de cuenta previa y luego 16 clics medidos.</span></li>
<li><span><b>Haz clic en «Comprobar la calibración»</b> y vuelve a tocar en los clics: el resultado debe salir en verde (desviación media inferior a 20 ms).</span></li>
</ol>
<p>La calibración vale para una configuración: interfaz, frecuencia y búfer. Repítela si cambia cualquiera de los tres. La app avisa cuando falta para la interfaz abierta.</p>'''),
    'contributeur.html': dict(
        title='Enviar comentarios al desarrollador' + T, fil='Más funciones › Enviar comentarios al desarrollador', h1='Enviar comentarios al desarrollador',
        chapo='El modo colaborador graba tus sesiones para que el desarrollador pueda reproducirlas tal cual y mejorar la app.',
        body='''<p>Está <b>desactivado por defecto</b>. Actívalo en la pantalla Audio si quieres ayudar a mejorar la detección.</p>
<h2>Qué se graba</h2>
<ul>
<li>Solo la guitarra, tal como la oye la app, antes de cualquier efecto. Sin micrófono.</li>
<li>Lo que la app oyó y evaluó, nota a nota, y los ajustes de la sesión.</li>
<li>El archivo de la canción tocada.</li>
</ul>
<h2>Enviar tus sesiones</h2>
<p><b>A mano:</b> pantalla Audio › Herramientas › «Exportar para el desarrollador…» crea un archivo zip en tu Escritorio, que tú mismo envías si quieres, por ejemplo adjuntándolo a una incidencia en <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>
<p><b>Automáticamente:</b> si el desarrollador te ha dado un <b>código de colaborador</b>, pégalo en pantalla Audio › Herramientas › «Código de colaborador», haz clic en «Guardar» y luego en «Probar», y marca «Enviar mis sesiones automáticamente al desarrollador». Para pedir un código, gratuito, escribe a <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> contando en pocas palabras tu nivel, lo que tocas y tu equipo.</p>
<ul>
<li>Cada sesión se envía sola unos segundos después de terminar, y nunca mientras tocas. Sin conexión, se envía más tarde.</li>
<li>El código se guarda en el Administrador de credenciales de Windows, no en un archivo.</li>
<li>El panel indica cuántas sesiones se han enviado y cuántas esperan.</li>
<li>Para parar: desmarca la opción u «Olvida» el código. Qué se envía y cómo pedir que se borre: ver la <a href="/confidentialite.html">política de privacidad</a>.</li>
</ul>'''),
    'depannage.html': dict(
        title='Si algo falla' + T, fil='Solución de problemas › Si algo falla', h1='Si algo falla',
        chapo='Los problemas más habituales y qué hacer.',
        body='''<table>
<tr><th>Problema</th><th>Qué hacer</th></tr>
<tr><td>No hay sonido en los auriculares</td><td>Pantalla Audio: ¿está abierta la interfaz («Aplicar»)? ¿Está activada la escucha en auriculares? ¿Está subido el volumen de auriculares de la interfaz?</td></tr>
<tr><td>El nivel de la guitarra no se mueve</td><td>Canal equivocado: elige la otra entrada y luego «Aplicar».</td></tr>
<tr><td>Chasquidos</td><td>Sube el búfer a 256 muestras y vuelve a calibrar el tiempo.</td></tr>
<tr><td>Notas correctas contadas como retrasadas</td><td>Falta la calibración del tiempo o ya no corresponde a la configuración: vuelve a hacerla.</td></tr>
<tr><td>La app no se cierra</td><td>Un plugin o un controlador ya no responde; la app se cierra sola al cabo de 10 segundos.</td></tr>
</table>
<p>¿Un problema que persiste? Abre una incidencia en <a href="https://github.com/fcourtaud/guitar-teacher/issues">GitHub</a>.</p>'''),
    'desinstaller.html': dict(
        title='Desinstalar' + T, fil='Solución de problemas › Desinstalar', h1='Desinstalar',
        chapo='Como cualquier app de Windows.',
        body='''<p><b>Configuración → Aplicaciones → Aplicaciones instaladas</b>, «Guitar Teacher» y luego «Desinstalar». Se quitan la app, sus accesos directos y sus actualizaciones.</p>
<p>Tus sesiones, tu biblioteca y tus ajustes se quedan en <code>%APPDATA%\\GuitarTeacher</code>, para una futura reinstalación. Borra esa carpeta para eliminarlo todo. Tus posibles claves de API están en el Administrador de credenciales de Windows («GuitarTeacher/…»): quítalas desde la pantalla «Modelo de IA» antes de desinstalar, o en el Administrador de credenciales.</p>'''),
    'enregistrer.html': dict(
        title='Grabar una idea' + T, fil='Más funciones › Grabar una idea', h1='Grabar una idea',
        chapo='Toca una idea con el metrónomo: la app la escribe en tablatura, que luego corriges en el Editor.',
        body='''<ol class="pas">
<li><span><b>Pantalla Grabar:</b> elige el tempo y el compás y empieza a grabar.</span></li>
<li><span><b>Toca</b> con el metrónomo y luego para.</span></li>
<li><span><b>El borrador se abre en el Editor:</b> el texto de la tablatura a la izquierda y su vista a la derecha. Corrige las notas y luego «Tocar esta canción».</span></li>
</ol>'''),
    'fautes.html': dict(
        title='Leer los fallos' + T, fil='Tocar › Leer los fallos', h1='Leer los fallos',
        chapo='Cada nota tocada se rodea en la partitura y la tablatura: en verde si es correcta, en coral si es falsa, en gris si se olvidó.',
        body='''<table>
<tr><th>Veredicto</th><th>Significado</th></tr>
<tr><td>Correcta</td><td>La nota buena, a tiempo.</td></tr>
<tr><td>Falsa</td><td>Otra nota distinta de la escrita.</td></tr>
<tr><td>Fuera de tiempo</td><td>La nota buena, pero demasiado pronto o demasiado tarde. Un punto bajo la nota muestra la desviación, en milisegundos a partir de 40 ms.</td></tr>
<tr><td>Olvidada</td><td>Una nota escrita que no se oyó.</td></tr>
<tr><td>De más</td><td>Una nota oída que no estaba escrita.</td></tr>
<tr><td>Acorde incompleto</td><td>Una cuerda del acorde no sonó: aparece punteada.</td></tr>
</table>
<p>La app no comprueba en qué cuerda se toca la nota: la misma nota tocada en otro lugar del mástil es correcta.</p>
<h2>Los acordes rasgueados</h2>
<p>Un acorde rasgueado (flechas ↓ ↑ o golpes ⊓ V en la partitura) es correcto cuando su ataque cae a tiempo y suenan la mayoría de sus cuerdas: una cuerda fallada no es un fallo. «Acorde equivocado»: las notas oídas no son las del acorde. Un golpe apagado (x) no tiene altura: solo se juzga su ataque, y «golpe apagado olvidado» indica que no se oyó. El sentido de los golpes se muestra, no se comprueba. Para el ritmo solo, ver <a href="rythme.html">Trabajar el ritmo</a>.</p>'''),
    'installer.html': dict(
        title='Instalar' + T, fil='Primeros pasos › Instalar', h1='Instalar',
        chapo='La instalación se hace en tu perfil de Windows, sin permisos de administrador, en pocos segundos.',
        body='''<ol class="pas">
<li><span><b>Descarga</b> <code>GuitarTeacher-win-Setup.exe</code> desde la <a href="/#telecharger">página de inicio</a>.</span></li>
<li><span><b>Ábrelo.</b> Si Windows muestra «Windows protegió su PC», haz clic en «Más información» y luego en «Ejecutar de todas formas». Con Microsoft Edge, ver <a href="#edge">más abajo</a>.</span></li>
<li><span><b>Eso es todo:</b> la app se instala en <code>%LOCALAPPDATA%\\GuitarTeacher</code>, crea un acceso directo en el Escritorio y en el menú Inicio, y se inicia.</span></li>
</ol>
<!-- EDGE:BEGIN (textos de Microsoft Edge en español: no comprobados en pantalla; quitar cuando el instalador esté firmado) -->
<h2 id="edge">Descargar con Microsoft Edge</h2>
<p>Edge puede presentar el instalador como un archivo poco habitual, incluso peligroso, y proponer eliminarlo. Es porque no está firmado («Editor: Desconocido») y es reciente, así que se descarga poco. Viene de este sitio, y su código es público en <a href="https://github.com/fcourtaud/guitar-teacher">GitHub</a>.</p>
<ol class="pas">
<li><span><b>El panel de descargas indica</b> que GuitarTeacher-win-Setup.exe no se descarga con frecuencia y que te asegures de que confías en él antes de abrirlo.</span></li>
<li><span><b>Conserva el archivo:</b> pasa el ratón por la descarga, haz clic en «…» (junto a la papelera) y luego en «Conservar». No hagas clic en «Eliminar».</span></li>
<li><span><b>Se abre una ventana</b> que te pide confirmar que confías en GuitarTeacher-win-Setup.exe. Muestra «Editor: Desconocido» y ofrece «Cancelar» y «Eliminar».</span></li>
<li><span><b>Haz clic en la flechita ⌄ del botón «Eliminar»</b> y luego en «Conservar de todos modos». Cuidado: el botón azul grande «Eliminar» borra el archivo; solo la flecha da acceso a «Conservar de todos modos».</span></li>
<li><span><b>Abre el archivo.</b> Si Windows muestra «Windows protegió su PC»: «Más información» y luego «Ejecutar de todas formas».</span></li>
</ol>
<p>Estos avisos solo afectan a la primera instalación: las actualizaciones automáticas no pasan por el navegador.</p>
<!-- EDGE:END -->
<h2>Primer inicio</h2>
<p>La app busca los dispositivos de audio, lo que puede tardar unos segundos. Guarda en su biblioteca los ejercicios que trae, y los sonidos de guitarra con los que toca la partitura.</p>
<p>Un aviso explica lo que la app envía por Internet: solo la pregunta «¿hay una versión más reciente?». Puedes desactivar esta comprobación enseguida o más tarde. Ver <a href="mises-a-jour.html">Actualizaciones</a> y la <a href="/confidentialite.html">política de privacidad</a>.</p>
<p>Se pasa de una pantalla a otra con la columna de la izquierda: Biblioteca, Canción, Afinador, Historial, Grabar, Editor, y Audio abajo. «Ayuda» (o <kbd>F1</kbd>) abre la página de ayuda de la pantalla mostrada.</p>'''),
    'jouer.html': dict(
        title='Tocar una canción' + T, fil='Tocar › Tocar una canción', h1='Tocar una canción',
        chapo='La pantalla Canción prepara la sesión; «Tocar» pasa a pantalla completa, solo con lo que hay que tocar.',
        body='''<h2>Abrir una canción</h2>
<p>Pantalla <b>Biblioteca</b> y luego «Tocar» en la canción. «Añadir una canción…» acepta archivos Guitar Pro (<code>.gp</code>, <code>.gp3</code> a <code>.gp5</code>, <code>.gpx</code>), alphaTex (<code>.tex</code>) y MusicXML. Los ejercicios que trae la app están ahí desde el primer inicio.</p>
<h2 id="bibliotheque">Tu biblioteca: eliminar, exportar, importar</h2>
<p>Cada tarjeta de la biblioteca tiene un menú <b>«…»</b> (o un clic derecho): <i>Eliminar…</i>, <i>Exportar…</i> y <i>Mostrar el archivo</i>. Para actuar sobre varias canciones, «Seleccionar» arriba de la pantalla: marca las tarjetas («Toda la página» marca la página mostrada) y luego «Exportar (N)» o «Eliminar (N)».</p>
<p><b>Eliminar</b> quita la canción de la biblioteca con su historial: sus sesiones, sus fallos por compás, el punto donde te detuviste y el sonido memorizado para ella. La app pide confirmación y dice cuántas sesiones se borrarán. El archivo, en cambio, se queda en tu disco: al volver a añadirlo, la canción vuelve, sin historial.</p>
<p><b>Exportar</b> escribe un zip (<code>GuitarTeacher-biblioteca-&lt;fecha&gt;.zip</code>) donde elijas. Contiene los archivos de tablatura tal cual y una breve descripción (título, artista, afinación, tempo, cejilla). No incluye nada personal: ni tu historial, ni tus ajustes, ni las rutas de tu PC. Una canción cuyo archivo ha desaparecido se señala y se deja fuera.</p>
<p><b>Importar…</b> abre un zip exportado por Guitar Teacher, o simplemente un zip de tablaturas. La lista de canciones muestra su título, artista, afinación y formato: marca las que quieras («Marcar todo», «Desmarcar todo»). Las que <i>ya están en tu biblioteca</i> (mismo título y mismo artista, o mismo archivo) se señalan y se desmarcan; un archivo ilegible se señala con el motivo y no se puede marcar. Las canciones importadas se copian en <code>%APPDATA%\\GuitarTeacher\\partitions\\importes\\</code>.</p>
<p>Por prudencia, un zip se rechaza entero si contiene una ruta que saldría de su carpeta, más de 200 archivos o más de 100 MB una vez descomprimido. Solo se leen las tablaturas; los demás archivos se dejan fuera.</p>
<div class="encadre"><span><b>Compartir una tablatura</b> es responsabilidad tuya: según la canción, sus derechos no siempre permiten difundirla. Intercambia preferentemente tus propias transcripciones, ejercicios o canciones libres de derechos.</span></div>
<h2 id="ranger">Ordenar: etiquetas y colecciones</h2>
<p><b>Las etiquetas</b> agrupan canciones libremente: «blues», «profe», «para practicar»… Una canción puede tener varias. Menú «…» de una tarjeta, <i>Etiquetas…</i>: escribe una etiqueta (la app propone las que ya existen) o haz clic en una etiqueta ya usada. En el modo «Seleccionar», «Etiquetar (N)» etiqueta de una vez todas las canciones marcadas. «Blues» y «blues» son la misma etiqueta.</p>
<p>Las etiquetas aparecen como pastillas encima de las tarjetas. Un clic en una pastilla muestra solo sus canciones; con varias pastillas, una canción debe tenerlas todas. «Todo» quita el filtro; «Sin etiqueta» muestra solo las canciones que no tienen ninguna. La búsqueda también encuentra las etiquetas, y la app recuerda el filtro de un inicio al siguiente.</p>
<p><b>Una colección</b> guarda sus canciones en un orden, como un método numerado del 1 al 24. Menú «…» de una tarjeta, <i>Añadir a una colección…</i> (o «A la colección (N)» en el modo «Seleccionar»): elige una colección o escribe el nombre de una nueva. La lista a la izquierda de las pastillas muestra una colección: sus canciones numeradas, en su orden, con cuántas están dominadas. En una colección, el menú «…» permite <i>Subir un puesto</i>, <i>Bajar un puesto</i> o <i>Quitar de la colección</i>. Una canción puede estar en varias colecciones.</p>
<p>«Gestionar…» renombra o elimina una etiqueta o una colección; eliminar pide un segundo clic y nunca elimina una canción. «Exportar la colección» pone toda la colección en un zip: las etiquetas y el orden de las colecciones viajan con la exportación, y una importación los recupera, incluso para una canción que ya está en tu biblioteca.</p>
<h2>Preparar la sesión</h2>
<table>
<tr><th>Ajuste</th><th>Efecto</th></tr>
<tr><td>Tempo</td><td>Del 40 al 150 % del tempo escrito.</td></tr>
<tr><td>Precisión</td><td>Principiante (±120 ms, ±45 cents), Normal o Exigente: la desviación tolerada en ritmo y afinación.</td></tr>
<tr><td>Modo espera</td><td>La partitura se detiene en cada nota hasta que se toca la buena.</td></tr>
<tr><td>Bucle</td><td>Repite un pasaje. Ver <a href="attente-boucle.html">El modo espera y el bucle</a>.</td></tr>
<tr><td>Metrónomo, Cuenta previa</td><td>Clics en los auriculares y un compás de cuenta previa antes de empezar.</td></tr>
<tr><td>Tocar acompañado</td><td>La app toca la canción a la vez que tú, en los auriculares. Su volumen: al 100 %, tan fuerte como tu guitarra (la app mide tus ataques); cada paso de 25 % quita 10 dB; al 0 %, apagado.</td></tr>
<tr><td>Sin cejilla</td><td>Para una canción escrita con cejilla y tocada sin ella: las notas esperadas bajan en consecuencia.</td></tr>
</table>
<h2 id="ecouter">Escuchar la canción</h2>
<p>«Escuchar la canción», bajo los ajustes, hace que la app toque la canción tal como debe tocarse, desde donde estás hasta el final, al tempo elegido. No se evalúa nada: ni modo espera, ni bucle, ni cuenta previa, ni sesión. Marca «con metrónomo» para oír también los clics. «Dejar de escuchar», «Tocar» u otra pantalla la detiene, y el cursor vuelve a donde empezó la escucha. El volumen es el de «Tocar acompañado».</p>
<h2>Tocando</h2>
<p>«Tocar» pasa a pantalla completa: la partitura y la tablatura avanzan, el mástil muestra la nota o el acorde que hay que tocar («Ahora») y el siguiente («Después»), y la parte de abajo muestra los últimos veredictos.</p>
<p><kbd>Espacio</kbd> pausa y luego sigue donde se detuvo la canción, sin cuenta previa; también funciona durante la escucha, a pantalla completa o no, pero no mientras escribes en un campo. <kbd>M</kbd> muestra u oculta el mástil, <kbd>Esc</kbd> vuelve a la pantalla Canción, donde «Lo que oyó la app» resume la sesión.</p>
<p><kbd>Inicio</kbd>, o el botón «Volver al principio», vuelve al principio del bucle, o de la canción si no hay bucle; si la canción sonaba, vuelve a empezar, con la cuenta previa si está activada. Si ya se tocaron notas, la app pregunta: «Empezar de cero» pone a cero la puntuación y los contadores (lo tocado queda en tu historial), «Conservar las estadísticas» vuelve al principio sin borrar nada.</p>
<p>Mientras la canción suena, cuenta previa y escucha incluidas, el ordenador no entra en suspensión y la pantalla sigue encendida. En pausa, la suspensión vuelve a estar permitida. Cambiar de pantalla pausa la canción.</p>'''),
    'mises-a-jour.html': dict(
        title='Actualizaciones' + T, fil='Solución de problemas › Actualizaciones', h1='Actualizaciones',
        chapo='La app se actualiza sola, sin permisos de administrador, y nunca te obliga a reiniciar mientras tocas.',
        body='''<ul>
<li><b>Al iniciarse</b>, la app pregunta al servidor <code>guitar-teacher.cheapbutsmart.com</code> si hay una versión más reciente. Si la hay, la instala antes de abrirse; la pregunta nunca la retrasa más de 5 segundos, y sin red se abre con normalidad.</li>
<li><b>Durante una sesión</b>, vuelve a preguntar cada hora. Una nueva versión hace aparecer un botón «Actualización X.Y.Z» abajo en la columna de la izquierda: se instala cuando haces clic en él, nunca por su cuenta.</li>
<li>Las actualizaciones solo descargan las diferencias: unos cientos de KB casi siempre.</li>
<li><b>Tras una actualización</b>, un aviso propone una vez «Ver las novedades»: abre la página <a href="/aide/nouveautes.html">Novedades</a>, que dice qué ha cambiado.</li>
</ul>
<h2>Desactivar la comprobación</h2>
<p>Haz clic en el logo arriba a la izquierda y desactiva «Buscar actualizaciones». La app ya no envía nada. Siempre puedes descargar una nueva versión desde el sitio.</p>
<p>La versión instalada se muestra abajo en la columna de la izquierda.</p>'''),
    'pdf.html': dict(
        title='Importar una partitura PDF' + T, fil='Más funciones › Importar una partitura PDF', h1='Importar una partitura PDF',
        chapo='Un modelo de IA puede transcribir una partitura PDF o una foto a una tablatura jugable, con tu propia clave.',
        body='''<h2>Con el botón «Convertir» del Editor</h2>
<ol class="pas">
<li><span><b>Editor → «Modelo de IA»:</b> elige el servicio (la API de Anthropic, o un router compatible con OpenAI con su dirección), pega tu clave de API y «Guardar». «Probar la conexión» comprueba la clave sin coste.</span></li>
<li><span><b>Editor → «Elegir un PDF…»</b> y luego «Convertir». Una página densa tarda uno o dos minutos.</span></li>
<li><span><b>Compara</b> la vista con el original compás a compás, corrige el texto y luego «Tocar esta canción».</span></li>
</ol>
<div class="encadre"><span><b>Tu clave se queda contigo.</b> Se guarda en el Administrador de credenciales de Windows, nunca en un archivo de la app. La partitura solo se envía al servicio elegido cuando haces clic en «Convertir», y ese servicio te factura cada conversión.</span></div>
<h2>Partituras sin tablatura</h2>
<p>También se acepta una partitura solo en notación clásica (un método de guitarra clásica, por ejemplo). El modelo lee las notas; la app elige por sí misma la cuerda y el traste de cada nota: primero la primera posición y las cuerdas al aire, respetando los dedos, las cuerdas en círculo y los recuadros «Case 5» escritos en la partitura.</p>
<ul>
<li><b>Una sola voz:</b> el bajo y la melodía se juntan; un bajo que se mantiene bajo la melodía suena libremente.</li>
<li><b>Revisa la digitación</b> en el Editor: se calcula, no se lee. Cambia una nota si tu profesor la toca en otro sitio.</li>
<li><b>Las anotaciones a lápiz se ignoran</b>, salvo los números de cuerda en círculo.</li>
<li><b>Lo que no se conserva tal cual:</b> D.C. al Fine y Coda (los compases se escriben en el orden en que se tocan), swing (corcheas rectas), notas «x» percutidas (silencios), la segunda guitarra de un dúo.</li>
</ul>
<h2>Con Claude Desktop</h2>
<p>La app es también un servidor MCP local: Claude Desktop, con tu cuenta de Claude, puede leer una partitura, escribirla en el Editor, comparar su representación con el original y guardar la canción en la biblioteca, sin clave de API. Para conectarlo, ver <a href="/aide/claude.html">Trabajar con Claude Desktop</a>.</p>'''),
        'claude.html': dict(
        title='Trabajar con Claude Desktop' + T, fil='Más funciones › Trabajar con Claude Desktop', h1='Trabajar con Claude Desktop',
        chapo='Con tu cuenta de Claude, Claude Desktop transcribe tus partituras, corrige tus tablaturas y prepara los pasajes para practicar, directamente en la app.',
        body=r'''<h2>Lo que Claude puede hacer con la app</h2>
<ul>
<li><b>Transcribir una partitura PDF o una foto</b> a una tablatura que se puede tocar: lee la partitura página a página, la escribe en el Editor, compara su representación con el original y guarda la canción en tu biblioteca. Sin clave de API: el trabajo lo hace tu cuenta de Claude.</li>
<li><b>Corregir una tablatura</b> abierta en el Editor: una nota, un compás, la afinación, el tempo, la cejilla, los diagramas de acordes. Cada cambio se ve al instante y se deshace con «Deshacer».</li>
<li><b>Escribir una tablatura</b> que le describas («un riff en mi menor, cuatro compases, negra a 90»).</li>
<li><b>Preparar un pasaje para practicar</b> en la pantalla Canción: el bucle en los compases adecuados, al tempo adecuado.</li>
</ul>

<h2>Lo que necesitas</h2>
<ul>
<li><b>Claude Desktop</b>, la aplicación de escritorio de Claude para Windows (<a href="https://claude.ai/download">claude.ai/download</a>), y tu cuenta de Claude. Los intercambios con Guitar Teacher cuentan en tu plan de Claude, como cualquier conversación.</li>
<li><b>Guitar Teacher instalado</b> en el mismo PC.</li>
</ul>

<h2>Conectar Claude Desktop, una sola vez</h2>
<ol class="pas">
<li><span><b>Localiza la ruta de la app.</b> En el Explorador, escribe <code>%LOCALAPPDATA%\GuitarTeacher\current</code> en la barra de direcciones. Haz Mayús + clic derecho en <code>GuitarTeacher.App.exe</code> y luego «Copiar como ruta de acceso». Suele ser <code>C:\Users\<i>tu nombre</i>\AppData\Local\GuitarTeacher\current\GuitarTeacher.App.exe</code>. Esta ruta no cambia con las actualizaciones.</span></li>
<li><span><b>Abre la configuración de Claude Desktop:</b> menú ☰ (o tu nombre) → <b>Configuración</b> → <b>Desarrollador</b> → <b>Editar configuración</b> (en inglés: Settings → Developer → Edit Config). El Explorador se abre en el archivo <code>claude_desktop_config.json</code>: ábrelo con el Bloc de notas.</span></li>
<li><span><b>Añade el servidor de Guitar Teacher.</b> Si el archivo está vacío o solo contiene <code>{}</code>, sustitúyelo todo por el bloque de abajo, con tu ruta. En este archivo, cada <code>\</code> se escribe <code>\\</code>.</span></li>
</ol>
<pre><code>{
  "mcpServers": {
    "guitar-teacher": {
      "command": "C:\\Users\\<i>tu nombre</i>\\AppData\\Local\\GuitarTeacher\\current\\GuitarTeacher.App.exe",
      "args": ["--mcp-stdio"]
    }
  }
}</code></pre>
<p>Si el archivo ya contiene otros ajustes, consérvalos: añade solo la parte <code>"mcpServers": { … }</code> dentro de las llaves exteriores, separada del resto por una coma. Si ya existe una sección <code>"mcpServers"</code>, añade <code>"guitar-teacher": { … }</code> dentro, junto a los demás servidores.</p>
<ol class="pas" style="counter-reset:pas 3">
<li><span><b>Guarda el archivo</b> y <b>cierra Claude Desktop por completo</b>: clic derecho en su icono junto al reloj → <b>Salir</b>. Cerrar la ventana no basta.</span></li>
<li><span><b>Vuelve a abrir Claude Desktop</b> e inicia una conversación nueva. En las herramientas y conectores de la conversación (icono bajo el cuadro de texto) aparece <b>guitar-teacher</b>, con sus herramientas: leer una partitura, escribir compases, colocar el bucle…</span></li>
</ol>
<div class="encadre"><span><b>No hace falta abrir Guitar Teacher antes:</b> si la app no está abierta, Claude la inicia y espera a que esté lista, hasta 45 segundos. Déjala abierta: en sus pantallas ves el trabajo de Claude.</span></div>

<h2>Algunas peticiones para empezar</h2>
<ul>
<li>«Transcribe a tablatura la partitura <code>C:\Users\…\Documents\Blues en la.pdf</code> y añádela a mi biblioteca.»</li>
<li>«En la tablatura abierta, el compás 7 debería empezar con un la en la 5.ª cuerda al aire. Corrígelo.»</li>
<li>«Pon la canción en drop D y el tempo a 80.»</li>
<li>«Quiero practicar los compases 12 a 14 al 70 %.»</li>
<li>«Escríbeme un ejercicio de cuatro compases en corcheas sobre la pentatónica de la menor, en 5.ª posición.»</li>
</ul>
<p>Para una transcripción, la app también ofrece un método ya preparado, <b>importer_pdf</b>: según la versión de Claude Desktop, está en el menú <b>+</b> del cuadro de texto, bajo <b>guitar-teacher</b>. Si no, basta una petición como la primera de arriba.</p>

<h2>Cómo transcribe Claude una partitura</h2>
<ol class="pas">
<li><span>Lee la primera página y crea una tablatura vacía con el título, el tempo, el compás y la afinación.</span></li>
<li><span>Escribe los compases en grupos de cuatro a ocho y muestra la representación para compararla con el original y corregir lo que difiere.</span></li>
<li><span>Revisa el conjunto, guarda el archivo y <b>debe pedirte permiso</b> antes de añadirlo a la biblioteca. La canción se abre entonces en la pantalla Canción, lista para tocar.</span></li>
</ol>
<p><b>Partitura sin tablatura</b> (solo notación clásica): Claude lee las notas y la app elige la cuerda y el traste de cada una, primero en la primera posición y respetando los dedos y cuerdas indicados. El resultado tiene una sola voz: revisa la digitación en el Editor.</p>
<p>Una partitura densa de varias páginas puede requerir varios intercambios. Revisa siempre el resultado en el Editor: una transcripción puede contener errores, y la app los señalaría luego como fallos al tocar.</p>

<h2>Lo que Claude ve y lo que puede cambiar</h2>
<ul>
<li>Ve la tablatura abierta en el Editor, la canción y el bucle de la pantalla Canción, y los PDF o imágenes del disco cuya ruta se le indica. No tiene acceso a tu historial de práctica ni al resto de tu PC.</li>
<li>Todos sus cambios pasan por el Editor: los ves y «Deshacer» los deshace. Una tablatura que crea se guarda enseguida en la carpeta de partituras de la app; sus cambios posteriores solo se escriben al guardar.</li>
<li>El servidor de la app solo escucha en tu PC (<code>127.0.0.1</code>) y rechaza las peticiones que vienen de una página web.</li>
<li>Las páginas leídas y vuestras conversaciones pasan por tu cuenta de Claude, según las condiciones de Anthropic.</li>
</ul>

<h2>Si no funciona</h2>
<ul>
<li><b>guitar-teacher no aparece en Claude Desktop:</b> casi siempre el archivo de configuración tiene un error (una coma de más o de menos, una <code>\</code> sin duplicar) o Claude Desktop no se cerró por completo. Vuelve a abrir el archivo con <b>Editar configuración</b> para corregir el correcto: Claude Desktop instalado desde Microsoft Store no guarda su configuración en el mismo sitio que la versión descargada.</li>
<li><b>Claude dice que Guitar Teacher no responde:</b> puede que la app se haya bloqueado o se cerrara durante el intercambio. Vuelve a abrirla y pide de nuevo.</li>
<li><b>Puerto ya en uso:</b> el encabezado del Editor lo indica. Otro programa usa el puerto 7337; ciérralo o reinicia el PC.</li>
<li><b>Registros:</b> Claude Desktop los guarda en la carpeta <code>logs</code> junto a su archivo de configuración (<code>mcp-server-guitar-teacher.log</code>). Adjúntalos si informas de un problema.</li>
<li><b>Una actualización de Guitar Teacher no se instala:</b> cierra Claude Desktop por completo, porque puede mantener abiertos archivos de la app, y vuelve a abrir Guitar Teacher.</li>
</ul>

<h2>Con Claude Code</h2>
<p>Si usas Claude Code, basta un comando, con Guitar Teacher abierto:</p>
<pre><code>claude mcp add --transport http --scope user guitar-teacher http://127.0.0.1:7337/mcp</code></pre>
<p>En Claude Code, <code>/mcp</code> muestra el estado de la conexión.</p>'''),
    'progression.html': dict(
        title='Tu progreso' + T, fil='Tocar › Tu progreso', h1='Tu progreso',
        chapo='Cada sesión se guarda en tu PC: puntuación, tempo, duración y pasajes que se resisten.',
        body='''<p>La pantalla <b>Historial</b> muestra tu progreso por canción: puntuación y tempo sesión tras sesión, los pasajes que vuelven una y otra vez en los fallos, y el detalle de cada sesión. Las pausas no cuentan en el tiempo tocado.</p>
<p>Estos datos se quedan en <code>%APPDATA%\\GuitarTeacher</code>: no se envían a ninguna parte.</p>
<h2>Tus bucles, día tras día</h2>
<p>Las vueltas de cada bucle se guardan con su sesión. En la pantalla Historial, «Tus bucles» muestra, para los bucles practicados en la canción, la media de las vueltas completas día a día, con el número de vueltas y el tempo, y el cambio desde el primer día. El detalle de cada sesión también da la puntuación de sus vueltas.</p>
<p>Borrar una canción de la biblioteca borra también sus vueltas. La exportación de la biblioteca no se las lleva.</p>'''),
    'son.html': dict(
        title='El sonido de la guitarra (Guitar Rig)' + T, fil='Más funciones › El sonido de la guitarra (Guitar Rig)', h1='El sonido de la guitarra (Guitar Rig)',
        chapo='Sin nada más, la guitarra se oye con su sonido directo. Guitar Rig 7 Player, gratuito, añade sonidos de amplificador.',
        body='''<ol class="pas">
<li><span><b>Instala Native Access</b> (Native Instruments, cuenta gratuita) y luego <b>Guitar Rig 7 Player</b>.</span></li>
<li><span><b>Pantalla Audio, Efecto:</b> «Cargar». Se volverá a cargar en cada inicio.</span></li>
<li><span><b>Pantalla Canción:</b> el sonido se elige entre Limpio, Crunch, Saturado y Solo, y queda asociado a la canción. Un sonido retocado en Guitar Rig se puede guardar para la canción.</span></li>
</ol>
<div class="encadre"><span><b>Volumen.</b> El sonido Solo suena bastante más fuerte que el Limpio: baja los auriculares antes de probarlo.</span></div>
<p>La detección siempre lee la guitarra <b>antes</b> del efecto: el sonido elegido no cambia los fallos señalados.</p>'''),
}

HEADER = '''<header class="top">
  <a class="brand" href="/"><img class="logo" src="/images/icone-96.png" width="48" height="48" alt="">Guitar Teacher{small}</a>
  <nav class="site" aria-label="Site">{nav}</nav>
</header>'''
FOOTER = '''<footer>
  <div class="wrap">
    <span>Guitar Teacher {{VERSION}} · proyecto personal, software libre (AGPLv3)</span>
    <nav aria-label="Enlaces"><a href="/aide/">Ayuda</a><a href="/confidentialite.html">Privacidad</a><a href="https://github.com/fcourtaud/guitar-teacher">Código fuente</a></nav>
  </div>
</footer>'''

HOME = '''<div class="wrap">
''' + HEADER.format(small='', nav='''
    <a href="#fonctions">Qué hace</a><a href="#materiel">Equipo</a><a href="/aide/">Ayuda</a><a class="cta" href="#telecharger">Descargar</a>
  ''') + '''

<section class="hero">
  <div>
    <span class="pastille">Para Windows 10 y 11</span>
    <h1>Toca con tu guitarra de verdad. La app te escucha.</h1>
    <p>Guitar Teacher muestra la partitura y la tablatura, escucha cada nota que tocas y te dice, nota a nota, qué sonó bien, qué estuvo mal, adelantado o retrasado, y qué cuerda de un acorde no sonó.</p>
    <div class="boutons">
      <a class="bouton" href="#telecharger"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Descargar para Windows</a>
      <a class="bouton second" href="/aide/">Leer la ayuda</a>
    </div>
    <span class="meta">Versión {{VERSION}} · Windows 10 u 11, 64 bits · se actualiza sola · libre y gratuita</span>
  </div>
  <div class="visuel"><img class="capture" src="/images/en-jeu.png" alt="La pantalla de juego: la partitura anotada nota a nota y el mástil que muestra el acorde que hay que tocar" width="1920" height="1200"></div>
</section>
</div>

<div class="bande" id="fonctions"><div class="wrap"><section class="bloc">
  <h2>Un profesor que lo oye todo, sin juzgarte</h2>
  <div class="grille">
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 12h3l3-8 4 16 3-8h5"></path></svg></span><b>Escucha cada nota</b><span>Tu guitarra pasa por tu interfaz de audio. La app reconoce la nota tocada, incluso dentro de un acorde, y la compara con la partitura.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 7v5l3 3M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z"></path></svg></span><b>Te espera</b><span>En modo espera, la partitura se detiene en la nota que hay que tocar hasta que la encuentras. Ideal para aprender un pasaje.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 6h16M4 10h16M4 14h16M4 18h16"></path></svg></span><b>Muestra dónde se atasca</b><span>Una cuerda muda en un acorde, una nota tocada 70 ms tarde: todo aparece en la partitura, la tablatura y el mástil.</span></div>
<div class="carte"><span class="icone"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 20V10M10 20V4M16 20v-8M22 20H2"></path></svg></span><b>Sigue tu progreso</b><span>Cada sesión se guarda: puntuación, tempo, pasajes que se resisten. Te dice cuándo acelerar.</span></div>
  </div>
</section></div></div>

<div class="wrap">
<section class="bloc">
  <h2>Tres pasos</h2>
  <ol class="etapes">
<li><span class="n">1</span><span><b>Conecta tu guitarra</b><span>A tu interfaz de audio, con los auriculares. La app ajusta el resto y afina tu guitarra.</span></span></li>
<li><span class="n">2</span><span><b>Abre una canción</b><span>Un archivo Guitar Pro, una tablatura en texto o una partitura PDF transcrita por un modelo de IA.</span></span></li>
<li><span class="n">3</span><span><b>Toca</b><span>Primero despacio, en bucle sobre el pasaje difícil, y luego a tempo.</span></span></li>
  </ol>
</section>

<section class="bloc" id="pourquoi">
  <h2>¿Por qué esta app?</h2>
  <div class="genese">
<p>Buscaba una herramienta gratuita para practicar la guitarra en casa: que me permitiera retomar fácilmente las piezas que me da mi profesor y volver a trabajarlas entre dos clases, sabiendo qué sale bien y qué falla. No la encontré, así que la construí.</p>
<p>Guitar Teacher es una herramienta sin pretensiones. Crece al ritmo de las necesidades que encuentro cada día en mi aprendizaje. Es gratuita, no está pensada para ser de pago y solo tiene un objetivo: ser útil a la comunidad de guitarristas. Si eres profesor de guitarra, me alegrará mucho que la uses con tus alumnos.</p>
<h3>Colaborar</h3>
<p>Todos los comentarios son bienvenidos en la <a href="https://github.com/fcourtaud/guitar-teacher">página de GitHub del proyecto</a>: un fallo, una idea, una canción que no sale bien.</p>
<p>Sobre todo busco guitarristas de muy buen nivel para mejorar el motor de detección, la parte más delicada del proyecto. Al tocar, detectan lo que la app oye mal: una nota correcta contada como fallo, o al revés. Sus sesiones, enviadas con un código de colaborador, me sirven luego para corregir la detección. El código es gratuito, como todo lo demás: para pedir uno, escribe a <a href="mailto:guitar-teacher@cheapbutsmart.com">guitar-teacher@cheapbutsmart.com</a> contando en pocas palabras tu nivel, lo que tocas y tu equipo.</p>
  </div>
</section>

<section id="telecharger" class="telecharger">
  <div id="materiel">
    <h2>Lo que necesitas</h2>
    <ul>
      <li>Un PC con Windows 10 (versión 2004 o posterior) o Windows 11, de 64 bits. No hay que instalar nada más.</li>
      <li>Una interfaz de audio con controlador ASIO (Focusrite Scarlett, Behringer UMC, Steinberg…), con el controlador del fabricante.</li>
      <li>Tu guitarra en la entrada de instrumento de la interfaz, y unos auriculares conectados a ella.</li>
      <li>Opcional: Guitar Rig 7 Player (gratuito) para los sonidos de amplificador.</li>
    </ul>
  </div>
  <div>
    <a class="bouton" href="/maj/win/GuitarTeacher-win-Setup.exe"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 4v12M6 11l6 6 6-6M5 20h14"></path></svg>Descargar Guitar Teacher {{VERSION}}</a>
    <span class="meta" style="text-align:center">GuitarTeacher-win-Setup.exe · {{SETUP_MB}} MB · publicado el {{DATE}} · se instala sin permisos de administrador</span>
    <p class="note">Si Windows muestra «Windows protegió su PC»: haz clic en «Más información» y luego en «Ejecutar de todas formas». Después, la app se actualiza sola.</p>
<!-- EDGE:BEGIN (textos de Microsoft Edge en español: no comprobados en pantalla; quitar cuando el instalador esté firmado) -->
    <details class="edge">
      <summary>Descargar con Microsoft Edge</summary>
      <p>Edge puede decir que el archivo no se descarga con frecuencia y proponer eliminarlo: el instalador es reciente y no está firmado. Para conservarlo: «…» en la descarga, «Conservar», luego la flechita ⌄ del botón «Eliminar» y «Conservar de todos modos» (el botón azul grande borra el archivo). <a href="/aide/installer.html#edge">Paso a paso</a>.</p>
    </details>
<!-- EDGE:END -->
    <a href="/aide/installer.html" style="text-align:center">Instalación paso a paso</a>
  </div>
</section>

</div>
''' + FOOTER

PRIVACY = '''<div class="wrap">
''' + HEADER.format(small=' <small>· Privacidad</small>', nav='<a href="/">Inicio</a><a href="/aide/">Ayuda</a><a class="cta" href="/#telecharger">Descargar</a>') + '''
<section class="politique">
  <h2>Política de privacidad</h2>
  <p>Guitar Teacher es una aplicación de escritorio. Tus sesiones, tu historial, tu biblioteca, tus ajustes y tus grabaciones se quedan en tu PC, en <code>%APPDATA%\\GuitarTeacher</code>. La app no tiene cuenta, ni publicidad, ni medición de audiencia.</p>
  <h3>Lo que sale de tu PC</h3>
  <ul>
    <li><b>La búsqueda de actualizaciones.</b> Al iniciarse y luego cada hora, la app pide al servidor <code>guitar-teacher.cheapbutsmart.com</code> la lista de versiones publicadas, y descarga la nueva versión cuando la hay. Como en cualquier petición por Internet, el servidor ve tu dirección IP; no recibe nada más y solo conserva los registros técnicos habituales. Esta comprobación se anuncia en el primer inicio, y puedes desactivarla en cualquier momento: logo arriba a la izquierda de la app, «Buscar actualizaciones».</li>
    <li><b>La conversión de una partitura, solo cuando la pides.</b> Cuando haces clic en «Convertir» en el Editor, las páginas de la partitura elegida se envían al servicio de IA que tú mismo configuraste (la API de Anthropic, o un router compatible con OpenAI de tu elección), con tu propia clave. Ese servicio aplica su propia política de privacidad. Sin clave configurada, no se envía nada.</li>
    <li><b>Tus sesiones, solo si eres colaborador y lo has elegido.</b> Con el modo colaborador activado, la opción «Enviar mis sesiones automáticamente al desarrollador» marcada y un código de colaborador que te dio el desarrollador, cada sesión grabada se envía, cuando no suena ninguna canción, al servidor <code>guitar-teacher.cheapbutsmart.com</code>. Una sesión contiene: el sonido sin procesar de tu guitarra durante la sesión (sin micrófono; una sesión sin fallos se envía sin el sonido), las notas esperadas y lo que la app oyó y evaluó, los ajustes de la sesión (tempo, tolerancias, latencia, nombre de la interfaz de audio y de sus entradas), la fecha y la hora de la sesión, las versiones de la app y del motor, y el archivo de la canción tocada con su título y su artista. Ni tu nombre ni ninguna ruta de tu PC. Tu código de colaborador acompaña el envío: permite al servidor saber de qué colaborador viene la sesión. Solo el desarrollador tiene acceso, para reproducir la sesión y mejorar la detección. Para parar: desmarca la opción u «Olvida» el código, en la pantalla Audio › Herramientas. Para que se borre lo enviado: pídeselo al desarrollador (incidencia en GitHub o directamente), que lo borra del servidor y de su PC.</li>
  </ul>
  <h3>Lo que nunca sale</h3>
  <ul>
    <li>El sonido de tu guitarra, tus sesiones y tu historial, salvo el envío de sesiones descrito arriba, que eliges tú. Sin él, el modo colaborador, desactivado por defecto, crea un archivo zip en tu Escritorio: tú decides si lo envías o no.</li>
    <li>Tu código de colaborador: se guarda en el Administrador de credenciales de Windows y solo se envía al servidor del desarrollador.</li>
    <li>Tus claves de API: se guardan en el Administrador de credenciales de Windows y solo se envían al servicio al que pertenecen.</li>
  </ul>
  <p>El botón «Ayuda» de la app (o la tecla F1) abre una página de este sitio en tu navegador: es una visita al sitio como cualquier otra, solo cuando haces clic.</p>
  <p>El servidor MCP de la app (para Claude Desktop o Claude Code) solo escucha en tu PC (<code>127.0.0.1</code>): no es accesible desde la red.</p>
  <p>Este sitio no usa cookies, ni rastreadores, ni fuentes o scripts de otros sitios.</p>
  <p class="meta">Preguntas: <a href="https://github.com/fcourtaud/guitar-teacher/issues">incidencias del repositorio de GitHub</a>.</p>
</section>
</div>
''' + FOOTER

TOP = {
    'index.html': dict(title='Guitar Teacher — aprende guitarra con tu guitarra de verdad',
                       desc='Guitar Teacher muestra la tablatura, escucha cada nota que tocas con tu guitarra y te dice qué estuvo bien, mal, adelantado o retrasado.',
                       body=HOME),
    'confidentialite.html': dict(title='Privacidad — Guitar Teacher',
                                 desc='Lo que Guitar Teacher envía por Internet y lo que nunca sale de tu PC.',
                                 body=PRIVACY),
}
