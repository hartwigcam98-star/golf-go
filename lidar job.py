# Pine Ridge: wide aerial of the surroundings (MnGeo FSA 2023), 2 yd a pixel
import os,time,requests
os.makedirs('out',exist_ok=True)
K,L,lo,la=84168.3049893663,120923.72639999999,-94.63821505,46.260543850000005
X0,Y0,X1,Y1=[-1860.7, -2419.0, 1918.1, 2411.8]
W,H=1889,2415;T=1800
for i in range(0,W,T):
    for j in range(0,H,T):
        ww,hh=min(T,W-i),min(T,H-j);a,b=X0+i*2,Y0+j*2
        u='https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=fsa2023&STYLES=&CRS=EPSG:4326&BBOX=%.8f,%.8f,%.8f,%.8f&WIDTH=%d&HEIGHT=%d&FORMAT=image/jpeg'%(la-(b+hh*2)/L,lo+a/K,la-b/L,lo+(a+ww*2)/K,ww,hh)
        for k in range(5):
            try:
                q=requests.get(u,timeout=300)
                if q.ok and q.headers.get('content-type','').startswith('image') and len(q.content)>20000:
                    open('out/wide_%d_%d.jpg'%(i,j),'wb').write(q.content);print('got',i,j,flush=True);break
                print('retry',q.status_code,len(q.content),flush=True)
            except Exception as e:print(e,flush=True)
            time.sleep(5)
