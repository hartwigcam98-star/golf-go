import json,math
from PIL import Image,ImageDraw,ImageFont
R='/home/claude/golf/run_pineridge/'
d=json.load(open(R+'osm_pineridge.json'));N=json.load(open(R+'naip_pineridge.json'))
W,S,E,Nn=N['ext'][0],N['ext'][1],N['ext'][2],N['ext'][3]
im=Image.open(R+'naip_pineridge.jpg').convert('RGB');w,h=im.size
def px(lon,lat):return ((lon-W)/(E-W)*w,(Nn-lat)/(Nn-S)*h)
dr=ImageDraw.Draw(im)
try:F=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',22)
except:F=None
col={'green':(0,255,0),'tee':(255,60,255),'fairway':(255,255,0),'bunker':(255,140,0),'lateral_water_hazard':(0,160,255),'water_hazard':(0,160,255),'driving_range':(255,0,0),'cartpath':(120,120,120)}
out={'green':[],'tee':[],'fairway':[]}
for e in d['elements']:
  t=e.get('tags',{});g=t.get('golf') or t.get('leisure')
  if e.get('type')!='way' or 'geometry' not in e:continue
  P=[px(q['lon'],q['lat']) for q in e['geometry']]
  c=col.get(g)
  if g=='golf_course':c=(255,255,255)
  if not c:continue
  dr.line(P+[P[0]] if g!='cartpath' else P,fill=c,width=3 if g!='cartpath' else 1)
  if g in out:
    cx=sum(p[0] for p in P)/len(P);cy=sum(p[1] for p in P)/len(P)
    lon=sum(q['lon'] for q in e['geometry'])/len(P);lat=sum(q['lat'] for q in e['geometry'])/len(P)
    out[g].append(dict(id=e['id'],lon=lon,lat=lat,px=[cx,cy],tags=t))
for g,L in out.items():
  for i,o in enumerate(L):
    lab=(g[0].upper())+str(i)
    o['lab']=lab
    if g!='fairway':dr.text((o['px'][0]+8,o['px'][1]-10),lab,fill=col[g],font=F,stroke_width=2,stroke_fill=(0,0,0))
json.dump(out,open('feats.json','w'),indent=0)
im.save('/tmp/claude-0/-home-claude-golf-go/ba502d93-852f-5a03-811f-1bd693365481/scratchpad/pr_feats.jpg',quality=80)
im.resize((w//2,h//2)).save('/tmp/claude-0/-home-claude-golf-go/ba502d93-852f-5a03-811f-1bd693365481/scratchpad/pr_feats_s.jpg',quality=80)
print({g:len(L) for g,L in out.items()})
for o in out['green']+out['tee']: print(o['lab'],o['id'],{k:v for k,v in o['tags'].items() if k not in('golf','surface')})
