using System;
using UnityEngine;
using UnityEngine.EventSystems;

/* Hold to confirm (Dec 2026, HudCraft.cs item 2): the button fills from the left while it's held; held to the end it pops and fires.
   Let go early and the fill drains back (a quick tap calls onTap, which says to hold). Moving the finger more than ~6 mm cancels, so
   the home screen still scrolls over it. Followed in Update like HoldPress, without taking drag events.
   The progress bar (Cam, Dec 22 2026: hard to tell the hold had started): a solid bar along the button's foot appears the moment it's
   pressed and runs across at an even pace to the end, and the label reads "Keep holding…" while it's held. */
public class HoldFill : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    // the click that follows the finger lifting stops here: unhandled, it went on to the tile under the button (End on a round's tile then opened the round)
    public void OnPointerClick(PointerEventData e) { }
    public float secs = .9f, fullW, barW; public RectTransform fill, target, bar; public UnityEngine.UI.Image track; public UnityEngine.UI.Text label; public string text, holdText = "Keep holding…"; public Action onDone, onTap;
    // (Cam, Dec 23 2026: the finger hides the End button's own fill) a bar across the whole tile the button sits on, and the tile's line saying what's happening
    public RectTransform wide; public float wideW; public UnityEngine.UI.Text wideLabel; public string wideText, wideHold;
    float t = -1, prog, popT = -1; Vector2 p0; int fid = -1; bool fired;
    static float Slop => (Screen.dpi > 0 ? Screen.dpi : 160) * .24f;
    public void OnPointerDown(PointerEventData e) { if (fired) return; t = 0; p0 = e.position; fid = e.pointerId; Hud.NoteTap(e.position); }
    public void OnPointerUp(PointerEventData e)
    {
        if (t >= 0 && !fired && t < .25f) onTap?.Invoke();
        t = -1;
    }
    bool Where(out Vector2 p)
    {
        p = default;
        for (int n = 0; n < Input.touchCount; n++)
        {
            var tc = Input.GetTouch(n); if (Input.touchCount > 1 && tc.fingerId != fid) continue;
            if (tc.phase == TouchPhase.Ended || tc.phase == TouchPhase.Canceled) return false;
            p = tc.position; return true;
        }
        if (Input.touchCount == 0 && Input.GetMouseButton(0)) { p = Input.mousePosition; return true; }
        return false;
    }
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (t >= 0)
        {
            if (!Where(out var p) || (p - p0).magnitude > Slop) t = -1;
            else { t += dt; prog = Mathf.Clamp01(t / secs); if (prog >= 1 && !fired) { fired = true; t = -1; popT = 0; } }
        }
        else if (!fired && prog > 0) prog = Mathf.Max(0, prog - dt * 2.5f);
        float e = 1 - Mathf.Pow(1 - prog, 2);
        if (fill) fill.sizeDelta = new Vector2(fullW * e, fill.sizeDelta.y);
        // the bar: shown from the first frame of the hold (and while it drains), linear so it reads as time left
        bool showBar = t >= 0 || prog > 0 || fired;
        if (track && track.gameObject.activeSelf != showBar) track.gameObject.SetActive(showBar);
        if (wide) wide.sizeDelta = new Vector2(Mathf.Max(0, wideW * prog), wide.sizeDelta.y);
        if (wideLabel && wideText != null) { var w2 = fired ? "Ending round…" : (t >= 0 ? wideHold : wideText); if (wideLabel.text != w2) wideLabel.text = w2; }
        if (bar) bar.sizeDelta = new Vector2(Mathf.Max(0, barW * prog), bar.sizeDelta.y);
        if (label && text != null) { var want = t >= 0 && !fired ? holdText : text; if (label.text != want) label.text = want; }
        if (popT >= 0)
        {
            popT += dt; float u = Mathf.Clamp01(popT / .22f), s = 1 + .07f * Mathf.Sin(Mathf.PI * u);
            if (target) target.localScale = new Vector3(s, s, 1);
            if (u >= 1) { popT = -1; if (target) target.localScale = Vector3.one; onDone?.Invoke(); }
        }
    }
    void OnDisable() { t = -1; }
}
