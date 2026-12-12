using UnityEngine;
using UnityEngine.Rendering;

/* Drawing at half rate while the picture is still (Dec 12 2026, Cam: "Alright let's do 1", after the Dec 11 perf review: the phone
   that slowed down did so only once hot, so less drawing in total means it heats up later).
   The game still runs every frame at 60 (taps, timers, the meter are checked 60 times a second); only every other frame is drawn,
   through Unity's OnDemandRendering, while all of these hold:
   - aiming (not on the meter, in flight, rolling or in a replay), or the home screen, a menu or a card is up;
   - no finger on the screen for 0.6 s and no aim arrow held;
   - the camera hasn't moved, turned or zoomed for 0.3 s;
   - the game isn't already held at 30 (PerfGuard) or set below 60 (the look check).
   Anything else draws every frame again at once. Perf reports give each hole's seconds at half rate ("idle"). */
public partial class HoleTest
{
    public static bool IdleHalf;
    float idleTouch = -99, idleCamAt = -99; Vector3 idleP; Quaternion idleR; float idleF;
    void IdleStep()
    {
        float now = Time.unscaledTime;
        if (Input.touchCount > 0 || Input.GetMouseButton(0) || (hud != null && hud.aimHold != 0)) idleTouch = now;
        if (cam != null)
        {
            var t = cam.transform;
            if ((t.position - idleP).sqrMagnitude > 1e-6f || Quaternion.Angle(t.rotation, idleR) > .02f || Mathf.Abs(cam.fieldOfView - idleF) > .01f)
            { idleP = t.position; idleR = t.rotation; idleF = cam.fieldOfView; idleCamAt = now; }
        }
        bool menus = homeUp || (hud != null && hud.ChoiceOpen);
        bool still = (menus || (st == S.Aim && !spec && clubShot == 0)) && now - idleTouch > .6f && now - idleCamAt > .3f
            && !pgCapped && Application.targetFrameRate >= 60;
        if (still != IdleHalf) { IdleHalf = still; OnDemandRendering.renderFrameInterval = still ? 2 : 1; }
    }
}
