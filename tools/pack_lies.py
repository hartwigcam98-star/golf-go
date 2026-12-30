"""Every hole's fairways and greens in one small file: unity/Assets/Resources/lies.bytes (Sim/LieMap.cs reads it).
The stats look up where the balls of a posted replay lay (fairways hit, greens in regulation, putts from the green), without the
course downloaded. From each hole's own lie grid (hNN_sim.json "lg", a yard a cell): 1 fairway, 2 green, 0 anything else.
  file    "GGL1", u16 courses; for each: u8 length + id, u32 offset, u32 length (into the rest); then the courses, each deflated
  course  18 holes: i16 x0, i16 y0, u16 nx, u16 ny (nx 0: no hole); then its cells row by row as runs, varint(length << 2 | kind)
Run it after a course is added or its ground changes (the app build runs it too):  python3 tools/pack_lies.py"""
import glob, json, os, struct, zlib
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'unity', 'Assets')

def varint(n, o):
    while n > 127: o.append(n & 127 | 128); n >>= 7
    o.append(n)

def course(d):
    o = bytearray()
    for h in range(1, 19):
        f = os.path.join(d, 'h%02d_sim.json' % h)
        if not os.path.exists(f): o += struct.pack('<hhHH', 0, 0, 0, 0); continue
        j = json.load(open(f)); g = j['lg']; names = j['lieNames']; D = g['data']; nx, ny = g['nx'], g['ny']
        if len(D) != nx * ny: raise SystemExit(f + ': the grid is not nx by ny')
        kind = [1 if n == 'fairway' else 2 if n == 'green' else 0 for n in names]
        o += struct.pack('<hhHH', int(g['x0']), int(g['y0']), nx, ny); i = 0; N = len(D)
        c = [kind[v] if 0 <= v < len(kind) else 0 for v in D]
        while i < N:
            k = i + 1
            while k < N and c[k] == c[i]: k += 1
            varint((k - i) << 2 | c[i], o); i = k
    z = zlib.compressobj(9, zlib.DEFLATED, -15); return z.compress(bytes(o)) + z.flush()

if __name__ == '__main__':
    dirs = sorted((os.path.basename(os.path.dirname(f)), os.path.dirname(f)) for f in glob.glob(ROOT + '/*/*/h01_sim.json'))
    head, body = bytearray(b'GGL1' + struct.pack('<H', len(dirs))), bytearray()
    for cid, d in dirs:
        z = course(d); b = cid.encode(); head += struct.pack('<B', len(b)) + b + struct.pack('<II', len(body), len(z)); body += z
    open(os.path.join(ROOT, 'Resources', 'lies.bytes'), 'wb').write(head + body)
    print('lies.bytes: %d courses, %d KB' % (len(dirs), (len(head) + len(body)) // 1024))
