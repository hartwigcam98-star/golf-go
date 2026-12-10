"""Lantern Point Links: turn design.py into the fetch job's files, so the normal pipeline can build it.
Writes run_lanternpt/: osm_lanternpt.json (Overpass 'out geom' shape), summary.json, dem_lanternpt.npz (1 m UTM 15N),
demll_lanternpt.npz + lidar_lanternpt.json, ned/nedwide json, pts_lanternpt.npz (empty: greens come from the 1 m model),
naip_lanternpt.jpg/json (a painted aerial, for draw.py), and auto/lanternpt/{scorecard.json, naip_lanternpt.json (trees)}.
usage (from golf/): python3 auto/lanternpt/gen.py"""
import json, math, os, sys
import numpy as np, cv2
from scipy import ndimage as ndi
sys.path.insert(0, '/home/claude/golf/auto/lanternpt'); sys.path.insert(0, '/home/claude/golf/lidar2')
from design import *
from utm import fwd, inv

KEY = 'lanternpt'; G = '/home/claude/golf/'; R = G + f'run_{KEY}/'; A = G + f'auto/{KEY}/'
os.makedirs(R, exist_ok=True)
LAT0, LON0 = 47.30, -91.30
K = math.cos(math.radians(LAT0)) * 111320 * 1.0936; L = 110574 * 1.0936
ll = lambda x, y: (x / K + LON0, LAT0 - y / L)          # course yards -> lon, lat
cy = lambda lon, lat: ((lon - LON0) * K, -(lat - LAT0) * L)
rng = np.random.default_rng(71)
YM = 0.9144

# ---------- master grid (2 yd) ----------
ST = 2.0; X0, Y0, X1, Y1 = -2800, -2800, 2800, 2800
nx = int((X1 - X0) / ST); ny = int((Y1 - Y0) / ST)
gx = X0 + (np.arange(nx) + .5) * ST; gy = Y0 + (np.arange(ny) + .5) * ST
GX, GY = np.meshgrid(gx, gy)
pix = lambda P: np.array([[(x - X0) / ST - .5, (y - Y0) / ST - .5] for x, y in P], np.float32)
def fill(P, val=1, img=None):
    m = np.zeros((ny, nx), np.uint8) if img is None else img
    cv2.fillPoly(m, [np.round(pix(P) * 4).astype(np.int32)], val, shift=2); return m
def noise(sig_yd, seed):
    r = np.random.default_rng(seed).standard_normal((ny, nx)).astype(np.float32)
    n = ndi.gaussian_filter(r, sig_yd / ST); return n / n.std()
def blur(m, sig_yd): return ndi.gaussian_filter(m.astype(np.float32), sig_yd / ST)
sstep = lambda t: (lambda c: c * c * (3 - 2 * c))(np.clip(t, 0, 1))

# ---------- features (course yards) ----------
def plen(Ls): return sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(Ls, Ls[1:]))
def at(Ls, s):
    for a, b in zip(Ls, Ls[1:]):
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        if s <= l: t = s / l; return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
        s -= l
    return Ls[-1]
def dirn(Ls, s, h=10):
    p, q = at(Ls, max(0, s - h)), at(Ls, min(plen(Ls), s + h)); d = math.hypot(q[0] - p[0], q[1] - p[1]); return ((q[0] - p[0]) / d, (q[1] - p[1]) / d)
def blob(c, u, a, b, seed, n=36, wob=.10):
    r = np.random.default_rng(seed); ph = r.uniform(0, 6.3, 3); out = []
    for k in range(n):
        t = 2 * math.pi * k / n; f = 1 + wob * (math.sin(2 * t + ph[0]) * .6 + math.sin(3 * t + ph[1]) * .3 + math.sin(5 * t + ph[2]) * .15)
        ex, ey = a * math.cos(t) * f, b * math.sin(t) * f
        out.append((round(c[0] + ex * u[0] - ey * u[1], 1), round(c[1] + ex * u[1] + ey * u[0], 1)))
    return out

feat = []   # (tags, ring or line)
greens = []; tees = []; fairways = []; bunkers = []; card = []
for i, h in enumerate(HOLES):
    Ls = h['line']; Lh = plen(Ls); u_in = dirn(Ls, Lh - 8, 8); gl, gw = h['g']; c = Ls[-1]
    g = blob(c, u_in, gl / 2, gw / 2, 100 + i); greens.append(dict(ring=g, c=c, u=u_in, tilt=h['tilt'], i=i))
    u0 = dirn(Ls, 8, 8); tc = Ls[0]; tl = 30 if h['par'] > 3 else 24; tw = 12
    t = [(tc[0] + sx * tl / 2 * u0[0] - sy * tw / 2 * u0[1], tc[1] + sx * tl / 2 * u0[1] + sy * tw / 2 * u0[0]) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    tees.append(t)
    if h['fw'][0]:
        s0, W = h['fw']; s1 = Lh - gl / 2 + 3; Lp, Rp = [], []
        r = np.random.default_rng(200 + i); ph = r.uniform(0, 6.3, 3)
        ss = np.arange(s0, s1, 4.0).tolist() + [s1]
        for s in ss:
            p = at(Ls, s); d = dirn(Ls, s, 14)
            w = W / 2 * (1 + .13 * math.sin(s / 37 + ph[0]) + .07 * math.sin(s / 13 + ph[1]))
            w = min(w, gw / 2 + (W / 2 - gw / 2) * min(1, (s1 - s) / 45))          # narrow into the green
            wl = w * (1 + .10 * math.sin(s / 29 + ph[2])); wr = w * (1 - .10 * math.sin(s / 29 + ph[2]))
            Lp.append((p[0] - d[1] * wl, p[1] + d[0] * wl)); Rp.append((p[0] + d[1] * wr, p[1] - d[0] * wr))
        p = at(Ls, s0); d = dirn(Ls, s0, 14); w0 = math.hypot(Lp[0][0] - Rp[0][0], Lp[0][1] - Rp[0][1]) / 2
        cap = [(p[0] + w0 * (math.cos(a) * -d[1] - math.sin(a) * d[0] * .6), p[1] + w0 * (math.cos(a) * d[0] - math.sin(a) * d[1] * .6)) for a in np.linspace(0, math.pi, 9)[1:-1]]
        fw = [tuple(round(v, 1) for v in q) for q in Lp + Rp[::-1] + cap]; fairways.append(fw)
    # bunkers
    r = np.random.default_rng(300 + i); side = 1 if i % 2 else -1
    def add_b(s, off, rad, seed):
        p = at(Ls, s); d = dirn(Ls, s, 10); q = (p[0] - d[1] * off, p[1] + d[0] * off)
        bunkers.append(blob(q, d, rad * r.uniform(1.0, 1.35), rad, seed, 20, .14))
    if h['par'] > 3:
        W = h['fw'][1]
        add_b(min(Lh - 150, 245 + r.uniform(-8, 8)), side * (W / 2 + 3), 7.5, 400 + i)
        if r.random() < .6: add_b(min(Lh - 130, 275 + r.uniform(-8, 8)), -side * (W / 2 + 2), 6.5, 420 + i)
        if h['par'] == 5:
            add_b(Lh - 120 + r.uniform(-10, 10), -side * (W / 2 + 1), 6.5, 440 + i)
            add_b(Lh - 70, r.uniform(-6, 6), 4.5, 460 + i)            # a pot in the fairway
        elif r.random() < .5: add_b(Lh - 85, side * r.uniform(2, 8), 4.5, 470 + i)
    nb = 3 if h['par'] == 3 else 2 + (r.random() < .5)
    angs = [-40, 42, 165, -105, 100][:nb] if h['par'] == 3 else [-38, 44, 160][:nb]
    for k, a in enumerate(angs):
        a = math.radians(a + r.uniform(-10, 10)); dx, dy = -math.cos(a), math.sin(a)      # 0 deg = short of the green
        ex, ey = dx * (gl / 2 + 6), dy * (gw / 2 + 6)
        q = (c[0] + ex * u_in[0] - ey * u_in[1], c[1] + ex * u_in[1] + ey * u_in[0])
        bunkers.append(blob(q, u_in, 5.2 * r.uniform(1, 1.3), 4.6, 500 + 10 * i + k, 20, .15))
    card.append([h['par'], HCP[i], round(Lh)])
json.dump({'tees': 'Lighthouse tees', 'yards': sum(c_[2] for c_ in card), 'card': card}, open(A + 'scorecard.json', 'w'))
print('card', sum(c_[2] for c_ in card), 'par', sum(c_[0] for c_ in card), [c_[2] for c_ in card])

# ---------- terrain (metres) ----------
lake = SHORE + [(2800, 2800), (-2800, 2800)]
water = fill(lake)
dl = ndi.distance_transform_edt(water == 0) * ST          # yd to the lake, on land
dw = ndi.distance_transform_edt(water == 1) * ST
top = 203.5 + 13 * sstep((260 - GY) / 1050) + 55 * sstep((-950 - GY) / 1500) + 7 * noise(160, 1) * sstep((-700 - GY) / 600)
top += 2.2 * noise(55, 2) + 1.4 * noise(22, 3) + .45 * noise(8, 4)           # heath: big swells, dunes, hummocks
top += 1.5 * sstep((GX - 880) / 300) * sstep((200 - GY) / 600)               # the east ridge (11-13) a touch higher
beach = sstep((GX - BEACH[0]) / 25) * sstep((BEACH[1] - GX) / 25)
cw = 8 + 50 * beach                                                          # cliff 8 yd wide; the cove shelves gently
face = sstep(dl / cw); rockn = noise(4, 5) * 1.2 * face * (1 - face) * 4 * (1 - beach)
zl = LAKE_Z + .8 + 1.2 * beach * sstep(dl / 60) + (top - LAKE_Z - .8) * face + rockn
Z = np.where(water == 1, LAKE_Z - .6 - np.minimum(9, dw * .12), zl).astype(np.float32)

def mask_of(rings, grow=0):
    m = np.zeros((ny, nx), np.uint8)
    for P in rings: fill(P, 1, m)
    if grow: m = cv2.dilate(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * int(grow / ST) + 1,) * 2))
    return m
def dl_at(p): return float(dl[int((p[1] - Y0) / ST), int((p[0] - X0) / ST)])
nb0 = len(bunkers); bunkers = [b for b in bunkers if min(dl_at(q) for q in b) > 6]
print('bunkers', len(bunkers), 'dropped near the cliff', nb0 - len(bunkers))
for g in greens: print('  green', g['i'] + 1, 'yd to the lake', round(min(dl_at(q) for q in g['ring'])))
FW = mask_of(fairways); GR = mask_of([g['ring'] for g in greens]); TE = mask_of(tees); BK = mask_of(bunkers)
land = water == 0
# fairways and green surrounds: keep the swells, smooth the hummocks
zs = ndi.gaussian_filter(Z, 9 / ST); w = blur(mask_of(fairways + [g['ring'] for g in greens], 8), 6) * land
Z = Z * (1 - .8 * w) + zs * .8 * w
# greens: a tilted plane (back to front), a little raised, feathered into the surround
zs = ndi.gaussian_filter(Z, 6 / ST)
for g in greens:
    r_ = np.random.default_rng(600 + g['i']); c = g['c']; u = g['u']
    P = np.array(g['ring']); x0_, y0_ = P.min(0) - 25; x1_, y1_ = P.max(0) + 25
    j0, j1 = int((y0_ - Y0) / ST), int((y1_ - Y0) / ST) + 1; i0, i1 = int((x0_ - X0) / ST), int((x1_ - X0) / ST) + 1
    sx, sy = GX[j0:j1, i0:i1] - c[0], GY[j0:j1, i0:i1] - c[1]
    along = sx * u[0] + sy * u[1]; across = -sx * u[1] + sy * u[0]
    z0 = float(zs[int((c[1] - Y0) / ST), int((c[0] - X0) / ST)]) + r_.uniform(.35, .8)
    ta = g['tilt'] / 100; tc_ = r_.uniform(-.6, .6) / 100
    zg = z0 + (ta * along + tc_ * across) * YM + .07 * np.exp(-((across - r_.uniform(-4, 4)) / 9) ** 2) * r_.choice([0, 1, 1])
    m = np.zeros((ny, nx), np.uint8); fill(g['ring'], 1, m); m = cv2.dilate(m, np.ones((5, 5), np.uint8))
    wg = np.clip(ndi.gaussian_filter(m[j0:j1, i0:i1].astype(np.float32), 2.5 / ST) * 1.6, 0, 1)
    Z[j0:j1, i0:i1] = Z[j0:j1, i0:i1] * (1 - wg) + zg * wg
# tees: flat pads
for t in tees:
    m = mask_of([t], 2); zt = float(Z[m > 0].mean()) + .45; wt = np.clip(blur(m, 2) * 1.5, 0, 1); Z = Z * (1 - wt) + zt * wt
# clubhouse, parking, range: graded flat
for P, lift in ((CLUBHOUSE, .3), (PARKING, 0), (RANGE, 0)):
    m = mask_of([P], 6); zf = float(np.median(Z[m > 0])) + lift
    if P is RANGE:   # the range keeps a gentle fall, not a table
        zf = ndi.gaussian_filter(Z, 40 / ST)
    wt = np.clip(blur(m, 5) * 1.4, 0, 1); Z = Z * (1 - wt) + zf * wt
# bunkers: pots ~0.9 m deep with a sharp edge
Z -= .95 * np.clip(blur(BK, 1.2) * 1.3, 0, 1) * land
Z = Z.astype(np.float32)
print('terrain m', float(Z[land].min()), float(Z[land].max()))

# ---------- sample helpers ----------
def samp(x, y):
    px = ((np.asarray(x) - X0) / ST - .5).astype(np.float32); py = ((np.asarray(y) - Y0) / ST - .5).astype(np.float32)
    return cv2.remap(Z, px, py, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
def samp_ll(lon, lat):
    x, y = cy(np.asarray(lon, float), np.asarray(lat, float)); return samp(x, y)

# course box for build_course (origin = its centre)
bw, bh = 1150 / K, 820 / L; bbox = [LON0 - bw, LAT0 - bh, LON0 + bw, LAT0 + bh]
# 1 m UTM DEM over the course
corn = [ll(x, y) for x, y in ((-1250, -1000), (1450, -1000), (1450, 760), (-1250, 760))]
ux, uy = fwd(np.array([c[0] for c in corn]), np.array([c[1] for c in corn]), 15)
ux0, ux1, uy0, uy1 = int(ux.min()), int(ux.max()) + 1, int(uy.min()), int(uy.max()) + 1
w_, h_ = ux1 - ux0, uy1 - uy0
UX, UY = np.meshgrid(ux0 + .5 + np.arange(w_), uy1 - .5 - np.arange(h_))
lo, la = inv(UX, UY, 15); dem = np.zeros((h_, w_), np.float32)
for j in range(0, h_, 500): dem[j:j + 500] = samp_ll(lo[j:j + 500], la[j:j + 500])
np.savez_compressed(R + f'dem_{KEY}.npz', z=dem, x0=np.int64(ux0), y1=np.int64(uy1), res=np.float64(1.0), epsg=np.int64(26915))
ctrl = []
for lon_, lat_ in corn:
    a, b = fwd(lon_, lat_, 15); ctrl.append([lon_, lat_, float(a), float(b)])
print('dem', dem.shape)
# demll + lidar json (≈1 m, lon/lat)
W_, S_ = ll(-1250, 760); E_, N_ = ll(1450, -1000)
wl, hl = int((E_ - W_) * K / 1.0936), int((N_ - S_) * L / 1.0936)
LO, LA = np.meshgrid(W_ + (np.arange(wl) + .5) * (E_ - W_) / wl, N_ - (np.arange(hl) + .5) * (N_ - S_) / hl)
np.savez_compressed(R + f'demll_{KEY}.npz', z=samp_ll(LO, LA).astype(np.float32))
json.dump({'bbox': bbox, 'size': [wl, hl], 'fmt': 'bsq', 'ext': [W_, S_, E_, N_]}, open(R + f'lidar_{KEY}.json', 'w'))
# NED-style grids
def ned(lonW, lonE, latS, latN, st):
    NC = int(round((lonE - lonW) / st)) + 1; NR = int(round((latN - latS) / st)) + 1
    LOg, LAg = np.meshgrid(lonW + np.arange(NC) * st, latN - np.arange(NR) * st)
    return NC, NR, [round(float(v), 2) for v in samp_ll(LOg, LAg).ravel()]
a0, b0 = ll(-1300, 800); a1, b1 = ll(1500, -1000)
lonW, lonE = math.floor(a0 / .0005) * .0005, math.ceil(a1 / .0005) * .0005; latS, latN = math.floor(b0 / .0005) * .0005, math.ceil(b1 / .0005) * .0005
NC, NR, z = ned(lonW, lonE, latS, latN, .0005)
json.dump({'latN': latN, 'latS': latS, 'lonW': lonW, 'lonE': lonE, 'st': .0005, 'NR': NR, 'NC': NC, 'z': z}, open(R + f'ned_{KEY}.json', 'w'))
a0, b0 = ll(-2400, 2200); a1, b1 = ll(2400, -2200); N = 17
LOg, LAg = np.meshgrid(np.linspace(a0, a1, N), np.linspace(b1, b0, N))
json.dump({'latN': b1, 'latS': b0, 'lonW': a0, 'lonE': a1, 'N': N, 'z': [round(float(v), 2) for v in samp_ll(LOg, LAg).ravel()]}, open(R + f'nedwide_{KEY}.json', 'w'))
np.savez(R + f'pts_{KEY}.npz')

# ---------- trees ----------
segs = []
for i, h in enumerate(HOLES):
    Ls = h['line']; hw = (h['fw'][1] / 2 + 16) if h['fw'][0] else 24
    for a, b in zip(Ls, Ls[1:]): segs.append((a, b, hw))
def dmin_seg(X, Y):
    D = np.full(X.shape, 1e9)
    for a, b, hw in segs:
        dx, dy = b[0] - a[0], b[1] - a[1]; l = dx * dx + dy * dy; t = np.clip(((X - a[0]) * dx + (Y - a[1]) * dy) / l, 0, 1)
        D = np.minimum(D, np.hypot(X - a[0] - dx * t, Y - a[1] - dy * t) - hw)
    return D
cand = np.mgrid[-1000:1160:6.5, -800:420:6.5].reshape(2, -1).T + rng.uniform(-3, 3, (1, 2))
cand = cand + rng.uniform(-3, 3, cand.shape); X, Y = cand[:, 0], cand[:, 1]
ps = lambda M: ndi.map_coordinates(M, [(Y - Y0) / ST - .5, (X - X0) / ST - .5], order=1)
clump = ps(noise(30, 9)); dsh = ps(dl.astype(np.float32))
inland = np.clip((dsh - 90) / 260, 0, 1)
keep = (dmin_seg(X, Y) > 0) & (dsh > 90) & (clump > .55 - .75 * inland) & (rng.random(len(X)) < .18 + .42 * inland)
for P, grow in ((RANGE, 18), (CLUBHOUSE, 30), (PARKING, 14)):
    pp = np.array(P); keep &= ~((X > pp[:, 0].min() - grow) & (X < pp[:, 0].max() + grow) & (Y > pp[:, 1].min() - grow) & (Y < pp[:, 1].max() + grow))
for g in greens: keep &= np.hypot(X - g['c'][0], Y - g['c'][1]) > 34
for t in tees:
    tc = np.mean(t, 0); keep &= np.hypot(X - tc[0], Y - tc[1]) > 22
keep &= np.abs(X - 65) > 9                                  # the club road
T = [(round(float(x), 1), round(float(y), 1), round(float(rng.uniform(2.3, 4.6)), 2), int(rng.random() < .78)) for x, y in zip(X[keep], Y[keep])]
xy = np.array([[round(t[0] * 2), round(t[1] * 2)] for t in T], np.int16).ravel()
rb = np.array([min(127, round(t[2] * 10)) | (t[3] << 7) for t in T], np.uint8)
import base64
ex = [min(t[0] for t in T), min(t[1] for t in T), max(t[0] for t in T), max(t[1] for t in T)]
json.dump({'n': len(T), 'xy': base64.b64encode(xy.tobytes()).decode(), 'r': base64.b64encode(rb.tobytes()).decode(), 'ext': ex}, open(A + f'naip_{KEY}.json', 'w'))
print('trees', len(T))

# ---------- OSM ----------
els = []; nid = [1000]
def way(tags, P, closed=True):
    nid[0] += 1; pts = list(P) + ([P[0]] if closed else [])
    g = [dict(zip(('lon', 'lat'), (round(v, 7) for v in ll(*p)))) for p in pts]
    els.append({'type': 'way', 'id': nid[0], 'nodes': list(range(len(g))), 'geometry': g, 'tags': tags}); return nid[0]
oid = way({'leisure': 'golf_course', 'name': 'Lantern Point Links'}, OUTLINE[:-1])
for i, h in enumerate(HOLES): way({'golf': 'hole', 'ref': str(i + 1), 'par': str(h['par'])}, h['line'], False)
for g in greens: way({'golf': 'green'}, g['ring'])
for t in tees: way({'golf': 'tee'}, t)
for f in fairways: way({'golf': 'fairway'}, f)
for b in bunkers: way({'golf': 'bunker', 'natural': 'sand'}, b)
way({'natural': 'water', 'water': 'lake', 'name': 'Lake Superior'}, lake)
way({'golf': 'clubhouse', 'building': 'yes', 'name': 'Lantern Point Links clubhouse'}, CLUBHOUSE)
way({'golf': 'driving_range'}, RANGE)
way({'amenity': 'parking'}, PARKING)
way({'highway': 'service', 'name': 'Lantern Point Road'}, [(65, -1150), (60, -700), (70, -300), (65, 40)], False)
way({'highway': 'primary', 'name': 'Shore Drive', 'ref': 'MN 61'}, [(-3500, -980), (-2000, -1080), (-1000, -1160), (0, -1150), (1000, -1120), (2000, -1040), (3500, -900)], False)
for k_ in range(14):   # cabins along Shore Drive
    x_ = -2600 + k_ * 400 + rng.uniform(-80, 80); y_ = -1150 - 40 - rng.uniform(0, 60)
    way({'building': 'house'}, [(x_, y_), (x_ + 14, y_), (x_ + 14, y_ - 11), (x_, y_ - 11)])
way({'natural': 'wood'}, [(-3500, -1230), (3500, -1230), (3500, -3200), (-3500, -3200)])
way({'natural': 'wood'}, [(-3500, -1100), (-1000, -1100), (-1000, -790), (-990, 300), (-3500, 340)])
way({'natural': 'wood'}, [(1150, -1080), (3500, -880), (3500, 440), (1210, 400), (1150, -790)])
way({'natural': 'wood'}, [(-960, -1090), (1120, -1080), (1120, -800), (-960, -800)])
els.append({'type': 'node', 'id': 99, 'lat': ll(*LIGHTHOUSE)[1], 'lon': ll(*LIGHTHOUSE)[0], 'tags': {'man_made': 'lighthouse', 'name': 'Lantern Point Light'}})
json.dump({'version': .6, 'generator': 'Lantern Point design (Claude)', 'osm3s': {}, 'elements': els}, open(R + f'osm_{KEY}.json', 'w'))
json.dump({'courses': {KEY: {'osm': [f'way/{oid}'], 'names': ['Lantern Point Links'], 'bbox': bbox, 'via': 'original design', 'region': 'US',
           'dem': {'epsg': 26915, 'x0': ux0, 'y0': uy0, 'x1': ux1, 'y1': uy1, 'w': w_, 'h': h_, 'nan': 0, 'ctrl': ctrl, 'src': 'designed'}, 'greens': []}},
           'errors': [], 'picked': {KEY: 'design'}}, open(R + 'summary.json', 'w'))

# ---------- painted aerial (for draw.py and checks) ----------
aw, ah = 2400, int(2400 * (N_ - S_) * L / ((E_ - W_) * K))
LO, LA = np.meshgrid(W_ + (np.arange(aw) + .5) * (E_ - W_) / aw, N_ - (np.arange(ah) + .5) * (N_ - S_) / ah)
AX, AY = cy(LO, LA); mp = lambda M: cv2.remap(M.astype(np.float32), ((AX - X0) / ST - .5).astype(np.float32), ((AY - Y0) / ST - .5).astype(np.float32), cv2.INTER_LINEAR)
hs = ndi.gaussian_filter(Z, 1); sh = np.clip(.75 + (np.gradient(hs, axis=1) - np.gradient(hs, axis=0)) * 1.5, .45, 1.2)
img = np.zeros((ah, aw, 3), np.float32); img[:] = (.42, .48, .30)                              # fescue (RGB)
for M, col in ((FW, (.36, .58, .26)), (TE, (.38, .62, .28)), (GR, (.40, .68, .32)), (BK, (.86, .80, .64))):
    a = np.clip(mp(M), 0, 1)[..., None]; img = img * (1 - a) + np.array(col) * a
a = np.clip(mp(beach * (dl < 45) * land), 0, 1)[..., None]; img = img * (1 - a) + np.array((.70, .66, .58)) * a
img *= mp(sh)[..., None]
a = np.clip(mp(water), 0, 1)[..., None]; img = img * (1 - a) + np.array((.12, .24, .38)) * a
for P, col in ((CLUBHOUSE, (.55, .55, .58)), (PARKING, (.35, .35, .35))):
    m = mask_of([P]); a = np.clip(mp(m), 0, 1)[..., None]; img = img * (1 - a) + np.array(col) * a
img8 = (np.clip(img, 0, 1) * 255).astype(np.uint8)[..., ::-1].copy()
for x, y, r_, c_ in T:
    lo_, la_ = ll(x, y); px_ = int((lo_ - W_) / (E_ - W_) * aw); py_ = int((N_ - la_) / (N_ - S_) * ah)
    cv2.circle(img8, (px_, py_), max(1, int(r_ * aw / ((E_ - W_) * K))), (30, 60, 25) if c_ else (40, 85, 45), -1)
cv2.imwrite(R + f'naip_{KEY}.jpg', img8, [cv2.IMWRITE_JPEG_QUALITY, 88])
json.dump({'bbox': bbox, 'size': [aw, ah], 'ext': [W_, S_, E_, N_], 'src': 'painted from the design'}, open(R + f'naip_{KEY}.json', 'w'))
np.save('/tmp/lp_Z.npy', Z)
print('done')
