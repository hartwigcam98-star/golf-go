using System;
using System.Collections.Generic;

namespace GolfGo.Sim
{
    /* The web game's own numbers (Resources/tuning.json, exported from the live game): one place to read every table. */
    public class Tuning
    {
        readonly Dictionary<string, object> t;
        public Tuning(string json) { t = (Dictionary<string, object>)MiniJson.Parse(json); }
        public object Raw(string k) => t.TryGetValue(k, out var v) ? v : null;
        public double Num(string k) => Convert.ToDouble(t[k]);
        public Dictionary<string, object> Obj(string k) => t.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
        // table[key] or table[key][sub]; null when missing (the JS `?.` / `??` cases)
        public double? Get(string k, string key) { var o = Obj(k); if (o == null || key == null || !o.TryGetValue(key, out var v) || v == null) return null; return v is double d ? d : (double?)null; }
        public double? Get(string k, string key, string sub)
        {
            var o = Obj(k); if (o == null || !o.TryGetValue(key, out var v) || !(v is Dictionary<string, object> d)) return null;
            return d.TryGetValue(sub, out var w) && w is double x ? x : (double?)null;
        }
        public Dictionary<string, object> Shot(string stype) => (Dictionary<string, object>)Obj("SHOTS")[stype];
        public double ShotK(string stype, string k) => Convert.ToDouble(Shot(stype)[k]);
        public List<Club> Clubs()
        {
            var l = new List<Club>();
            foreach (var o in (List<object>)t["CLUBS"])
            {
                var d = (Dictionary<string, object>)o;
                l.Add(new Club
                {
                    id = (string)d["id"], name = (string)d["name"], kind = d.TryGetValue("kind", out var k) ? (string)k : "",
                    carry = d.TryGetValue("carry", out var c) && c is double cc ? cc : 0, roll = d.TryGetValue("roll", out var r) && r is double rr ? rr : 0,
                    apex = d.TryGetValue("apex", out var a) && a is double aa ? aa : 0, loft = d.TryGetValue("loft", out var lf) && lf is double ll ? ll : 1, deg = d.TryGetValue("deg", out var dg) && dg is double dd ? dd : 0,
                    putter = d.TryGetValue("putter", out var p) && p is bool pb && pb, tid = d.TryGetValue("tid", out var ti) ? ti as string : null
                });
            }
            return l;
        }
        /* v103 club swaps (clubs-and-surfaces.js CLUB_ALT): a slot, named by its stock club, can hold another club; tid = the stock club
           whose tables it borrows */
        public static readonly Dictionary<string, Club[]> ALT = new Dictionary<string, Club[]>
        {
            { "3W", new[] { A("4W", "4 Wood", 16.5, 222, .105, 29.5, .855, "wood", "3W"), A("MD", "Mini Driver", 13, 240, .12, 28.5, .82, "wood", "3W") } },
            { "5W", new[] { A("7W", "7 Wood", 21, 205, .09, 31.5, .89, "wood", "5W"), A("3H", "3 Hybrid", 19, 210, .09, 30.5, .88, "hybrid", "4H") } },
            { "4H", new[] { A("3H", "3 Hybrid", 19, 210, .09, 30.5, .88, "hybrid", "4H"), A("5H", "5 Hybrid", 25, 190, .08, 32, .93, "hybrid", "4H"), A("4I", "4 Iron", 23, 192, .075, 31, .93, "iron", "5I"), A("DI", "Driving Iron", 20, 205, .095, 28.5, .88, "iron", "5I") } },
            { "5I", new[] { A("5H", "5 Hybrid", 25, 190, .08, 32, .93, "hybrid", "4H") } },
            { "GW", new[] { A("52", "52\u00b0 Gap Wedge", 52, 107, .02, 38.5, 1.21, "wedge", "GW") } },
            { "SW", new[] { A("54", "54\u00b0 Sand Wedge", 54, 102, .018, 38.5, 1.23, "wedge", "SW") } },
            { "LW", new[] { A("58", "58\u00b0 Lob Wedge", 58, 90, .014, 39.5, 1.29, "wedge", "LW"), A("64", "64\u00b0 Lob Wedge", 64, 72, .01, 41, 1.38, "wedge", "LW") } }
        };
        static Club A(string id, string name, double deg, double carry, double roll, double apex, double loft, string kind, string tid) => new Club { id = id, name = name, deg = deg, carry = carry, roll = roll, apex = apex, loft = loft, kind = kind, tid = tid };
        static Tuning() { foreach (var kv in ALT) foreach (var c in kv.Value) c.slot = kv.Key; }
        // clubSet: the stock set with the swaps (slot -> club id), the four slots after the driver kept longest first
        public List<Club> ClubSet(IDictionary<string, string> sw)
        {
            var a = Clubs();
            for (int i = 0; i < a.Count; i++) if (sw != null && sw.TryGetValue(a[i].id, out var id) && ALT.TryGetValue(a[i].id, out var alts)) { var x = Array.Find(alts, q => q.id == id); if (x != null) a[i] = x; }
            var L = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(a.GetRange(1, 4), x => x.carry));   // (a stable sort, as JS's)
            for (int i = 0; i < 4; i++) a[1 + i] = L[i];
            return a;
        }
    }

    public class Club
    {
        public string id, name, kind, tid, slot; public double carry, roll, apex, loft, deg; public bool putter;
        public string Tid => tid ?? id;
        public string Group
        {
            get
            {
                var i = Tid;
                return kind == "wood" ? "wood" : kind == "hybrid" ? "hyb" : (i == "5I" || i == "6I") ? "long" : (i == "7I" || i == "8I") ? "mid" : (i == "9I" || i == "PW") ? "short" : (i == "SW" || i == "LW") ? "sand" : "gap";
            }
        }
    }

    /* The game's seeded dice (mulberry32, start.js rng), bit for bit, so a shot struck with the same seed comes out the same. */
    public class Rng
    {
        int seed;
        public Rng(int s) { seed = s; }
        public double Next()
        {
            unchecked
            {
                seed = seed + 0x6D2B79F5;
                int t = (seed ^ (int)((uint)seed >> 15)) * (1 | seed);
                t = (t + ((t ^ (int)((uint)t >> 7)) * (61 | t))) ^ t;
                return ((uint)(t ^ (int)((uint)t >> 14))) / 4294967296.0;
            }
        }
        // match-state.js gauss(): Box-Muller, redrawing zeros
        public double Gauss() { double u = 0, v = 0; while (u == 0) u = Next(); while (v == 0) v = Next(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
    }

    /* The ground the sim plays on: heights on the hole's 2-yd grid (hAt), the fine green grid (hFine) and the lie map. */
    public class Course
    {
        public double[] pin, tee; public int par; public double len; public double[][] segs; public double[] line0 = { 0, 0 }; public double[][] pins;   // the hole's three pin spots (pinIndex picks one per round)
        // h.at: the point s yards along the centreline (and its heading)
        public (double x, double y, double a) At(double s0)
        {
            var g = segs[segs.Length - 1]; foreach (var q in segs) if (s0 <= q[4] + q[3]) { g = q; break; }
            if (s0 < 0) g = segs[0]; double t = s0 - g[4]; return (g[0] + Math.Sin(g[2]) * t, g[1] - Math.Cos(g[2]) * t, g[2]);
        }
        // alongCl: how far along the centreline the nearest point to (x, y) is
        public double AlongCl(double x, double y)
        {
            double best = 1e9, bs = 0;
            for (int i = 0; i < segs.Length; i++)
            {
                var g = segs[i]; double dx = Math.Sin(g[2]), dy = -Math.Cos(g[2]), t = (x - g[0]) * dx + (y - g[1]) * dy;
                double tc = M.Clamp(t, i == 0 ? -1e4 : 0, i == segs.Length - 1 ? 1e4 : g[3]), d = M.Hypot(x - g[0] - dx * tc, y - g[1] - dy * tc);
                if (d < best) { best = d; bs = g[4] + tc; }
            }
            return bs;
        }
        G hg, gg, outer; double lx0, ly0; int lnx, lny; int[] lie; string[] lieNames;
        class G { public double x0, y0, st; public int nx, ny; public double[] d; }
        static G Grid(Dictionary<string, object> o)
        {
            var l = (List<object>)o["data"]; var d = new double[l.Count]; for (int i = 0; i < d.Length; i++) d[i] = Convert.ToDouble(l[i]);
            return new G { x0 = Convert.ToDouble(o["x0"]), y0 = Convert.ToDouble(o["y0"]), st = Convert.ToDouble(o["st"]), nx = Convert.ToInt32(o["nx"]), ny = Convert.ToInt32(o["ny"]), d = d };
        }
        static double[] Arr(object o) { var l = (List<object>)o; var a = new double[l.Count]; for (int i = 0; i < a.Length; i++) a[i] = Convert.ToDouble(l[i]); return a; }
        public Course(string json)
        {
            var o = (Dictionary<string, object>)MiniJson.Parse(json);
            hg = Grid((Dictionary<string, object>)o["hg"]); gg = Grid((Dictionary<string, object>)o["gg"]);
            var lg = (Dictionary<string, object>)o["lg"]; lx0 = Convert.ToDouble(lg["x0"]); ly0 = Convert.ToDouble(lg["y0"]); lnx = Convert.ToInt32(lg["nx"]); lny = Convert.ToInt32(lg["ny"]);
            var ld = (List<object>)lg["data"]; lie = new int[ld.Count]; for (int i = 0; i < lie.Length; i++) lie[i] = Convert.ToInt32(ld[i]);
            var ln = (List<object>)o["lieNames"]; lieNames = new string[ln.Count]; for (int i = 0; i < ln.Count; i++) lieNames[i] = (string)ln[i];
            pin = Arr(o["pin"]); tee = Arr(o["tee"]); par = Convert.ToInt32(o["par"]);
            // the hole's centreline (h.segs: x, y, heading, length, distance from the tee) and the tee spot line0, for aimTarget / onTeeBox
            if (o.TryGetValue("segs", out var sg) && sg is List<object> sl) { segs = new double[sl.Count][]; for (int i = 0; i < sl.Count; i++) segs[i] = Arr(sl[i]); }
            if (o.TryGetValue("line0", out var l0) && l0 is List<object>) line0 = Arr(l0);
            if (o.TryGetValue("len", out var lenO) && lenO is double lnd) len = lnd;
            if (o.TryGetValue("pins", out var pso) && pso is List<object> psl) { pins = new double[psl.Count][]; for (int i = 0; i < psl.Count; i++) pins[i] = Arr(psl[i]); }
        }
        // terrain-height.js hAtH: bilinear on the 2-yd grid (outside it the game reads the elevation model; the test hole stays inside)
        public BkFaces bk;   // the hole's built bunker faces (Tiburón), or null
        public double HAt(double x, double y)
        {
            var g = hg; double fx = (x - g.x0) / g.st, fy = (y - g.y0) / g.st; bool inG = true;
            if (outer != null && (fx < 0 || fy < 0 || fx >= g.nx - 1 || fy >= g.ny - 1)) { g = outer; fx = (x - g.x0) / g.st; fy = (y - g.y0) / g.st; inG = false; }
            if (fx < 0) fx = 0; if (fy < 0) fy = 0; if (fx > g.nx - 1.000001) fx = g.nx - 1.000001; if (fy > g.ny - 1.000001) fy = g.ny - 1.000001;
            int i = (int)fx, j = (int)fy; double tx = fx - i, ty = fy - j; var d = g.d; int n = g.nx;
            double v = (d[j * n + i] * (1 - tx) + d[j * n + i + 1] * tx) * (1 - ty) + (d[(j + 1) * n + i] * (1 - tx) + d[(j + 1) * n + i + 1] * tx) * ty;
            return bk != null && inG ? bk.HFix(x, y, v) : v;   // (hAtH: a faced bunker's rim right up to its edge)
        }
        // beyond the hole's grid the web game reads the course's elevation model (demRel); the sim uses the web game's own heights
        // there, sampled every 4 yd (hNN_sim.json "wide"): close, not bit for bit, and only out of bounds
        public bool Outside(double x, double y) { var g = hg; double fx = (x - g.x0) / g.st, fy = (y - g.y0) / g.st; return fx < 0 || fy < 0 || fx >= g.nx - 1 || fy >= g.ny - 1; }
        public void SetOuter(double x0, double y0, double st, int nx, int ny, double[] d) { outer = new G { x0 = x0, y0 = y0, st = st, nx = nx, ny = ny, d = d }; }
        // hFineH: the 0.5-yd grid round the green, else hAt
        public double HFine(double x, double y)
        {
            var q = gg; double fx = (x - q.x0) / q.st, fy = (y - q.y0) / q.st;
            if (fx >= 0 && fy >= 0 && fx < q.nx - 1 && fy < q.ny - 1)
            {
                int i = (int)fx, j = (int)fy; double tx = fx - i, ty = fy - j; var d = q.d; int n = q.nx;
                return (d[j * n + i] * (1 - tx) + d[j * n + i + 1] * tx) * (1 - ty) + (d[(j + 1) * n + i] * (1 - tx) + d[(j + 1) * n + i + 1] * tx) * ty;
            }
            return HAt(x, y);
        }
        public (double, double) Grad(double x, double y) => (HFine(x + .5, y) - HFine(x - .5, y), HFine(x, y + .5) - HFine(x, y - .5));
        /* Stakes (stakeAreas / stakeAt in save-file.js, Dec 22 2026, Cam): every pond on the hole is a penalty area, red or yellow by how
           the hole plays it. Water the hole's centreline crosses (a carry) is yellow: back on the line or stroke and distance. Water beside
           the hole is red: lateral relief too. Ponds are the 4-connected water cells of the lie grid; StakeFix (a point in a pond and its
           colour, hole yards, from stakes.json) overrides. Out of bounds (white) is the edge of the grid. */
        public List<(double x, double y, string col)> StakeFix;
        int[] stLab; List<string> stCol;
        public int GridX0 => (int)Math.Round(lx0); public int GridY0 => (int)Math.Round(ly0); public int GridNX => lnx; public int GridNY => lny;
        public int[] LieCodes => lie; public int WaterCode => Array.IndexOf(lieNames, "water");
        public int[] StakeLabels { get { StakeAreas(); return stLab; } }
        public List<string> StakeCols { get { StakeAreas(); return stCol; } }
        int Cell(double x, double y) { int i = (int)Math.Floor(x - lx0 + .5), j = (int)Math.Floor(y - ly0 + .5); return i < 0 || j < 0 || i >= lnx || j >= lny ? -1 : j * lnx + i; }
        void StakeAreas()
        {
            if (stLab != null) return;
            int W = WaterCode, n = lnx * lny; stLab = new int[n]; stCol = new List<string>(); for (int k = 0; k < n; k++) stLab[k] = -1;
            var q = new Queue<int>();
            for (int k = 0; k < n; k++)
            {
                if (lie[k] != W || stLab[k] >= 0) continue; int a = stCol.Count; stCol.Add("red"); stLab[k] = a; q.Enqueue(k);
                while (q.Count > 0)
                {
                    int c = q.Dequeue(), i = c % lnx, j = c / lnx;
                    void Go(int ii, int jj) { if (ii < 0 || jj < 0 || ii >= lnx || jj >= lny) return; int m = jj * lnx + ii; if (lie[m] == W && stLab[m] < 0) { stLab[m] = a; q.Enqueue(m); } }
                    Go(i + 1, j); Go(i - 1, j); Go(i, j + 1); Go(i, j - 1);
                }
            }
            if (segs != null) foreach (var g in segs)
                    for (double t = 0; t <= g[3]; t += .5) { int c = Cell(g[0] + Math.Sin(g[2]) * t, g[1] - Math.Cos(g[2]) * t); if (c >= 0 && stLab[c] >= 0) stCol[stLab[c]] = "yellow"; }
            if (StakeFix != null) foreach (var f in StakeFix) { int c = Cell(f.x, f.y); if (c >= 0 && stLab[c] >= 0) stCol[stLab[c]] = f.col; }
        }
        // the colour of the pond at (or within 2 yd of) a point: where the ball crossed into it
        public string StakeAt(double x, double y)
        {
            StakeAreas(); int best = -1; double bd = 1e9;
            for (int dj = -2; dj <= 2; dj++) for (int di = -2; di <= 2; di++)
                {
                    int c = Cell(x + di, y + dj); if (c < 0 || stLab[c] < 0) continue;
                    double cx = lx0 + c % lnx, cy = ly0 + c / lnx, d = (cx - x) * (cx - x) + (cy - y) * (cy - y); if (d < bd) { bd = d; best = c; }
                }
            return best >= 0 ? stCol[stLab[best]] : "red";
        }
        /* stakePosts (save-file.js): where the posts stand, 36 yd apart (Cam's call) (real courses stake by sightline; the first cut, every
           10-12 yd, was far too many: Cam, Dec 22 2026). Each pond of 12 cells or more: along its edge every ~36 yd (scan order, the first
           edge cell 30 yd from every post already placed on that pond), 1.2 yd out from the water onto the dry side, never on a green, tee
           or bunker. White: the grid's edge every 36 yd, half a yard outside the last cell, not beside water, green, tee or sand. */
        public List<(double x, double y, string col)> StakePosts()
        {
            StakeAreas(); var o = new List<(double, double, string)>(); int W = WaterCode;
            var cnt = new int[stCol.Count]; foreach (var l in stLab) if (l >= 0) cnt[l]++;
            var placed = new List<(double x, double y)>[stCol.Count]; for (int a = 0; a < placed.Length; a++) placed[a] = new List<(double, double)>();
            bool Bad(int c) => c < 0 || lie[c] == W || lieNames[lie[c]] == "green" || lieNames[lie[c]] == "tee" || lieNames[lie[c]] == "sand";
            int[] DI = { 1, -1, 0, 0 }, DJ = { 0, 0, 1, -1 };
            for (int j = 0; j < lny; j++) for (int i = 0; i < lnx; i++)
                {
                    int k = j * lnx + i, a = stLab[k]; if (a < 0 || cnt[a] < 12) continue;
                    for (int e = 0; e < 4; e++)
                    {
                        int ii = i + DI[e], jj = j + DJ[e]; if (ii < 0 || jj < 0 || ii >= lnx || jj >= lny) continue; int m = jj * lnx + ii; if (Bad(m)) continue;
                        double x = lx0 + i + DI[e] * 1.2, y = ly0 + j + DJ[e] * 1.2; bool far = true;
                        foreach (var p in placed[a]) if ((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y) < 1296) { far = false; break; }
                        if (far) { placed[a].Add((x, y)); o.Add((x, y, stCol[a])); }
                        break;
                    }
                }
            void Edge(int ci, int cj, double x, double y) { int c = cj * lnx + ci; if (lie[c] == W || Bad(c)) return; o.Add((x, y, "white")); }
            for (int i = 18; i < lnx; i += 36) { Edge(i, 0, lx0 + i, ly0 - .5); Edge(i, lny - 1, lx0 + i, ly0 + lny - .5); }
            for (int j = 18; j < lny; j += 36) { Edge(0, j, lx0 - .5, ly0 + j); Edge(lnx - 1, j, lx0 + lnx - .5, ly0 + j); }
            return o;
        }
        // lieCodeAt: the 1-yd surface grid (rounded to the nearest cell)
        public string Lie(double x, double y)
        {
            int i = (int)Math.Floor(x - lx0 + .5), j = (int)Math.Floor(y - ly0 + .5);
            if (i < 0 || j < 0 || i >= lnx || j >= lny) return "ob";
            int c = lie[j * lnx + i]; return c >= 0 && c < lieNames.Length ? lieNames[c] : "ob";
        }
    }

    public static class M
    {
        public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
        public static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);
        // Math.hypot as V8 computes it (scaled by the larger value, Kahan sum): plain sqrt(a*a+b*b) can differ in the last bit,
        // and a roll that runs thousands of steps can carry that difference to a stop/no-stop decision
        public static double Hypot(double a, double b)
        {
            a = Math.Abs(a); b = Math.Abs(b); double max = Math.Max(a, b);
            if (double.IsInfinity(max)) return double.PositiveInfinity; if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN; if (max == 0) return 0;
            double sum = 0, comp = 0;
            double n = a / max, summand = n * n - comp, pre = sum + summand; comp = (pre - sum) - summand; sum = pre;   // (unrolled: no allocation per call)
            n = b / max; summand = n * n - comp; pre = sum + summand; sum = pre;
            return Math.Sqrt(sum) * max;
        }
        public static (double, double) Dir(double a) => (Math.Sin(a), -Math.Cos(a));
        public static double Sign(double v) => v > 0 ? 1 : v < 0 ? -1 : 0;
    }
}
