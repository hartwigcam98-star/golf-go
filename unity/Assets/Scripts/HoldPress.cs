using System;
using UnityEngine;
using UnityEngine.EventSystems;

/* A press held for a while (the web's owner-only hold on the Daily round button, home-screen.js): fires once after `secs` if the
   finger stays put; a drag (the home screen scrolling), lifting or leaving cancels it. `Used` tells the button's tap to stand down. */
public class HoldPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IDragHandler
{
    public float secs = 2.5f; public Action onHold; public bool Used;
    float t0 = -1; Vector2 p0;
    public void OnPointerDown(PointerEventData e) { t0 = Time.unscaledTime; p0 = e.position; Used = false; }
    public void OnPointerUp(PointerEventData e) { t0 = -1; }
    public void OnPointerExit(PointerEventData e) { t0 = -1; }
    public void OnDrag(PointerEventData e) { if ((e.position - p0).magnitude > 12) t0 = -1; ExecuteEvents.ExecuteHierarchy(transform.parent ? transform.parent.gameObject : gameObject, e, ExecuteEvents.dragHandler); }
    void Update() { if (t0 >= 0 && Time.unscaledTime - t0 >= secs) { t0 = -1; Used = true; onHold?.Invoke(); } }
}
