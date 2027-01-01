import json,sys,numpy as np
from PIL import Image,ImageDraw
from all import F
M={}
for y in(2023,2025):
    m=Image.new('RGB',(4000,4000))
    for i in(0,1):
        for j in(0,1):m.paste(Image.open(f'air/fsa{y}_{i}_{j}.jpg').convert('RGB'),(i*2000,j*2000))
    M[y]=np.asarray(m).astype(float)
def warp(info,y,W,H):
    P=np.array(info['pts']);u=P[:,2]/info['W'];v=P[:,3]/info['H'];A=lambda u,v:np.stack([np.ones_like(u),u,v,u*u,u*v,v*v],-1)
    cx=np.linalg.lstsq(A(u,v),P[:,0],rcond=None)[0];cy=np.linalg.lstsq(A(u,v),P[:,1],rcond=None)[0]
    res=np.hypot(A(u,v)@cx-P[:,0],A(u,v)@cy-P[:,1]).max()
    V,U=np.mgrid[0:H,0:W];U=(U+.5)/W;V=(V+.5)/H;B=A(U,V);X=((B@cx)+500)*4;Y=((B@cy)+500)*4;m=M[y]
    i=np.clip(X.astype(int),0,3998);j=np.clip(Y.astype(int),0,3998);a=np.clip(X-i,0,1)[...,None];b=np.clip(Y-j,0,1)[...,None]
    o=(m[j,i]*(1-a)+m[j,i+1]*a)*(1-b)+(m[j+1,i]*(1-a)+m[j+1,i+1]*a)*b;o[(X<0)|(Y<0)|(X>3999)|(Y>3999)]=40;return Image.fromarray(o.clip(0,255).astype('uint8')),res
if __name__=='__main__':
    for h in map(int,sys.argv[1:]):
        I=json.load(open(f'over_{h}.json'));g=Image.open(f'over_{h}.png').convert('RGB');ph,res=warp(I,2023,*g.size);print(h,'fit err yd %.2f'%res)
        W=Image.new('RGB',(g.width*2+10,g.height),(255,255,255));W.paste(ph,(0,0));W.paste(g,(g.width+10,0));W.save(f'pair_{h}.jpg',quality=88);ph.save(f'photo_{h}.jpg',quality=86)
