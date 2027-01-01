# Trees for the canopy the measured crowns leave bare: python3 fill.py -> fill.json (course yards, game frame)
import json,sys,numpy as np
z=np.load('can/canopy.npz');top=z['top']/4.;prof=z['prof'].astype(float);X0,Y0=int(z['x0']),int(z['y0']);N=top.shape[0]
L=np.load('L.npz');xy,r=L['xy'],L['r'];C=json.load(open('wpg_new.json'))
ys,xs=np.mgrid[0:N,0:N]
def disc(a,x,y,q,fn):
    i0,i1,j0,j1=max(0,int(x-q-1)),min(N,int(x+q+2)),max(0,int(y-q-1)),min(N,int(y+q+2))
    if i0>=i1 or j0>=j1:return
    m=np.hypot(xs[j0:j1,i0:i1]+.5-x,ys[j0:j1,i0:i1]+.5-y)<q;fn(a,(slice(j0,j1),slice(i0,i1)),m)
def put(a,s,m):a[s]|=m
def cover(dx,dy,k=1.):
    c=np.zeros((N,N),bool)
    for (x,y),q in zip(xy,r):disc(c,x-X0-dx,y-Y0-dy,q*k,put)
    return c
can=top>3
best=max(((can&cover(dx,dy)).sum(),dx,dy) for dx in(-2,-1,0,1) for dy in(-3,-2,-1,0,1));_,DX,DY=best;print('game = survey +',DX,DY)   # crowns against canopy
cov=cover(DX,DY);print('canopy covered before %.2f'%((can&cov).sum()/can.sum()))
def inP(P,x,y):
    c=np.zeros(x.shape,bool)
    for a,b in zip(P,P[1:]+P[:1]):
        if a[1]!=b[1]:c^=((a[1]>y)!=(b[1]>y))&(x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0])
    return c
GX=xs+.5+X0+DX;GY=ys+.5+Y0+DY;no=np.zeros((N,N),bool)
for k in('fairway','green','tee','bunker','water'):
    for P in C['polys'].get(k,[]):
        for ox,oy in((0,0),(2,0),(-2,0),(0,2),(0,-2)):no|=inP([[p[0]+ox,p[1]+oy] for p in P],GX,GY)
no|=(GX>-324)&(GX<-274)&(GY>302)&(GY<327)      # cleared on 4 since the survey
# nothing new in the way of a tee shot: 8 yd either side for the first 60, 5 after, to 240
for h in C['holes']:
    a=0
    for p,q in zip(h['line'],h['line'][1:]):
        l=np.hypot(q[0]-p[0],q[1]-p[1]);ux,uy=(q[0]-p[0])/l,(q[1]-p[1])/l;t=(GX-p[0])*ux+(GY-p[1])*uy;d=abs((GX-p[0])*uy-(GY-p[1])*ux);no|=(t>-12)&(t<l)&(a+t<240)&(d<np.where(a+t<60,8,6));a+=l
def box(a,n):
    p=np.pad(a,((n+1,n),(n+1,n))).cumsum(0).cumsum(1);k=2*n+1;return p[k:,k:]-p[:-k,k:]-p[k:,:-k]+p[:-k,:-k]
free=can&~cov;out=[];M=N//2
for q in(5.5,5,4.5,4,3.5,3,2.5):      # biggest gaps first; a new crown may overlap its neighbours a little, as real ones do
    off=[(i,j) for i in range(-6,7) for j in range(-6,7) if np.hypot(i,j)<q]
    while True:
        s=np.zeros((N,N),np.int16);f=np.pad(free,6)
        for i,j in off:s+=f[6+j:6+j+N,6+i:6+i+N]
        s[no|~can]=0;need=.72*len(off);cand=np.argwhere(s>=need)
        if not len(cand):break
        v=s[cand[:,0],cand[:,1]];o=np.argsort(-v,kind='stable');n0=len(out);used=np.zeros((N,N),bool)
        for a in o:
            j,i=cand[a]
            if used[j,i]:continue
            hh=top[max(0,j-3):j+4,max(0,i-3):i+4];hh=hh[hh>3];H=float(np.percentile(hh,85))
            P=prof[max(0,j//2-1):j//2+2,max(0,i//2-1):i//2+2].sum((0,1));P=P[2:];cb=2+int(np.searchsorted(np.cumsum(P),.08*P.sum())) if P.sum()>5 else H*.3
            out.append([round(i+.5+X0+DX,1),round(j+.5+Y0+DY,1),q,round(H,2),round(min(cb,.6*H),2)])
            disc(free,i+.5,j+.5,q,lambda A,sl,m:A.__setitem__(sl,A[sl]&~m));disc(used,i+.5,j+.5,2*q,put)
        if len(out)==n0:break
c2=can&~free;print('added',len(out),'covered after %.2f'%(c2.sum()/can.sum()),'median h %.1f r %.1f cb %.1f'%tuple(np.median(np.array(out)[:,[3,2,4]],0)));json.dump(out,open('fill.json','w'))

# crowns standing in closed woods spread to meet: a quarter wider where the ring outside the crown is canopy in the survey too
AL=[(x,y,q) for (x,y),q in zip(xy,r)]+[(o[0],o[1],o[2]) for o in out];W=[]
for x,y,q in AL:
    n=[0,0]
    def f(a,s,m,n=n):
        d=np.hypot(xs[s]+.5-(x-X0-DX),ys[s]+.5-(y-Y0-DY));g=(d>=q)&(d<1.35*q+.5);n[0]+=g.sum();n[1]+=(g&can[s]&~no[s]).sum()
    disc(can,x-X0-DX,y-Y0-DY,1.35*q+.5,f);W.append(round(min(1.35,1+max(0,(n[1]/max(n[0],1)-.3))*.7),2))
json.dump(W,open('widen.json','w'));print('widened',sum(w>1.05 for w in W),'of',len(W),'mean %.2f'%np.mean(W))
# the woods' outline, for the leaf-and-needle floor: closed canopy, traced in 48-yd tiles so clearings stay clear
def dil(a,q):
    o=np.zeros_like(a);p=np.pad(a,q)
    for i in range(-q,q+1):
        for j in range(-q,q+1):
            if i*i+j*j<=q*q+1:o|=p[q+j:q+j+N,q+i:q+i+N]
    return o
er=lambda a,q:~dil(~a,q)
cl=er(dil(can,2),2);wd=dil(er(cl,5),4)&cl     # at least ~10 yd across: a lone tree or a thin row keeps its own small patch
wd&=~((GX>-324)&(GX<-274)&(GY>302)&(GY<327))
def dp(P,tol):
    if len(P)<3:return P
    a,b=np.array(P[0],float),np.array(P[-1],float);Q=np.array(P,float);v=b-a;l=np.hypot(*v)
    d=np.abs(v[0]*(Q[:,1]-a[1])-v[1]*(Q[:,0]-a[0]))/l if l>0 else np.hypot(*(Q-a).T);k=int(d.argmax())
    return [P[0],P[-1]] if d[k]<tol else dp(P[:k+1],tol)[:-1]+dp(P[k:],tol)
polys=[];TS=48
for ty in range(0,N,TS):
    for tx in range(0,N,TS):
        m=wd[ty:ty+TS,tx:tx+TS]
        if m.sum()<40:continue
        p=np.pad(m,1);E={}
        for j,i in np.argwhere(p):
            for a,b,nj,ni in(((i,j),(i+1,j),j-1,i),((i+1,j),(i+1,j+1),j,i+1),((i+1,j+1),(i,j+1),j+1,i),((i,j+1),(i,j),j,i-1)):
                if not p[nj,ni]:E.setdefault((int(a[0]),int(a[1])),[]).append((int(b[0]),int(b[1])))
        while E:
            s=next(iter(E));q=s;P=[s]
            while True:
                n=E[q].pop()
                if not E[q]:del E[q]
                if n==s:break
                P.append(n);q=n
            A=sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(P,P[1:]+P[:1]))/2
            if A<40:continue            # holes run the other way round
            h=len(P)//2;R=dp(P[:h+1],1.2)[:-1]+dp(P[h:]+[P[0]],1.2)[:-1]
            if len(R)>=3:polys.append([[round(a-1+tx+X0+DX,1),round(b-1+ty+Y0+DY,1)] for a,b in R])
json.dump(polys,open('woods.json','w'));print('woods',len(polys),'pieces,',sum(map(len,polys)),'points, share %.2f'%wd.mean())
