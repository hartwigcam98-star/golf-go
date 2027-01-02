# hillshade of the 1 m survey in the course frame, 2 px a yard
import numpy as np,json,math
from PIL import Image
S='/tmp/claude-0/-home-claude-golf-go/ba502d93-852f-5a03-811f-1bd693365481/scratchpad/'
z=np.load('/home/claude/golf/run_pineridge/demll_pineridge.npz')['z'];e=json.load(open('/home/claude/golf/run_pineridge/lidar_pineridge.json'))['ext']
b=[-94.6438418,46.2522317,-94.6325883,46.268856];lat0=(b[1]+b[3])/2;lon0=(b[0]+b[2])/2;K=math.cos(math.radians(lat0))*111320*1.0936;L=110574*1.0936
H,W=z.shape;gy,gx=np.gradient(z,1.0);sh=np.clip(.55+(-gx*.7-gy*.7)*3.0,0,1)
im=Image.fromarray((sh*255).astype('uint8'))
X=np.arange(-550,550,.5);Y=np.arange(-1100,1100,.5)
px=((X/K+lon0)-e[0])/(e[2]-e[0])*W;py=(e[3]-(lat0-Y/L))/(e[3]-e[1])*H
from scipy.ndimage import map_coordinates
o=map_coordinates(np.asarray(im).astype(float),np.meshgrid(py,px,indexing='ij'),order=1)
Image.fromarray(o.astype('uint8')).save(S+'hill.png')
print(o.shape,z[1000,500])
