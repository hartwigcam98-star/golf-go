using System;
using UnityEngine;
using UnityEngine.UI;

/* The mini-map (Dec 31 2026, app only): a small picture of what's left of the hole, under the hole plate. The ball is at the foot and
   the green at the top, with the aim line, the landing ring, the flag and the ball drawn over it. A tap opens the full map.
   MiniMap.cs paints the picture and says when it shows. */
public partial class Hud
{
    public const float MiniW = 78, MiniH = 156;
    RectTransform mini, miniLine, miniRing, miniFlag, miniBall; RawImage miniPic; Image miniBorder; bool miniShown;
    void BuildMini()
    {
        mini = At(RT("Mini", root), 12, STop + 10 + 67 + 11, MiniW, MiniH);
        var sh = Box(mini, "Shade", 12, new Color(0, 0, 0, .28f)); At(sh.rectTransform, 0, 3, MiniW, MiniH);
        miniPic = Pic(mini, "Map", null); At(miniPic.rectTransform, 0, 0, MiniW, MiniH);
        Press(miniPic, () => onMap?.Invoke());
        var ln = Box(mini, "Line", 0, A(Color.white, .95f)); miniLine = ln.rectTransform; miniLine.anchorMin = miniLine.anchorMax = new Vector2(0, 1); miniLine.pivot = new Vector2(.5f, 0);
        var rg = Pic(mini, "Ring", Tex(12, 12, (x, y) => { float d = Mathf.Sqrt((x - 6) * (x - 6) + (y - 6) * (y - 6)); return A(Sun, Cov(d - 5.5f) * (1 - Cov(d - 3.3f))); })); miniRing = Mid(rg.rectTransform, 12);
        // the flag: the pole's foot is the pin
        var pole = new[] { new Vector2(2, 1), new Vector2(8, 3.4f), new Vector2(2, 6) };
        var fl = Pic(mini, "Flag", Tex(9, 11, (x, y) => Over(Over(Color.clear, Coral, Cov(SdPoly(x, y, pole))), Color.white, Cov(SdSeg(x, y, 1.6f, 1, 1.6f, 10.2f) - .7f))));
        miniFlag = fl.rectTransform; miniFlag.anchorMin = miniFlag.anchorMax = new Vector2(0, 1); miniFlag.pivot = new Vector2(1.6f / 9, 0); miniFlag.sizeDelta = new Vector2(9, 11);
        var bl = Pic(mini, "Ball", Tex(8, 8, (x, y) => { float d = Mathf.Sqrt((x - 4) * (x - 4) + (y - 4) * (y - 4)); return Over(Over(Color.clear, Ink, Cov(d - 3.8f)), Color.white, Cov(d - 2.8f)); })); miniBall = Mid(bl.rectTransform, 8);
        miniBorder = Box(mini, "Rim", 12, Color.clear, 2, Panel); At(miniBorder.rectTransform, 0, 0, MiniW, MiniH);
        mini.gameObject.SetActive(false);
    }
    static RectTransform Mid(RectTransform r, float d) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(d, d); return r; }
    // tap: whether it takes touches (not while the meter runs: a tap anywhere sets the power then, the map included)
    public void SetMini(bool shown, bool tap)
    {
        if (miniShown != shown) { miniShown = shown; mini.gameObject.SetActive(shown); fpsT.rectTransform.anchoredPosition = new Vector2(shown ? 12 + MiniW + 8 : 14, fpsT.rectTransform.anchoredPosition.y); }
        if (miniPic.raycastTarget != tap) miniPic.raycastTarget = tap;
    }
    public void MiniPic(Texture2D t) { miniPic.texture = t; }
    // everything in the map's own points: x right, y down from its top-left; aimed = the line and ring show
    public void MiniMarks(Vector2 from, Vector2 land, Vector2 pin, Vector2 ball, bool aimed)
    {
        miniFlag.anchoredPosition = new Vector2(pin.x, -pin.y);
        bool In(Vector2 p, float m) => p.x >= m && p.y >= m && p.x <= MiniW - m && p.y <= MiniH - m;
        bool bs = In(ball, 4); if (miniBall.gameObject.activeSelf != bs) miniBall.gameObject.SetActive(bs); miniBall.anchoredPosition = new Vector2(ball.x, -ball.y);
        var d = land - from; float len = d.magnitude, k = 1;   // (a line that runs off the map stops at its edge)
        if (d.x > .01f) k = Mathf.Min(k, (MiniW - 3 - from.x) / d.x); else if (d.x < -.01f) k = Mathf.Min(k, (3 - from.x) / d.x);
        if (d.y > .01f) k = Mathf.Min(k, (MiniH - 3 - from.y) / d.y); else if (d.y < -.01f) k = Mathf.Min(k, (3 - from.y) / d.y);
        bool rs = aimed && In(land, 6), ls = aimed && len > 8; float L = Mathf.Max(0, k * len - (rs ? 5 : 0));
        if (miniRing.gameObject.activeSelf != rs) miniRing.gameObject.SetActive(rs); if (miniLine.gameObject.activeSelf != ls) miniLine.gameObject.SetActive(ls);
        miniRing.anchoredPosition = new Vector2(land.x, -land.y);
        miniLine.anchoredPosition = new Vector2(from.x, -from.y); miniLine.sizeDelta = new Vector2(1.5f, L); miniLine.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);
    }
}
