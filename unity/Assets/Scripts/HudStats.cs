using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The player's stats (StatsFlow.cs fills StatsView): the Me tab's section (six tiles; a tap opens the card) and the full card
   (scoring, tee to green, putting, by par, bests, recent rounds), which scrolls between its title and Done. */
public partial class Hud
{
    public class StatsView
    {
        public bool any; public string line, fine;                // any: at least one hole recorded; line: "12 rounds · 214 holes"
        public (string v, string l, bool dark)[] head, putting, byPar;
        public (string l, int n)[] scoring; public (string l, int hit, int of)[] game;
        public List<(string a, string b, string v)> bests; public List<(string a, string b, string toPar, string strokes)> recent = new List<(string, string, string, string)>();
        public string title = "Your stats", empty, done = "Done";   // (another golfer's: their name, "Loading…", Back: TheirStats.cs)
        public Action<int> onRecent; public Func<int, bool> canRecent; public float scroll;
        public bool card, allRounds; public List<string> recentCid = new List<string>(); public Func<int, bool> canWatch; public Action<int> onWatch;   // card: another golfer's player card, its rounds first (three, then all), each with its course's picture and Watch   // tapping a recent round (null: the list only shows); where the card was scrolled to, for coming back to it
    }
    // a tap on the card's scrolling part (a drag still scrolls)
    void CardTap(Image g, Action act)
    {
        g.raycastTarget = true; var b = g.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = g; var nv = b.navigation; nv.mode = Navigation.Mode.None; b.navigation = nv; b.onClick.AddListener(() => act());
    }
    // a row of three tiles, 50 tall (as the hole intro's)
    void StatTiles(Transform p, float x, float y, float w, (string v, string l, bool dark)[] q, int from, int n)
    {
        float gap = 8, tw = (w - gap * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            var c = q[from + i]; var tb = Box(p, "Stat", 14, Color.white, 1.5f, PInk); tb.sprite = Round(14, 1.5f, c.dark ? PInk : A(PInk, .25f), c.dark ? PInk : HowBg); At(tb.rectTransform, x + i * (tw + gap), y, tw, 50);
            var v = Txt(tb.transform, "V", fDisp, 23, c.dark ? Mint : PInk, TextAnchor.MiddleCenter); At(v.rectTransform, 0, 3, tw, 28); v.text = c.v; FitText(v, tw - 8);
            var l = Txt(tb.transform, "L", fBold, 12, c.dark ? Cream : PMuted, TextAnchor.MiddleCenter); At(l.rectTransform, 0, 30, tw, 15); l.text = c.l.ToUpperInvariant(); FitText(l, tw - 6);
        }
    }
    // the Me tab's section; returns its height
    float StatsSection(Transform ct, float px, float y, float iw, StatsView d)
    {
        float h = d.any ? 176 : 58;
        var lp = Box(ct, "Lip", 16, PInk); At(lp.rectTransform, px, y + 3, iw, h);
        var r = Box(ct, "Stats", 16, Color.white, 2.5f, PInk); At(r.rectTransform, px, y, iw, h); Tap(r, "stats");
        Badge(r.transform, 10, 10, 38, "stats");
        var n = Txt(r.transform, "N", fDisp, 19, PInk); At(n.rectTransform, 60, 8, iw - 100, 24); n.text = "Your stats";
        var s = Txt(r.transform, "S", fBody, 12, PMuted); At(s.rectTransform, 60, 32, iw - 100, 16); s.text = d.any ? d.line : "Finish a hole and your numbers start here"; FitText(s, iw - 100);
        var c = Txt(r.transform, "C", fBody, 26, PInk, TextAnchor.MiddleCenter); At(c.rectTransform, iw - 36, 0, 26, 58); c.text = "›";
        if (d.any) { StatTiles(r.transform, 10, 56, iw - 20, d.head, 0, 3); StatTiles(r.transform, 10, 114, iw - 20, d.head, 3, 3); }
        return h;
    }
    public void ShowStats(StatsView d, Action done)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float sBot = Screen.safeArea.yMin / K, cw = Mathf.Min(W - 24, 440), px = 18, iw = cw - 36, top = STop + 12, ch = d.any ? Hh - top - sBot - 20 : 18 + 58 + 84 + 82;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var bt = card.transform; card.raycastTarget = true; paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        var eb = Txt(bt, "Eb", fBold, 12, PCoral); eb.text = d.any || d.line != null ? d.line.ToUpperInvariant() : "NOTHING RECORDED YET"; At(eb.rectTransform, px, 18, iw, 16);
        var h1 = Txt(bt, "H1", fDisp, 30, PInk); h1.text = d.title ?? "Your stats"; FitText(h1, iw); At(h1.rectTransform, px, 38, iw, 36);
        float y0 = 82, foot = 82, vh = ch - y0 - foot;   // (the title; Done with its lip)
        if (!d.any)
        {
            var e = Txt(bt, "Empty", fBody, 16, PInk, TextAnchor.UpperLeft); e.horizontalOverflow = HorizontalWrapMode.Wrap; At(e.rectTransform, px, y0, iw, 66);
            e.text = d.empty ?? "Play a Quick play or daily round. Each hole you finish is counted here; practice holes and the range aren’t.";
        }
        else
        {
            var view = Box(bt, "View", 0, Color.clear); At(view.rectTransform, 3, y0, cw - 6, vh); view.raycastTarget = true; view.gameObject.AddComponent<RectMask2D>();
            var ct = RT("Rows", view.transform); var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = ct; sr.viewport = view.rectTransform; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.decelerationRate = .12f;
            float x = px - 3, y = 4;
            void Head(string s) { var t = Txt(ct, "Hd", fBold, 12, PMuted); t.text = s; At(t.rectTransform, x, y, iw, 16); y += 22; }
            // a thin ink bar on a pale track
            void Bar(float bx, float by, float bw, float f) { var tr = Box(ct, "Track", 4, A(PInk, .1f)); At(tr.rectTransform, bx, by, bw, 8); if (f > 0) { var b = Box(ct, "Bar", 4, PInk); At(b.rectTransform, bx, by, Mathf.Max(8, bw * f), 8); } }
            void Line() { var l = Box(ct, "Line", 0, A(PInk, .12f)); At(l.rectTransform, x, y, iw, 1); }
            StatTiles(ct, x, y, iw, d.head, 0, 3); y += 50 + 18;
            if (d.card) { y -= 10; StatTiles(ct, x, y, iw, d.head, 3, 3); y += 50 + 18; CardRounds(); }
            Head("SCORING");
            int mx = 1; foreach (var q in d.scoring) mx = Mathf.Max(mx, q.n);
            foreach (var q in d.scoring)
            {
                var l = Txt(ct, "L", fBody, 15, PInk); l.text = q.l; At(l.rectTransform, x, y, 112, 26);
                Bar(x + 116, y + 9, iw - 116 - 48, q.n / (float)mx);
                var v = Txt(ct, "V", fDisp, 17, PInk, TextAnchor.MiddleRight); v.text = q.n.ToString(); At(v.rectTransform, x + iw - 44, y, 44, 26); y += 26;
            }
            y += 14; Head("TEE TO GREEN");
            foreach (var q in d.game)
            {
                var l = Txt(ct, "L", fBody, 15, PInk); l.text = q.l; At(l.rectTransform, x, y, 150, 20);
                var o = Txt(ct, "O", fBody, 12, PMuted, TextAnchor.MiddleRight); o.text = q.of > 0 ? q.hit + " of " + q.of : "None yet"; At(o.rectTransform, x + 150, y, iw - 150 - 56, 20);
                var v = Txt(ct, "V", fDisp, 17, PInk, TextAnchor.MiddleRight); v.text = q.of > 0 ? Mathf.RoundToInt(100f * q.hit / q.of) + "%" : "–"; At(v.rectTransform, x + iw - 50, y, 50, 20);
                Bar(x, y + 24, iw, q.of > 0 ? q.hit / (float)q.of : 0); y += 44;
            }
            y += 6; Head("PUTTING"); StatTiles(ct, x, y, iw, d.putting, 0, 3); y += 50 + 18;
            Head("AVERAGE SCORE BY PAR"); StatTiles(ct, x, y, iw, d.byPar, 0, 3); y += 50 + 18;
            void Row(string a, string b, string v, string v2)
            {
                float rw = v2 != null ? 96 : 110; bool two = !string.IsNullOrEmpty(b);
                var n = Txt(ct, "N", fBold, 15, PInk); At(n.rectTransform, x, y + (two ? 5 : 0), iw - rw, two ? 20 : 46); n.text = a; FitText(n, iw - rw - 6);
                if (two) { var s = Txt(ct, "S", fBody, 12, PMuted); At(s.rectTransform, x, y + 25, iw - rw, 16); s.text = b; FitText(s, iw - rw - 6); }
                var t = Txt(ct, "V", fDisp, 18, PInk, TextAnchor.MiddleRight); At(t.rectTransform, x + iw - rw, y, v2 != null ? rw - 40 : rw, 46); t.text = v; FitText(t, rw);
                if (v2 != null) { var t2 = Txt(ct, "V2", fBody, 15, PMuted, TextAnchor.MiddleRight); At(t2.rectTransform, x + iw - 36, y, 36, 46); t2.text = v2; }
                y += 46;
            }
            Head("BESTS AND TOTALS"); for (int i = 0; i < d.bests.Count; i++) { if (i > 0) Line(); Row(d.bests[i].a, d.bests[i].b, d.bests[i].v, null); }
            void CardRounds()
            {
                Head("RECENT ROUNDS"); int n = d.allRounds ? d.recent.Count : Mathf.Min(3, d.recent.Count); var lazy = ct.gameObject.AddComponent<LazyPics>(); lazy.view = view.rectTransform;
                if (n == 0) { var e = Txt(ct, "E", fBody, 15, PMuted); e.text = "No finished rounds yet"; At(e.rectTransform, x, y, iw, 24); y += 24; }
                for (int i = 0; i < n; i++)
                {
                    int k = i; var q = d.recent[i]; if (i > 0) Line(); bool can = d.canRecent == null || d.canRecent(k), w = d.canWatch != null && d.canWatch(k);
                    var row = Box(ct, "Round", 8, Color.clear); At(row.rectTransform, x, y, iw, 54); if (can && d.onRecent != null) CardTap(row, () => { d.scroll = ct.anchoredPosition.y; d.onRecent(k); });
                    var p = Pic(row.transform, "Pic", null); p.color = A(PInk, .12f); At(p.rectTransform, 0, 8, 62, 38); p.uvRect = new Rect(.04f, 0, .92f, 1); if (i < d.recentCid.Count) lazy.pics.Add((p, d.recentCid[i] + "/hero"));
                    float tw = iw - 72 - 118;
                    var a = Txt(row.transform, "N", fBold, 16, PInk); At(a.rectTransform, 72, 8, tw, 20); a.text = q.a; FitText(a, tw);
                    var b = Txt(row.transform, "S", fBody, 13, PMuted); At(b.rectTransform, 72, 29, tw, 17); b.text = q.b; FitText(b, tw);
                    var v = Txt(row.transform, "V", fDisp, 18, PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 114, 0, 44, 54); v.text = q.toPar; FitText(v, 44);
                    if (w) { var wb = Box(row.transform, "Watch", 10, PInk); At(wb.rectTransform, iw - 62, 9, 62, 36); CardTap(wb, () => { d.scroll = ct.anchoredPosition.y; d.onWatch(k); }); var wt = Txt(wb.transform, "T", fBold, 14, Sun, TextAnchor.MiddleCenter); At(wt.rectTransform, 0, 0, 62, 36); wt.text = "Watch"; }
                    y += 54;
                }
                if (n < d.recent.Count) { y += 6; var mb = Box(ct, "More", 14, Color.clear, 2, PInk); At(mb.rectTransform, x, y, iw, 44); CardTap(mb, () => { d.scroll = ct.anchoredPosition.y; d.allRounds = true; ShowStats(d, done); }); var mt = Txt(mb.transform, "T", fDisp, 17, PInk, TextAnchor.MiddleCenter); At(mt.rectTransform, 0, 0, iw, 44); mt.text = "All rounds"; y += 44; }
                y += 18;
            }
            if (d.card) y += 14;
            else
            {
            y += 14; Head("RECENT ROUNDS");
            if (d.recent.Count == 0) { var e = Txt(ct, "E", fBody, 15, PMuted); e.text = "No finished rounds yet"; At(e.rectTransform, x, y, iw, 24); y += 24; }
            for (int i = 0; i < d.recent.Count; i++) { if (i > 0) Line(); var q = d.recent[i]; int k = i;
                if (d.onRecent != null && (d.canRecent == null || d.canRecent(k)))
                {   // (behind the row's words: a tap opens the round, a drag still scrolls)
                    var hit = Box(ct, "Hit", 8, Color.clear); At(hit.rectTransform, x - 4, y, iw + 8, 46); hit.raycastTarget = true;
                    var bn = hit.gameObject.AddComponent<Button>(); bn.transition = Selectable.Transition.None; bn.targetGraphic = hit; var nv = bn.navigation; nv.mode = Navigation.Mode.None; bn.navigation = nv;
                    bn.onClick.AddListener(() => { d.scroll = ct.anchoredPosition.y; d.onRecent(k); });
                }
                Row(q.a, q.b, q.toPar, q.strokes); }
            }
            y += 14; Para(ct, d.fine, fBody, 12, PMuted, x, ref y, iw, 12);
            At(ct, 0, 0, cw - 6, y); if (d.scroll > 0) ct.anchoredPosition = new Vector2(ct.anchoredPosition.x, Mathf.Min(d.scroll, Mathf.Max(0, y - vh)));
        }
        var fl = Box(bt, "FootLine", 0, A(PInk, .12f)); At(fl.rectTransform, 3, ch - foot, cw - 6, 1.5f); if (!d.any) fl.enabled = false;
        Primary(bt, px, ch - foot + 12, iw, d.done ?? "Done", done);
        At(paperCard, (W - cw) / 2, d.any ? top : (Hh - ch) / 2, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
}
