import json,math,numpy as np
from PIL import Image,ImageDraw
from all import ground,F,C,H
DX,DY=-.7,-1.2   # survey -> game
S={2:[(309,20),(298.5,25),(271,17)],3:[(-54,200),(-80,185)],4:[(-319.5,335),(-300,331)],5:[(135,284)],6:[(70,375.5),(112,371)],7:[(446,375)],8:[(281.5,347),(294,311)],15:[(-232,-12)]}
def hull(P):
    P=sorted(set(P));cr=lambda o,a,b:(a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0]);lo=[];up=[]
    for p in P:
        while len(lo)>1 and cr(lo[-2],lo[-1],p)<=0:lo.pop()
        lo.append(p)
    for p in reversed(P):
        while len(up)>1 and cr(up[-2],up[-1],p)<=0:up.pop()
        up.append(p)
    return lo[:-1]+up[:-1]
def simp(P,tol=.6):
    P=list(P);ch=True
    while ch and len(P)>5:
        ch=False
        for i in range(len(P)):
            a,b,c=P[i-1],P[i],P[(i+1)%len(P)];L=math.dist(a,c) or 1
            if abs((c[0]-a[0])*(b[1]-a[1])-(c[1]-a[1])*(b[0]-a[0]))/L<tol:P.pop(i);ch=True;break
    return P
out={}
for h,sd in S.items():
    T0=C['holes'][h-1]['line'][0];G,T=ground(f'h{h:02d}',T0);gy,gx=np.gradient(G);sl=np.hypot(gx,gy)*100;out[h]=[]
    for s in sd:
        i0,j0=int(s[0]-T0[0]+H),int(s[1]-T0[1]+H)
        # start at the flattest cell within 2
        j0,i0=min(((j,i) for j in range(j0-2,j0+3) for i in range(i0-2,i0+3)),key=lambda q:sl[q]);z0=G[j0,i0];seen={(j0,i0)};st=[(j0,i0)]
        while st:
            j,i=st.pop()
            for a,b in((j+1,i),(j-1,i),(j,i+1),(j,i-1)):
                if (a,b) not in seen and 0<=a<2*H and 0<=b<2*H and sl[a,b]<7 and abs(G[a,b]-z0)<.55:seen.add((a,b));st.append((a,b))
        pts=[(i+u-H+T0[0]+DX,j+v-H+T0[1]+DY) for j,i in seen for u in(0,1) for v in(0,1)]
        P=[(round(x,1),round(y,1)) for x,y in simp(hull(pts))];A=abs(sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(P,P[1:]+P[:1])))/2
        out[h].append(P);print(h,s,len(seen),'cells hull',round(A),P)
json.dump(out,open('pads.json','w'))
