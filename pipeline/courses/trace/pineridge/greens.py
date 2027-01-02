import json,sys,os
from spots import *
import spots
ORD=[('1','G1'),('2','G19'),('3',None),('4','G2'),('5','G3'),('6','G4'),('7','G5'),('8','G9'),('9','G0'),('10','G11'),('11','G16'),('12','G15'),('13','G14'),('14','G17'),('15','G13'),('16','G12'),('17','G10'),('18','G8')]
def main(out):
  T=json.load(open('greens.json')) if os.path.exists('greens.json') else {}
  rows=[]
  for h,g in ORD:
    P=next((p for k,n,t,p in FE if n==g),None) if g else [(-25,-735),(6,-735),(6,-717),(-25,-717),(-25,-735)]
    cx=(min(p[0] for p in P)+max(p[0] for p in P))/2;cy=(min(p[1] for p in P)+max(p[1] for p in P))/2
    a,b=round(cx)-34,round(cy)-34;tiles=[]
    for v in views(a,b,68,68):
      im=draw(Image.fromarray(v[...,::-1].copy()),a,b,4,names=False,grid=10);d=ImageDraw.Draw(im)
      if h in T:d.line([((x-a)*4,(y-b)*4) for x,y in T[h]+T[h][:1]],fill='#f00',width=2)
      tiles.append(np.asarray(im))
    im=Image.fromarray(np.hstack([tiles[0],tiles[1],tiles[3]]));ImageDraw.Draw(im).text((30,240),'H'+h,fill='#fff',font=FT,stroke_width=3,stroke_fill='#000');rows.append(np.asarray(im))
  for k in range(3):
    q=rows[k*6:k*6+6];Image.fromarray(np.vstack([np.hstack(q[i:i+2]) for i in(0,2,4)])).save(f'{out}{k}.jpg',quality=88)
if __name__=='__main__':main(sys.argv[1])
