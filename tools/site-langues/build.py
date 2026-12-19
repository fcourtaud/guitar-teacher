# Lot 22: builds site/en, site/de and site/es from the French pages and the translations in
# tr_<lang>.py, then adds the language links and hreflang to every page (French included).
# Usage, from the repository root: python tools/site-langues/build.py .
# The French pages stay the reference: change them, change tr_<lang>.py, run this script, commit.
import re,sys,os,glob,importlib.util,html
sys.dont_write_bytecode = True
sys.stdout.reconfigure(encoding='utf-8')
HERE=os.path.dirname(os.path.abspath(__file__))
root=os.path.join(sys.argv[1],'site')
SITE='https://guitar-teacher.cheapbutsmart.com'
LANGS=['fr','en','de','es']
NAMES={'fr':'Français','en':'English','de':'Deutsch','es':'Español'}
# The flag shown for each language (English: the United Kingdom's).
FLAGS={'fr':'fr','en':'gb','de':'de','es':'es'}
def load(lang):
    spec=importlib.util.spec_from_file_location('tr_'+lang,os.path.join(HERE,f'tr_{lang}.py'))
    m=importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m
def pages():
    out=['index.html','confidentialite.html']
    out+=['aide/'+os.path.basename(f) for f in sorted(glob.glob(os.path.join(root,'aide','*.html')))]
    return out
def url(lang,page):
    path=page.replace('index.html','') if page.endswith('index.html') else page
    return SITE+('/' if lang=='fr' else f'/{lang}/')+path
def strip_extras(s):
    s=re.sub(r'\n<link rel="alternate" hreflang="[^"]*" href="[^"]*">','',s)
    s=re.sub(r'<span class="langues"[^>]*>.*?</span>','',s,flags=re.S)
    return s
def add_extras(s,lang,page):
    links=''.join(f'\n<link rel="alternate" hreflang="{l}" href="{url(l,page)}">' for l in LANGS)
    links+=f'\n<link rel="alternate" hreflang="x-default" href="{url("fr",page)}">'
    s=s.replace('<link rel="stylesheet" href="/style.css">','<link rel="stylesheet" href="/style.css">'+links,1)
    rel=page.replace('index.html','') if page.endswith('index.html') else page
    langs=''.join(f'<a href="{"/" if l=="fr" else "/"+l+"/"}{rel}" hreflang="{l}" lang="{l}" title="{NAMES[l]}"'+(' aria-current="true"' if l==lang else '')+f'><img src="/images/drapeaux/{FLAGS[l]}.svg" width="24" height="16" alt="{NAMES[l]}"></a>' for l in LANGS)
    s=re.sub(r'(<nav class="site" aria-label="[^"]*">)',r'\1'+f'<span class="langues" role="group" aria-label="Language / Langue">{langs}</span>',s,count=1)
    return s
def relink(s,lang):
    p=f'/{lang}/'
    s=re.sub(r'href="/(aide/[^"]*|confidentialite\.html[^"]*|#[^"]*)?"',lambda m:f'href="{p}{m.group(1) or ""}"',s)
    return s
def replace_once(s,old,new,where):
    if old not in s: raise SystemExit(f'{where}: not found: {old[:90]!r}')
    return s.replace(old,new)
def build(lang,tr):
    for page in pages():
        fr=strip_extras(open(os.path.join(root,page),encoding='utf-8').read())
        s=fr
        if page in ('index.html','confidentialite.html'):
            d=tr.TOP[page]
            s=re.sub(r'<title>.*?</title>',lambda m:f'<title>{d["title"]}</title>',s,count=1,flags=re.S)
            s=re.sub(r'<meta name="description" content=".*?">',lambda m:f'<meta name="description" content="{d["desc"]}">',s,count=1)
            s=re.sub(r'<body>.*</body>',lambda m:'<body>\n'+d['body'].strip('\n')+'\n</body>',s,count=1,flags=re.S)
        else:
            name=page.split('/')[1]; d=tr.PAGES[name]
            s=re.sub(r'<title>.*?</title>',lambda m:f'<title>{d["title"]}</title>',s,count=1,flags=re.S)
            s=re.sub(r'<meta name="description" content=".*?">',lambda m:f'<meta name="description" content="{d["chapo"]}">',s,count=1)
            art=re.search(r'<article>(.*?)<div class="suite">',s,re.S)
            new=f'\n      <span class="fil">{d["fil"]}</span>\n      <h1>{d["h1"]}</h1>\n      <p class="chapo">{d["chapo"]}</p>\n\n{d["body"].strip(chr(10))}\n\n      '
            s=s[:art.start(1)]+new+s[art.end(1):]
            for old,newt in tr.CHROME:
                s=s.replace(old,newt)
            for old,newt in tr.CHAPTERS:
                for a,b in ((f'>{old}</a>',f'>{newt}</a>'),(f'>← {old}</a>',f'>← {newt}</a>'),(f'>{old} →</a>',f'>{newt} →</a>')):
                    s=s.replace(a,b)
        for old,newt in tr.COMMON:
            s=s.replace(old,newt)
        s=s.replace('<html lang="fr">',f'<html lang="{lang}">',1)
        s=relink(s,lang)
        s=add_extras(s,lang,page)
        out=os.path.join(root,lang,page)
        os.makedirs(os.path.dirname(out),exist_ok=True)
        open(out,'w',encoding='utf-8',newline='\n').write(s)
for lang in ['en','de','es']:
    build(lang,load(lang))
for page in pages():
    p=os.path.join(root,page); s=strip_extras(open(p,encoding='utf-8').read())
    open(p,'w',encoding='utf-8',newline='\n').write(add_extras(s,'fr',page))
print('ok')
