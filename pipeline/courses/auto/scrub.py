"""California canyon / foothill courses: the natural ground round the holes is chaparral and sage scrub, not prairie grass.
Writes into auto/<key>/: <key>_surr.json  coast {beach:[],shore:[],scrub:[...],near:1}  and <key>_course.json  polys.rough (mown ground).
Mown ground = green turf on the NAIP photo that touches a maintained area (within 45 yd of it); scrub = the rest of the natural ground
within 110 yd of the holes, cut into 140-yd tiles so the game only paints the ones near the hole being played.
Run after build_course.py, before inject_auto.py.   usage (from golf/): python3 auto/scrub.py key run_key [preview.png]"""
import sys,json,numpy as np,cv2
k,run=sys.argv[1:3];D=f'auto/{k}/';S=json.load(open(D+f'{k}_surr.json'));C=json.load(open(D+f'{k}_course.json'))
X=np.array(json.load(open('naip/xf.json'))[k]);A=X[:2,:2];t=X[2]
im=cv2.imread(f'{run}/naip_{k}.jpg');J=json.load(open(f'{run}/naip_{k}.json'));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
allp=np.vstack([np.array(p) for q in ('fairway','green','tee') for p in C['polys'][q]]+[np.array(h['line']) for h in C['holes']])
x0,y0=allp.min(0)-130;x1,y1=allp.max(0)+130;R=1.5;w=int((x1-x0)/R);h=int((y1-y0)/R)
gx,gy=np.meshgrid(x0+np.arange(w)*R,y0+np.arange(h)*R);ll=(np.stack([gx,gy],-1)-t)@np.linalg.inv(A)
mx=((ll[...,0]-e[0])/(e[2]-e[0])*W).astype(np.float32);my=((e[3]-ll[...,1])/(e[3]-e[1])*H).astype(np.float32)
P=cv2.remap(im,mx,my,cv2.INTER_AREA,borderValue=(90,110,110));px=lambda q:np.round((np.array(q,float)-[x0,y0])/R).astype(np.int32)
def m(L):
    z=np.zeros((h,w),np.uint8)
    for q in L or []:cv2.fillPoly(z,[px(q)],1)
    return z
ker=lambda yd:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(yd/R)*2+1,)*2)
fw=m(C['polys']['fairway']);main=fw|m(C['polys']['green'])|m(C['polys']['tee'])|m(C['polys']['bunker'])|m(C['polys'].get('range'))
water=m(C['polys']['water'])|m(S['polys'].get('water'))
B=cv2.GaussianBlur(P,(0,0),2.2).astype(np.float32);b,g,r=B[...,0],B[...,1],B[...,2];lum=(b+g+r)/3;gr=(g-r)/lum
fl=np.median(lum[fw>0]);fg=np.median(gr[fw>0]);sd=cv2.blur(cv2.absdiff(cv2.cvtColor(P,6),cv2.GaussianBlur(cv2.cvtColor(P,6),(0,0),3)),(7,7)).astype(float)
LT={'strawberryfarms':.89}.get(k,.72)   # pale turf beside dark creek woods needs the tighter cut
turf=((gr>fg*.55)&(lum>fl*LT)&(lum<fl*1.45)&(sd<np.percentile(sd[fw>0],97)*1.6)).astype(np.uint8)
near=cv2.dilate(main,ker(45 if LT<.8 else 36));mow=((turf&near)|cv2.dilate(main,ker(7)))
mow=cv2.morphologyEx(mow,cv2.MORPH_CLOSE,ker(9));mow=cv2.morphologyEx(mow,cv2.MORPH_OPEN,ker(4))|cv2.dilate(main,ker(6))
n,lab=cv2.connectedComponents(mow);keep=np.unique(lab[main>0]);mow=(np.isin(lab,keep[keep>0])&(water==0)).astype(np.uint8)
nn,lb,stt,_=cv2.connectedComponentsWithStats(1-(mow|water));mow|=np.isin(lb,[i for i in range(1,nn) if stt[i,4]*R*R<1500]).astype(np.uint8)   # tree clumps inside the mown ground
built=m(S['polys'].get('res'))|m(S['polys'].get('comm'))|m(S['polys'].get('park'))|cv2.dilate(m([b[0] for b in S.get('bld',[])]),ker(8))
hole=cv2.dilate(main,ker(110));road=np.zeros((h,w),np.uint8)
for q in S['roads']:
    if q[0] not in('stream','footway','path'):cv2.polylines(road,[px(np.array(q[2:]))],False,1,max(1,int((q[1]+4)/R)))
scr=hole&(1-mow)&(1-water)&(1-built)&(1-road);scr=cv2.morphologyEx(scr,cv2.MORPH_OPEN,ker(3))
def polys(z,amin,eps=1.1):
    o=[]
    for c in cv2.findContours(z,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0]:
        if cv2.contourArea(c)*R*R<amin:continue
        c=cv2.approxPolyDP(c,eps,True)[:,0]
        if len(c)>2:o.append([[int(round(x0+u*R)),int(round(y0+v*R))] for u,v in c])
    return o
# tiles (holes inside a tile's outline are split away by the tiling and by drawing the mown ground afterwards)
T=int(140/R);sc=[]
for j in range(0,h,T):
    for i in range(0,w,T):
        z=np.zeros_like(scr);z[j:j+T,i:i+T]=scr[j:j+T,i:i+T]
        # an outline can't have a hole: cut tiles in strips until none is left
        def rec(z,x,y,ww,hh,d=0):
            a=z[y:y+hh,x:x+ww]
            if not a.any():return
            cs,hr=cv2.findContours(a,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE);big=any(q[3]>=0 and cv2.contourArea(c)*R*R>60 for c,q in zip(cs,hr[0]))
            if big and d<4:
                if ww>hh:rec(z,x,y,ww//2,hh,d+1);rec(z,x+ww//2,y,ww-ww//2,hh,d+1)
                else:rec(z,x,y,ww,hh//2,d+1);rec(z,x,y+hh//2,ww,hh-hh//2,d+1)
                return
            q=np.zeros_like(z);q[y:y+hh,x:x+ww]=a;sc.extend(polys(q,60))
        rec(z,i,j,min(T,w-i),min(T,h-j))
ro=polys(mow,150);S['polys']['wood']=[]   # no forests in this country: the hills are chaparral (trees near the holes come from the survey)
S['coast']=dict(beach=[],shore=[],scrub=sc,near=1);C['polys']['rough']=ro
json.dump(S,open(D+f'{k}_surr.json','w'),separators=(',',':'));json.dump(C,open(D+f'{k}_course.json','w'))
print(k,'scrub',len(sc),sum(map(len,sc)),'rough',len(ro),sum(map(len,ro)),'fairway tone',round(float(fl)),round(float(fg),3))
if len(sys.argv)>3:
    v=P.copy();o=v.copy();o[scr>0]=(40,70,200);o[mow>0]=(80,220,80);v=cv2.addWeighted(v,.62,o,.38,0)
    for q in ro:cv2.polylines(v,[px(q)],True,(255,255,255),1)
    cv2.imwrite(sys.argv[3],v if v.shape[0]<1500 else cv2.resize(v,None,fx=.6,fy=.6,interpolation=3))
