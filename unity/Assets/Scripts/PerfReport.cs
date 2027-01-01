using System.Collections.Generic;
using System.Text;
using UnityEngine;

/* How the game runs on players' phones (Dec 1 2026, Cam: "check performance of the app for players"). Nothing personal: each hole
   played adds a line (seconds on it, average FPS, how often frames slipped past 60, hitches over 50 ms, the lowest dynamic resolution,
   time held at 30, the load time), and a summary row goes to the perf table (Supabase, insert-only for the public key) when the player
   goes back to the home screen or the app goes to the background. Menus and the home screen don't count. */
public partial class HoleTest
{
    int pfSetup;
    class PfHole { public string c; public int h; public float secs, sum; public int n, slip, hitch; public float dyn = 1, cap, idle, f40; public int load = -1; public double gpu, cpu; public int tn, th, look; }
    readonly List<PfHole> pfHoles = new List<PfHole>();
    PfHole pfCur; float pfLoadAt = -1; int pfThermal; bool pfLow; string pfMode = "round"; bool pfSending;

    // LoadHole calls this first: a new line for the hole, and its load timed to its first drawn frame
    void PfHoleStart()
    {
        pfLoadAt = Time.realtimeSinceStartup;
        pfMode = spec ? "spectate" : rangeOn ? "range" : daily ? "daily" : practice ? "practice" : "round";
        string c = HoleCid; int h = HoleFile;
        if (pfCur != null && pfCur.c == c && pfCur.h == h) return;   // (the same hole again: a drop, a retry)
        pfCur = new PfHole { c = c, h = h, look = LookTest.Mode }; pfHoles.Add(pfCur); if (pfHoles.Count > 40) pfHoles.RemoveAt(0);
    }
    void PfFrame(float raw)
    {
        if (pfLoadAt > 0 && pfCur != null) { if (pfCur.load < 0) pfCur.load = Mathf.RoundToInt((Time.realtimeSinceStartup - pfLoadAt) * 1000); pfLoadAt = -1; return; }
        if (pfCur == null || homeUp || hud == null || hud.ChoiceOpen || raw <= 0 || raw > 1) return;
        pfCur.secs += raw; pfCur.sum += raw; pfCur.n++;
        if (raw > .0205f) pfCur.slip++; if (raw > .05f) pfCur.hitch++;
        pfCur.dyn = Mathf.Min(pfCur.dyn, DynScale); if (pgCapped) pfCur.cap += raw; if (IdleHalf) pfCur.idle += raw;
        if (HeatFps) pfCur.f40 += raw;
        // the phone's own frame timings (FrameTimingManager, Dec 18 2026): how long the graphics chip and the game's main thread took
        if (PfTiming(out var g, out var c)) { pfCur.gpu += g; pfCur.cpu += c; pfCur.tn++; }
        if (pfCur.n % 600 == 0) { try { int th = GGThermal(); pfThermal = Mathf.Max(pfThermal, th); pfCur.th = Mathf.Max(pfCur.th, th); pfLow |= GGLowPower(); } catch { } }
    }
    // home screen or background: what was played since the last report goes up as one row
    void PfSend()
    {
        if (pfSending) return; var hs = pfHoles.FindAll(x => x.n >= 60); if (hs.Count == 0) return;
        float secs = 0, sum = 0; int n = 0, slip = 0, hitch = 0, ln = 0, lsum = 0; float dyn = 1, cap = 0;
        var arr = new StringBuilder("[");
        foreach (var x in hs)
        {
            secs += x.secs; sum += x.sum; n += x.n; slip += x.slip; hitch += x.hitch; dyn = Mathf.Min(dyn, x.dyn); cap += x.cap; if (x.load >= 0) { ln++; lsum += x.load; }
            if (arr.Length > 1) arr.Append(',');
            arr.Append(new Online.Obj().S("c", x.c).N("h", x.h).N("s", Mathf.Round(x.secs)).N("fps", Mathf.Round(x.n / Mathf.Max(.01f, x.sum)))
                .N("slip", Mathf.Round(100f * x.slip / x.n)).N("hitch", x.hitch).N("dyn", Mathf.Round(x.dyn * 100)).N("cap", Mathf.Round(x.cap)).N("idle", Mathf.Round(x.idle)).N("load", x.load)
                .N("gpu", x.tn > 0 ? Mathf.Round((float)(10 * x.gpu / x.tn)) / 10f : -1).N("cpu", x.tn > 0 ? Mathf.Round((float)(10 * x.cpu / x.tn)) / 10f : -1).N("th", x.th).N("look", x.look).N("f40", Mathf.Round(x.f40)).N("setup", pfSetup)); pfSetup = 0;   // (setup: ms the get-ready screen took, on the first hole after it: Setup.cs)
        }
        arr.Append(']');
        var errJ = new StringBuilder("["); for (int i = 0; i < errs.Count && i < 4; i++) { if (i > 0) errJ.Append(','); var e = errs[i]; errJ.Append(Online.Q(e.Length > 300 ? e.Substring(0, 300) : e)); } errJ.Append(']');
        var body = new Online.Obj().S("pid", Online.Pid).S("ver", Application.version).S("device", SystemInfo.deviceModel).S("os", SystemInfo.operatingSystem)
            .N("mem", SystemInfo.systemMemorySize).S("course", hs[hs.Count - 1].c).S("mode", pfMode).N("secs", Mathf.Round(secs))
            .N("fps", Mathf.Round(10 * n / Mathf.Max(.01f, sum)) / 10f).N("slip", Mathf.Round(1000f * slip / n) / 10f).N("hitch", hitch).N("dyn", Mathf.Round(dyn * 100))
            .N("capped", Mathf.Round(cap)).N("thermal", pfThermal).B("lowpower", pfLow).N("loadms", ln > 0 ? lsum / ln : -1)
            .S("gfx", (GfxLow ? "low" : GolfGoLook.Enhanced || HeatDown ? "enhanced" : "web") + (PlayerPrefs.GetInt("fps120", 0) == 1 ? " 120" : " 60") + (HeatDownSeen ? " heat" : ""))
            .Raw("holes", arr.ToString()).Raw("errs", errJ.ToString()).ToString();
        pfHoles.Clear(); pfCur = null; pfThermal = 0; HeatDownSeen = HeatDown; pfLow = false; pfSending = true;
        StartCoroutine(Online.Rest("POST", "perf", body, (code, txt) => { pfSending = false; if (code != 201 && code != 0) Debug.LogWarning("perf report " + code + " " + txt); }));
    }
    void OnApplicationPause(bool paused) { if (paused) PfSend(); }
    // the latest frame's GPU and main-thread times in ms (0 where the phone doesn't report them); needs Frame Timing Stats (GolfGoBuild)
    static readonly FrameTiming[] pfFt = new FrameTiming[1]; static int pfFtFrame = -1; static double pfGpu, pfCpu;
    public static bool PfTiming(out double gpu, out double cpu)
    {
        if (pfFtFrame != Time.frameCount)
        {
            pfFtFrame = Time.frameCount; pfGpu = pfCpu = 0;
            try { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, pfFt) > 0) { pfGpu = pfFt[0].gpuFrameTime; pfCpu = pfFt[0].cpuMainThreadFrameTime; } } catch { }
        }
        gpu = pfGpu; cpu = pfCpu; return gpu > 0 && gpu < 500;
    }
}
