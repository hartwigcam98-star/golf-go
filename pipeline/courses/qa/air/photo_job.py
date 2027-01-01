# Whispering Pines: the whole course from the air (MnGeo FSA 2023 and 2025), in 500-yard tiles at 4 px a yard, for side-by-sides with the game.
import os, time, requests
os.makedirs('out', exist_ok=True)
AX, BX, AY, BY = 85706.48016232585, 8062563.091941782, -120923.72639999999, 5471795.173273797   # course yards <-> lon/lat (naip/xf.json)
X0, Y0, NX, NY, T = -500, -500, 2, 2, 500
for name in ('fsa2023', 'fsa2025'):
    for i in range(NX):
        for j in range(NY):
            x, y = X0 + i * T, Y0 + j * T
            W, E, N, S = (x - BX) / AX, (x + T - BX) / AX, (y - BY) / AY, (y + T - BY) / AY
            u = ('https://imageserver.gisdata.mn.gov/cgi-bin/wmsll?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=%s&STYLES=&CRS=EPSG:4326&BBOX=%.8f,%.8f,%.8f,%.8f&WIDTH=2000&HEIGHT=2000&FORMAT=image/jpeg' % (name, S, W, N, E))
            for k in range(4):
                q = requests.get(u, timeout=300)
                if q.ok and q.headers.get('content-type', '').startswith('image') and len(q.content) > 50000:
                    open('out/%s_%d_%d.jpg' % (name, i, j), 'wb').write(q.content); print('got', name, i, j, len(q.content), flush=True); break
                print('retry', name, i, j, q.status_code, len(q.content), flush=True); time.sleep(5)
