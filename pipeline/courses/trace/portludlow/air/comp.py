"""Aerial beside the game's straight-down picture of each hole. python3 comp.py <photo dir> <air dir>   (photo dir: mid0.png, mid1.png of setting.py)"""
import json,sys,os,numpy as np
from PIL import Image
P0,A0=sys.argv[1:3];M=np.vstack([np.asarray(Image.open(f'{P0}/mid{i}.png').convert('RGB')) for i in(0,1)]).astype(float)   # x -800.., y -1350.., 0.5 yd
for hh in range(1,19):
    f=f'{A0}/over_{hh}.json'
    if not os.path.exists(f):continue
    I=json.load(open(f));g=Image.open(f'{A0}/over_{hh}.png').convert('RGB');W,H=g.size
    P=np.array(I['pts']);u=P[:,2]/I['W'];v=P[:,3]/I['H'];A=lambda u,v:np.stack([np.ones_like(u),u,v,u*u,u*v,v*v],-1)
    cx=np.linalg.lstsq(A(u,v),P[:,0],rcond=None)[0];cy=np.linalg.lstsq(A(u,v),P[:,1],rcond=None)[0];err=np.hypot(A(u,v)@cx-P[:,0],A(u,v)@cy-P[:,1]).max()
    V,U=np.mgrid[0:H,0:W];B=A((U+.5)/W,(V+.5)/H);X=(B@cx+800)*2;Y=(B@cy+1350)*2;i=np.clip(X.astype(int),0,M.shape[1]-2);j=np.clip(Y.astype(int),0,M.shape[0]-2);a=np.clip(X-i,0,1)[...,None];b=np.clip(Y-j,0,1)[...,None]
    o=(M[j,i]*(1-a)+M[j,i+1]*a)*(1-b)+(M[j+1,i]*(1-a)+M[j+1,i+1]*a)*b
    Image.fromarray((255*np.clip(o/255,0,1)**.9).astype('uint8')).save(f'{A0}/photo_{hh}.jpg',quality=86);g.save(f'{A0}/game_{hh}.jpg',quality=86);print(hh,'fit err %.2f yd'%err)
