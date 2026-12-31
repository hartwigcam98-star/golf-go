"""Real homes round a course from FEMA's USA Structures (building outlines): replaces the few that OSM's driveways give.
usage (from golf/): python3 auto/homes.py key fema.json course.json surr.json naip.jpg naip.json xf.json [far=130] [preview.jpg]
Homes within `far` yd of the played ground, nearest first, at most 440. Each: [x,y,rot,w,d,colour,roof hex sampled from the photo]."""
import json,sys,math,numpy as np,cv2
k,ff,cf,sf,ij,jj,xf=sys.argv[1:8];far=float(sys.argv[8]) if len(sys.argv)>8 else 130
F=json.load(open(ff));C=json.load(open(cf));S=json.load(open(sf));X=np.array(json.load(open(xf))[k]);A=X[:2,:2];t=X[2]
im=cv2.imread(ij);J=json.load(open(jj));e=J.get('ext') or J['bbox'];H,W=im.shape[:2]
def px(P):
    ll=(np.array(P)-t)@np.linalg.inv(A);return np.stack([(ll[:,0]-e[0])/(e[2]-e[0])*W,(e[3]-ll[:,1])/(e[3]-e[1])*H],-1)
play=[np.array(p,np.float32) for q in('fairway','green','tee') for p in C['polys'][q]];bk=[np.array(p,np.float32) for p in C['polys']['bunker']]
dist=lambda x,y,L:min(-cv2.pointPolygonTest(p.reshape(-1,1,2),(float(x),float(y)),True) for p in L)
club=[np.array(p,np.float32) for q in C['polys'] if 'club' in q for p in C['polys'][q]]
osm=[np.array(b[0],np.float32) for b in S.get('bld',[])];out=[];big=[];skip=0
WALL=['#e8e2d4','#c9d3d8','#d8c6a8','#a9b8a2','#ece8e0','#b7a58c','#dcd6cc','#8e9aa6'];pick=[0,2,4,6,0,4,2,5]
for f in F:
    g=f['geometry'];R=g['coordinates'][0] if g['type']=='Polygon' else max((q[0] for q in g['coordinates']),key=len)
    P=(np.array(R)[:,:2]@A+t).astype(np.float32);(cx,cy),(a,b),r=cv2.minAreaRect(P);ar=cv2.contourArea(P)
    if ar<70:continue
    if osm and max(cv2.pointPolygonTest(q.reshape(-1,1,2),(cx,cy),True) for q in osm)>-6:continue
    d=dist(cx,cy,play)
    if d>far:continue
    if d<9 or dist(cx,cy,bk)<9:skip+=1;continue
    if a>b:a,b,r=b,a,r+90            # b = the long side; the game's ridge runs along d
    if f['properties'].get('OCC_CLS') not in('Residential','Unclassified') or (club and max(cv2.pointPolygonTest(q.reshape(-1,1,2),(cx,cy),True) for q in club)>-25):continue
    th=math.radians(r)
    if b/a>1.75 and b>30:   # a townhouse row: units side by side, each with its own ridge across the row
        n=max(2,round(b/15));units=[(cx-math.sin(th)*(i+.5-n/2)*b/n,cy+math.cos(th)*(i+.5-n/2)*b/n,th+math.pi/2,b/n*.99,min(a,24)) for i in range(n)]
    else:units=None
    # one rectangle of the same area, in the sizes the game's house takes
    w=float(np.clip(a,10.5,19));L=float(np.clip(ar/w*1.02,w*.9,24))
    q=px(P);m=np.zeros((H,W),np.uint8);x0,y0=np.floor(q.min(0)).astype(int);x1,y1=np.ceil(q.max(0)).astype(int)
    if x0<0 or y0<0 or x1>=W or y1>=H:hexc=None
    else:
        z=np.zeros((y1-y0+1,x1-x0+1),np.uint8);cv2.fillPoly(z,[np.round(q-[x0,y0]).astype(np.int32)],1);z=cv2.erode(z,np.ones((5,5),np.uint8))
        c=im[y0:y1+1,x0:x1+1][z>0]
        if len(c)<20:hexc=None
        else:
            l=c.mean(1);c=c[(l>np.percentile(l,35))&(l<np.percentile(l,85))].astype(float);v=np.median(c,0)[::-1];v=v.mean()+(v-v.mean())*1.25;v=np.clip(v*.82,45,205);hexc='#%02x%02x%02x'%tuple(int(u) for u in v)
    n=int(abs(cx*3.7+cy*5.3))
    for u in units or [(cx,cy,th,w,L)]:out.append((d,[round(u[0],1),round(u[1],1),round(u[2],2),round(u[3],1),round(u[4],1),pick[n%8]]+([hexc] if hexc else [])))
out.sort(key=lambda o:o[0]);out=out[:440];S['houses']=[o[1] for o in out];S['bld']+=[[p,5] for d,p in big];json.dump(S,open(sf,'w'),separators=(',',':'))
print(k,'homes',len(out),'large',len(big),'on the course, skipped',skip,'farthest',round(out[-1][0]) if out else 0)
if len(sys.argv)>9:
    v=im.copy()
    for d,h in out:
        c,s=math.cos(h[2]),math.sin(h[2]);q=[[h[0]+u*c-z*s,h[1]+u*s+z*c] for u,z in((-h[3]/2,-h[4]/2),(h[3]/2,-h[4]/2),(h[3]/2,h[4]/2),(-h[3]/2,h[4]/2))];cl=tuple(int(h[6][i:i+2],16) for i in(5,3,1)) if len(h)>6 else (0,0,255)
        cv2.fillPoly(v,[px(q).astype(np.int32)],cl);cv2.polylines(v,[px(q).astype(np.int32)],True,(0,0,255),1)
    for d,p in big:cv2.polylines(v,[px(p).astype(np.int32)],True,(0,255,255),2)
    cv2.imwrite(sys.argv[9],cv2.resize(v,None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
