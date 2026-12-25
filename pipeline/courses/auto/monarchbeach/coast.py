"""Monarch Beach's seaside: writes SURR.coast (beach sand, coastal scrub, shoreline for the surf) and COURSE polys.rough (the mown
ground between the holes) into data/SURR_MBG.js and data/COURSE_MBG.js. Drawn by coastPaint / coastShrubs (src/surroundings.js).
Beach = OSM natural=beach (Salt Creek, Strands...) plus everything between it and the sea; scrub by hole 3 traced on the NAIP photo.
Run after ocean.py and shipping: python3 coast.py [out preview.png]     Needs auto/monarchbeach/monarchbeach_b.geojson (from build_course.py)."""
import json, re, sys, numpy as np, cv2
GG = '/home/claude/golf-go/'; K = 'monarchbeach'; W = '/home/claude/golf/auto/monarchbeach/'
G = json.load(open(W + f'{K}_b.geojson')); X = np.array(json.load(open(GG + 'pipeline/courses/naip/xf.json'))[K]); A = X[:2, :2]; t = X[2]
S0 = json.load(open(W + f'{K}_surr.json')); C0 = json.load(open(W + f'{K}_course.json'))
x0, y0, x1, y1 = S0['box']; R = 2.0; w = int((x1 - x0) / R) + 1; h = int((y1 - y0) / R) + 1
px = lambda P: np.round((np.array(P, float) - [x0, y0]) / R).astype(np.int32)
sea = np.zeros((h, w), np.uint8); cv2.fillPoly(sea, [px(max(S0['polys']['water'], key=lambda P: cv2.contourArea(np.array(P, np.float32))))], 1)
beach = np.zeros_like(sea)
for f in G['features']:
    if f['properties'].get('natural') != 'beach': continue
    g = f['geometry']
    for p in ([g['coordinates']] if g['type'] == 'Polygon' else g['coordinates']): cv2.fillPoly(beach, [px(np.array(p[0]) @ A + t)], 1)
# the wash between the mapped sand and the mapped waterline
ker = lambda yd: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(yd / R) * 2 + 1,) * 2)
beach = cv2.morphologyEx(beach | sea, cv2.MORPH_CLOSE, ker(12)) & (1 - sea) & cv2.dilate(beach, ker(14))
# coastal scrub beside holes 3 and 4 (course yards, traced on the photo)
SCRUB = [[[-827, 455], [-829, 495], [-821, 540], [-803, 590], [-785, 635], [-769, 675], [-738, 702], [-712, 692], [-706, 640], [-717, 659], [-740, 658], [-763, 643], [-784, 609], [-802, 557], [-807, 505], [-804, 470], [-806, 452]],
         [[-769, 675], [-738, 702], [-716, 735], [-700, 768], [-714, 772], [-742, 726]],
         [[-862, 392], [-812, 440], [-806, 452], [-827, 455], [-850, 430], [-878, 405]]]
scrub = np.zeros_like(sea)
for P in SCRUB: cv2.fillPoly(scrub, [px(P)], 1)
beach &= 1 - scrub
# mown rough: 30 yd round everything maintained, the gaps between neighbouring holes closed, never the scrub, sand or houses
mow = np.zeros_like(sea)
for k in ('fairway', 'green', 'tee', 'bunker'):
    for P in C0['polys'][k]: cv2.fillPoly(mow, [px(P)], 1)
mow = cv2.erode(cv2.dilate(mow, ker(48)), ker(20))
hole34 = np.zeros_like(sea); cv2.fillPoly(hole34, [px([[-660, 335], [-590, 400], [-585, 470], [-620, 500], [-690, 648], [-712, 655], [-742, 656], [-764, 641], [-785, 607], [-803, 555], [-808, 505], [-805, 465], [-775, 430], [-720, 405]])], 1)
mow = (mow | hole34) & (1 - scrub) & (1 - beach) & (1 - sea)
def polys(m, amin, eps=1.2):
    cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE); o = []
    for c in cs:
        if cv2.contourArea(c) * R * R < amin: continue
        c = cv2.approxPolyDP(c, eps, True)[:, 0, :]
        if len(c) > 2: o.append([[int(round(x0 + u * R)), int(round(y0 + v * R))] for u, v in c])
    return o
# shoreline, open lines (the box edge left out), from the sea outline
cs, _ = cv2.findContours(sea, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE); c = max(cs, key=len)[:, 0, :]
on = (c[:, 0] > 2) & (c[:, 1] > 2) & (c[:, 0] < w - 3) & (c[:, 1] < h - 3); i = int(np.argmin(on)); c = np.roll(c, -i, 0); on = np.roll(on, -i)
shore, run = [], []
for p, o in zip(c, on):
    if o: run.append(p)
    elif run: shore.append(run); run = []
if run: shore.append(run)
def line(r):
    r = np.array(r, float); k = 7; r = np.array([r[max(0, j - k):j + k + 1].mean(0) for j in range(0, len(r), 4)])
    a, b = r[:-1], r[1:]; d = b - a; n = np.stack([-d[:, 1], d[:, 0]], 1); q = (a + b) / 2 + 4 * n / np.maximum(1e-6, np.hypot(*n.T))[:, None]
    u = np.clip(q.round().astype(int), 0, [w - 1, h - 1])
    if sea[u[:, 1], u[:, 0]].mean() < .5: r = r[::-1]        # the sea is on the (-dy, dx) side
    return [[round(float(x0 + p[0] * R), 1), round(float(y0 + p[1] * R), 1)] for p in r]
shore = [line(r) for r in shore if len(r) > 40]
coast = dict(beach=polys(beach, 300), scrub=SCRUB, shore=shore); rough = polys(mow, 400)
print({k: (len(v), sum(map(len, v))) for k, v in coast.items()}, 'rough', len(rough), sum(map(len, rough)))
f = GG + 'data/SURR_MBG.js'; s = open(f).read(); s = re.sub(r',"coast":\{.*?\]\]\]\}(?=\})', '', s, flags=re.S); i = s.rindex('}'); s = s[:i] + ',"coast":' + json.dumps(coast, separators=(',', ':')) + s[i:]; open(f, 'w').write(s)
f = GG + 'data/COURSE_MBG.js'; s = open(f).read(); s = re.sub(r',?"rough":\[\[\[.*?\]\]\]', '', s, flags=re.S); a = 'polys:{'; assert s.count(a) == 1, s.count(a)
s = s.replace(a, a + '"rough":' + json.dumps(rough, separators=(',', ':')) + ','); open(f, 'w').write(s)
v = np.full((h, w, 3), 170, np.uint8); v[sea > 0] = (190, 120, 50); v[beach > 0] = (170, 215, 240); v[scrub > 0] = (40, 80, 40); v[mow > 0] = (90, 190, 110)
for k, col in (('fairway', (60, 140, 50)), ('green', (120, 255, 150)), ('tee', (0, 160, 255))): cv2.fillPoly(v, [px(P) for P in C0['polys'][k]], col)
for l in shore: cv2.polylines(v, [px(l)], False, (255, 255, 255), 1)
cv2.imwrite('/tmp/coast.png', v[int((-950 - y0) / R):int((1000 - y0) / R), int((-1500 - x0) / R):int((1000 - x0) / R)])
