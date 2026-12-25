# Green check data job (template; first used for Whispering Pines, Dec 7 2026). Set KEY, W/S/E/N (the NAIP 'ext' from
# naip_<key>.json) and EPT (the newest survey project from summary.json), then push as 'lidar job.py' on autobuild.
# 1. Minnesota's own air photos (MnGeo WMS, EPSG:4326): the capabilities list, then every likely layer over the course
#    (FSA/NAIP years, spring leaf-off, county and metro sets), each as a JPEG with its extent.
# 2. The 2022 survey (MN_CentralMissRiver_3_B22) over the whole course: points binned to 0.5 m grids in UTM 15N:
#    ground height, ground intensity, first-return intensity, highest return (canopy), ground point count.
# Results go to the course-data branch (out/).
import os, re, json, time, requests, numpy as np, pdal
from pyproj import Transformer
os.makedirs('out', exist_ok=True)
KEY = 'monarchbeach'
W, S, E, N = -117.72500454772918, 33.4768727889858, -117.70769755227082, 33.494244411014215   # same extent as the NAIP photo
LOG = []
def log(*a):
    s = ' '.join(str(x) for x in a); print(s, flush=True); LOG.append(s)

# ---------- 1. MnGeo photos
CAP = 'https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?VERSION=1.3.0&SERVICE=WMS&REQUEST=GetCapabilities'
layers = []
try:
    r = requests.get(CAP, timeout=120); r.raise_for_status(); open('out/mngeo_caps.xml', 'w').write(r.text)
    for m in re.finditer(r'<Layer[^>]*>\s*<Name>([^<]+)</Name>\s*<Title>([^<]*)</Title>', r.text):
        layers.append((m.group(1), m.group(2)))
    log('mngeo layers', len(layers))
except Exception as e: log('caps failed', e)
PICK = ['fsa2025', 'fsa2023', 'fsa2021', 'smet10']   # Minnesota statewide FSA years + 2010 north counties; outside MN this part finds nothing
want = [l for n in PICK for l in layers if l[0] == n]
log('picked', [l[0] for l in want])
meta = {}
for name, title in want[:24]:
    for size in (3600, 2400):
        url = ('https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=%s&STYLES=&CRS=EPSG:4326'
               '&BBOX=%f,%f,%f,%f&WIDTH=%d&HEIGHT=%d&FORMAT=image/jpeg' % (name, S, W, N, E, int(size * (E - W) / (N - S) * 0.704), size))
        try:
            r = requests.get(url, timeout=300)
            if r.ok and r.headers.get('content-type', '').startswith('image') and len(r.content) > 20000:
                fn = 'mn_%s.jpg' % re.sub(r'[^A-Za-z0-9_]', '_', name); open('out/' + fn, 'wb').write(r.content)
                meta[name] = dict(file=fn, title=title, ext=[W, S, E, N], bytes=len(r.content)); log('  got', name, title, len(r.content)); break
            log('  no image', name, r.status_code, r.headers.get('content-type'), len(r.content))
        except Exception as e: log('  failed', name, e)
        time.sleep(1)
json.dump(meta, open('out/mngeo.json', 'w'), indent=1)

# ---------- 2. Survey rasters
EPT = 'https://s3-us-west-2.amazonaws.com/usgs-lidar-public/USGS_LPC_CA_SoCal_Wildfires_B1_2018_LAS_2019/ept.json'
t3857 = Transformer.from_crs(4326, 3857, always_xy=True); x0, y0 = t3857.transform(W, S); x1, y1 = t3857.transform(E, N)
tutm = Transformer.from_crs(3857, 26911, always_xy=True)
ux0, uy0 = Transformer.from_crs(4326, 26911, always_xy=True).transform(W, S); ux1, uy1 = Transformer.from_crs(4326, 26911, always_xy=True).transform(E, N)
ux0, uy0, ux1, uy1 = np.floor(ux0) - 20, np.floor(uy0) - 20, np.ceil(ux1) + 20, np.ceil(uy1) + 20
R = 0.5; nx = int((ux1 - ux0) / R); ny = int((uy1 - uy0) / R)
acc = {k: np.zeros(nx * ny, np.float64) for k in ('gz', 'gi', 'gn', 'fi', 'fn')}; top = np.full(nx * ny, -1e9)
tiles = 4; xs = np.linspace(x0 - 30, x1 + 30, tiles + 1); ys = np.linspace(y0 - 30, y1 + 30, tiles + 1); tot = 0
for i in range(tiles):
    for j in range(tiles):
        spec = [{'type': 'readers.ept', 'filename': EPT, 'bounds': f'([{xs[i]:.2f},{xs[i+1]:.2f}],[{ys[j]:.2f},{ys[j+1]:.2f}])', 'threads': 6}]
        for k in range(3):
            try:
                p = pdal.Pipeline(json.dumps(spec)); p.execute(); a = p.arrays[0]; break
            except Exception as e: log('  ept retry', i, j, e); time.sleep(10); a = None
        if a is None or len(a) == 0: continue
        X, Y = tutm.transform(a['X'], a['Y']); X = np.asarray(X); Y = np.asarray(Y)
        ci = ((X - ux0) / R).astype(np.int64); cj = ((uy1 - Y) / R).astype(np.int64); ok = (ci >= 0) & (cj >= 0) & (ci < nx) & (cj < ny)
        k_ = cj * nx + ci; Z = np.asarray(a['Z'], float); I = np.asarray(a['Intensity'], float); C = np.asarray(a['Classification']); RN = np.asarray(a['ReturnNumber'])
        g = ok & (C == 2); f = ok & (RN == 1) & (C != 7) & (C != 18)
        np.add.at(acc['gz'], k_[g], Z[g]); np.add.at(acc['gi'], k_[g], I[g]); np.add.at(acc['gn'], k_[g], 1)
        np.add.at(acc['fi'], k_[f], I[f]); np.add.at(acc['fn'], k_[f], 1); np.maximum.at(top, k_[f], Z[f])
        tot += len(a); log('  tile', i, j, len(a))
gn = acc['gn'].reshape(ny, nx); fn = acc['fn'].reshape(ny, nx)
with np.errstate(invalid='ignore', divide='ignore'):
    gz = (acc['gz'].reshape(ny, nx) / gn).astype(np.float32); gi = (acc['gi'].reshape(ny, nx) / gn).astype(np.float32); fi = (acc['fi'].reshape(ny, nx) / fn).astype(np.float32)
top = top.reshape(ny, nx).astype(np.float32); top[top < -1e8] = np.nan
np.savez_compressed(f'out/survey_{KEY}.npz', ground=gz, gint=gi, fint=fi, top=top, gcount=gn.astype(np.uint16), fcount=fn.astype(np.uint16),
                    x0=ux0, y1=uy1, res=R, epsg=26911)
log('survey points', tot, 'grid', nx, ny)
json.dump(dict(log=LOG), open('out/summary.json', 'w'), indent=1)
