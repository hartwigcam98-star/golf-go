using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace GolfGo.Sim
{
    /* Where the fairways and greens are on every hole of every course (lies.bytes, made by tools/pack_lies.py from the courses' own lie
       grids), so the stats can tell where a posted replay's balls lay without the course downloaded. A course is unpacked the first
       time it's asked for and kept as its runs. */
    public class LieMap
    {
        public const int Unknown = -1, Other = 0, Fairway = 1, Green = 2;   // (as StatShot's Other, Fairway, Green)
        class HoleMap { public int x0, y0, nx, ny; public int[] end; public byte[] kind; }   // end: the cell after each run
        readonly byte[] file; readonly int body; readonly Dictionary<string, (int at, int len)> index = new Dictionary<string, (int, int)>();
        readonly Dictionary<string, HoleMap[]> open = new Dictionary<string, HoleMap[]>();
        public int Courses => index.Count;
        public LieMap(byte[] file)
        {
            this.file = file; if (file == null || file.Length < 6 || Encoding.ASCII.GetString(file, 0, 4) != "GGL1") return;
            int n = file[4] | file[5] << 8, p = 6;
            for (int i = 0; i < n; i++) { int L = file[p++]; string id = Encoding.ASCII.GetString(file, p, L); p += L; int at = BitConverter.ToInt32(file, p), len = BitConverter.ToInt32(file, p + 4); p += 8; index[id] = (at, len); }
            body = p;
        }
        // hole: from 0; x, y in yards on the hole's map (as Course.Lie). Off the map: Other
        public int At(string cid, int hole, double x, double y)
        {
            var C = Of(cid); if (C == null || hole < 0 || hole >= C.Length || C[hole] == null) return Unknown; var H = C[hole];
            double fi = Math.Floor(x - H.x0 + .5), fj = Math.Floor(y - H.y0 + .5); if (!(fi >= 0 && fj >= 0 && fi < H.nx && fj < H.ny)) return Other;
            int cell = (int)fj * H.nx + (int)fi, k = Array.BinarySearch(H.end, cell + 1); if (k < 0) k = ~k;
            return k < H.kind.Length ? H.kind[k] : Other;
        }
        HoleMap[] Of(string cid)
        {
            if (cid == null || !index.TryGetValue(cid, out var e)) return null; if (open.TryGetValue(cid, out var C)) return C;
            C = null;
            try
            {
                byte[] d; using (var z = new DeflateStream(new MemoryStream(file, body + e.at, e.len), CompressionMode.Decompress)) using (var m = new MemoryStream()) { z.CopyTo(m); d = m.ToArray(); }
                int p = 0; var R = new HoleMap[18];
                for (int h = 0; h < 18; h++)
                {
                    int x0 = BitConverter.ToInt16(d, p), y0 = BitConverter.ToInt16(d, p + 2), nx = BitConverter.ToUInt16(d, p + 4), ny = BitConverter.ToUInt16(d, p + 6); p += 8; if (nx == 0) continue;
                    var end = new List<int>(); var kind = new List<byte>(); int at = 0;
                    while (at < nx * ny) { int v = 0, s = 0; while (true) { int b = d[p++]; v |= (b & 127) << s; if (b < 128) break; s += 7; } at += v >> 2; end.Add(at); kind.Add((byte)(v & 3)); }
                    R[h] = new HoleMap { x0 = x0, y0 = y0, nx = nx, ny = ny, end = end.ToArray(), kind = kind.ToArray() };
                }
                C = R;
            }
            catch { }   // (a damaged file: every lie unknown)
            return open[cid] = C;
        }
    }
}
