"""Pine Ridge's setting: woods and mown ground on the course from the May 2022 survey (canopy height, first-return brightness), woods round it from the
2023 state aerial (wide_*.jpg, 2 yd a pixel over the SURR box). Writes polys.wood/rough into pineridge_course.json and polys.wood into pineridge_surr.json.
usage: python3 setting.py   (after build_course.py, before consts.py / inject)"""
import json,glob,re,os,cv2,numpy as np
os.chdir('/home/claude/golf/trace/pineridge')
from spots import *
from scipy import ndimage as nd
A='/home/claude/golf/auto/pineridge/';C=json.load(open(A+'pineridge_course.json'));S=json.load(open(A+'pineridge_surr.json'));p=C['polys'];p.pop('rough',None);p.pop('wood',None)
ker=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,)*2)
X0,Y0,X1,Y1=-500,-1050,500,1050;w,h=X1-X0,Y1-Y0
X,Y=np.meshgrid(X0+np.arange(w)+.5,Y0+np.arange(h)+.5);ux,uy=fwd(X/K+LON0,LAT0-Y/L,15);px=((ux-x0)/rs-.5).astype('f4');py=((y1-uy)/rs-.5).astype('f4')
top=np.nan_to_num(V['top']-gz,nan=0).clip(0,40).astype('f4');can=cv2.remap(cv2.blur(top,(3,3)),px,py,1);ff=cv2.remap(cv2.blur(fi,(3,3)),px,py,1)
def m(Ls,o=(X0,Y0),st=1,sh=(h,w)):
  z=np.zeros(sh,'u1')
  for q in Ls or []:cv2.fillPoly(z,[np.round((np.array(q,float)-o)/st).astype('i4')],1)
  return z
main=m(p['fairway'])|m(p['green'])|m(p['tee'])|m(p['bunker'])|m(p.get('range'))
water=m(p['water'])|m(S['polys'].get('water'));med=np.median(ff[(m(p['fairway'])>0)&(can<1)])
turf=((ff>med*.80)&(can<1.2)).astype('u1');turf=cv2.morphologyEx(turf,cv2.MORPH_OPEN,ker(2))&cv2.dilate(main,ker(110))
mow=(turf|(cv2.dilate(main,ker(3))&(can<4).astype('u1')))&(1-water);mow=cv2.morphologyEx(mow,cv2.MORPH_CLOSE,ker(2))&(1-water)
n,lb,ss,_=cv2.connectedComponentsWithStats(mow);keep=set(np.unique(lb[main>0]))-{0};mow=np.isin(lb,list(keep)).astype('u1')
n,lb,ss,_=cv2.connectedComponentsWithStats(1-mow);mow|=np.isin(lb,[i for i in range(1,n) if ss[i,4]<70]).astype('u1')
wood=(cv2.blur((can>3.5).astype('f4'),(9,9))>.5).astype('u1')&(1-cv2.dilate(mow,ker(1)))&(1-water)&(1-cv2.dilate(m([q[0] for q in S['bld']]),ker(3)));wood=cv2.morphologyEx(wood,cv2.MORPH_OPEN,ker(2))
def polys(z,o,st,T,eps,amin):
  out=[];H,W=z.shape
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
      if len(k)>2:cc=k.mean(0);k=k+np.sign(k-cc)*.5;out.append([[int(round(o[0]+(x+u+.5)*st)),int(round(o[1]+(y+v+.5)*st))] for u,v in k])
  for y in range(0,H,T):
    for x in range(0,W,T):rec(x,y,min(T,W-x),min(T,H-y))
  return out
p['rough']=polys(mow,(X0,Y0),1,260,1.1,30);p['wood']=polys(wood,(X0,Y0),1,260,1.3,40)
# ---- surroundings from the wide photo
W=glob.glob('/home/claude/golf/run_wide/wide_*.jpg');pv=None
if W:
  bx=S['box'];T={tuple(map(int,re.findall(r'_(\d+)',f))):cv2.imread(f) for f in W};WW=max(k[0]+t.shape[1] for k,t in T.items());HH=max(k[1]+t.shape[0] for k,t in T.items());im=np.zeros((HH,WW,3),'u1')
  for (i,j),t in T.items():im[j:j+t.shape[0],i:i+t.shape[1]]=t
  st=2.0;o=(bx[0],bx[1]);B=cv2.GaussianBlur(im,(0,0),2).astype('f4');l=B.mean(-1);tx=cv2.GaussianBlur(cv2.absdiff(im,cv2.GaussianBlur(im,(0,0),2)).astype('f4').mean(-1),(0,0),4)
  ins=np.zeros((HH,WW),'u1');a=((np.array([X0,Y0])-o)/st).astype(int);b=((np.array([X1,Y1])-o)/st).astype(int)
  cw=cv2.resize((can>3.5).astype('f4'),(w//2,h//2),interpolation=cv2.INTER_AREA)   # learn from the survey where the photo shows woods
  sl=(slice(a[1],a[1]+h//2),slice(a[0],a[0]+w//2));F=np.stack([B[...,0],B[...,1],B[...,2],l,tx],-1)
  from sklearn.ensemble import RandomForestClassifier
  rng=np.random.default_rng(0);f0=F[sl].reshape(-1,5);y0_=(cv2.blur(cw,(5,5))>.5).reshape(-1);ix=rng.choice(len(f0),40000,replace=False)
  rf=RandomForestClassifier(60,min_samples_leaf=20,n_jobs=-1,random_state=0).fit(f0[ix],y0_[ix]);print('woods from the photo: agreement with the survey %.2f'%rf.score(f0,y0_))
  f=(rf.predict_proba(F.reshape(-1,5))[:,1].reshape(HH,WW)>.5).astype('u1')
  f&=(tx>.6*np.median(tx[sl][:h//2,:w//2][cw>.5])).astype('u1')
  f=cv2.morphologyEx(f,cv2.MORPH_CLOSE,ker(3));f=cv2.morphologyEx(f,cv2.MORPH_OPEN,ker(4))
  rd=np.zeros((HH,WW),'u1')
  for q in S['roads']:
    if q[0] not in('stream','footway','path','track'):cv2.polylines(rd,[np.round((np.array(q[2:],float)-o)/st).astype('i4')],False,1,max(1,int((q[1]+6)/st)))
  f&=(1-rd)&(1-m(S['polys']['water'],o,st,(HH,WW)))&(1-cv2.dilate(m([q[0] for q in S['bld']],o,st,(HH,WW)),ker(4)));cv2.rectangle(f,(int(a[0]),int(a[1])),(int(b[0]),int(b[1])),0,-1)   # (the course itself: polys.wood above)
  S['polys']['wood']=polys(f,o,st,160,1.6,60);json.dump(S,open(A+'pineridge_surr.json','w'),separators=(',',':'))
  pv=im.copy();pv[f>0]=(pv[f>0]*.5+np.array([0,0,255])*.5);cv2.imwrite('/tmp/wide_pv.jpg',cv2.resize(pv,None,fx=.5,fy=.5))
json.dump(C,open(A+'pineridge_course.json','w'),separators=(',',':'))
q=views(X0,Y0,w,h) if 0 else None
ph=cv2.remap(M['fsa2023'],((X+550)*2000/550).astype('f4'),((Y+1100)*2000/550).astype('f4'),1);ph[mow>0]=ph[mow>0]*.6+np.array([0,255,255])*.4;ph[wood>0]=ph[wood>0]*.6+np.array([0,0,255])*.4;cv2.imwrite('/tmp/set_pv.jpg',cv2.resize(ph,None,fx=.8,fy=.8))
print('rough',len(p['rough']),'wood',len(p['wood']),'surr wood',len(S['polys'].get('wood',[])),'med',med)
