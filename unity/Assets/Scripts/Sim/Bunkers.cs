using System;
using System.Collections.Generic;

namespace GolfGo.Sim
{
    /* Built bunker faces (bunkers.js, Tiburón's stacked sod walls: BK_FACE): the faced bunkers of a hole as the web game attaches
       them (bkAttach: each bunker's outline, the face height and the rim height at each outline point, the outward normals, a
       bounding box), from export_bunkers.js (hNN_bk.json). bkNear, bkHFix (the ground beside a face: the rim right up to the
       edge, read by every height lookup on such a hole) and bkFaceHit (a ball moving out of the bunker below the rim runs into
       the face) are the web's own. */
    public class BkFaces
    {
        public class B { public double[][] p, n; public double[] fh, rim, bb; public string fs; }
        public List<B> list = new List<B>();
        public static BkFaces Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> o) || !(o.TryGetValue("b", out var bo) && bo is List<object> L)) return null;
            double[] Arr(object v) { var l = (List<object>)v; var a = new double[l.Count]; for (int i = 0; i < l.Count; i++) a[i] = Convert.ToDouble(l[i], System.Globalization.CultureInfo.InvariantCulture); return a; }
            double[][] Pairs(object v) { var a = Arr(v); var r = new double[a.Length / 2][]; for (int i = 0; i < r.Length; i++) r[i] = new[] { a[i * 2], a[i * 2 + 1] }; return r; }
            var F = new BkFaces();
            foreach (var e in L)
            {
                if (!(e is Dictionary<string, object> d)) continue;
                F.list.Add(new B { p = Pairs(d["p"]), n = Pairs(d["n"]), fh = Arr(d["fh"]), rim = Arr(d["rim"]), bb = Arr(d["bb"]), fs = d.TryGetValue("fs", out var fs) ? fs as string : "sod" });
            }
            return F.list.Count > 0 ? F : null;
        }
        static bool InPoly(double[][] P, double x, double y)
        {
            bool r = false; for (int a = 0, b = P.Length - 1; a < P.Length; b = a++) { double xa = P[a][0], ya = P[a][1], xb = P[b][0], yb = P[b][1]; if ((ya > y) != (yb > y) && x < (xb - xa) * (y - ya) / (yb - ya) + xa) r = !r; }
            return r;
        }
        static double Smooth(double e0, double e1, double x) { double t = M.Clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); }
        // bkNear: the nearest point of the edge: distance (negative inside), the face and rim heights there
        public (double d, double fh, double rim) Near(B b, double x, double y)
        {
            var P = b.p; int n = P.Length; double m = 1e9, mt = 0; int mi = 0;
            for (int i = 0; i < n; i++)
            {
                var a = P[i]; var c = P[(i + 1) % n]; double dx = c[0] - a[0], dy = c[1] - a[1], l = dx * dx + dy * dy, t = l != 0 ? ((x - a[0]) * dx + (y - a[1]) * dy) / l : 0;
                t = t < 0 ? 0 : t > 1 ? 1 : t; double ex = a[0] + dx * t - x, ey = a[1] + dy * t - y, d = ex * ex + ey * ey; if (d < m) { m = d; mi = i; mt = t; }
            }
            int j = (mi + 1) % n; double dd = Math.Sqrt(m);
            return (InPoly(P, x, y) ? -dd : dd, b.fh[mi] * (1 - mt) + b.fh[j] * mt, b.rim != null ? b.rim[mi] * (1 - mt) + b.rim[j] * mt : 0);
        }
        // bkHFix: beside a face the ground is the rim right up to the edge (the 2-yd grid would sag into the bunker)
        public double HFix(double x, double y, double v)
        {
            foreach (var b in list)
            {
                var B = b.bb; if (x < B[0] || x > B[2] || y < B[1] || y > B[3]) continue; var q = Near(b, x, y); if (q.fh <= .05) continue;
                if (q.d >= 0 && q.d < 2.5) return v + (q.rim - v) * (1 - Smooth(1.5, 2.5, q.d)) * Math.Min(1, q.fh / .3);
                if (q.d < 0 && -q.d < .6) return Math.Min(v, q.rim - q.fh);
            }
            return v;
        }
        // bkMeshH: the drawn ground under a face's turf strip is let down to the bunker floor (so the floor runs flat to the wall)
        public double MeshH(double x, double y, double v)
        {
            foreach (var b in list) { var B = b.bb; if (x < B[0] || x > B[2] || y < B[1] || y > B[3]) continue; var q = Near(b, x, y); if (q.fh <= .05) continue; if (q.d >= -.2 && q.d < 2.2) return Math.Min(v, q.rim - q.fh); }
            return v;
        }
        public class Hit { public double x, y, nx, ny, below, fh, top; public string fs; }
        // bkFaceHit: a ball moving from (x0, y0) to (x1, y1) at height Y (its bottom) runs into a face on the way out, below the rim
        public Hit FaceHit(double x0, double y0, double x1, double y1, double Y)
        {
            foreach (var b in list)
            {
                var B = b.bb; if (Math.Max(x0, x1) < B[0] || Math.Min(x0, x1) > B[2] || Math.Max(y0, y1) < B[1] || Math.Min(y0, y1) > B[3]) continue;
                var P = b.p; int n = P.Length;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n; if (b.fh[i] <= 0 && b.fh[j] <= 0) continue; var a = P[i]; var c = P[j];
                    double ex = c[0] - a[0], ey = c[1] - a[1], mx = x1 - x0, my = y1 - y0, den = mx * ey - my * ex; if (Math.Abs(den) < 1e-9) continue;
                    double t = ((a[0] - x0) * ey - (a[1] - y0) * ex) / den, u = ((a[0] - x0) * my - (a[1] - y0) * mx) / den; if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                    double nx = b.n[i][0] * (1 - u) + b.n[j][0] * u, ny = b.n[i][1] * (1 - u) + b.n[j][1] * u; if (mx * nx + my * ny <= 0) continue;   // (only on the way out)
                    double top = b.rim[i] * (1 - u) + b.rim[j] * u, fh = b.fh[i] * (1 - u) + b.fh[j] * u; if (fh <= .05 || Y >= top - .02) continue;
                    double l = M.Hypot(nx, ny); if (l == 0) l = 1;
                    return new Hit { x = x0 + mx * t, y = y0 + my * t, nx = nx / l, ny = ny / l, below = top - Y, fh = fh, top = top, fs = b.fs };
                }
            }
            return null;
        }
    }
}
