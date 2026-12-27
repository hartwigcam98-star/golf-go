"""The Ranch: umbrella pines the tree survey missed (crowns that touch are one blob to it). Dark crowns standing on the mown ground in the aerial
photo, split at their widest points, away from the measured trees -> TREE_ONE entries.  usage: groves.py key run_key trees-dir preview"""
import sys,json,base64,numpy as np,cv2
k,run,TD,pv=sys.argv[1:5];C=json.load(open(f'auto/{k}/{k}_course.json'));Pj=C['polys']
X=np.array(json.load(open('naip/xf.json'))[k]);A=X[:2,:2];t=X[2];im=cv2.imread(f'{run}/naip_{k}.jpg');J=json.load(open(f'{run}/naip_{k}.json'));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
x0,y0,w,h=-340,-330,700,660;s=2
gx,gy=np.meshgrid(x0+(np.arange(w*s)+.5)/s,y0+(np.arange(h*s)+.5)/s);ll=(np.stack([gx,gy],-1)-t)@np.linalg.inv(A)
P=cv2.remap(im,((ll[...,0]-e[0])/(e[2]-e[0])*W).astype(np.float32),((e[3]-ll[...,1])/(e[3]-e[1])*H).astype(np.float32),cv2.INTER_LINEAR)
px=lambda q:np.round((np.array(q,float)-[x0,y0])*s).astype(np.int32)
def m(L):
    z=np.zeros((h*s,w*s),np.uint8)
    for q in L:cv2.fillPoly(z,[px(q)],1)
    return z
mow=cv2.dilate(m(Pj['rough']),np.ones((9,9),np.uint8));wat=cv2.dilate(m(Pj['water']),np.ones((25,25),np.uint8));keep=cv2.dilate(m(Pj['fairway'])|m(Pj['green'])|m(Pj['tee'])|m(Pj['bunker']),np.ones((5,5),np.uint8))
g=cv2.GaussianBlur(P,(0,0),2).astype(np.float32);lum=g.mean(-1);gr=(g[...,1]-g[...,2])/(lum+1)
d=((lum<74)&(gr>.02)&(mow>0)&(wat==0)&(keep==0)).astype(np.uint8);d=cv2.morphologyEx(d,cv2.MORPH_OPEN,cv2.getStructuringElement(2,(9,9)))
D=cv2.distanceTransform(d,cv2.DIST_L2,5)/s
L=json.load(open(f'{TD}/{k}/L.json'));xy=np.frombuffer(base64.b64decode(L['xy']),np.int16).reshape(-1,2)/2.;r=(np.frombuffer(base64.b64decode(L['r']),np.uint8)&127)/10.
out=[];D2=D.copy()
T=[(x,y,c) for (x,y),c in zip(xy,r)]
for _ in range(80):
    v,u=np.unravel_index(np.argmax(D2),D2.shape);q=D2[v,u]
    if q<2.4:break
    x,y=x0+u/s,y0+v/s;cv2.circle(D2,(int(u),int(v)),int(max(q*1.25,5.5)*s),0,-1)
    if any(np.hypot(x-a,y-b)<max(4.6,c*.8) for a,b,c in T):continue
    out.append([round(float(x),1),round(float(y),1),round(float(min(6.2,max(4.2,q*1.05))),1)])
print(len(out));json.dump(out,open(f'auto/{k}/groves.json','w'))
for a,b,c in T:cv2.circle(P,tuple(int(z) for z in px([a,b])),int(c*s),(255,0,255),1)
for a,b,c in out:cv2.circle(P,tuple(int(z) for z in px([a,b])),int(c*s),(0,255,255),2)
cv2.imwrite(pv,P[:, :])
