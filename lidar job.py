# Whispering Pines 4 and 7: are the trees just off the back tees still there? Air photos by year + the 2022 survey, cropped to the two tees.
import os, re, json, time, requests, numpy as np, pdal
from pyproj import Transformer
os.makedirs('out', exist_ok=True)
AX, BX, AY, BY = 85706.48016232585, 8062563.091941782, -120923.72639999999, 5471795.173273797   # course yards <-> lon/lat (naip/xf.json)
SPOTS = {'h02': (290.8, 28.3), 'h03': (-50.8, 201.4), 'h04': (-334.1, 313.8), 'h05': (144.4, 272.1), 'h06': (76, 377.5), 'h07': (427.9, 389.4), 'h08': (315.6, 379), 'h13': (-357, 113.5), 'h14': (84, 10.2), 'h15': (-274, -10.2)}   # the game's tees, course yards
HALF = 100
def log(*a): print(*a, flush=True)
def ext(c):
    x, y = c; return ((x - HALF - BX) / AX, (y + HALF - BY) / AY, (x + HALF - BX) / AX, (y - HALF - BY) / AY)   # W S E N
CAP = 'https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?VERSION=1.3.0&SERVICE=WMS&REQUEST=GetCapabilities'
r = requests.get(CAP, timeout=120); r.raise_for_status()
layers = re.findall(r'<Layer[^>]*>\s*<Name>([^<]+)</Name>\s*<Title>([^<]*)</Title>', r.text)
json.dump(layers, open('out/layers.json', 'w'), indent=0)
want = [l for l in layers if re.match(r'fsa20(15|19|21|23|25)$', l[0])]
log('picked', want)
for k, c in SPOTS.items():
    W, S, E, N = ext(c)
    for name, title in want[:30]:
        u = ('https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=%s&STYLES=&CRS=EPSG:4326&BBOX=%.8f,%.8f,%.8f,%.8f&WIDTH=900&HEIGHT=900&FORMAT=image/jpeg' % (name, S, W, N, E))
        try:
            q = requests.get(u, timeout=200)
            if q.ok and q.headers.get('content-type', '').startswith('image') and len(q.content) > 9000:
                open('out/%s_%s.jpg' % (k, re.sub(r'\W', '_', name)), 'wb').write(q.content); log('got', k, name, title, len(q.content))
            else: log('none', k, name, q.status_code, len(q.content))
        except Exception as e: log('failed', k, name, e)
        time.sleep(.5)
EPT = 'https://s3-us-west-2.amazonaws.com/usgs-lidar-public/MN_CentralMissRiver_3_B22/ept.json'
t = Transformer.from_crs(4326, 3857, always_xy=True); b = Transformer.from_crs(3857, 4326, always_xy=True)
for k, c in SPOTS.items():
    W, S, E, N = ext(c); x0, y0 = t.transform(W, S); x1, y1 = t.transform(E, N)
    p = pdal.Pipeline(json.dumps([{'type': 'readers.ept', 'filename': EPT, 'bounds': f'([{x0:.2f},{x1:.2f}],[{y0:.2f},{y1:.2f}])', 'threads': 6}])); p.execute(); a = p.arrays[0]
    lo, la = b.transform(a['X'], a['Y']); X = AX * np.asarray(lo) + BX; Y = AY * np.asarray(la) + BY
    np.savez_compressed(f'out/{k}_pts.npz', x=X.astype('f4'), y=Y.astype('f4'), z=(np.asarray(a['Z']) * 1.0936133).astype('f4'), c=np.asarray(a['Classification']), rn=np.asarray(a['ReturnNumber']), t=np.asarray(a['GpsTime']))
    log('pts', k, len(a), 'gps', float(a['GpsTime'].min()), float(a['GpsTime'].max()))
