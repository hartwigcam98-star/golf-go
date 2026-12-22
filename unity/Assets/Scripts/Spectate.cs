using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/* Watching a posted round (a-golfer-s-daily.js specStart / specHole / specShot, daily-round.js recWatch): a golfer's card on the
   daily leaderboard or the course records has Watch the round. The course loads with that round's pins (the day's, or the posted
   Quick play round's seed) and weather, and each recorded shot is played as a replay: the swing from where they stood, then the
   ball along its saved path (save-file.js dailyDecShot + recDensify: 10 points a second, rebuilt at 60 with arcs and smooth rolls).
   The bar at the bottom: who and which hole, Next hole, Exit; the replay's speed pill (1×, 2×, 4×) carries from shot to shot.
   Nothing is saved while watching: your own round stays where it was. Exit goes back to their card. */
public partial class HoleTest
{
    bool spec; Spec specS;
    GolfGo.Sim.Club specClub;
    class SpecShot { public int h, c; public string k, ci; public float b, l, a, gx, gy; public bool o; public int f; public List<double> p; public float[] m; }
    class Spec { public string cid, day, name; public int pin = 0, pv = 2, wx = -1, ff = 1; public int[] sc; public List<SpecShot> s = new List<SpecShot>(); public List<int> holes = new List<int>(); public int hi, k, tok; public Action back; }

    static Spec SpecParse(string json)
    {
        if (string.IsNullOrEmpty(json) || json == "null") return null;
        object root; try { root = GolfGo.Sim.MiniJson.Parse(json); } catch { return null; }
        if (root is List<object> L) { if (L.Count == 0) return null; root = L[0]; }
        if (!(root is Dictionary<string, object> r0)) return null;
        if (r0.TryGetValue("shots", out var sh)) root = sh;   // (a row: {shots:{…}})
        if (!(root is Dictionary<string, object> S)) return null;
        double D(Dictionary<string, object> j, string k, double d = 0) => j.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture) : d;
        var sp = new Spec { pin = (int)D(S, "pin"), pv = (int)D(S, "pv", 2), wx = S.ContainsKey("wx") && S["wx"] != null ? (int)D(S, "wx") : -1 };
        if (!(S.TryGetValue("s", out var so) && so is List<object> sl)) return null;
        foreach (var o in sl)
        {
            if (!(o is Dictionary<string, object> j)) continue;
            var x = new SpecShot { h = (int)D(j, "h"), c = (int)D(j, "c"), k = j.TryGetValue("k", out var kk) && kk != null ? kk.ToString() : "full", b = (float)D(j, "b", 1), l = (float)D(j, "l"), a = (float)D(j, "a"), gx = (float)D(j, "gx"), gy = (float)D(j, "gy"), o = D(j, "o") > 0, f = (int)D(j, "f"), ci = j.TryGetValue("ci", out var cio) && cio != null ? cio.ToString() : null, p = new List<double>() };
            if (j.TryGetValue("p", out var pp) && pp is List<object> pl) foreach (var v in pl) x.p.Add(v == null ? 0 : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture));
            if (j.TryGetValue("m", out var mm) && mm is List<object> ml && ml.Count >= 6) { x.m = new float[ml.Count]; for (int q = 0; q < ml.Count; q++) x.m[q] = Convert.ToSingle(ml[q], System.Globalization.CultureInfo.InvariantCulture); }
            if (x.h >= 0 && x.h < 18) sp.s.Add(x);
        }
        foreach (var x in sp.s) if (!sp.holes.Contains(x.h)) sp.holes.Add(x.h);
        sp.holes.Sort();
        return sp.s.Count > 0 ? sp : null;
    }
    // fetch a round's shots: a daily row (day + player) or a records row (its id)
    IEnumerator SpecFetch(string path, Action<Spec> done)
    {
        Spec S = null; yield return Online.Rest("GET", path, null, (c, t) => { if (c == 200) S = SpecParse(t); });
        done(S);
    }

    // dailyDecShot + recDensify
    List<Vector4> SpecPath(SpecShot s)
    {
        var R = new List<(double t, double x, double y, double Y, bool gr)>(); double o0 = 0, o1 = 0, o2 = 0, o3 = 0;
        for (int i = 0; i + 3 < s.p.Count; i += 4)
        {
            o0 += s.p[i]; o1 += s.p[i + 1]; o2 += s.p[i + 2]; o3 += s.p[i + 3];
            double x = o1 / 10, y = o2 / 10, g = D.H((float)x, (float)y), Y = o3 / 10; bool gr = Math.Abs(Y - g) < .11; if (gr) Y = g;
            R.Add((o0 / 100, x, y, Y, gr));
        }
        var outp = new List<Vector4>(); int n = R.Count;
        if (n < 3) { foreach (var r in R) outp.Add(new Vector4((float)r.t, (float)r.x, (float)r.y, (float)r.Y)); return outp; }
        var gs = new List<double>();
        for (int i = 1; i < n - 1; i++) { var a = R[i - 1]; var b0 = R[i]; var c = R[i + 1]; if (a.gr || b0.gr || c.gr) continue; double h1 = b0.t - a.t, h2 = c.t - b0.t; if (h1 <= 0 || h2 <= 0) continue; double acc = 2 * ((c.Y - b0.Y) / h2 - (b0.Y - a.Y) / h1) / (h1 + h2); if (acc < -1) gs.Add(-acc); }
        gs.Sort(); double gv = gs.Count > 0 ? gs[gs.Count >> 1] : 20;
        double? vEnd(int i) { if (i < 1) return null; var a = R[i - 1]; var b0 = R[i]; double h = b0.t - a.t; if (h <= 0 || a.gr) return null; return (b0.Y - a.Y) / h - .5 * gv * h; }
        double cr(double p0, double p1, double p2, double p3, double k) { double k2 = k * k, k3 = k2 * k; return .5 * ((2 * p1) + (-p0 + p2) * k + (2 * p0 - 5 * p1 + 4 * p2 - p3) * k2 + (-p0 + 3 * p1 - 3 * p2 + p3) * k3); }
        var sm = new (double x, double y, double vx, double vy)?[n];
        for (int i = 0; i < n; i++)
        {
            if (!R[i].gr) continue; int lo = i, hi2 = i; while (lo > 0 && R[lo - 1].gr && i - lo < 3) lo--; while (hi2 < n - 1 && R[hi2 + 1].gr && hi2 - i < 3) hi2++;
            if (hi2 - lo < 2) continue;
            double[] Fit(Func<int, double> val)
            {
                var S5 = new double[5]; var T3 = new double[3];
                for (int j = lo; j <= hi2; j++) { double d = R[j].t - R[i].t, v = val(j), p = 1; for (int e = 0; e < 5; e++) { S5[e] += p; if (e < 3) T3[e] += v * p; p *= d; } }
                double[,] M = { { S5[0], S5[1], S5[2] }, { S5[1], S5[2], S5[3] }, { S5[2], S5[3], S5[4] } };
                double Det(double[,] m) => m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
                double D0 = Det(M); if (Math.Abs(D0) < 1e-12) return null;
                double[,] Col(int c) { var m = (double[,])M.Clone(); for (int k = 0; k < 3; k++) m[k, c] = T3[k]; return m; }
                return new[] { Det(Col(0)) / D0, Det(Col(1)) / D0 };
            }
            var fx = Fit(j => R[j].x); var fy = Fit(j => R[j].y);
            if (fx != null && fy != null) sm[i] = (fx[0], fy[0], fx[1], fy[1]);
        }
        for (int i = 0; i < n; i++) if (sm[i].HasValue && (i == n - 1 || i == 0 || !R[i - 1].gr)) { var v = sm[i].Value; sm[i] = (R[i].x, R[i].y, v.vx, v.vy); }
        outp.Add(new Vector4((float)R[0].t, (float)R[0].x, (float)R[0].y, (float)R[0].Y));
        for (int i = 0; i < n - 1; i++)
        {
            var a = R[i]; var b0 = R[i + 1]; double h = b0.t - a.t; if (h <= 0) continue; int m = Math.Max(1, (int)Math.Round(h * 60));
            bool roll = a.gr && b0.gr; var P = R[Math.Max(0, i - 1)]; var Q = R[Math.Min(n - 1, i + 2)]; bool pIsA = i == 0, qIsB = i + 2 > n - 1;
            double? tc = null; double gc = 0; var va = vEnd(i);
            if (!roll && !a.gr && va.HasValue && va.Value < 0)
            {
                double vs = (b0.Y - a.Y) / h + .5 * gv * h;
                if (vs - va.Value > Math.Max(1.5, .25 * -va.Value))
                {
                    double ga = D.H((float)a.x, (float)a.y), gb = D.H((float)b0.x, (float)b0.y), A2 = -.5 * gv, B = va.Value - (gb - ga) / h, C = a.Y - ga, Dd = B * B - 4 * A2 * C;
                    if (Dd >= 0) { double r1 = (-B - Math.Sqrt(Dd)) / (2 * A2), r2 = (-B + Math.Sqrt(Dd)) / (2 * A2); double best = double.MaxValue; foreach (var rr in new[] { r1, r2 }) if (rr > 0 && rr < h && rr < best) best = rr; if (best < double.MaxValue) { tc = best; gc = ga + (gb - ga) * best / h; } }
                }
            }
            for (int j = 1; j <= m; j++)
            {
                double k = (double)j / m, t = a.t + h * k, x, y, Y;
                var sa = roll ? sm[i] : null; var sb = roll ? sm[i + 1] : null;
                if (sa.HasValue && sb.HasValue)
                {
                    double k2 = k * k, k3 = k2 * k, h00 = 2 * k3 - 3 * k2 + 1, h10 = k3 - 2 * k2 + k, h01 = -2 * k3 + 3 * k2, h11 = k3 - k2; var A0 = sa.Value; var B1 = sb.Value;
                    x = h00 * A0.x + h10 * h * A0.vx + h01 * B1.x + h11 * h * B1.vx; y = h00 * A0.y + h10 * h * A0.vy + h01 * B1.y + h11 * h * B1.vy;
                }
                else if (roll || (tc == null && !P.gr && !a.gr && !b0.gr && !Q.gr && !pIsA && !qIsB)) { x = cr(P.x, a.x, b0.x, Q.x, k); y = cr(P.y, a.y, b0.y, Q.y, k); }
                else { x = a.x + (b0.x - a.x) * k; y = a.y + (b0.y - a.y) * k; }
                if (j == m && !(sa.HasValue && sb.HasValue)) { x = b0.x; y = b0.y; }
                double g = D.H((float)x, (float)y);
                if (roll) Y = g;
                else if (tc.HasValue) { double sx = h * k; if (sx <= tc.Value) Y = a.Y + va.Value * sx - .5 * gv * sx * sx; else { double r = sx - tc.Value, H = h - tc.Value, vu = (b0.Y - gc) / H + .5 * gv * H; Y = gc + vu * r - .5 * gv * r * r; } }
                else Y = a.Y + (b0.Y - a.Y) * k + .5 * gv * (h * k) * (h - h * k);
                if (j == m) Y = b0.Y; if (Y < g) Y = g;
                outp.Add(new Vector4((float)t, (float)x, (float)y, (float)Y));
            }
        }
        return outp;
    }

    // specStart: from a card (cid, the day for a daily round or null, their name and 18 scores; back: their card again)
    void SpecStart(Spec S, string cid, string day, string name, int[] sc, Action back)
    {
        if (S == null || S.holes.Count == 0) return;
        if (!CourseStore.Ready(cid)) { AskDownload(cid, () => SpecStart(S, cid, day, name, sc, back)); return; }
        if (string.IsNullOrEmpty(day)) day = null;   // (Dec 21 fix: saved shots from Quick play come back from the file with day "", which read as a daily and threw in DailyNum, so Watch and Share video stopped before the replay)
        S.cid = cid; S.day = day; S.name = name; S.sc = sc ?? new int[18]; S.back = back; S.ff = PlayerPrefs.GetInt("specff", 1);
        HideHome(); CancelInvoke(); hud.HideChoice(); hud.HidePaper(); cardUp = false;
        spec = true; specS = S; practice = false;
        if (day == null) { daily = false; roundSeed = S.pin != 0 ? S.pin : 1; pinV = S.pv > 0 ? S.pv : 2; }   // (a posted Quick play round: its own pins)
        else { daily = true; dailyDayCur = day; dailySeed = unchecked(DailyNum(day) * 7919); roundSeed = dailySeed; }
        SetCourse(cid);
        int wx = S.wx >= 0 ? S.wx : day != null ? (int)Math.Floor(new GolfGo.Sim.Rng(unchecked(DailyNum(day) * 31 + 7)).Next() * 4) % 4 : -1;
        if (wx >= 0 && gLook != null && gLook.Ok) Try("weather", () => gLook.Weather(Mathf.Clamp(wx, 0, GolfGoLook.WX.Length - 1)));
        hud.ShowSpecBar(() => SpecNext(), () => SpecEnd(true));
        SpecHole(S.holes[0]);
    }
    void SpecHole(int h)
    {
        var S = specS; if (!spec || S == null) return; S.hi = h; S.k = 0; int tok = ++S.tok;
        resuming = true; LoadHole(h); resuming = false; intro = false; mapView = false; hud.HidePaper();
        st = S_Watch; hud.SetSwing("SWING", 0, false); hud.AimHide(); hud.SetHint("");
        for (int k = 0; k < 18; k++) { scores[k] = k < h && k < S.sc.Length ? S.sc[k] : 0; }
        var pf = ParsFull(); hud.SetSpecLine("Watching " + S.name, "Hole " + (h + 1) + " · Par " + (h < pf.Length ? pf[h] : pars[h]));
        StartCoroutine(After(1.2f, () => { if (spec && S.tok == tok) SpecShotNext(); }));
    }
    const S S_Watch = S.Holed;   // (between replays: nothing to swing)
    void SpecShotNext()
    {
        var S = specS; if (!spec || S == null) return; int tok = S.tok;
        var list = S.s.FindAll(x => x.h == S.hi);
        if (S.k >= list.Count)
        {
            if (VidFor(S) && vid.on) { VidEnd(); return; }   // (ShotVideo.cs: the video's shot is over)
            int v = S.hi < S.sc.Length ? S.sc[S.hi] : 0, par = ParsFull()[S.hi];
            hud.Toast("HOLE " + (S.hi + 1), S.name + (v > 0 ? " · " + v + " · " + Cap1(ScoreName(v, par).Replace("!", "").ToLowerInvariant()) : ""), Hud.Mint);
            int nx = S.holes.FindIndex(x => x > S.hi);
            StartCoroutine(After(2.6f / Mathf.Max(1, S.ff), () => { if (!spec || S.tok != tok) return; if (nx >= 0) SpecHole(S.holes[nx]); else SpecEnd(true); }));
            return;
        }
        var s = list[S.k]; var rec = SpecPath(s);
        if (rec.Count < 2) { S.k++; SpecShotNext(); return; }
        while (rec.Count < 6) { var e = rec[rec.Count - 1]; rec.Add(new Vector4(e.x + .05f, e.y, e.z, e.w)); }
        b = new Vector2(rec[0].y, rec[0].z); prev = b; strokes = S.k + 1; aim = s.a;
        // the club they hit: by its id (posted since Dec 2026: their own bag), else by its place in the stock set
        bool putt = s.k == "putt"; var all = AllClubs(); var stock = TU.Clubs();
        var club = (s.ci != null ? all.Find(q => q.id == s.ci) : null) ?? (putt ? stock.Find(q => q.putter) : stock[Mathf.Clamp(s.c, 0, stock.Count - 1)]);
        if (putt && !club.putter) club = stock.Find(q => q.putter);
        specClub = club; stype = putt ? "full" : s.k; pshot = false;
        last = new LastShot { rec = rec, at = new Vector2(s.gx, s.gy), aim = s.a, launchAt = s.l > 0 ? s.l : putt ? .55f : .9f, back = s.b, holed = s.o, putt = putt, club = club.id, stype = putt ? "full" : s.k, meter = s.m };
        int sk = strokes; strokes = S.k; Try("watch hud", RefreshHud); strokes = sk;   // (strokes so far: the tee shot reads "Off the tee")   // (their club, shot type, lie and the pin, and the meter's yards, as in your own replay)
        inCup = false;
        if (VidFor(S)) VidBegin();   // (ShotVideo.cs: drawing the video from here)
        StartReplay(() =>
        {
            if (!spec || S.tok != tok) return; S.ff = ff; PlayerPrefs.SetInt("specff", ff);
            var e = rec[rec.Count - 1]; b = new Vector2(e.y, e.z); bY = e.w; inCup = s.o; S.k++;
            StartCoroutine(After(.45f / Mathf.Max(1, S.ff), () => { if (spec && S.tok == tok) SpecShotNext(); }));
        });
        ff = S.ff;
    }
    void SpecNext()
    {
        var W = specS; if (!spec || W == null) return; SFX?.Tick(); W.tok++; if (st == HoleTest.S.Replay) { rpDone = null; st = S_Watch; }
        int nx = W.holes.FindIndex(x => x > W.hi); if (nx >= 0) SpecHole(W.holes[nx]); else SpecEnd(true);
    }
    void SpecEnd(bool back)
    {
        var W = specS; if (!spec) return; spec = false; specS = null; specClub = null; if (W != null) W.tok++;
        if (st == HoleTest.S.Replay) { rpDone = null; st = S_Watch; }
        hud.HideSpecBar(); daily = false; ShowHome();
        if (back) W?.back?.Invoke();
    }
}
