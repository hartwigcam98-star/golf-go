using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

/* Holding the frame rate (loop.js perfCheck / sysTick, Nov 30 2026: Cam saw the app stuck at 30 FPS at times).
   - Resolution that follows the frame rate (the web's v121 dynamic resolution): the 3D picture (not the HUD) is drawn with fewer
     pixels when more than 1 frame in 8 misses 60 FPS, 10% a side at a time down to 62%, and sharpens back a step after about 5 s
     of clean frames. Unity's dynamic resolution (the camera's allowDynamicResolution, ScalableBufferManager) on Metal.
   - Being held at 30 by the phone itself (frames that come at 33 ms and almost none sooner): fewer pixels wouldn't help, so the
     resolution is left alone, and the reason is shown once a session: LIMITED TO 30 FPS, Low Power Mode is on, or the phone is
     warm (iOS's own state, GGSys.mm). */
public partial class HoleTest
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern bool GGLowPower();
    [DllImport("__Internal")] static extern int GGThermal();
#else
    static bool GGLowPower() => false; static int GGThermal() => 0;
#endif
    readonly List<float> pgW = new List<float>(); float pgDyn = 1, pgClean, pgT; bool pgCapped, pgTold;
    public static float DynScale = 1, DynMax = 1;   // (DynMax: Low graphics draws at 85% at most)
    void PerfGuard(float raw)
    {
        if (cam == null) return;
        if (!cam.allowDynamicResolution) cam.allowDynamicResolution = true;
        if (raw <= 0 || raw > .25f || hud == null || homeUp || hud.ChoiceOpen) return;   // (stalls from loading, and menus, don't count)
        pgW.Add(raw); if (pgW.Count < 40) return;
        var w = pgW.ToArray(); System.Array.Sort(w); pgW.Clear();
        float med = w[w.Length / 2], slip = 0, fast = 0; foreach (var v in w) { if (v > .0205f) slip++; if (v < .027f) fast++; }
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
        if (Mathf.Abs(DynScale - pgDyn) > .001f) { DynScale = pgDyn; ScalableBufferManager.ResizeBuffers(pgDyn, pgDyn); }
    }
}
