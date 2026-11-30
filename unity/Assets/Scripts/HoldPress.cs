using System;
using UnityEngine;
using UnityEngine.EventSystems;

/* A press held for a while (the web's owner-only hold on the Daily round button, home-screen.js): fires once after `secs` if the
   finger stays put; moving it (the home screen scrolling) or lifting it cancels the hold. `Used` tells the button's tap to stand down.
   The finger is followed here in Update, not through drag events: taking drags would steal them from the home screen's scrolling,
   and the old drag-based version cancelled on a few pixels of wobble (12 screen pixels is about 4 points on an iPhone). */
public class HoldPress : MonoBehaviour, IPointerDownHandler
{
    public float secs = 2.5f; public Action onHold; public bool Used;
    float t0 = -1; Vector2 p0; int fid = -1;
    public void OnPointerDown(PointerEventData e) { t0 = Time.unscaledTime; p0 = e.position; fid = e.pointerId; Used = false; }
    // how far the finger may drift: about 6 mm, in screen pixels
    static float Slop => (Screen.dpi > 0 ? Screen.dpi : 160) * .24f;
    bool Where(out Vector2 p)
    {
        p = default;
        for (int n = 0; n < Input.touchCount; n++)
        {
            var t = Input.GetTouch(n); if (Input.touchCount > 1 && t.fingerId != fid) continue;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) return false;
            p = t.position; return true;
        }
        if (Input.touchCount == 0 && Input.GetMouseButton(0)) { p = Input.mousePosition; return true; }
        return false;
    }
    void Update()
    {
        if (t0 < 0) return;
        if (!Where(out var p) || (p - p0).magnitude > Slop) { t0 = -1; return; }
        if (Time.unscaledTime - t0 >= secs) { t0 = -1; Used = true; onHold?.Invoke(); }
    }
    void OnDisable() { t0 = -1; }
}
