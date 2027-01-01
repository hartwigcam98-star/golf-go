import subprocess,sys,os,math
import requests
os.makedirs('out',exist_ok=True)
bb=(-122.7005,47.8915,-122.6815,47.9135);h=3900;K=math.cos(math.radians(47.9025));w=int(h*((bb[2]-bb[0])*K)/(bb[3]-bb[1]))
for u in ['https://gis.apfo.usda.gov/arcgis/rest/services/NAIP/USDA_CONUS_PRIME/ImageServer/exportImage','https://imagery.nationalmap.gov/arcgis/rest/services/USGSNAIPPlus/ImageServer/exportImage','https://imagery.nationalmap.gov/arcgis/rest/services/USGSNAIPImagery/ImageServer/exportImage']:
    try:
        r=requests.get(u,params={'bbox':','.join(map(str,bb)),'bboxSR':4326,'imageSR':4326,'size':f'{w},{h}','format':'jpg','bandIds':'0,1,2','f':'image','adjustAspectRatio':'false'},timeout=180)
        print(u,r.status_code,len(r.content),w,h)
        if len(r.content)>200000:open('out/naip.jpg','wb').write(r.content);break
    except Exception as e:print(u,e)
