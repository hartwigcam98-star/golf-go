"""Mown rough from the aerial photo, for courses that are mown wall to wall (Florida, Dec 2026): polys.rough = smooth turf that touches a
fairway, green, tee or bunker. Woods, marsh, water, houses and roads stay out, so tall native grass is left only where it really grows.
usage: python3 mown.py key course.json surr.json naip.jpg naip.json xf.json out.json [preview.jpg]     (out: [[[x,y],..],..] course yards)"""
import sys,json,numpy as np,cv2
k,cf,sf,ij,jj,xf,of=sys.argv[1:8];C=json.load(open(cf));S=json.load(open(sf))
# reach: yd from the maintained ground; sd: texture limit; lo/hi: brightness against the fairway; dk: darkest smooth ground kept (wet marsh is darker)
CFG={'portludlow':dict(reach=60,sd=13,lo=.58,hi=1.8,gr=-.10),'tustinranch':dict(reach=55,sd=11,lo=.68,hi=1.8,gr=-.14,isl=1),'tpctampa':dict(reach=55,sd=9.5,lo=.70,hi=1.75,gr=-.09),'lakejovita':dict(reach=60,sd=9.5,lo=.78,hi=1.8,gr=-.13)}.get(k,dict(reach=50,sd=9.5,lo=.72,hi=1.7,gr=-.08))
X=np.array(json.load(open(xf))[k]);A=X[:2,:2];t=X[2];im=cv2.imread(ij);J=json.load(open(jj));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
allp=np.vstack([np.array(p) for q in('fairway','green','tee') for p in C['polys'][q]]);x0,y0=np.floor(allp.min(0)-130);x1,y1=np.ceil(allp.max(0)+130);w=int(x1-x0);h=int(y1-y0)
gx,gy=np.meshgrid(x0+np.arange(w)+.5,y0+np.arange(h)+.5);ll=(np.stack([gx,gy],-1)-t)@np.linalg.inv(A)
P=cv2.remap(im,((ll[...,0]-e[0])/(e[2]-e[0])*W).astype(np.float32),((e[3]-ll[...,1])/(e[3]-e[1])*H).astype(np.float32),cv2.INTER_LINEAR)
px=lambda q:np.round(np.array(q,float)-[x0,y0]).astype(np.int32)
def m(L):
    z=np.zeros((h,w),np.uint8)
    for q in L or []:cv2.fillPoly(z,[px(q)],1)
    return z
ker=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,)*2);p=C['polys'];s=S['polys']
main=m(p['fairway'])|m(p['green'])|m(p['tee'])|m(p['bunker'])|m(p.get('range'))
try:main|=m([r['P'] if isinstance(r,dict) else r for r in [json.load(open(__file__.rsplit('/courses/',1)[0]+'/ranges/traced.json')).get(k)] if r])   # the traced practice range is mown too
except OSError:pass
water=m(p['water'])|(0 if CFG.get('isl') else m(s.get('water')))   # (isl: the surroundings' lake outlines have no holes for the islands)
built=cv2.dilate(m([b[0] for b in S.get('bld',[])]),ker(5))|m(s.get('park'));road=np.zeros((h,w),np.uint8)
for q in S['roads']:
    if q[0] not in('stream','footway','path'):cv2.polylines(road,[px(np.array(q[2:]))],False,1,max(1,int(q[1]+3)))
g=cv2.cvtColor(P,6).astype(np.float32);B=cv2.GaussianBlur(P,(0,0),2).astype(np.float32);lum=B.mean(-1);gr=(B[...,1]-B[...,2])/(lum+1)
mu=cv2.blur(g,(7,7));sd=np.sqrt(np.maximum(0,cv2.blur(g*g,(7,7))-mu*mu));fl=np.median(lum[m(p['fairway'])>0])
turf=((lum>fl*CFG['lo'])&(lum<fl*CFG['hi'])&(sd<CFG['sd'])&(gr>CFG['gr'])).astype(np.uint8)
turf=cv2.morphologyEx(turf,cv2.MORPH_OPEN,ker(2));near=cv2.dilate(main,ker(CFG['reach']))
mow=((turf&near)|cv2.dilate(main,ker(7)))&(1-water)&(1-built)&(1-road)
mow=cv2.morphologyEx(mow,cv2.MORPH_CLOSE,ker(5));n,lb,st,_=cv2.connectedComponentsWithStats(1-mow);mow|=np.isin(lb,[i for i in range(1,n) if st[i,4]<900]).astype(np.uint8)   # single trees and small clumps stand on mown grass
mow=cv2.morphologyEx(mow,cv2.MORPH_OPEN,ker(3))&(1-water)
n,lb=cv2.connectedComponents(mow);kp=np.unique(lb[main>0]);mow=np.isin(lb,kp[kp>0]).astype(np.uint8)
# outlines can't have holes: tiles, split until none is left
out=[]
def rec(z,x,y,ww,hh,d):
    a=z[y:y+hh,x:x+ww]
    if not a.any():return
    cs,hr=cv2.findContours(a.copy(),cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
    if any(q[3]>=0 and cv2.contourArea(c)>40 for c,q in zip(cs,hr[0])) and min(ww,hh)>8:
        if ww>hh:rec(z,x,y,ww//2,hh,d+1);rec(z,x+ww//2,y,ww-ww//2,hh,d+1)
        else:rec(z,x,y,ww,hh//2,d+1);rec(z,x,y+hh//2,ww,hh-hh//2,d+1)
        return
    for c,q in zip(cs,hr[0]):
        if q[3]>=0 or cv2.contourArea(c)<20:continue
        c=cv2.approxPolyDP(c,1.0,True)[:,0]
        if len(c)>2:
            c=c.astype(float);cc=c.mean(0);c=c+np.sign(c-cc)*.6   # a hair of overlap so tiles leave no seams
            out.append([[int(round(x0+x+u+.5)),int(round(y0+y+v+.5))] for u,v in c])
T=150
for j in range(0,h,T):
    for i in range(0,w,T):rec(mow,i,j,min(T,w-i),min(T,h-j),0)
json.dump(out,open(of,'w'),separators=(',',':'));print(k,'rough polys',len(out),'pts',sum(map(len,out)),'share of ground within reach',round(float((mow&near).sum()/near.sum()),2))
if len(sys.argv)>8:
    o=P.copy();o[mow>0]=(80,220,80);v=cv2.addWeighted(P,.7,o,.3,0)
    for q in p['green']:cv2.polylines(v,[px(q)],True,(255,255,255),2)
    cv2.imwrite(sys.argv[8],np.hstack([P,v]) if w<1200 else v)
