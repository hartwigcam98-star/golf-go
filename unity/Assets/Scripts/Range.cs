using System.Collections.Generic;
using UnityEngine;

/* The driving range (save-file.js rangeGoTo / rangeNext / rangeLog / rangeChart / tmShow, hole-construction-from-the.js rangeOf):
   each course's mapped range, played as one more "hole" after its last (exported as h19 with GGHOLES=18; h19_range.json has the
   target greens every 50 yd). Hit the range on the 1st tee's card goes there in a round or the daily (they keep their place; nothing
   on the range is saved); Leave range comes back to the 1st tee. Every ball comes back to the mat with the same club, shot and aim,
   at 4x speed to start (the speed is kept for the next balls). After each ball the launch monitor's numbers; Data lists the last
   ones, Chart shows where the balls at each target finished. The camera trails the ball, or stays at the golfer (the button). */
public partial class HoleTest
{
    [System.Serializable] class RgTarget { public float x, y, r, d; public string col; public int pin; }
    [System.Serializable] class RgData { public float len; public RgTarget[] targets; }
    bool rangeOn; RgData rg; int rangeN, rangeFF = 4; bool rangeFollow = true; List<GameObject> rgFlags = new List<GameObject>();
    class TmRow { public string club, side; public int bs, cs, carry, tot, spin; public string launch; }
    readonly List<TmRow> tmHist = new List<TmRow>();
    class RgLog { public float d, lo, ri; public float? carry; }
    readonly List<RgLog> rgLog = new List<RgLog>(); float? tmLastCarry; float rgChartD = -1;
    // what the strike knew (G.tmShot): the club, the flight's apex, the miss, the strike point's height, the shot type, aim, power
    struct TmShot { public GolfGo.Sim.Club club; public float apex, miss, iy, pw, aim; public string st; }
    TmShot? tmShot;

    // a few courses share another's range (the web's RANGE_AT): the range loads from that course, the round stays here
    static readonly Dictionary<string, string> RANGE_AT = new Dictionary<string, string> { { "valley", "rossbridge" }, { "ridge", "rossbridge" }, { "gnlake", "gnlinks" }, { "sandbox", "sandvalley" }, { "gnshort", "gnlinks" } };
    static string RangeCid => RANGE_AT.TryGetValue(CourseId, out var o) ? o : CourseId;
    bool RangeHere => RangeCid != CourseId ? CourseStore.Known(RangeCid) : CourseStore.Load<TextAsset>(CourseId + "/h19_range") != null;
    int HoleFile => rangeOn ? 19 : hi + 1;
    string HoleCid => rangeOn ? RangeCid : CourseId;
    void RangeGo()
    {
        if (!RangeHere) return;
        if (!CourseStore.Ready(RangeCid)) { AskDownload(RangeCid, RangeGo, ShowIntro); return; }   // (the shared range's course isn't on the phone yet)
        if (CourseStore.Load<TextAsset>(RangeCid + "/h19_range") == null) return; SFX?.Tick();
        rangeOn = true; rangeN = 0; tmHist.Clear(); rgLog.Clear(); tmLastCarry = null; rangeFollow = PlayerPrefs.GetString("rangecam", "trail") != "golfer";
        try { rg = JsonUtility.FromJson<RgData>(CourseStore.Load<TextAsset>(RangeCid + "/h19_range").text); } catch { rg = null; }
        hud.HidePaper(); intro = false; mapView = false; resuming = true; LoadHole(0); resuming = false; hud.HidePaper();
        hud.Toast("DRIVING RANGE", "Every ball comes back to the mat", Hud.Mint);
    }
    void RangeLeave()
    {
        if (!rangeOn) return; SFX?.Tick(); rangeOn = false; hud.SetTm(null, null); hud.SetRangeLabels(null); hud.SetRangeBar(false, false, false);
        LoadHole(0);
    }
    // (not CreatePrimitive: it adds a collider, and the build has no physics: Prims.cs)
    static GameObject RgPrim(string n, PrimitiveType t) { var g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = Prims.Get(t); return g; }
    // after LoadHole on the range: the target flags (the greens are in the ground)
    void RangeBuild()
    {
        foreach (var g in rgFlags) if (g) Destroy(g); rgFlags.Clear(); if (!rangeOn || rg?.targets == null) return;
        foreach (var t in rg.targets)
        {
            if (t.pin == 1) continue;   // (the hole's own flag is there)
            float gy = D.H(t.x, t.y); var go = new GameObject("Target " + t.d); go.transform.SetParent(holeRoot, false);
            var pole = RgPrim("Pole", PrimitiveType.Cylinder); pole.transform.SetParent(go.transform, false);
            pole.transform.position = HoleData.U(t.x, t.y, gy + 1.15f); pole.transform.localScale = new Vector3(.03f, 1.15f, .03f);
            pole.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard")) { color = new Color(.95f, .95f, .93f) };
            var fl = RgPrim("Flag", PrimitiveType.Cube); fl.transform.SetParent(go.transform, false);
            fl.transform.position = HoleData.U(t.x, t.y, gy + 2.05f) + new Vector3(.32f, 0, 0); fl.transform.localScale = new Vector3(.62f, .42f, .015f);
            fl.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard")) { color = Hud.Hex(t.col ?? "#ffd23c") };
            rgFlags.Add(go);
        }
    }
    // each frame on the range: the HUD's top, the pills, the yardage labels
    void RangeTick()
    {
        if (!rangeOn) return;
        hud.SetTopS(D.course + " · " + (HoleTown ?? ""), "R", "Driving range", "Ball " + (rangeN + 1));
        bool aimNow = st == S.Aim && !mapView && fc == null && !hud.ChoiceOpen;
        hud.SetRangeBar(aimNow, rgLog.Count > 0, tmHist.Count > 0);
        var L = new List<(Vector2, string, Color)>();
        if (rg?.targets != null && !hud.ChoiceOpen && !mapView)
        {
            var ts = new List<RgTarget>(rg.targets); ts.Sort((a, c) => a.d.CompareTo(c.d));
            foreach (var t in ts)
            {
                var s = cam.WorldToScreenPoint(HoleData.U(t.x, t.y, D.H(t.x, t.y) + 2.6f)); if (s.z < .5f || s.x < 0 || s.x > Screen.width || s.y < 0 || s.y > Screen.height) continue;
                L.Add((new Vector2(s.x, s.y), Mathf.RoundToInt(Mathf.Sqrt(t.x * t.x + t.y * t.y)) + "y", Hud.Hex(t.col ?? "#ffffff")));
            }
        }
        hud.SetRangeLabels(L);
    }
    // the camera on the range when it stays at the golfer (camera.js: the view holds at the mat, looking down the range)
    bool RangeCam(out Vector3 E, out Vector3 L)
    {
        E = L = default; if (!rangeOn || rangeFollow || !(st == S.Flight || st == S.Roll || st == S.Holed)) return false;
        var ga = prev; var a = shotRot; float g0 = D.H(ga.x, ga.y); var e = ga - a * 12; var l = ga + a * 90;
        E = HoleData.U(e.x, e.y, g0 + 4.2f); L = HoleData.U(l.x, l.y, g0 + 6); return true;
    }
    void RangeStrike(GolfGo.Sim.Flight f) { tmShot = new TmShot { club = C, apex = (float)f.apex, miss = (float)f.missBy, iy = imp.y, pw = (float)Power, aim = aim, st = stype }; }
    // the ball has stopped (or is in the water, out of bounds, in the hole): the numbers, the log, and the next ball
    void RangeFinish(GolfGo.Sim.Outcome o)
    {
        EndRec(false); st = S.Holed;
        if (o != null && o.kind == "water") { SFX?.Splash(); hud.Toast("SPLASH!", "", Hud.Hex("#6cc8ff")); }
        else if (o != null && o.kind == "ob") hud.Toast("OFF THE RANGE", "", Hud.Coral);
        else if (o != null && o.kind == "holed") { inCup = true; SFX?.Cup(false); Haptics.Cup(); hud.Toast("IN THE HOLE!", "Shame it doesn’t count", Hud.Sun); }
        if (shotInfo.HasValue)
        {
            var I = shotInfo.Value; shotInfo = null; float tot = Vector2.Distance(b, new Vector2(I.x, I.y));
            hud.ShotStats(Mathf.RoundToInt(I.z), Mathf.RoundToInt(tot), Mathf.RoundToInt(I.w * 3)); TmShow(I, tot);
        }
        RangeLog(); rangeN++;
        float aim0 = aim; int c0 = ci; string st0 = stype; var imp0 = imp; int tr0 = traj;
        StartCoroutine(After(1.6f, () =>
        {
            if (!rangeOn || st != S.Holed) return;
            b = new Vector2(D.tee[0], D.tee[1]); prev = b; bY = D.H(b.x, b.y); strokes = 0; fromLie = "tee"; inCup = false; buried = false;
            PrepareShot(true); aim = aim0; ci = c0; stype = st0; imp = imp0; traj = tr0; PrepareShot(false);   // (the same club, shot and aim for the next ball)
        }));
    }
    void TmShow(Vector4 I, float tot)
    {
        var S0 = tmShot; tmShot = null; tmLastCarry = I.z; if (!S0.HasValue || S0.Value.club == null || S0.Value.club.putter) { hud.SetTm(null, null); return; }
        var S = S0.Value; float[] R = TmRef((float)S.club.carry); float carry = I.z;
        float stK = S.st == "punch" ? .75f : S.st == "chip" ? .8f : S.st == "pitch" ? .95f : S.st == "flop" ? 1.15f : 1, cc = S.club.carry > 0 ? (float)S.club.carry : carry;
        float pw = Mathf.Clamp(S.pw, .15f, 1.1f), cs = R[1] * cc / R[2] * Mathf.Pow(pw, .6f), smash = R[2] * (1 - Mathf.Min(.4f, Mathf.Max(0, S.miss) * 3)), bs = cs * smash;
        float expA = (float)(S.club.apex > 0 ? S.club.apex : 1) * Mathf.Sqrt(Mathf.Clamp(Mathf.Pow(pw, 1.4f), .2f, 1)), launch = R[3] * Mathf.Pow(Mathf.Clamp(S.apex / expA, .3f, 2), .7f) * (1 - .12f * S.iy), spin = R[4] * stK * (1 - .35f * S.iy) * (1 - Mathf.Min(.3f, S.miss * 3));
        float head = Mathf.Atan2(b.x - I.x, -(b.y - I.y)), dA = Mathf.DeltaAngle(S.aim * Mathf.Rad2Deg, head * Mathf.Rad2Deg) * Mathf.Deg2Rad, off = tot * Mathf.Sin(dA);
        string sd = Mathf.Abs(off) < .5f ? "0" : Mathf.Abs(off).ToString("0.0") + (off > 0 ? "R" : "L");
        tmHist.Add(new TmRow { club = ClubLabel(S.club), bs = Mathf.RoundToInt(bs), cs = Mathf.RoundToInt(cs), carry = Mathf.RoundToInt(carry), tot = Mathf.RoundToInt(tot), side = sd, spin = Mathf.RoundToInt(spin / 50) * 50, launch = launch.ToString("0.0") });
        if (tmHist.Count > 50) tmHist.RemoveAt(0);
        string U(string v, string u) => v + "<size=11> " + u + "</size>";
        hud.SetTm(new[] { U(Mathf.RoundToInt(bs).ToString(), "mph"), U(Mathf.RoundToInt(cs).ToString(), "mph"), smash.ToString("0.00"), U(launch.ToString("0.0"), "°"), U((Mathf.RoundToInt(spin / 50) * 50).ToString(), "rpm"), U(Mathf.RoundToInt(I.w * 3).ToString(), "ft"),
            U(Mathf.RoundToInt(carry).ToString(), "yd"), U(Mathf.RoundToInt(tot).ToString(), "yd"), U(Mathf.Abs(off) < .5f ? "0" : Mathf.Abs(off).ToString("0.0"), Mathf.Abs(off) < .5f ? "yd" : "yd " + (off > 0 ? "R" : "L")) },
            new[] { "Ball speed", "Club speed", "Smash", "Launch", "Spin", "Apex", "Carry", "Total", "Side" });
    }
    static readonly float[][] TM_REF = { new[] { 250, .655f, 1.48f, 11, 2700 }, new[] { 230, .68f, 1.47f, 9.5f, 3600 }, new[] { 215, .69f, 1.46f, 10, 4300 }, new[] { 200, .70f, 1.45f, 11, 4500 }, new[] { 182, .73f, 1.40f, 12, 5400 },
        new[] { 171, .74f, 1.38f, 14, 6200 }, new[] { 160, .75f, 1.36f, 16, 7000 }, new[] { 148, .77f, 1.34f, 18, 7900 }, new[] { 136, .79f, 1.31f, 20.5f, 8600 }, new[] { 124, .81f, 1.25f, 24, 9300 },
        new[] { 108, .85f, 1.22f, 27, 9800 }, new[] { 92, .90f, 1.20f, 30, 10200 }, new[] { 75, .98f, 1.17f, 33, 10500 } };
    static float[] TmRef(float k)
    {
        if (k <= 0) k = 150; int i = 0; while (i < TM_REF.Length - 1 && TM_REF[i + 1][0] >= k) i++;
        var a = TM_REF[i]; var c = TM_REF[Mathf.Min(i + 1, TM_REF.Length - 1)]; float t = a == c || a[0] == c[0] ? 0 : Mathf.Clamp01((a[0] - k) / (a[0] - c[0]));
        var r = new float[5]; for (int j = 0; j < 5; j++) r[j] = a[j] + (c[j] - a[j]) * t; return r;
    }
    // rangeLog: where the ball finished against the nearest target (short / long, left / right)
    void RangeLog()
    {
        if (rg?.targets == null || rg.targets.Length == 0 || (b - new Vector2(D.tee[0], D.tee[1])).sqrMagnitude < .01f) return;
        RgTarget t = rg.targets[0]; foreach (var q in rg.targets) if ((b - new Vector2(q.x, q.y)).sqrMagnitude < (b - new Vector2(t.x, t.y)).sqrMagnitude) t = q;
        float a = Mathf.Atan2(t.x, -t.y), rx = b.x - t.x, ry = b.y - t.y;   // (angTo(0, 0, t.x, t.y): the target's direction from the mat, as dirOf's angle)
        rgLog.Add(new RgLog { d = t.d, lo = rx * Mathf.Sin(a) - ry * Mathf.Cos(a), ri = rx * Mathf.Cos(a) + ry * Mathf.Sin(a), carry = tmLastCarry });
    }
    void RangeData()
    {
        SFX?.Tick(); if (tmHist.Count == 0) { hud.Toast("NO SHOTS YET", "Hit a ball first", Hud.Cream); return; }
        var bd = new Hud.Board { eyebrow = "Driving range", title = "Launch monitor", nav = false, date = "The last " + Mathf.Min(12, tmHist.Count) + " balls, newest first", head = "# · club · ball speed, side, spin · carry · total", buttons = new[] { "_Close" } };
        for (int i = tmHist.Count - 1; i >= 0 && i >= tmHist.Count - 12; i--) { var q = tmHist[i]; bd.rows.Add(((i + 1).ToString(), q.club + "  · " + q.bs + " mph · " + q.side + " · " + q.spin, q.carry.ToString(), q.tot.ToString(), i == tmHist.Count - 1, false)); }
        hud.ShowBoard(bd, ev => { hud.HidePaper(); });
    }
    void RangeChart(float d = -1)
    {
        SFX?.Tick(); if (rgLog.Count == 0 || rg?.targets == null) { hud.Toast("NO SHOTS YET", "Hit a few balls first", Hud.Cream); return; }
        var ds = new List<float>(); foreach (var q in rgLog) if (!ds.Contains(q.d)) ds.Add(q.d); ds.Sort();
        if (d < 0 || !ds.Contains(d)) d = rgChartD >= 0 && ds.Contains(rgChartD) ? rgChartD : rgLog[rgLog.Count - 1].d; rgChartD = d;
        RgTarget t = null; foreach (var q in rg.targets) if (q.d == d) t = q; float tr = t != null ? t.r : 8;
        var Q = rgLog.FindAll(q => q.d == d); float ext = Mathf.Max(tr * 1.6f, 25); foreach (var q in Q) ext = Mathf.Max(ext, Mathf.Max(Mathf.Abs(q.lo), Mathf.Abs(q.ri)) * 1.15f);
        var balls = new List<Vector2>(); foreach (var q in Q) balls.Add(new Vector2(q.ri, q.lo));
        var plot = hud.ChartPlot(ext, tr, Hud.Hex(t?.col ?? "#ffd23c"), balls); holeAssets.Add(plot);
        float av = 0, best = 1e9f, acSum = 0; int on = 0, acN = 0;
        foreach (var q in Q) { float dist = Mathf.Sqrt(q.lo * q.lo + q.ri * q.ri); av += dist; best = Mathf.Min(best, dist); if (Mathf.Sqrt(q.ri * q.ri + q.lo * 1.25f * q.lo * 1.25f) < tr) on++; if (q.carry.HasValue) { acSum += q.carry.Value; acN++; } }
        av /= Mathf.Max(1, Q.Count);
        string Dd(float v) => v < 10 ? Mathf.RoundToInt(v * 3) + " ft" : v.ToString("0.0") + " yd";
        var stats = new List<(string, string)> { (Q.Count.ToString(), "Shots"), (Dd(av), "Avg to pin"), (Dd(best), "Closest"), (on + "/" + Q.Count, "On green"), (acN > 0 ? Mathf.RoundToInt(acSum / acN) + " yd" : "–", "Avg carry") };
        var tabs = new List<(string, Color)>(); foreach (var x in ds) { RgTarget tg = null; foreach (var q in rg.targets) if (q.d == x) tg = q; tabs.Add((x + "y", Hud.Hex(tg?.col ?? "#ffffff"))); }
        hud.ShowChart(tabs, ds.IndexOf(d), plot, stats, k => RangeChart(ds[k]), null);
    }
}
