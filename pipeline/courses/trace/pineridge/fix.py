"""OSM for Pine Ridge -> corrected copy: greens (and their bunkers) moved onto the survey's pads, 3rd green added, extras dropped,
tee pads from the survey, hole lines. Writes run_pineridge/osm_pineridge.json (original kept as osm_orig.json) and auto/pineridge files."""
import json,math,os,shutil
R='/home/claude/golf/run_pineridge/';A='/home/claude/golf/auto/pineridge/'
if not os.path.exists(R+'osm_orig.json'):shutil.copy(R+'osm_pineridge.json',R+'osm_orig.json')
LAT0,LON0=46.260543850000005,-94.63821505;K,L=84168.3049893663,120923.72639999999
xy=lambda q:((q['lon']-LON0)*K,-(q['lat']-LAT0)*L);ll=lambda p:{'lat':LAT0-p[1]/L,'lon':LON0+p[0]/K}
d=json.load(open(R+'osm_orig.json'));F=json.load(open('/home/claude/golf/trace/pineridge/feats.json'));lab={o['id']:o['lab'] for g in F.values() for o in g}
SH={'G19':(2,6),'G2':(7,5),'G3':(3,7),'G4':(2,2),'G5':(3,2),'G9':(1,2),'G0':(6,4),'G11':(3,6),'G16':(5,6),'G14':(3,4),'G17':(3,8),'G13':(2,3),'G12':(5,9),'G10':(6,3),'G8':(7,2)}
el=lambda cx,cy,a,b,r=0,n=20:[(cx+a*math.cos(t)*math.cos(r)-b*math.sin(t)*math.sin(r),cy+a*math.cos(t)*math.sin(r)+b*math.sin(t)*math.cos(r)) for t in [2*math.pi*i/n for i in range(n)]]
NEW={'G1':el(-271,-466,16,16),'G15':el(45,828,14,9,-.35)}
G3=[(-25,-734),(-10,-734),(0,-735),(5,-731),(6,-721),(1,-716),(-12,-718),(-25,-722)]
H={1:[(-382,-25),(-292,-300),(-272,-466)],2:[(-378,-767),(-393,-938)],3:[(-276,-863),(-235,-755),(-150,-722),(-10,-726)],4:[(-26,-787),(355,-785)],
5:[(403,-822),(448,-681)],6:[(348,-728),(260,-715),(160,-620),(30,-570),(-25,-478)],7:[(-57,-385),(-75,-251)],8:[(-138,-296),(-138,-390),(-108,-490),(-135,-585),(-224,-646)],
9:[(-266,-614),(-208,-490),(-178,-390),(-190,-280),(-244,-97)],10:[(-317,28),(-312,168)],11:[(-293,410),(-280,590),(-255,760),(-238,905)],12:[(-243,957),(-60,890),(45,828)],
13:[(86,818),(35,690),(60,590),(103,505)],14:[(168,424),(50,395),(-90,416)],15:[(-124,478),(-258,375)],16:[(-272,178),(-140,130),(-20,112),(38,82)],
17:[(72,-41),(76,-420)],18:[(84,-508),(18,-430),(-3,-350),(8,-280),(0,-180),(-23,-95)]}
H={int(k):v for k,v in (json.load(open('lines.json')) if os.path.exists('lines.json') else H).items()}
# tee pads: centre, unit direction to play, half length/width
pads=[]
for h,P in H.items():
  (a,b),(c,e)=P[0],P[1];l=math.hypot(c-a,e-b);u=((c-a)/l,(e-b)/l);cx,cy=a+u[0]*4,b+u[1]*4;hl,hw=7,4
  pads.append((h,(cx,cy),[(cx+u[0]*s*hl-u[1]*t*hw,cy+u[1]*s*hl+u[0]*t*hw) for s,t in((-1,-1),(1,-1),(1,1),(-1,1))]))
# forward pads seen in the survey/photo on 2, 9, 13 (OSM has none there)
for x,y in((-385,-792),(-233,-572),(74,768)):pads.append((0,(x,y),[(x-4,y-7),(x+4,y-7),(x+4,y+7),(x-4,y+7)]))
gc={}
for e in d['elements']:
  n=lab.get(e.get('id'))
  if n and n[0]=='G':P=[xy(q) for q in e['geometry']];gc[n]=(sum(p[0] for p in P)/len(P),sum(p[1] for p in P)/len(P))
out=[]
for e in d['elements']:
  n=lab.get(e.get('id'));t=e.get('tags',{});g=t.get('golf')
  if n in('G6','G7','G18'):continue     # second small green at 7, strip by the range, putting green
  if g in('green','bunker','tee') and 'geometry' in e:
    P=[xy(q) for q in e['geometry']];c=(sum(p[0] for p in P)/len(P),sum(p[1] for p in P)/len(P));s=SH.get(n,(0,0))
    if g=='tee' and any(math.dist(c,p[1])<24 for p in pads):continue
    if g=='bunker':
      k=min(gc,key=lambda k:math.dist(gc[k],c));s=SH.get(k,(0,0)) if math.dist(gc[k],c)<38 else (0,0)
    P=NEW.get(n) or [(x+s[0],y+s[1]) for x,y in P];P=P+[P[0]] if P[0]!=P[-1] else P
    e=dict(e,geometry=[ll(p) for p in P]);e.pop('nodes',None)
  out.append(e)
if os.path.exists('bunkers.json'):   # snap.py: each bunker to its hollow (only where one was found)
  B=json.load(open('bunkers.json'))
  for e in out:
    v=B.get(str(e.get('id')))
    if v and v[2]<=-5:e['geometry']=[ll((xy(q)[0]+v[0],xy(q)[1]+v[1])) for q in e['geometry']]
i=9000000000
def add(kind,P):
  global i;i+=1;out.append({'type':'way','id':i,'tags':{'golf':kind},'geometry':[ll(p) for p in P+[P[0]]]})
add('green',G3)
for h,c,P in pads:add('tee',P)
json.dump(dict(d,elements=out),open(R+'osm_pineridge.json','w'))
b=[455,177,350,385,143,477,140,413,575,143,535,340,353,315,175,355,400,465];p=[5,3,4,4,3,5,3,4,5,3,5,4,4,4,3,4,4,5];hc=[17,9,13,5,11,7,15,3,1,18,6,14,4,12,10,8,2,16]
json.dump({'tees':'Blue tees','yards':sum(b),'card':[[p[i],hc[i],b[i]] for i in range(18)]},open(A+'scorecard.json','w'))
json.dump({'newholes':{str(h):[list(q) for q in P] for h,P in H.items()},'tees':{str(h):list(P[0]) for h,P in H.items()}},open(A+'pineridge_edits.json','w'))
T=0
for h,P in H.items():l=sum(math.dist(a,c) for a,c in zip(P,P[1:]));T+=l;print(h,p[h-1],round(l),b[h-1],'%.0f%%'%(100*l/b[h-1]))
print('total',round(T),sum(b),round(100*T/sum(b),1))
