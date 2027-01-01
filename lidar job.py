# Whispering Pines: the whole course's canopy from the 2023 survey, on a 1-yard grid in course yards (top height, ground, lowest branches).
import os, json, numpy as np, pdal
from pyproj import Transformer
os.makedirs('out', exist_ok=True)
AX, BX, AY, BY = 85706.48016232585, 8062563.091941782, -120923.72639999999, 5471795.173273797
X0, Y0, N = -520, -520, 1040; B = 32   # height bins of 1 yd for the lowest-branches profile, 2-yard cells
EPT = 'https://s3-us-west-2.amazonaws.com/usgs-lidar-public/MN_CentralMissRiver_3_B22/ept.json'
t = Transformer.from_crs(4326, 3857, always_xy=True); b = Transformer.from_crs(3857, 4326, always_xy=True)
gs = np.zeros(N * N); gn = np.zeros(N * N); P = []
for i in range(4):
    for j in range(4):
        xa, ya = X0 + i * N / 4, Y0 + j * N / 4; xb, yb = xa + N / 4, ya + N / 4
        x0, y0 = t.transform((xa - BX) / AX, (yb - BY) / AY); x1, y1 = t.transform((xb - BX) / AX, (ya - BY) / AY)
        for k in range(4):
            try:
                p = pdal.Pipeline(json.dumps([{'type': 'readers.ept', 'filename': EPT, 'bounds': f'([{x0:.2f},{x1:.2f}],[{y0:.2f},{y1:.2f}])', 'threads': 6}])); p.execute(); a = p.arrays[0]; break
            except Exception as e: print('retry', i, j, e, flush=True); a = None
        if a is None or not len(a): print('none', i, j); continue
        lo, la = b.transform(a['X'], a['Y']); X = AX * np.asarray(lo) + BX - X0; Y = AY * np.asarray(la) + BY - Y0; Z = np.asarray(a['Z']) * 1.0936133; c = np.asarray(a['Classification'])
        ok = (X >= 0) & (Y >= 0) & (X < N) & (Y < N) & (c != 7) & (c != 18); X, Y, Z, c = X[ok], Y[ok], Z[ok], c[ok]
        k_ = Y.astype(int) * N + X.astype(int); g = c == 2; np.add.at(gs, k_[g], Z[g]); np.add.at(gn, k_[g], 1); P.append((k_[~g], Z[~g].astype('f4'), X[~g].astype('f4'), Y[~g].astype('f4'))); print('tile', i, j, len(a), flush=True)
from scipy import ndimage as ndi
G = (gs / np.maximum(gn, 1)).reshape(N, N); bad = gn.reshape(N, N) == 0; idx = ndi.distance_transform_edt(bad, return_distances=False, return_indices=True); G = ndi.median_filter(G[tuple(idx)], 3)
M = N // 2; H = np.zeros((M * M, B), np.uint32); top = np.zeros(N * N, 'f4')
for k_, Z, X, Y in P:
    h = Z - G.ravel()[k_]; u = (h > 1) & (h < B); cell = (Y[u] // 2).astype(int) * M + (X[u] // 2).astype(int); np.add.at(H, (cell, h[u].astype(int)), 1)
H = H.reshape(M, M, B); Hc = H.copy()
for k_, Z, X, Y in P:   # stray returns: a top counts only within a yard of a 3-yd band that holds 3+ returns
    h = Z - G.ravel()[k_]; u = (h > 1) & (h < B - 1); hh = h[u]; q = hh.astype(int); cy = (Y[u] // 2).astype(int); cx = (X[u] // 2).astype(int)
    s = sum(Hc[cy, cx, np.clip(q + d, 0, B - 1)].astype(int) for d in (-2, -1, 0)); v = s >= 3; np.maximum.at(top, k_[u][v], hh[v])
np.savez_compressed('out/canopy.npz', top=(top.reshape(N, N) * 4).astype(np.uint8), prof=H.clip(0, 65535).astype(np.uint16), x0=X0, y0=Y0); print('canopy share', float((top > 3).mean()))
