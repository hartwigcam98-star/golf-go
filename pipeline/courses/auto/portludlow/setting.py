"""Port Ludlow's setting from the 2023 USDA aerial (Jan 1 2027): the map has almost no woods here, so the game drew bare prairie hills. Writes
  SURR_PLU polys.wood (forest), polys.water (Port Ludlow Bay and two lakes), COURSE_PLU polys.rough (mown.py) and REEDS.portludlow (17's pond).
usage (after the photos of the 'wide aerial' job are in DIR): python3 setting.py DIR [preview.jpg]   Safe to run again.
DIR: wide.png = the SURR box at 2 yd/px; mid0/mid1.png = x -800..800, y -1350..-250 / -250..1150 at 0.5 yd/px"""
import json,sys,os,subprocess,base64,numpy as np,cv2
H=os.path.abspath(__file__);R=H.split('/pipeline/')[0]+'/';D=sys.argv[1].rstrip('/')+'/';J=lambda o:json.dumps(o,separators=(',',':'))
def load(f):
    s=open(R+f).read();i=s.index('{');return s,i
ker=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,)*2)
# --- surroundings
s=open(R+'data/SURR_PLU.js').read();i=s.index('{');j=s.rindex('}')+1;S=json.loads(s[i:j]);bx=S['box']
c=open(R+'data/COURSE_PLU.js').read();a=c.index('polys:{');b=c.index('},paths:',a)+1;P=json.loads(c[a+6:b]);P.pop('rough',None)
# --- mown rough first
W='/tmp/plu_mown/';os.makedirs(W,exist_ok=True)
m=np.vstack([cv2.imread(D+'mid0.png'),cv2.imread(D+'mid1.png')]);cv2.imwrite(W+'n.png',m)
lo=lambda x:-122.691+x/81613.49486915336;la=lambda y:47.9025-y/120923.7264
json.dump({'ext':[lo(-800),la(1150),lo(800),la(-1350)]},open(W+'n.json','w'));json.dump({'polys':P},open(W+'c.json','w'));json.dump(S,open(W+'s.json','w'))
json.dump({'portludlow':[[81613.49486915336,0],[0,-120923.7264],[10013241.298991296,5792548.8038759995]]},open(W+'xf.json','w'))
subprocess.run([sys.executable,R+'pipeline/courses/auto/mown.py','portludlow',W+'c.json',W+'s.json',W+'n.png',W+'n.json',W+'xf.json',W+'rough.json',W+'mown.jpg'],check=True)
rough=json.load(open(W+'rough.json'));P['rough']=rough;open(R+'data/COURSE_PLU.js','w').write(c[:a+6]+J(P)+c[b:])
# --- forest: green or dark, rough-textured ground; not roofs, roads, clear-cuts, lawns or water
im=cv2.imread(D+'wide.png');h,w=im.shape[:2];st=(bx[2]-bx[0])/w;B=cv2.GaussianBlur(im,(0,0),2.5).astype(np.float32);l=B.mean(-1);bb,g,r=[B[...,k] for k in range(3)]
px=lambda q:np.round((np.array(q,float)-[bx[0],bx[1]])/st).astype(np.int32)
def mask(L):
    z=np.zeros((h,w),np.uint8)
    for q in L or []:cv2.fillPoly(z,[px(q)],1)
    return z
blue=((bb>g*1.02)&(bb>r*1.25)).astype(np.uint8)
sm=cv2.GaussianBlur(cv2.absdiff(im,cv2.GaussianBlur(im,(0,0),2)).astype(np.float32).mean(-1),(0,0),6)
wat=((sm<4.2)&(bb>r*1.12)&(l<105)).astype(np.uint8);wat=cv2.morphologyEx(wat,cv2.MORPH_OPEN,ker(7));wat=cv2.morphologyEx(wat,cv2.MORPH_CLOSE,ker(14))
n,lb,ss,_=cv2.connectedComponentsWithStats(wat);wat=np.isin(lb,[k for k in range(1,n) if ss[k,4]>9000]).astype(np.uint8)
# the bay: blue or teal, connected, north of the course (glitter and the shallows break the smoothness test)
bay=((bb>r*1.16)&(bb>g*.84)).astype(np.uint8);bay[int((-1330-bx[1])/st):]=0;bay=cv2.morphologyEx(bay,cv2.MORPH_OPEN,ker(6));bay=cv2.morphologyEx(bay,cv2.MORPH_CLOSE,ker(9))
n,lb,ss,_=cv2.connectedComponentsWithStats(bay);k=1+int(np.argmax(ss[1:,4]));bay=(lb==k).astype(np.uint8);n,lb,ss,_=cv2.connectedComponentsWithStats(1-bay);bay|=np.isin(lb,[k for k in range(1,n) if ss[k,4]<1500]).astype(np.uint8);wat|=bay
main=mask(P['fairway'])|mask(P['green'])|mask(P['tee'])|mask(P['bunker'])|mask(P['water'])|mask(rough)
build=cv2.dilate(mask([q[0] for q in S['bld']]),ker(4))
road=np.zeros((h,w),np.uint8)
for q in S['roads']:
    if q[0] not in('stream','footway','path','track'):cv2.polylines(road,[px(q[2:])],False,1,max(1,int((q[1]+5)/st)))
f=(((g>r*1.03)&(l<92)&(g>bb*.92))|(l<42)).astype(np.uint8)
f=cv2.morphologyEx(f,cv2.MORPH_CLOSE,ker(5));f=cv2.morphologyEx(f,cv2.MORPH_OPEN,ker(4))
f&=(1-wat)&(1-build)&(1-road)&(1-main)
f=cv2.morphologyEx(f,cv2.MORPH_OPEN,ker(2))
# inside the survey, woods are where its crowns stand close together (dark lawn and pond banks read as trees on the photo)
t=open(R+'trees.js').read();q=t.index('"portludlow":{"n"');L=json.JSONDecoder().raw_decode(t[q+13:])[0];E=L['ext'];L=L['L'];B64=lambda k,d:np.frombuffer(base64.b64decode(L[k]),d)
xy=B64('xy','<i2').reshape(-1,2)/2;rr=(B64('r','u1')&127)/10;hh_=B64('h','u1')/4;cov=np.zeros((h,w),np.uint8)
for (x,y),c_,t_ in zip(xy,rr,hh_):
    if t_>5:cv2.circle(cov,tuple(px([x,y]).tolist()),max(1,int(round(max(c_,2)/st))),1,-1)
den=cv2.blur(cov.astype(np.float32),(11,11));ins=np.zeros((h,w),np.uint8);e0,e1=px([E[0]+20,E[1]+20]),px([E[2]-20,E[3]-20]);ins[max(0,e0[1]):e1[1],max(0,e0[0]):e1[0]]=1
ins&=cv2.dilate(main,ker(35))   # (only near play: the young plantations further out are solid on the photo and thin in the survey)
f=np.where(ins>0,f&(den>.27),f).astype(np.uint8);f=cv2.morphologyEx(f,cv2.MORPH_OPEN,ker(2))
n,lb,ss,_=cv2.connectedComponentsWithStats(f);f=np.isin(lb,[k for k in range(1,n) if ss[k,4]>150]).astype(np.uint8)
n,lb,ss,_=cv2.connectedComponentsWithStats(1-f);f|=(np.isin(lb,[k for k in range(1,n) if ss[k,4]<60]).astype(np.uint8)&(1-build)&(1-road)&(1-main)&(1-wat))
def polys(z,T,eps,amin):
    out=[]
    def rec(x,y,ww,hh):
        q=z[y:y+hh,x:x+ww]
        if not q.any():return
        cs,hr=cv2.findContours(q.copy(),cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
        if any(t[3]>=0 and cv2.contourArea(k)>25 for k,t in zip(cs,hr[0])) and min(ww,hh)>10:
            if ww>hh:rec(x,y,ww//2,hh);rec(x+ww//2,y,ww-ww//2,hh)
            else:rec(x,y,ww,hh//2);rec(x,y+hh//2,ww,hh-hh//2)
            return
        for k,t in zip(cs,hr[0]):
            if t[3]>=0 or cv2.contourArea(k)<amin:continue
            k=cv2.approxPolyDP(k,eps,True)[:,0].astype(float)
            if len(k)>2:
                cc=k.mean(0);k=k+np.sign(k-cc)*.5;out.append([[int(round(bx[0]+(x+u+.5)*st)),int(round(bx[1]+(y+v+.5)*st))] for u,v in k])
    for y in range(0,h,T):
        for x in range(0,w,T):rec(x,y,min(T,w-x),min(T,h-y))
    return out
S['polys']['wood']=polys(f,160,1.6,40)
old=[q for q in S['polys']['water'] if max(abs(np.array(q)[:,0]).max(),0)<2e9 and not q[0][0]==99999]
if 'bay' not in S:S['bay']=len(S['polys']['water'])
S['polys']['water']=S['polys']['water'][:S['bay']]+polys(wat,4000,1.5,500)
open(R+'data/SURR_PLU.js','w').write(s[:i]+J(S)+s[j:])
# --- reeds on the near bank of 17's pond (club photos): 2-yd cells, run-length as in trees.js
X0,Y0,NX,NY=180,56,40,30;Z=np.zeros((NY,NX),int)
for x,y,rx,ry,hh in[(214,100,9,2.4,15),(190,106,3,3,13),(226,66,4,3,14),(200,64,6,2,12)]:
    for v in range(NY):
        for u in range(NX):
            if ((X0+u*2+1-x)/rx)**2+((Y0+v*2+1-y)/ry)**2<1:Z[v,u]=hh
def vi(n):
    o=b''
    while n>127:o+=bytes([n&127|128]);n>>=7
    return o+bytes([n])
q=Z.ravel();k=0;out=b''
while k<len(q):
    z=k
    while k<len(q) and q[k]==0:k+=1
    if k>=len(q):break
    e=k
    while e<len(q) and q[e]==q[k]:e+=1
    out+=vi(k-z)+vi(e-k)+bytes([q[k]]);k=e
t=open(R+'trees.js').read();a=t.index('const REEDS={');b=t.index('\n',a) if '\n' in t[a:] else len(t);ln=t[a:b];o=json.loads(ln[12:].rstrip().rstrip(';'))
o['portludlow']={'x0':X0,'y0':Y0,'st':2.0,'nx':NX,'ny':NY,'d':base64.b64encode(out).decode()};t=t[:a]+'const REEDS='+J(o)+';'+t[b:];open(R+'trees.js','w').write(t)
print('wood',len(S['polys']['wood']),sum(map(len,S['polys']['wood'])),'share %.2f'%f.mean(),'water',[len(x) for x in S['polys']['water'][S['bay']:]],'rough',len(rough))
if len(sys.argv)>2:
    v=im.copy();v[f>0]=v[f>0]*.5+np.array([0,110,0]);v[wat>0]=(230,120,0);v[mask(rough)>0]=(80,230,230);cv2.imwrite(sys.argv[2],cv2.resize(np.hstack([im,v]),None,fx=.48,fy=.48,interpolation=cv2.INTER_AREA))
