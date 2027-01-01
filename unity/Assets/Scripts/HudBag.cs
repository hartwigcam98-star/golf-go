using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The bag screen (Jan 1 2027, Cam: closer to PGA 2K's, no upgrades and nothing to unlock): a whole screen with three tabs.
   - Bag: the 3D bag (BagStage's picture), the clubs in a strip, and under them the gear: tap a club to turn it over, pick one of its
     models to see what it gains and gives up against the one in the bag, and Use it.
   - Yardages: every club's carry and total, with the gap to the next.
   - Clubs: which 14 are in the bag.
   Drawn whole from a BagView on each change (as the other cards are); BagScreen.cs fills it and answers its taps. */
public partial class Hud
{
    public class BagView
    {
        public string tab = "bag"; public Action<string> ev; public Action<Vector2> drag; public Action dragEnd; public Texture pic; public string hint;
        public List<(string id, string l, string s, bool on)> strip = new List<(string, string, string, bool)>(); public float stripX, listY;
        public List<(string slot, string name, string model)> gear;                       // the whole bag: the five slots
        public string title, sub, big, bigSub, note, use;                                 // one club
        public (string id, string name, bool on, bool mine)[] models; public List<(string n, float f, float mark, int dir, string v)> stats;
        public List<(string l, float carry, float total, string c, string t, string gap, bool warn)> yards; public string yardNote;
        public string editHead, editNote; public bool editWarn; public List<(string h, List<BagItem> items)> groups;
    }
    public static readonly Color BagSky = Hex("#2f86c4"); static readonly Color BagGood = Hex("#187a45"), BagBad = Hex("#c43d1d"), BagTrack = Hex("#e9dcb6");
    RectTransform bagRoot;
    public bool BagUp => bagRoot != null && paper == bagRoot;
    float BagTop => STop + 6 + 44 + 8;
    public float BagStageTop => BagTop;
    float BagBottom => Screen.safeArea.yMin / K;
    // the 3D picture's height: what's left over the strip and the panel, which needs 352
    public float BagStageH { get { float av = Hh - BagTop; return Mathf.Clamp(av - 64 - 340 - BagBottom, 165, av * .48f); } }

    public void ShowBagScreen(BagView d)
    {
        HideChoice(); HidePaper();
        var bg = Box(root, "BagScreen", 0, BagSky); bg.sprite = null; bg.raycastTarget = true; paper = bagRoot = At(bg.rectTransform, 0, 0, W, Hh); paperT = -1; paperFrom = null;
        float y = STop + 6, pad = 12;
        // back, the title, the tabs
        var bk = Box(paper, "Back", 14, Color.white, 2.5f, PInk); bk.sprite = Round(14, 2.5f, PInk, PaperC); At(bk.rectTransform, pad, y, 44, 44); Press(bk, () => d.ev("back"));
        var bt = Txt(bk.transform, "T", fBody, 30, PInk, TextAnchor.MiddleCenter); bt.text = "‹"; At(bt.rectTransform, 0, -3, 44, 44);
        var tabs = new[] { ("bag", "Bag", 52f), ("yards", "Yardages", 84f), ("edit", "Clubs", 62f) }; float sw = 6; foreach (var t in tabs) sw += t.Item3;
        var seg = Box(paper, "Seg", 14, PInk); At(seg.rectTransform, W - pad - sw, y, sw, 44); float sx = 3;
        foreach (var (id, nm, tw) in tabs)
        {
            bool on = d.tab == id; var b = Box(seg.transform, "Tab", 11, on ? Sun : Color.clear); At(b.rectTransform, sx, 3, tw, 38); sx += tw; string e = "tab:" + id; if (!on) Press(b, () => d.ev(e));
            var t = Txt(b.transform, "T", fBold, 16, on ? PInk : Cream, TextAnchor.MiddleCenter); t.text = nm; At(t.rectTransform, 0, 0, tw, 38);
        }
        float hw = W - pad - sw - 8 - (pad + 52); var h1 = Txt(paper, "H1", fDisp, 26, Color.white); h1.text = "Your bag"; At(h1.rectTransform, pad + 52, y, hw, 44); FitText(h1, hw); var hs = h1.gameObject.AddComponent<Shadow>(); hs.effectColor = PInk; hs.effectDistance = new Vector2(0, -2);
        y = BagTop;
        if (d.tab == "bag") BagTab(d, y); else if (d.tab == "yards") YardTab(d, y); else EditTab(d, y);
        Restyle(paper);
    }
    // the cream panel to the foot of the screen; returns its inside
    Transform BagPanel(float y)
    {
        var p = Box(paper, "Panel", 24, Color.white, 3, PInk); p.sprite = Round(24, 3, PInk, PaperC); p.raycastTarget = true; At(p.rectTransform, 0, y, W, Hh - y + 30); return p.transform;
    }
    RectTransform BagScroll(Transform p, float y, float h, BagView d, out Action<float> end)
    {
        var view = Box(p, "View", 0, Color.clear); At(view.rectTransform, 3, y, W - 6, h); view.raycastTarget = true; view.gameObject.AddComponent<RectMask2D>();
        var ct = RT("Rows", view.transform); var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = ct; sr.viewport = view.rectTransform; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.decelerationRate = .12f;
        end = len => { At(ct, 0, 0, W - 6, len); if (d.listY > 0) ct.anchoredPosition = new Vector2(0, Mathf.Min(d.listY, Mathf.Max(0, len - h))); sr.onValueChanged.AddListener(_ => d.listY = ct.anchoredPosition.y); };
        return ct;
    }

    void BagTab(BagView d, float y)
    {
        float sh = BagStageH, sb = BagBottom; bool club = d.title != null;
        var pic = RT("Stage", paper).gameObject.AddComponent<RawImage>(); pic.texture = d.pic; At(pic.rectTransform, 0, y, W, sh); pic.raycastTarget = true;
        var dh = pic.gameObject.AddComponent<DragHandler>(); dh.onMove = d.drag; dh.onEnd = d.dragEnd;
        if (club)
        {
            var b = Box(paper, "Whole", 14, Color.white, 2.5f, PInk); b.sprite = Round(14, 2.5f, PInk, PaperC); At(b.rectTransform, 12, y, 104, 40); Lip(b, 3, 14); Press(b, () => d.ev("whole"));
            var t = Txt(b.transform, "T", fBold, 16, PInk, TextAnchor.MiddleCenter); t.text = "Whole bag"; At(t.rectTransform, 0, 0, 104, 40);
        }
        else if (!string.IsNullOrEmpty(d.hint))
        {
            var t = Txt(paper, "Hint", fBold, 14, Cream, TextAnchor.MiddleCenter); t.text = d.hint; float w = t.preferredWidth + 24; var b = Box(paper, "HintBg", 10, PInk); At(b.rectTransform, (W - w) / 2, y + sh - 32, w, 26); At(t.rectTransform, (W - w) / 2, y + sh - 32, w, 26); t.transform.SetAsLastSibling();
        }
        y += sh;
        // the strip: every club with its carry, then the ball
        var view = Box(paper, "Strip", 0, Color.clear); At(view.rectTransform, 0, y, W, 64); view.raycastTarget = true; view.gameObject.AddComponent<RectMask2D>();
        var ct = RT("Row", view.transform); var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = ct; sr.viewport = view.rectTransform; sr.horizontal = true; sr.vertical = false; sr.decelerationRate = .12f;
        float x = 12, cw = 54; foreach (var q in d.strip)
        {
            var b = Box(ct, "Chip", 13, Color.white, 2.5f, PInk); b.sprite = Round(13, 2.5f, PInk, q.on ? PInk : PaperC); At(b.rectTransform, x, 4, cw, 52); string e = "club:" + q.id; CardTap(b, () => d.ev(e));
            if (q.id == "ball") { var o = Box(b.transform, "Dot", 7, Color.white, 2, q.on ? Sun : PInk); At(o.rectTransform, cw / 2 - 7, 11, 14, 14); }
            else { var a = Txt(b.transform, "L", fDisp, 19, q.on ? Sun : PInk, TextAnchor.MiddleCenter); a.text = q.l; At(a.rectTransform, 0, 6, cw, 24); }
            var s = Txt(b.transform, "S", fBody, 13, q.on ? Cream : PMuted, TextAnchor.MiddleCenter); s.text = q.s; At(s.rectTransform, 0, 29, cw, 16); x += cw + 6;
        }
        float len = x + 6; At(ct, 0, 0, len, 64); ct.anchoredPosition = new Vector2(-Mathf.Clamp(d.stripX, 0, Mathf.Max(0, len - W)), 0); sr.onValueChanged.AddListener(_ => d.stripX = -ct.anchoredPosition.x);
        y += 64;
        var p = BagPanel(y); float ph = Hh - y - sb, px = 18, iw = W - 36;
        if (!club)
        {
            float rh = Mathf.Min(62, (ph - 20) / d.gear.Count), ry = 8;
            for (int i = 0; i < d.gear.Count; i++)
            {
                var g = d.gear[i]; var b = Box(p, "Gear", 8, Color.clear); At(b.rectTransform, px, ry, iw, rh); string e = "gear:" + g.slot; Press(b, () => d.ev(e));
                var a = Txt(b.transform, "N", fBody, 14, PMuted); a.text = g.name; At(a.rectTransform, 0, rh / 2 - 21, iw - 90, 18);
                var m = Txt(b.transform, "M", fDisp, 20, PInk); m.text = g.model; At(m.rectTransform, 0, rh / 2 - 4, iw - 90, 24);
                var c = Txt(b.transform, "C", fBold, 15, PInk, TextAnchor.MiddleRight); c.text = "Change  ›"; At(c.rectTransform, iw - 90, 0, 90, rh);
                if (i < d.gear.Count - 1) { var l = Box(p, "Line", 0, A(PInk, .12f)); At(l.rectTransform, px, ry + rh - 1, iw, 1.5f); }
                ry += rh;
            }
            return;
        }
        float yy = 14; var h = Txt(p, "H", fDisp, 26, PInk); h.text = d.title; At(h.rectTransform, px, yy, iw - 120, 28); FitText(h, iw - 120);
        var su = Txt(p, "Sub", fBody, 14, PMuted); su.text = d.sub; At(su.rectTransform, px, yy + 29, iw - 120, 17); FitText(su, iw - 120);
        if (d.big != null)
        {
            var n = Txt(p, "Big", fDisp, 30, PInk, TextAnchor.MiddleRight); n.text = d.big; At(n.rectTransform, px + iw - 120, yy - 2, 120, 32);
            var n2 = Txt(p, "BigS", fBody, 14, PMuted, TextAnchor.MiddleRight); n2.text = d.bigSub; At(n2.rectTransform, px + iw - 120, yy + 29, 120, 17);
        }
        yy += 54; float mw = (iw - 6 * (d.models.Length - 1)) / d.models.Length;
        for (int i = 0; i < d.models.Length; i++)
        {
            var m = d.models[i]; var b = Box(p, "Model", 12, Color.white, 2.5f, PInk); b.sprite = Round(12, 2.5f, PInk, m.on ? Sun : Color.white); At(b.rectTransform, px + i * (mw + 6), yy, mw, 48); string e = "model:" + m.id; if (!m.on) Press(b, () => d.ev(e));
            var t = Txt(b.transform, "T", fBold, 14, PInk, TextAnchor.MiddleCenter); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.lineSpacing = .9f; t.text = m.name; At(t.rectTransform, 4, m.mine ? 5 : 0, mw - 8, m.mine ? 24 : 48);
            if (m.mine) { FitText(t, mw - 8); var s = Txt(b.transform, "S", fBold, 12, BagGood, TextAnchor.MiddleCenter); s.text = "In bag"; At(s.rectTransform, 0, 27, mw, 14); }
        }
        yy += 48 + 10; float btn = d.use != null ? 62 : 22, sr2 = Mathf.Clamp((ph - yy - btn) / d.stats.Count, 20, 30), lw = 116, vw = 50, bw = iw - lw - vw;
        foreach (var s in d.stats)
        {
            var l = Txt(p, "L", fBody, 15, PInk); l.text = s.n; At(l.rectTransform, px, yy, lw - 6, sr2); FitText(l, lw - 6); float by = yy + (sr2 - 13) / 2;
            var tr = Box(p, "Track", 6.5f, BagTrack); At(tr.rectTransform, px + lw, by, bw, 13); var fl = Box(p, "Fill", 6.5f, s.dir > 0 ? Hex("#2aa866") : s.dir < 0 ? Hex("#ef6a48") : PInk); At(fl.rectTransform, px + lw, by, Mathf.Max(13, bw * s.f), 13);
            if (s.mark >= 0) { var mk = Box(p, "Mark", 2, Color.white, 1, PInk); At(mk.rectTransform, px + lw + bw * s.mark - 2.5f, by - 3, 5, 19); }
            if (s.v != null) { var v = Txt(p, "V", fBold, 15, s.dir > 0 ? BagGood : BagBad, TextAnchor.MiddleRight); v.text = s.v; At(v.rectTransform, px + iw - vw, yy, vw, sr2); }
            yy += sr2;
        }
        if (d.use != null)
        {
            var b = Box(p, "Primary", 16, PInk); At(b.rectTransform, px, ph - 58, iw, 48); Press(b, () => d.ev("use"));
            var t = Txt(b.transform, "T", fDisp, 20, Sun, TextAnchor.MiddleCenter); t.text = d.use; At(t.rectTransform, 0, 0, iw, 48);
        }
        else if (d.note != null) { var t = Txt(p, "Note", fBody, 13, PMuted, TextAnchor.MiddleCenter); t.text = d.note; At(t.rectTransform, px, Mathf.Min(yy + 2, ph - 20), iw, 18); FitText(t, iw); }
    }

    void YardTab(BagView d, float y)
    {
        var p = BagPanel(y); float ph = Hh - y, px = 15, iw = W - 36;
        var h = Txt(p, "H", fDisp, 24, PInk); h.text = "Carry and gaps"; At(h.rectTransform, 18, 14, iw, 28);
        void Hd(string s, float hx, float w, TextAnchor a) { var t = Txt(p, "Hd", fBody, 13, PMuted, a); t.text = s; At(t.rectTransform, hx, 46, w, 16); }
        Hd("Club", 18, 50, TextAnchor.MiddleLeft); Hd("Carry, then roll", 66, 120, TextAnchor.MiddleLeft); Hd("Carry", 18 + iw - 96, 46, TextAnchor.MiddleRight); Hd("Total", 18 + iw - 46, 46, TextAnchor.MiddleRight);
        var ct = BagScroll(p, 64, ph - 64, d, out var end); float yy = 2, bx = px + 48, bw = iw - 48 - 104, mx = 1; foreach (var q in d.yards) mx = Mathf.Max(mx, q.total);
        foreach (var q in d.yards)
        {
            var l = Txt(ct, "L", fDisp, 18, PInk); l.text = q.l; At(l.rectTransform, px, yy, 46, 24);
            var t = Box(ct, "Roll", 7, Hex("#9fd0ee")); At(t.rectTransform, bx, yy + 5, bw * q.total / mx, 14); var c = Box(ct, "Carry", 7, BagSky); At(c.rectTransform, bx, yy + 5, bw * q.carry / mx, 14);
            var a = Txt(ct, "C", fBold, 17, PInk, TextAnchor.MiddleRight); a.text = q.c; At(a.rectTransform, px + iw - 96, yy, 46, 24); var b = Txt(ct, "T", fBody, 16, PMuted, TextAnchor.MiddleRight); b.text = q.t; At(b.rectTransform, px + iw - 46, yy, 46, 24); yy += 24;
            if (q.gap != null) { var g = Txt(ct, "G", q.warn ? fBold : fBody, 13, q.warn ? BagBad : PMuted); g.text = q.gap; At(g.rectTransform, bx, yy - 1, bw + 40, 17); yy += 18; }
        }
        yy += 10; Para(ct, d.yardNote, fBody, 13, PMuted, px, ref yy, iw, 14); end(yy + BagBottom);
    }

    void EditTab(BagView d, float y)
    {
        var p = BagPanel(y); float ph = Hh - y, px = 15, iw = W - 36;
        var h = Txt(p, "H", fDisp, 24, d.editWarn ? BagBad : PInk); h.text = d.editHead; At(h.rectTransform, 18, 14, iw, 28);
        var n = Txt(p, "N", fBody, 15, d.editWarn ? BagBad : PMuted); n.text = d.editNote; At(n.rectTransform, 18, 43, iw, 18); FitText(n, iw);
        var ct = BagScroll(p, 68, ph - 68, d, out var end); float yy = 2; const int N = 5; float gap = 7, bw = (iw - gap * (N - 1)) / N;
        foreach (var (head, items) in d.groups)
        {
            var t = Txt(ct, "Hd", fBold, 15, PInk); t.text = head; At(t.rectTransform, px, yy, iw, 18); yy += 22;
            for (int i = 0; i < items.Count; i++)
            {
                var q = items[i]; if (i > 0 && i % N == 0) yy += 52 + gap; var b = Box(ct, "Chip", 13, Color.white, 2.5f, PInk); b.sprite = Round(13, 2.5f, PInk, q.on ? PInk : Color.white); At(b.rectTransform, px + i % N * (bw + gap), yy, bw, 52); int k = q.idx; CardTap(b, () => d.ev("edit:" + k));
                var a = Txt(b.transform, "L", fDisp, 19, q.on ? Sun : PInk, TextAnchor.MiddleCenter); a.text = q.label; At(a.rectTransform, 0, 6, bw, 24); var s = Txt(b.transform, "S", fBody, 13, q.on ? Cream : PMuted, TextAnchor.MiddleCenter); s.text = q.sub; At(s.rectTransform, 0, 29, bw, 16);
            }
            yy += 52 + 14;
        }
        end(yy + BagBottom + 6);
    }
}
