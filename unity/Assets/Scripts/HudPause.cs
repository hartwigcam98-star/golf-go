using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The pause card and the settings card (Dec 2026, Cam: "cleaner than the web, use your judgement"). Both are paper cards like the
   hole card, replacing the long dark option lists:
   - Pause: where you are (course, hole, par, yards, tees) and the round in three tiles (hole, score, thru); Resume; six tiles in a
     2 x 3 grid (Scorecard, Settings, Golfer, Your bag, Help & FAQ, Send feedback); Restart hole in practice; Quit to home with what
     happens to the round.
   - Settings: one row per setting with its choices side by side (the web's segmented buttons); a tap takes effect at once. Done. */
public partial class Hud
{
    public class PauseCard { public string eyebrow, title, sub, quitNote; public (string v, string l)[] stats; public (string id, string t, string s)[] tiles; public (string id, string t, string s)? wide; public (string id, string t)[] links; }
    public class SetRow { public string label; public string[] opts; public int on; public string note; }

    Text PTxt(Transform p, Font f, int size, Color c, string s, TextAnchor a = TextAnchor.MiddleCenter) { var t = Txt(p, "T", f, size, c, a); t.text = s; return t; }
    Image Primary(Transform ct, float x, float y, float w, string label, Action tap)
    {
        var sh = Box(ct, "Shadow", 16, Hex("#050e16")); At(sh.rectTransform, x, y + 4, w, 54);
        var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, x, y, w, 54); var t = PTxt(b.transform, fDisp, 24, Sun, label); At(t.rectTransform, 0, 0, w, 54);
        Press(b, () => tap?.Invoke());
        return b;
    }
    void Card(float cw, out Transform ct, out Image card)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        paperCard = RT("Holder", paper); card = Box(paperCard, "Card", 22, PaperC); ct = card.transform; card.raycastTarget = true; paperCG = paper.gameObject.AddComponent<CanvasGroup>();
    }
    void CardDone(Image card, float cw, float ch)
    {
        float top = STop + 8, avail = Hh - top - 12; ch = Mathf.Min(ch, avail);
        At(paperCard, (W - cw) / 2, Mathf.Max(top, (Hh - ch) / 2), cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }

    public void ShowPause(PauseCard d, Action<string> ev)
    {
        float cw = Mathf.Min(W - 24, 400), px = 18, iw = cw - 36, y = 18; Card(cw, out var ct, out var card);
        var eb = PTxt(ct, fBold, 12, PCoral, d.eyebrow, TextAnchor.MiddleLeft); At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = PTxt(ct, fDisp, 30, PInk, d.title, TextAnchor.MiddleLeft); h1.resizeTextForBestFit = true; h1.resizeTextMinSize = 18; h1.resizeTextMaxSize = 30; At(h1.rectTransform, px, y, iw, 36); y += 38;
        if (!string.IsNullOrEmpty(d.sub)) { var sb = PTxt(ct, fBody, 14, PMuted, d.sub, TextAnchor.MiddleLeft); At(sb.rectTransform, px, y, iw, 18); y += 26; }
        if (d.stats != null && d.stats.Length > 0)
        {   // the round at a glance
            float gap = 8, tw = (iw - gap * (d.stats.Length - 1)) / d.stats.Length;
            for (int i = 0; i < d.stats.Length; i++)
            {
                bool dk = d.stats[i].l == "Score";   // (HudLook: the score tile is the dark one)
                var tb = Box(ct, "Stat", 14, dk ? PInk : HowBg, 2, dk ? PInk : A(PInk, .25f)); tb.sprite = Round(14, 2, dk ? PInk : A(PInk, .25f), dk ? PInk : HowBg); At(tb.rectTransform, px + i * (tw + gap), y, tw, 58);
                var v = PTxt(tb.transform, fDisp, 24, dk ? Mint : PInk, d.stats[i].v); At(v.rectTransform, 0, 6, tw, 28);
                var l = PTxt(tb.transform, fBold, 12, dk ? Cream : PMuted, d.stats[i].l.ToUpperInvariant()); At(l.rectTransform, 0, 35, tw, 14);
            }
            y += 70;
        }
        Primary(ct, px, y, iw, "Resume", () => ev("resume")); y += 66;
        if (d.tiles != null)
        {
            float gap = 8, half = (iw - gap) / 2, th = 62;
            for (int i = d.wide != null ? -1 : 0; i < d.tiles.Length; i++)
            {   // (-1: the wide tile, a row of its own above the grid: the daily's leaderboard)
                var q = i < 0 ? d.wide.Value : d.tiles[i]; float tw = i < 0 ? iw : half, tx = i < 0 ? px : px + (i % 2) * (half + gap), ty = i < 0 ? y : y + (i / 2) * (th + gap);
                // (HudLook: white tiles with a lip and a coloured icon badge)
                // (Dec 21 tweak: the tiles are secondary: a light edge and no lip, so Resume stands out)
                var tb = Box(ct, "Tile", 16, Color.white, 1.5f, A(PInk, .28f)); tb.sprite = Round(16, 1.5f, A(PInk, .28f), Color.white); At(tb.rectTransform, tx, ty, tw, th);
                Badge(tb.transform, 10, (th - 36) / 2, 36, q.id == "yards" ? "bag" : q.id == "board" ? "stats" : q.id);
                var t = PTxt(tb.transform, fDisp, 18, PInk, q.t, TextAnchor.MiddleLeft); t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = 18; At(t.rectTransform, 54, 9, tw - 60, 24);
                var s = PTxt(tb.transform, fBody, 12, PMuted, q.s ?? "", TextAnchor.MiddleLeft); s.resizeTextForBestFit = true; s.resizeTextMinSize = 12; s.resizeTextMaxSize = 13; s.fontSize = 13; At(s.rectTransform, 54, 34, tw - 60, 16);
                string id = q.id; Press(tb, () => ev(id));
                if (i < 0) y += th + gap;
            }
            y += ((d.tiles.Length + 1) / 2) * (th + gap) + 4;
        }
        if (d.links != null && d.links.Length > 0)
        {
            float lw = iw / d.links.Length;
            for (int i = 0; i < d.links.Length; i++)
            {
                string id = d.links[i].id; var bb = Box(ct, "Link", 0, Color.clear); At(bb.rectTransform, px + i * lw, y, lw, 32);
                var bt = PTxt(bb.transform, fBold, 15, PInk, d.links[i].t); At(bt.rectTransform, 0, 0, lw, 32); float tw = bt.preferredWidth;
                var ul = Box(bb.transform, "U", 0, PInk); At(ul.rectTransform, (lw - tw) / 2, 24, tw, 1.5f); Press(bb, () => ev(id));
            }
            y += 38;
        }
        {   // Quit to home
            var gb = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(gb.rectTransform, px, y, iw, 46); var gt = PTxt(gb.transform, fDisp, 19, PCoral, "Quit to home"); At(gt.rectTransform, 0, 0, iw, 46);
            Press(gb, () => ev("home")); y += 52;
            if (!string.IsNullOrEmpty(d.quitNote)) { var n = PTxt(ct, fBody, 13, PMuted, d.quitNote); n.horizontalOverflow = HorizontalWrapMode.Wrap; At(n.rectTransform, px, y, iw, 34); y += 36; }
        }
        CardDone(card, cw, y + 10);
    }

    public void ShowSettings(string eyebrow, List<SetRow> rows, Action<int, int> pick, Action done)
    {
        float cw = Mathf.Min(W - 24, 400), px = 18, iw = cw - 36, y = 18; Card(cw, out var ct, out var card);
        var eb = PTxt(ct, fBold, 12, PCoral, eyebrow, TextAnchor.MiddleLeft); At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = PTxt(ct, fDisp, 30, PInk, "Settings", TextAnchor.MiddleLeft); At(h1.rectTransform, px, y, iw, 36); y += 46;
        /* the rows scroll when the phone is too short for them, and Done keeps its place under them (Dec 27 2026: the test switches grew past
           the bottom of the screen and took Done with them). A tap rebuilds the card, so it opens where it was scrolled to. */
        float rowsH = 0; foreach (var q in rows) rowsH += 44 + (string.IsNullOrEmpty(q.note) ? 0 : 26); rowsH += 4;
        float room = Hh - (STop + 8) - 12 - y - 78 - SetShort, viewH = Mathf.Min(rowsH, Mathf.Max(120, room)); bool scr = rowsH > viewH + 1;
        var view = Box(ct, "Rows", 0, Color.clear); At(view.rectTransform, 0, y, cw, viewH); view.raycastTarget = true; view.gameObject.AddComponent<RectMask2D>();
        var lc = RT("Content", view.transform); float ry = 0;
        for (int r = 0; r < rows.Count; r++)
        {
            var R = rows[r]; int n = R.opts.Length; float sw = Mathf.Min(iw * .62f, n <= 2 ? 160 : 216), sx = px + iw - sw;
            var lb = PTxt(lc, fBold, 15, PInk, R.label, TextAnchor.MiddleLeft); At(lb.rectTransform, px, ry, iw - sw - 8, 38);
            int rr = r;   // (HudCraft 1 + 4: the ink thumb glides and squashes to the tapped choice, then it counts)
            SegGlide(lc, sx, ry, sw, 38, R.opts, R.on, new SegStyle { pad = 3, radius = 8, size = 13, track = true, button = scr }, kk => pick(rr, kk));   // (button: counts on a tap, not on the touch that starts a scroll)
            ry += 44;
            if (!string.IsNullOrEmpty(R.note)) { var nt = PTxt(lc, fBody, 12, PMuted, R.note, TextAnchor.UpperLeft); nt.horizontalOverflow = HorizontalWrapMode.Wrap; At(nt.rectTransform, px, ry - 4, iw, 30); ry += 26; }
        }
        At(lc, 0, 0, cw, rowsH);
        if (scr)
        {
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = lc; sr.viewport = view.rectTransform; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.decelerationRate = .12f;
            float max = rowsH - viewH, th = Mathf.Max(36, viewH * viewH / rowsH); var bar = Box(view.transform, "Bar", 2, A(PInk, .35f)); bar.raycastTarget = false;
            void Bar() { float s = Mathf.Clamp(lc.anchoredPosition.y, 0, max); setAt = s; At(bar.rectTransform, cw - 8, (viewH - th) * s / max, 4, th); }
            if (setFor != eyebrow) setAt = 0;
            lc.anchoredPosition = new Vector2(lc.anchoredPosition.x, Mathf.Clamp(setAt, 0, max)); Bar(); sr.onValueChanged.AddListener(_ => Bar());
        }
        setFor = eyebrow; y += viewH + 8;
        Primary(ct, px, y, iw, "Done", () => { setFor = null; done?.Invoke(); }); y += 64;
        CardDone(card, cw, y + 6);
    }
    public float SetShort;   // (the look check: as if the screen were this much shorter)
    public void SetScrollTo(string card, float at) { setFor = card; setAt = at; }
    string setFor; float setAt;   // (which settings card was up last, and how far down it was)
    // the HUD's sound button follows the setting
    Action soundRefresh;
    public void SoundChanged() => soundRefresh?.Invoke();
}
