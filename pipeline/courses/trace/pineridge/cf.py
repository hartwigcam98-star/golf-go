# mapped features in course yards (x east, y south) + overlay drawing over any course-frame raster
import json,math
from PIL import Image,ImageDraw,ImageFont
LAT0,LON0=46.260543850000005,-94.63821505;K,L=84168.3049893663,120923.72639999999
xy=lambda lon,lat:((lon-LON0)*K,-(lat-LAT0)*L)
F=json.load(open('/home/claude/golf/trace/pineridge/feats.json'));lab={o['id']:o['lab'] for g in F.values() for o in g}
FE=[]
for e in json.load(open('/home/claude/golf/run_pineridge/osm_pineridge.json'))['elements']:
  t=e.get('tags',{});g=t.get('golf') or ('building' if 'building' in t else None)
  if g and e.get('type')=='way' and 'geometry' in e:FE.append((g,lab.get(e['id'],''),t,[xy(q['lon'],q['lat']) for q in e['geometry']]))
COL={'green':'#0f0','tee':'#f4f','fairway':'#ff0','bunker':'#f80','lateral_water_hazard':'#0af','driving_range':'#f00','cartpath':'#999','building':'#0ff'}
FT=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',17)
def draw(im,x0,y0,s,names=True,grid=100):
  d=ImageDraw.Draw(im);W,H=im.size
  for g,n,t,P in FE:
    Q=[((x-x0)*s,(y-y0)*s) for x,y in P];d.line(Q,fill=COL.get(g,'#fff'),width=2)
    if names and n and g!='fairway':d.text((Q[0][0]+6,Q[0][1]),n,fill=COL[g],font=FT,stroke_width=2,stroke_fill='#000')
  for gx in range(int(x0//grid+1)*grid,int(x0+W/s)+1,grid):d.line([((gx-x0)*s,0),((gx-x0)*s,8)],fill='#fff');d.text(((gx-x0)*s,8),str(gx),fill='#fff',font=FT,stroke_width=2,stroke_fill='#000')
  for gy in range(int(y0//grid+1)*grid,int(y0+H/s)+1,grid):d.line([(0,(gy-y0)*s),(8,(gy-y0)*s)],fill='#fff');d.text((10,(gy-y0)*s-8),str(gy),fill='#fff',font=FT,stroke_width=2,stroke_fill='#000')
  return im
