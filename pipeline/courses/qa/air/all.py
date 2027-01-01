import json,math,numpy as np,sys
from PIL import Image,ImageDraw,ImageFont
import glob
fp=[f for f in glob.glob('/usr/share/fonts/**/*.ttf',recursive=True) if 'DejaVuSans-Bold' in f or 'LiberationSans-Bold' in f][0]
F=lambda s:ImageFont.truetype(fp,s)
C=json.load(open('wpg.json')); H=100; N=200
def box(a,r):
    p=np.pad(a,r+1,mode='edge').cumsum(0).cumsum(1);n=2*r+1;return p[n:,n:][:N,:N]-p[:-n,n:][:N,:N]-p[n:,:-n][:N,:N]+p[:-n,:-n][:N,:N]
def ground(k,c):
    z=np.load(f'tees2/{k}_pts.npz');g=z['c']==2;X=(z['x'][g]-c[0]+H).astype(int);Y=(z['y'][g]-c[1]+H).astype(int);ok=(X>=0)&(X<N)&(Y>=0)&(Y<N)
    S=np.zeros((N,N));Q=np.zeros((N,N));np.add.at(S,(Y[ok],X[ok]),z['z'][g][ok]);np.add.at(Q,(Y[ok],X[ok]),1)
    G=box(S,1)/np.maximum(box(Q,1),1e-9);bad=box(Q,1)==0;G[bad]=(box(S,5)/np.maximum(box(Q,5),1e-9))[bad]
    a=z['c'];hi=(a!=7)&(a!=18);X=(z['x'][hi]-c[0]+H).astype(int);Y=(z['y'][hi]-c[1]+H).astype(int);ok=(X>=0)&(X<N)&(Y>=0)&(Y<N)
    T=np.full((N,N),-1e9);np.maximum.at(T,(Y[ok],X[ok]),z['z'][hi][ok]);return G,np.clip(T-G,0,30)
if __name__=='__main__':
  for h in map(int,sys.argv[1:]):
    k=f'h{h:02d}';L=C['holes'][h-1]['line'];c=L[0];G,T=ground(k,c);gy,gx=np.gradient(G);sl=np.hypot(gx,gy)*100
    rel=G-box(G,15)/961
    sm=lambda a:Image.fromarray(a.astype('uint8')).resize((900,900),1).convert('RGB')
    s=json.load(open(f'/home/claude/golf-go/unity/Assets/Courses/whispering/h{h:02d}_sim.json'))
    def mark(im,lab,trees=False):
        d=ImageDraw.Draw(im);p=lambda u:((u[0]-c[0]+H)*4.5,(u[1]-c[1]+H)*4.5)
        d.line([p(u) for u in L],fill=(255,70,70),width=2);a=p(c);d.ellipse([a[0]-6,a[1]-6,a[0]+6,a[1]+6],outline=(255,70,70),width=3)
        for q in C['polys']['tee']:d.polygon([p(u) for u in q],outline=(255,70,70))
        for q in C['polys']['green']:d.polygon([p(u) for u in q],outline=(90,255,140))
        if trees:
            for t in s['trees']:
                X,Y=p((c[0]+t['x'],c[1]+t['y']));r=t['cr']*4.5;d.ellipse([X-r,Y-r,X+r,Y+r],outline=(0,255,255))
        for m in range(0,200,20):
            d.text((m*4.5,878),str(round(c[0]-H+m)),font=F(17),fill=(255,255,0));d.text((2,m*4.5),str(round(c[1]-H+m)),font=F(17),fill=(255,255,0))
        d.rectangle([60,0,330,28],fill=(0,0,0));d.text((66,4),f'{h} {lab}',font=F(19),fill=(255,255,255));return im
    P=[mark(Image.open(f'tees2/{k}_fsa2023.jpg').convert('RGB'),'2023'),mark(Image.open(f'tees2/{k}_fsa2025.jpg').convert('RGB'),'2025'),mark(sm(np.clip(255-sl*22,0,255)),'flat = white'),mark(sm(np.clip(128+rel*110,0,255)*(1-.0*T)),'raised = bright'),]
    W=Image.new('RGB',(1810,1810))
    for i,m in enumerate(P):W.paste(m,((i%2)*910,(i//2)*910))
    W.save(f'all_{k}.jpg',quality=87)
