import os,requests
os.makedirs('out',exist_ok=True)
X=lambda x:-122.691+x/81613.495;Y=lambda y:47.9025-y/120923.726
def get(n,b,w,h):
    bb=(X(b[0]),Y(b[3]),X(b[2]),Y(b[1]))
    r=requests.get('https://imagery.nationalmap.gov/arcgis/rest/services/USGSNAIPPlus/ImageServer/exportImage',params={'bbox':','.join(map(str,bb)),'bboxSR':4326,'imageSR':4326,'size':f'{w},{h}','format':'png','bandIds':'0,1,2,3','f':'image','adjustAspectRatio':'false'},timeout=300);print(n,r.status_code,len(r.content),r.headers.get('content-type'),flush=True);open(f'out/{n}.png','wb').write(r.content)
get('wide',(-2049.5,-2580.8,2044.3,2472.2),2047,2527)
for i,(a,b) in enumerate([(-1350,-250),(-250,1150)]):get(f'mid{i}',(-800,a,800,b),3200,(b-a)*2)
