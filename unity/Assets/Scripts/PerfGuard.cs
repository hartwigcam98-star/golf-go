using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

/* Holding the frame rate (loop.js perfCheck / sysTick, Nov 30 2026: Cam saw the app stuck at 30 FPS at times).
   - Resolution that follows the frame rate (the web's v121 dynamic resolution): the 3D picture (not the HUD) is drawn with fewer
     pixels when more than 1 frame in 8 misses 60 FPS, 10% a side at a time down to 62%, and sharpens back a step after about 5 s
     of clean frames. Unity's dynamic resolution (the camera's allowDynamicResolution, ScalableBufferManager) on Metal.
   - Being held at 30 by the phone itself (frames that come at 33 ms and almost none sooner): fewer pixels wouldn't help, so the
     resolution is left alone, and the reason is shown once a session: LIMITED TO 30 FPS, Low Power Mode is on, or the phone is
     warm (iOS's own state, GGSys.mm).
   - Heat step-down (Dec 11 2026, Cam: "Yes let's do it"): the Enhanced look on a hot phone (iOS thermal Serious or Critical) ran
     44 fps with 42% slow frames and minutes at 30, against 59 fps when cool. So while the phone is that hot, Enhanced plays with the
     Web look (not saved: the menu still says Enhanced), switched only while aiming, and comes back after 2 minutes at Fair or
     cooler. Checked every 10 s. Web and Low are left alone.
   - A phone that can't keep up (Jan 1 2027, Cam: "Yes please"): first-time phones on Enhanced ran 35 to 55 fps with the picture already
     at its softest. So when it's at its softest and still missing frames for 10 s of play, the setting goes down one step (Enhanced to
     Standard, Standard to Low) and is kept, with a note saying so. Never on a setting the player picked in Settings themselves, and not
     while the phone is hot (that's the step-down above). */
public partial class HoleTest
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern bool GGLowPower();
    [DllImport("__Internal")] static extern int GGThermal();
#else
    static bool GGLowPower() => false; static int GGThermal() => 0;
#endif
    readonly List<float> pgW = new List<float>(); float pgDyn = 1, pgClean, pgT; bool pgCapped, pgTold; float pgFloor;
    public static bool HeatDown, HeatDownSeen;   // (HeatDownSeen: stepped down since the last perf report)
    float heatAt = -99, heatCool;
    void HeatCheck()
    {
        float now = Time.unscaledTime; if (now - heatAt < 10) return;
        float dt = heatAt < 0 ? 0 : now - heatAt; heatAt = now;
        int th = 0; try { th = GGThermal(); } catch { }
        HeatFpsCheck(th, dt);
        if (PlayerPrefs.GetInt("gfx", 1) != 1) { HeatDown = false; heatCool = 0; return; }   // (only the Enhanced choice)
        if (!HeatDown)
        {
            if (th >= 2 && st == S.Aim && !spec)
            {
                HeatDown = HeatDownSeen = true; heatCool = 0; ApplyGfx(0);
                hud.Toast("PHONE IS WARM", "Lighter graphics until it cools", Hud.Hex("#ffd166"));
            }
            return;
        }
        heatCool = th <= 1 ? heatCool + dt : 0;
        if (heatCool >= 120 && st == S.Aim && !spec)
        {
            HeatDown = false; heatCool = 0; ApplyGfx(1);
            hud.Toast("ENHANCED GRAPHICS BACK", "The phone has cooled", Hud.Hex("#9be15d"));
        }
    }
    /* 40 FPS when hot (Dec 18 2026): on a ProMotion phone (120 Hz, which 40 divides evenly, so every frame is shown for the same
       time) a phone at iOS thermal Serious or worse plays at a steady 40 instead of 60 (or 120): a third less work, so it can cool
       before iOS itself holds it at 30. Any graphics choice. Back to the chosen rate after 2 minutes at Fair or cooler. Not saved. */
    public static bool HeatFps; float heatFpsCool;
    static bool ProMotion { get { try { return Screen.currentResolution.refreshRateRatio.value > 100; } catch { return false; } } }
    void HeatFpsCheck(int th, float dt)
    {
        if (!HeatFps)
        {
            if (th >= 2 && ProMotion && st == S.Aim && !spec) { HeatFps = true; heatFpsCool = 0; Application.targetFrameRate = 40; pgW.Clear(); }
            return;
        }
        heatFpsCool = th <= 1 ? heatFpsCool + dt : 0;
        if (heatFpsCool >= 120 && st == S.Aim && !spec) { HeatFps = false; heatFpsCool = 0; Application.targetFrameRate = Fps120 ? 120 : 60; pgW.Clear(); }
    }
    public static float DynScale = 1, DynMax = 1;   // (DynMax: Low graphics draws at 85% at most)
    public static float LabRes;   // (the test switches: held at this resolution; 0 follows the frame rate as always)
    void PerfGuard(float raw)
    {
        if (cam == null) return;
        if (!cam.allowDynamicResolution) cam.allowDynamicResolution = true;
        if (LabRes > 0) { if (Mathf.Abs(DynScale - LabRes) > .001f) { DynScale = LabRes; ScalableBufferManager.ResizeBuffers(LabRes, LabRes); } HeatCheck(); return; }
        if (raw <= 0 || raw > .25f || hud == null || homeUp || hud.ChoiceOpen) return;   // (stalls from loading, and menus, don't count)
        HeatCheck();
        pgW.Add(raw); if (pgW.Count < 40) return;
        var w = pgW.ToArray(); System.Array.Sort(w); pgW.Clear();
        float med = w[w.Length / 2], slip = 0, fast = 0; float slipT = HeatFps ? .0305f : .0205f;   // (at 40 FPS every frame is 25 ms: only frames past 30 count as slipping)
        foreach (var v in w) { if (v > slipT) slip++; if (v < .027f) fast++; }
        slip /= w.Length; fast /= w.Length;
        // held at 30 by the phone: nearly every frame at ~33 ms
        bool capped = pgCapped ? med > .027f : med > .0305f && med < .037f && fast < .08f;
        if (capped != pgCapped) pgCapped = capped;
        if (pgCapped)
        {
            if (!pgTold && st == S.Aim && !spec)
            {
                pgTold = true; bool lp = false; int th = 0; try { lp = GGLowPower(); th = GGThermal(); } catch { }
                hud.Toast("LIMITED TO 30 FPS", lp ? "Low Power Mode is on" : th >= 2 ? "The phone is warm: it will speed up as it cools" : "The phone is holding the frame rate", Hud.Hex("#ffd166"));
            }
            return;
        }
        if (pgDyn > DynMax) pgDyn = DynMax;
        if (slip > .125f && pgDyn > .63f) { pgDyn = Mathf.Max(.62f, pgDyn * .9f); pgClean = 0; }
        else if (slip < .03f) { pgClean += w.Length * med; if (pgClean > 5 && pgDyn < DynMax) { pgDyn = Mathf.Min(DynMax, pgDyn / .9f); pgClean = 0; } }
        else pgClean = 0;
        // still missing frames at its softest: one setting down (see the top)
        if (slip > .125f && pgDyn <= .63f) pgFloor += w.Length * med; else if (slip < .06f) pgFloor = 0;
        if (pgFloor > 10 && st == S.Aim && !spec && !HeatDown && PlayerPrefs.GetInt("gfxmine", 0) == 0 && PlayerPrefs.GetInt("gfx", 1) != 2)
        {
            pgFloor = 0; int th = 0; try { th = GGThermal(); } catch { }
            if (th < 2)
            {
                int g = PlayerPrefs.GetInt("gfx", 1) == 1 ? 0 : 2; PlayerPrefs.SetInt("gfx", g); PlayerPrefs.Save(); ApplyGfx(g); pgDyn = Mathf.Min(DynMax, .77f); pgClean = 0;
                hud.Toast("GRAPHICS SET TO " + (g == 0 ? "STANDARD" : "LOW"), "Smoother on this phone. Change it in Settings", Hud.Hex("#9be15d"));
            }
        }
        if (Mathf.Abs(DynScale - pgDyn) > .001f) { DynScale = pgDyn; ScalableBufferManager.ResizeBuffers(pgDyn, pgDyn); }
    }
}
