"""Photo references for a course's look (trees, grasses, pond edges, clubhouse): crawls the pages in P and writes resized photos + contact sheets.
Runs on GitHub: put the pages in P, save this file as "lidar job.py" on the autobuild branch and push (RUNBOOK 6b step 0); results on course-data
(<key>_sheetN.jpg, <key>/NN.jpg, <key>.json). A site that answers 403 has refused: leave it and use other pages. Reference only: never ship the photos."""
import subprocess,sys,os,io,re,json
subprocess.run([sys.executable,'-m','pip','install','-q','pillow','beautifulsoup4','requests'])
import requests
from bs4 import BeautifulSoup
from urllib.parse import urljoin
from PIL import Image,ImageDraw
S=requests.Session();S.headers['User-Agent']='Mozilla/5.0 (Macintosh; Intel Mac OS X 13_5) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126 Safari/537.36'
P={'<key>':['https://<blog hole-by-hole review>','https://<club website>']}
BAD=re.compile(r'logo|icon|sprite|avatar|gravatar|badge|\.svg|\.gif|pixel|banner',re.I)
for k,pages in P.items():
    seen=set();got=[];D=f'out/{k}';os.makedirs(D,exist_ok=True)
    for u in pages:
        try:r=S.get(u,timeout=30)
        except Exception as e:print(k,u,'ERR',type(e).__name__);continue
        b=BeautifulSoup(r.text,'html.parser');c=[]
        for im in b.find_all(['img','source','a','meta']):
            v=None
            if im.name=='a':
                h=im.get('href') or ''
                if re.search(r'\.(jpe?g|png|webp)(\?|$)',h,re.I):v=h
            elif im.name=='meta':
                if im.get('property')=='og:image':v=im.get('content')
            else:
                for a in('data-orig-file','data-large-file','data-lazy-src','data-src','srcset','data-srcset','src'):
                    v=im.get(a)
                    if v:
                        if 'srcset' in a:v=sorted([p.strip().split(' ') for p in re.split(r',\s+',v) if p.strip()],key=lambda p:-int(re.sub(r'\D','',p[1]) or 0) if len(p)>1 else 0)[0][0]
                        break
            if v and not v.startswith('data:'):
                cap='';f=im.find_parent('figure')
                if f and f.find('figcaption'):cap=f.find('figcaption').get_text(' ',strip=True)
                c.append((urljoin(u,v),((im.get('alt') or '')+' | '+cap).strip(' |')[:110]))
        n0=len(got)
        for v,t in c:
            key=re.sub(r'\?.*','',v) if 'brightspot' not in v else v.split('url=')[-1]
            key=re.sub(r'-\d+x\d+(?=\.\w+$)','',key)
            if key in seen or BAD.search(v):continue
            seen.add(key)
            try:im=Image.open(io.BytesIO(S.get(v,timeout=30).content)).convert('RGB')
            except Exception:continue
            if im.width<400 or im.height<250:continue
            im.thumbnail((1000,1000));f=f'{D}/{len(got):02d}.jpg';im.save(f,quality=80);got.append((f,u.split('/')[2],t))
            if len(got)>=90:break
        print(k,r.status_code,len(c),'->',len(got)-n0,u,flush=True)
    json.dump(got,open(f'out/{k}.json','w'),indent=0)
    for s in range(0,len(got),20):
        W=Image.new('RGB',(5*380,4*300),'#111');d=ImageDraw.Draw(W)
        for i,(f,h,t) in enumerate(got[s:s+20]):
            im=Image.open(f);im.thumbnail((376,276));x,y=i%5*380,i//5*300;W.paste(im,(x,y+18));d.text((x+3,y+3),f'{s+i} {h[:14]} {t[:44]}'.encode('ascii','ignore').decode(),fill='#ff0')
        W.save(f'out/{k}_sheet{s//20}.jpg',quality=82)
