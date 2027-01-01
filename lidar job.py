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
P={'portludlow': ['https://portludlowresort.com/golf/pro-tips', 'https://portludlowresort.com/golf', 'https://explorewashingtonstate.com/golf/port-ludlow-golf-course/', 'https://www.top100golfcourses.com/golf-course/port-ludlow', 'http://www.golfti.com/portludlow/pl/', 'https://www.cascadegolfer.com/from_the_magazine/by-air-land-sea/', 'https://www.golfpass.com/travel-advisor/courses/1650-port-ludlow-golf-resort', 'https://www.golfpass.com/travel-advisor/courses/1650-port-ludlow-golf-resort?page=2', 'https://www.golfpass.com/travel-advisor/courses/1650-port-ludlow-golf-resort?page=3', 'https://www.golfnow.com/courses/1037905-port-ludlow-golf-resort-details', 'https://where2golf.com/usa-washington/the-resort-at-port-ludlow', 'https://www.golfdigest.com/courses/wa/port-ludlow-golf-course-port-ludlow-golf', 'https://golflink.com/golf-courses/wa/port-ludlow/resort-at-port-ludlow-11680']}
BAD=re.compile(r'logo|icon|sprite|avatar|gravatar|badge|\.svg|\.gif|pixel|banner',re.I)
for k,pages in P.items():
    seen=set();got=[];D=f'out/{k}';os.makedirs(D,exist_ok=True)
    for v in ['https://portludlowresort.com/wp-content/uploads/2024/07/golf-fall.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/07/golf-header.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/07/golf-pond.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/07/golf-rates-1024x555.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/07/golf-tenth.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/08/golf-tournamentcarts.jpg', 'https://portludlowresort.com/wp-content/uploads/2024/08/golfshop.jpg']:
        try:im=Image.open(io.BytesIO(S.get(v,timeout=30).content)).convert('RGB')
        except Exception as e:print('direct',v,type(e).__name__);continue
        seen.add(v);im.thumbnail((1600,1600));f=f'{D}/{len(got):02d}.jpg';im.save(f,quality=88);got.append((f,'club',v.split('/')[-1]))
    try:
        b=BeautifulSoup(S.get('https://portludlowresort.com/golf/pro-tips',timeout=30).text,'html.parser');open('out/protips.txt','w').write(b.get_text(' ',strip=True))
        L=sorted({urljoin('https://portludlowresort.com',a['href']).split('#')[0] for a in b.find_all('a',href=True)});L=[x for x in L if 'portludlowresort.com/' in x and re.search('golf|gallery|photo|hole',x) and not re.search(r'\.(jpg|pdf|png)$',x)];print(L);pages=L+[p for p in pages if p not in L]
    except Exception as e:print('tips',e)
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
            im.thumbnail((1600,1600));f=f'{D}/{len(got):02d}.jpg';im.save(f,quality=80);got.append((f,u.split('/')[2],t))
            if len(got)>=90:break
        print(k,r.status_code,len(c),'->',len(got)-n0,u,flush=True)
    json.dump(got,open(f'out/{k}.json','w'),indent=0)
    for s in range(0,len(got),20):
        W=Image.new('RGB',(5*380,4*300),'#111');d=ImageDraw.Draw(W)
        for i,(f,h,t) in enumerate(got[s:s+20]):
            im=Image.open(f);im.thumbnail((376,276));x,y=i%5*380,i//5*300;W.paste(im,(x,y+18));d.text((x+3,y+3),f'{s+i} {h[:14]} {t[:44]}'.encode('ascii','ignore').decode(),fill='#ff0')
        W.save(f'out/{k}_sheet{s//20}.jpg',quality=82)

# straight-down aerial (USDA NAIP)
import math
bb=(-122.7005,47.8915,-122.6815,47.9135);w=3000;K=math.cos(math.radians(47.9025));h=int(w*(bb[3]-bb[1])/((bb[2]-bb[0])*K))
r=S.get('https://imagery.nationalmap.gov/arcgis/rest/services/USGSNAIPPlus/ImageServer/exportImage',params={'bbox':','.join(map(str,bb)),'bboxSR':4326,'imageSR':4326,'size':f'{w},{h}','format':'jpg','f':'image','adjustAspectRatio':'false'},timeout=180);print('naip',r.status_code,len(r.content),r.headers.get('content-type'))
open('out/naip.jpg','wb').write(r.content)
