"""Aerial (MnGeo FSA 2023) beside the game's straight-down picture of each hole. python3 comp.py <dir of fsa2023_i_j.jpg tiles> <air dir>   (tiles: 550 yd, 2000 px, from x -550, y -1100)"""
import json,sys,os,numpy as np,cv2
from PIL import Image,ImageDraw,ImageFont
P0,A0=sys.argv[1:3];yr=sys.argv[3] if len(sys.argv)>3 else 'fsa2023'
M=np.vstack([np.hstack([cv2.imread(f'{P0}/{yr}_{i}_{j}.jpg') for i in(0,1)]) for j in range(4)])[...,::-1]
FT=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',26);rows=[]
for hh in range(1,19):
    f=f'{A0}/over_{hh}.json'
    if not os.path.exists(f):continue
    I=json.load(open(f));g=Image.open(f'{A0}/over_{hh}.png').convert('RGB');W,H=g.size
    P=np.array(I['pts']);u=P[:,2]/I['W'];v=P[:,3]/I['H'];A=lambda u,v:np.stack([np.ones_like(u),u,v,u*u,u*v,v*v],-1)
    cx=np.linalg.lstsq(A(u,v),P[:,0],rcond=None)[0];cy=np.linalg.lstsq(A(u,v),P[:,1],rcond=None)[0];err=np.hypot(A(u,v)@cx-P[:,0],A(u,v)@cy-P[:,1]).max()
    V,U=np.mgrid[0:H,0:W];B=A((U+.5)/W,(V+.5)/H);o=cv2.remap(M,((B@cx+550)*2000/550).astype('f4'),((B@cy+1100)*2000/550).astype('f4'),cv2.INTER_AREA)
    Image.fromarray((255*np.clip(o/255,0,1)**.9).astype('uint8')).save(f'{A0}/photo_{hh}.jpg',quality=86);g.save(f'{A0}/game_{hh}.jpg',quality=86)
    q=Image.new('RGB',(W*2+6,H),'#fff');q.paste(Image.open(f'{A0}/photo_{hh}.jpg'),(0,0));q.paste(g,(W+6,0));ImageDraw.Draw(q).text((10,8),str(hh),fill='#fff',font=FT,stroke_width=3,stroke_fill='#000');rows.append(q);print(hh,'fit err %.2f yd'%err)
for k in range(0,len(rows),3):
    q=rows[k:k+3];s=Image.new('RGB',(sum(r.width+14 for r in q),q[0].height),'#fff');x=0
    for r in q:s.paste(r,(x,0));x+=r.width+14
    s.resize((s.width*2000//s.width,s.height*2000//s.width)).save(f'{A0}/sheet_{k//3}.jpg',quality=88)
