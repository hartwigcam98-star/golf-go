using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The upgraded cartoon look (Dec 20 2026, Cam picked it from the design canvas "Golf Go: new look"; the in-round HUD stays as it is).
   Every menu card and button outside the HUD is restyled in one pass after it's built (Restyle), so the many screens that build
   their own "Primary" / "Ghost" / "Card" boxes all get it:
   - Primary: a candy button: sun-yellow gradient, a white highlight along the top, a 2.5 px ink outline, ink words, a 5 px ink lip.
   - Ghost: a paper button: cream with the same outline and lip.
   - Card: cream paper with a 3 px ink outline (the 8 px drop stays).
   Tokens: corners 12 chips / 16 buttons / 24 cards; drops 3 / 5 / 8. Plus the hole medallion, icon badges and the home tab bar. */
public partial class Hud
{
    static readonly Color CandyTop = Hex("#ffe07a"), CandyMid = Hex("#ffc93c"), CandyBot = Hex("#f5b21f");
    readonly Dictionary<string, Sprite> lookSprites = new Dictionary<string, Sprite>();
    Sprite CandySprite(float w, float h, float r)
    {
        string key = "candy/" + Mathf.Round(w) + "x" + Mathf.Round(h) + "/" + r; if (lookSprites.TryGetValue(key, out var s)) return s;
        var t = Tex(w, h, (x, y) =>
        {
            float d = SdBox(x, y, w / 2, h / 2, w / 2, h / 2, r), v = Mathf.Clamp01(y / h);
            Color fill = v < .55f ? Color.Lerp(CandyTop, CandyMid, v / .55f) : Color.Lerp(CandyMid, CandyBot, (v - .55f) / .45f);
            var c = Over(Color.clear, fill, Cov(d));
            float hl = Cov(d + 2.5f) * (1 - Cov(d + 5f)) * (y < h * .45f ? 1 : 0);   // the white highlight inside the top edge
            if (hl > 0) c = Over(c, new Color(1, 1, 1, .7f), hl);
            float ob = Cov(d) * (1 - Cov(d + 2.5f)); if (ob > 0) c = Over(c, PInk, ob);
            return c;
        });
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100); lookSprites[key] = s; return s;
    }
    readonly HashSet<Transform> restyled = new HashSet<Transform>();
    // restyles the buttons and cards under root once (a screen's root, built by one of the Show… calls)
    void Restyle(Transform root)
    {
        if (root == null || restyled.Contains(root)) return; restyled.Add(root);
        var imgs = root.GetComponentsInChildren<Image>(true);
        foreach (var im in imgs)
        {
            if (im == null) continue; var rt = im.rectTransform; string n = im.gameObject.name;
            if (n == "Primary" && (im.color == PInk || im.color == Ink))
            {
                float w = rt.sizeDelta.x, h = rt.sizeDelta.y; if (w < 8 || h < 8) continue;
                im.sprite = CandySprite(w, h, 16); im.type = Image.Type.Simple; im.color = Color.white;
                foreach (var t in im.GetComponentsInChildren<Text>(true)) if (t.color == Sun) t.color = PInk;
                Lip(im, 5, 16);
            }
            else if (n == "Ghost" && im.color == Color.white && im.sprite != null)
            {
                im.sprite = Round(16, 2, PInk, PaperC); im.type = Image.Type.Sliced;
                Lip(im, 3, 16);   // (Dec 21 tweak: paper buttons a step lighter than the candy ones: 2 px edge, 3 px lip)
            }
            else if (n == "Card" && (im.color == PaperC || im.color == Color.white))
            {
                im.sprite = Round(24, 3, PInk, PaperC); im.type = Image.Type.Sliced; im.color = Color.white;
            }
        }
    }
    // the button's lip: an ink copy behind it, dy lower; an old shadow sitting right behind it is reused
    void Lip(Image b, float dy, float r)
    {
        var rt = b.rectTransform; var p = rt.parent; int i = rt.GetSiblingIndex();
        Image old = null;
        if (i > 0) { var prev = p.GetChild(i - 1); if (prev.name == "Shadow" || prev.name.EndsWith("Drop") || prev.name == "Lip") old = prev.GetComponent<Image>(); }
        if (old == null) { old = Box(p, "Lip", r, PInk); old.rectTransform.SetSiblingIndex(i); }
        var o = old.rectTransform; o.anchorMin = rt.anchorMin; o.anchorMax = rt.anchorMax; o.pivot = rt.pivot; o.sizeDelta = rt.sizeDelta;
        o.anchoredPosition = rt.anchoredPosition + new Vector2(0, -dy); old.sprite = Round(r, 0, default, Color.white); old.type = Image.Type.Sliced; old.color = PInk;
        old.raycastTarget = false;
    }
    // catches every screen root the frame it appears (the HUD itself is never one of these)
    void LookTick()
    {
        if (paper) Restyle(paper); if (home) Restyle(home); if (load) Restyle(load); if (sheet) Restyle(sheet);
        if (restyled.Count > 200) restyled.RemoveWhere(t => t == null);
    }

    // ---------- the hole medallion (the hole intro) ----------
    void Medal(Transform ct, float cx, float cy, float d, int n)
    {
        var lip = Box(ct, "MedalLip", d / 2, PInk); At(lip.rectTransform, cx - d / 2, cy - d / 2 + 5, d, d);
        var m = Pic(ct, "Medal", MedalTex(d)); At(m.rectTransform, cx - d / 2, cy - d / 2, d, d);
        var l = Txt(m.transform, "L", fBold, 12, PInk, TextAnchor.MiddleCenter); At(l.rectTransform, 0, d * .17f, d, 14); l.text = "HOLE";
        var v = Txt(m.transform, "N", fDisp, Mathf.RoundToInt(d * .48f), PInk, TextAnchor.MiddleCenter); At(v.rectTransform, 0, d * .3f, d, d * .56f); v.text = n.ToString();
    }
    readonly Dictionary<float, Texture2D> medalTex = new Dictionary<float, Texture2D>();
    Texture2D MedalTex(float d)
    {
        if (medalTex.TryGetValue(d, out var t)) return t;
        float r = d / 2;
        t = Tex(d, d, (x, y) =>
        {
            float dx = x - r, dy = y - r, dist = Mathf.Sqrt(dx * dx + dy * dy), sd = dist - r;
            float g = Mathf.Clamp01(Mathf.Sqrt((x - r * .8f) * (x - r * .8f) + (y - r * .6f) * (y - r * .6f)) / (r * 1.4f));
            var fill = g < .6f ? Color.Lerp(CandyTop, CandyMid, g / .6f) : Color.Lerp(CandyMid, Hex("#f0a818"), (g - .6f) / .4f);
            var c = Over(Color.clear, fill, Cov(sd));
            float ob = Cov(sd) * (1 - Cov(sd + 3)); if (ob > 0) c = Over(c, PInk, ob);
            return c;
        });
        medalTex[d] = t; return t;
    }

    // ---------- icon badges (the pause tiles, the Me tab's rows) ----------
    static readonly Color BMint = Hex("#8ee6a8"), BSun = Hex("#ffc93c"), BSky = Hex("#6cc8ff"), BCoral = Hex("#ff9a78"), BSand = Hex("#e3dccb");
    readonly Dictionary<string, Texture2D> glyphs = new Dictionary<string, Texture2D>();
    // chunky outlined glyphs in a 24-unit square, ink, 2.6 strokes
    Texture2D Glyph(string id)
    {
        if (glyphs.TryGetValue(id, out var t)) return t;
        Func<float, float, float> f;   // signed distance to the stroke's centre line
        float Ring(float x, float y, float cx, float cy, float r) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
        float RBox(float x, float y, float cx, float cy, float hw, float hh, float rr) => Mathf.Abs(SdBox(x, y, cx, cy, hw, hh, rr));
        switch (id)
        {
            case "card": f = (x, y) => Mathf.Min(RBox(x, y, 12, 12, 7, 9, 2), Mathf.Min(SdSeg(x, y, 9, 8, 15, 8), Mathf.Min(SdSeg(x, y, 9, 12, 15, 12), SdSeg(x, y, 9, 16, 12, 16)))); break;
            case "settings": f = (x, y) => Mathf.Min(Mathf.Min(SdSeg(x, y, 4, 7, 12.5f, 7), SdSeg(x, y, 17.5f, 7, 20, 7)), Mathf.Min(Mathf.Min(SdSeg(x, y, 4, 17, 6.5f, 17), SdSeg(x, y, 11.5f, 17, 20, 17)), Mathf.Min(Ring(x, y, 15, 7, 2.3f), Ring(x, y, 9, 17, 2.3f)))); break;
            case "golfer": f = (x, y) => Mathf.Min(Ring(x, y, 12, 8, 4), y > 14 ? Ring(x, y, 12, 24, 8) : 99); break;
            case "bag": f = (x, y) => Mathf.Min(RBox(x, y, 12, 14, 6, 7, 2.5f), Mathf.Min(SdSeg(x, y, 9, 7, 7, 2), SdSeg(x, y, 15, 7, 17, 2))); break;
            case "help": f = (x, y) => Mathf.Min(Ring(x, y, 12, 12, 9), Mathf.Min(y < 12.5f ? Ring(x, y, 12, 9.5f, 2.6f) : 99, Mathf.Min(SdSeg(x, y, 12, 12.1f, 12, 14), SdSeg(x, y, 12, 17.4f, 12, 17.6f)))); break;
            case "feedback": f = (x, y) => Mathf.Min(RBox(x, y, 12, 10.5f, 8, 5.5f, 1.5f), SdSeg(x, y, 8, 16, 5, 20)); break;
            case "news": f = (x, y) => Mathf.Min(RBox(x, y, 12, 12, 8, 8, 2), Mathf.Min(SdSeg(x, y, 8, 9, 16, 9), Mathf.Min(SdSeg(x, y, 8, 13, 16, 13), SdSeg(x, y, 8, 17, 13, 17)))); break;
            case "saved": f = (x, y) => Mathf.Min(SdSeg(x, y, 6, 3, 18, 3), Mathf.Min(SdSeg(x, y, 6, 3, 6, 21), Mathf.Min(SdSeg(x, y, 18, 3, 18, 21), Mathf.Min(SdSeg(x, y, 6, 21, 12, 16), SdSeg(x, y, 18, 21, 12, 16))))); break;
            case "records": f = (x, y) => Mathf.Min(RBox(x, y, 12, 9, 5, 5, 3), Mathf.Min(SdSeg(x, y, 12, 14, 12, 18), SdSeg(x, y, 8, 20, 16, 20))); break;
            case "stats": f = (x, y) => Mathf.Min(SdSeg(x, y, 5, 20, 5, 14), Mathf.Min(SdSeg(x, y, 12, 20, 12, 9), SdSeg(x, y, 19, 20, 19, 4))); break;
            case "holes": f = (x, y) => Mathf.Min(SdSeg(x, y, 8, 21, 8, 3), Mathf.Min(SdSeg(x, y, 8, 3, 18, 7), SdSeg(x, y, 18, 7, 8, 11))); break;
            default: f = (x, y) => Ring(x, y, 12, 12, 8); break;
        }
        t = Tex(24, 24, (x, y) => A(PInk, Cov(f(x, y) - 1.3f)));
        glyphs[id] = t; return t;
    }
    static Color BadgeColor(string id) => id == "card" || id == "records" || id == "stats" ? BMint : id == "settings" || id == "saved" ? BSun : id == "golfer" || id == "news" ? BSky : id == "help" || id == "holes" ? BCoral : BSand;
    // a coloured badge with its glyph, w square
    void Badge(Transform p, float x, float y, float w, string id)
    {
        var b = Box(p, "Badge", 12, BadgeColor(id), 2, PInk); b.sprite = Round(12, 2, PInk, BadgeColor(id)); b.color = Color.white; At(b.rectTransform, x, y, w, w);
        var g = Pic(b.transform, "G", Glyph(id)); At(g.rectTransform, w * .2f, w * .2f, w * .6f, w * .6f);
    }

    // ---------- the home screen's header: the flag and the name, search, your golfer ----------
    void HomeHeader(Transform home, float cw, float y, HomeData d)
    {
        float x = (W - cw) / 2;
        var flag = Pic(home, "Flag", FlagMark()); At(flag.rectTransform, x + 2, y + 6, 32, 32);
        var wm = Txt(home, "Wordmark", fDisp, 30, Sun); At(wm.rectTransform, x + 36, y, 180, 44); wm.text = "Golf Go";
        var sh = wm.gameObject.AddComponent<Shadow>(); sh.effectColor = Hex("#050e16"); sh.effectDistance = new Vector2(0, -3 * K);
        var ol = wm.gameObject.AddComponent<Outline>(); ol.effectColor = Hex("#050e16"); ol.effectDistance = new Vector2(1.2f * K, -1.2f * K);
        // your golfer: a paper chip
        var gl = Txt(home, "GN", fBold, 16, PInk); gl.text = d.golferName ?? ""; float gw = Mathf.Min(150, Mathf.Ceil(gl.preferredWidth) + 54);
        float gx = x + cw - gw;
        var glp = Box(home, "Lip", 16, PInk); At(glp.rectTransform, gx, y + 5, gw, 44);
        var gb = Box(home, "Golfer", 16, PaperC, 2.5f, PInk); gb.sprite = Round(16, 2.5f, PInk, PaperC); At(gb.rectTransform, gx, y, gw, 44); Tap(gb, "golfer");
        if (d.golferPic) { var gp = Pic(gb.transform, "Pic", (Texture2D)d.golferPic); At(gp.rectTransform, 5, 5, 34, 34); }
        gl.transform.SetParent(gb.transform, false); At(gl.rectTransform, 44, 0, gw - 50, 44); FitText(gl, gw - 52);
        // search: opens the Courses tab with the field open (HudCraft 8)
        float sx = gx - 54;
        var slp = Box(home, "Lip", 16, PInk); At(slp.rectTransform, sx, y + 5, 44, 44);
        var sb = Box(home, "SearchBtn", 16, PaperC, 2.5f, PInk); sb.sprite = Round(16, 2.5f, PInk, PaperC); At(sb.rectTransform, sx, y, 44, 44); Tap(sb, "search:open");
        var ln = Pic(sb.transform, "Lens", Lens()); At(ln.rectTransform, 11, 11, 22, 22);
    }
    Texture2D flagMark;
    Texture2D FlagMark() => flagMark ? flagMark : flagMark = Tex(32, 32, (x, y) =>
    {
        var c = Color.clear; var pts = new[] { new Vector2(10, 4), new Vector2(26, 10), new Vector2(10, 16) };
        c = Over(c, Cream, Cov(SdSeg(x, y, 8, 4, 8, 29) - 1.8f));
        float fl = SdPoly(x, y, pts); c = Over(c, Hex("#050e16"), Cov(fl - 1.4f)); c = Over(c, Coral, Cov(fl + .4f));
        float ball = Mathf.Sqrt((x - 21) * (x - 21) + (y - 25) * (y - 25)) - 4; c = Over(c, Hex("#050e16"), Cov(ball - 1.2f)); c = Over(c, Cream, Cov(ball + .3f));
        return c;
    });

    // ---------- the home screen's tab bar (Play · Daily · Clubhouse · Courses · Me) ----------
    float TabBar(Transform home, float cw, float y, string tab)
    {
        float h = 72, x = (W - cw) / 2;
        var bar = Box(home, "TabBar", 22, PInk, 3, Hex("#050e16")); bar.sprite = Round(22, 3, Hex("#050e16"), PInk); bar.color = Color.white; At(bar.rectTransform, x, y, cw, h); bar.raycastTarget = true;
        string[] ids = { "play", "daily", "club", "courses", "me" }, names = { "Play", "Daily", "Clubhouse", "Courses", "Me" };
        float tw = (cw - 6) / 5;
        for (int i = 0; i < 5; i++)
        {
            bool on = tab == ids[i]; var hit = Box(bar.transform, "Tab", 0, Color.clear); At(hit.rectTransform, 3 + i * tw, 0, tw, h); Tap(hit, "tab:" + ids[i]);
            if (on) { var pill = Box(hit.transform, "On", 12, Sun, 2, Hex("#050e16")); pill.sprite = Round(12, 2, Hex("#050e16"), Sun); pill.color = Color.white; At(pill.rectTransform, tw / 2 - 23, 8, 46, 34); }
            var g = Pic(hit.transform, "G", TabGlyph(ids[i], on)); At(g.rectTransform, tw / 2 - 12, 13, 24, 24);
            var t = Txt(hit.transform, "T", fDisp, 14, on ? Sun : A(Cream, .82f), TextAnchor.MiddleCenter); At(t.rectTransform, 0, 44, tw, 20); t.text = names[i]; FitText(t, tw - 2);
        }
        return h;
    }
    Texture2D TabGlyph(string id, bool on)
    {
        string key = "tab-" + id + (on ? "-on" : ""); if (glyphs.TryGetValue(key, out var t)) return t;
        Color c = on ? PInk : Cream;
        float Ring(float x, float y, float cx, float cy, float r) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
        Func<float, float, float> f = id == "play" ? (x, y) => Mathf.Min(SdSeg(x, y, 7, 21, 7, 3), Mathf.Min(SdSeg(x, y, 7, 3, 18, 7), SdSeg(x, y, 18, 7, 7, 11)))
            : id == "daily" ? (x, y) => Mathf.Min(Mathf.Abs(SdBox(x, y, 12, 12.5f, 8, 7.5f, 3)), Mathf.Min(SdSeg(x, y, 4, 10, 20, 10), Mathf.Min(SdSeg(x, y, 9, 3, 9, 7), SdSeg(x, y, 15, 3, 15, 7))))
            : id == "club" ? (x, y) => Mathf.Min(Mathf.Min(SdSeg(x, y, 3, 11.5f, 12, 4), SdSeg(x, y, 12, 4, 21, 11.5f)), Mathf.Min(Mathf.Min(SdSeg(x, y, 5.5f, 11, 5.5f, 20), SdSeg(x, y, 18.5f, 11, 18.5f, 20)), Mathf.Min(SdSeg(x, y, 5.5f, 20, 18.5f, 20), Mathf.Min(SdSeg(x, y, 10, 20, 10, 14.5f), Mathf.Min(SdSeg(x, y, 10, 14.5f, 14, 14.5f), SdSeg(x, y, 14, 14.5f, 14, 20))))))
            : id == "courses" ? (x, y) => Mathf.Min(Ring(x, y, 12, 10, 6), Ring(x, y, 12, 10, 2.2f))
            : (Func<float, float, float>)((x, y) => Mathf.Min(Ring(x, y, 12, 8, 4), y > 14 ? Ring(x, y, 12, 24, 8) : 99));
        bool flag = id == "play";
        var pts = new[] { new Vector2(7, 3), new Vector2(18, 7), new Vector2(7, 11) };
        t = Tex(24, 24, (x, y) =>
        {
            var col = Color.clear;
            if (flag && on) col = Over(col, Coral, Cov(SdPoly(x, y, pts)));
            if (id == "courses" && y > 14) { float v = Mathf.Abs(x - 12) - (21 - y) * .55f; col = Over(col, c, Cov(Mathf.Abs(v) - 1.2f) * (y < 21.5f ? 1 : 0)); }
            return Over(col, c, Cov(f(x, y) - 1.2f));
        });
        glyphs[key] = t; return t;
    }
}
