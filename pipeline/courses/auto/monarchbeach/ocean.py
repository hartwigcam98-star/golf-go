"""Pacific Ocean for Monarch Beach's surroundings: OSM has the coastline only as lines, so the sea was drawn as land.
Rasterises the coastline inside the surroundings box, floods the sea from the SW corner and adds the outline(s) to
SURR polys.water. Run from auto/monarchbeach after build_course.py: python3 ocean.py"""
import json, numpy as np, cv2
K = 'monarchbeach'; G = json.load(open(f'{K}_b.geojson')); S = json.load(open(f'{K}_surr.json'))
X = np.array(json.load(open('/home/claude/golf/naip/xf.json'))[K]); A = X[:2, :2]; t = X[2]
x0, y0, x1, y1 = S['box']; R = 2.0; W = int((x1 - x0) / R) + 1; H = int((y1 - y0) / R) + 1
im = np.zeros((H, W), np.uint8)
for f in G['features']:
    p = f.get('properties', {})
    if p.get('natural') != 'coastline': continue
    g = f['geometry']; ls = [g['coordinates']] if g['type'] == 'LineString' else [r for r in g['coordinates']] if g['type'] == 'Polygon' else []
    for l in ls:
        c = np.array(l) @ A + t; q = np.round((c - [x0, y0]) / R).astype(np.int32)
        cv2.polylines(im, [q], False, 255, 2)
sea = im.copy(); mask = np.zeros((H + 2, W + 2), np.uint8)
seed = (2, H - 3)                                  # SW corner of the box is open sea
assert im[seed[1], seed[0]] == 0
cv2.floodFill(sea, mask, seed, 128)
m = (sea == 128).astype(np.uint8) * 255
m = cv2.dilate(m, np.ones((3, 3), np.uint8))       # close over the 2-px coastline stroke
cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
add = []
for c in cs:
    if cv2.contourArea(c) < 2000: continue
    c = cv2.approxPolyDP(c, 1.5, True)[:, 0, :]
    add.append([[int(round(x0 + u * R)), int(round(y0 + v * R))] for u, v in c])
print('sea polygons', len(add), [len(a) for a in add], 'share of box %.2f' % ((m > 0).mean()))
S['polys']['water'] = [w for w in S['polys']['water'] if not (isinstance(w, list) and len(w) > 2 and w[0] == 'sea')] + add
json.dump(S, open(f'{K}_surr.json', 'w'), separators=(',', ':'))
cv2.imwrite('/tmp/ocean_mask.png', cv2.resize(m, (W // 4, H // 4)))
