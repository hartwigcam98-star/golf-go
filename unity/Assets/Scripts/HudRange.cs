using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The driving range's HUD (index.html #rangeGo, #rangeChartBtn, #rangeDataBtn, #tmPanel, #chartM, #tmM; post-chain.js drawRangeLabels):
   the pills above the controls (Leave range on the left; Chart and Data on the right), the launch monitor's nine numbers under the
   top plate after each ball, each target's yardage over its flag, and the shot chart (where the balls at one target finished). */
public partial class Hud
{
    public void SetTopS(string course, string hole, string l1, string l2) { Fit(courseT, course.ToUpperInvariant(), courseW); Set(holeN, hole); Set(parT, l1); Set(strokeT, l2); }

    // ---- the pills ----
    Image rgLeave, rgChart, rgData, rgLeaveD, rgChartD, rgDataD; int rgShown = -1;
    public Action onRangeLeave, onRangeChart, onRangeData;
    Image Pill(string name, string label, float x, bool right, Action tap, out Image drop)
    {
        var b = Box(root, name, 19, new Color(15 / 255f, 34 / 255f, 51 / 255f, .9f)); var t = Txt(b.transform, "T", fDisp, 15, Cream, TextAnchor.MiddleCenter); t.text = label;
        float w = Mathf.Ceil(t.preferredWidth) + 28, y = Hh - BotH - 4 - 38; float px = right ? W - x - w : x;
        At(b.rectTransform, px, y, w, 38); At(t.rectTransform, 0, 0, w, 38); drop = Drop(root, b.rectTransform, 19, 3, new Color(0, 0, 0, .28f)); At(drop.rectTransform, px, y + 3, w, 38); Press(b, () => tap?.Invoke());
        b.gameObject.SetActive(false); drop.gameObject.SetActive(false); return b;
    }
    public void SetRangeBar(bool shown, bool chart, bool data)
    {
        if (rgLeave == null)
        {
            // (beside the camera-height and look buttons, which sit at the two ends of the same row)
            rgLeave = Pill("RangeLeave", "‹ Leave range", 12 + 46 + 8, false, () => onRangeLeave?.Invoke(), out rgLeaveD);
            rgData = Pill("RangeData", "Data", 12 + 46 + 8, true, () => onRangeData?.Invoke(), out rgDataD);
            float dw = rgData.rectTransform.sizeDelta.x;
            rgChart = Pill("RangeChart", "Chart", 12 + 46 + 8 + dw + 8, true, () => onRangeChart?.Invoke(), out rgChartD);
        }
        int key = (shown ? 1 : 0) | (chart ? 2 : 0) | (data ? 4 : 0); if (key == rgShown) return; rgShown = key;
        rgLeave.gameObject.SetActive(shown); rgLeaveD.gameObject.SetActive(shown);
        rgChart.gameObject.SetActive(shown && chart); rgChartD.gameObject.SetActive(shown && chart);
        rgData.gameObject.SetActive(shown && data); rgDataD.gameObject.SetActive(shown && data);
    }

    // ---- the launch monitor (#tmPanel): nine numbers in three rows, under the top plate ----
    RectTransform tmRT; Text[] tmV, tmL;
    public void SetTm(string[] vals, string[] labels)
    {
        if (vals == null) { if (tmRT) tmRT.gameObject.SetActive(false); return; }
        if (tmRT == null)
        {
            float w = Mathf.Min(W - 24, 360), cw = w / 3, ch = 40;
            var bg = Box(root, "TM", 14, new Color(12 / 255f, 30 / 255f, 46 / 255f, .86f)); tmRT = At(bg.rectTransform, (W - w) / 2, TopH + 6, w, ch * 3 + 8);
            tmV = new Text[9]; tmL = new Text[9];
            for (int k = 0; k < 9; k++)
            {
                float x = (k % 3) * cw, y = 4 + (k / 3) * ch;
                tmV[k] = Txt(tmRT, "V", fDisp, 19, Sun, TextAnchor.MiddleCenter); At(tmV[k].rectTransform, x, y, cw, 24); tmV[k].supportRichText = true;
                tmL[k] = Txt(tmRT, "L", fBody, 11, A(Cream, .75f), TextAnchor.MiddleCenter); At(tmL[k].rectTransform, x, y + 22, cw, 14);
            }
        }
        tmRT.gameObject.SetActive(true);
        for (int k = 0; k < 9 && k < vals.Length; k++) { tmV[k].text = vals[k]; tmL[k].text = labels[k]; }
    }

    // ---- each target's yardage over its flag (drawRangeLabels): nearest first; one that would cover another moves up once, or goes ----
    readonly List<(Image bg, Image dot, Text t)> rgLab = new List<(Image, Image, Text)>();
    public void SetRangeLabels(List<(Vector2 px, string text, Color col)> L)
    {
        int n = L == null ? 0 : L.Count, used = 0; var boxes = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            var q = L[i]; float x = q.px.x / K, y = Hh - q.px.y / K - 16;   // (screen pixels, y up, to CSS px from the top)
            if (rgLab.Count <= used)
            {
                var bg = Box(root, "RangeLabel", 10, new Color(12 / 255f, 30 / 255f, 46 / 255f, .85f)); bg.raycastTarget = false;
                var dot = Box(bg.transform, "Dot", 3, Color.white); var t = Txt(bg.transform, "T", fBold, 13, Cream, TextAnchor.MiddleCenter); t.raycastTarget = false; rgLab.Add((bg, dot, t));
                bg.transform.SetAsFirstSibling();   // (under the panels)
            }
            var (b, d, tx) = rgLab[used]; tx.text = q.text; float w = Mathf.Ceil(tx.preferredWidth) + 18;
            bool Hit(float yy) { foreach (var o in boxes) if (Mathf.Abs(o.x - x) < (o.z + w) / 2 + 3 && Mathf.Abs(o.y - yy) < 22) return true; return false; }
            if (Hit(y)) { y -= 22; if (Hit(y)) continue; }
            boxes.Add(new Vector3(x, y, w));
            At(b.rectTransform, x - w / 2, y - 10, w, 20); d.color = q.col; At(d.rectTransform, 5, 7, 6, 6); At(tx.rectTransform, 6, 0, w - 6, 20); b.gameObject.SetActive(true); used++;
        }
        for (int i = used; i < rgLab.Count; i++) if (rgLab[i].bg.gameObject.activeSelf) rgLab[i].bg.gameObject.SetActive(false);
    }

    // ---- a faced bunker's warning over the face (post-chain.js: WON'T CLEAR THE LIP) ----
    Image lipB; Text lipT;
    public void SetLipLabel(Vector2? px, string text)
    {
        if (px == null || text == null) { if (lipB && lipB.gameObject.activeSelf) lipB.gameObject.SetActive(false); return; }
        if (lipB == null) { lipB = Box(root, "Lip", 10, new Color(1, 90 / 255f, 70 / 255f, .92f)); lipB.raycastTarget = false; lipT = Txt(lipB.transform, "T", fBold, 12, Color.white, TextAnchor.MiddleCenter); lipT.raycastTarget = false; lipB.transform.SetAsFirstSibling(); }
        lipT.text = text; float w = Mathf.Ceil(lipT.preferredWidth) + 16, x = px.Value.x / K, y = Hh - px.Value.y / K - 12;
        At(lipB.rectTransform, x - w / 2, y - 10, w, 20); At(lipT.rectTransform, 0, 0, w, 20); lipB.gameObject.SetActive(true);
    }

    // ---- the shot chart (#chartM): tabs by target, the plot, five numbers ----
    public void ShowChart(List<(string label, Color col)> tabs, int on, Texture2D plot, List<(string v, string l)> stats, Action<int> tab, Action close)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 24, 400), px = 18, iw = cw - 36, y = 18;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform; card.raycastTarget = true; paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = "DRIVING RANGE"; At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = Txt(ct, "H1", fDisp, 30, PInk); h1.text = "Shot chart"; At(h1.rectTransform, px, y, iw, 36); y += 42;
        {   // the targets
            float x = px;
            for (int i = 0; i < tabs.Count; i++)
            {
                int k = i; bool o = i == on; var t = Txt(ct, "Tab", fBold, 14, o ? Sun : PInk, TextAnchor.MiddleCenter); t.text = tabs[i].label; float w = Mathf.Ceil(t.preferredWidth) + 30;
                if (x + w > px + iw) { x = px; y += 38; }
                var b = Box(ct, "TabB", 15, o ? PInk : Color.clear, o ? 0 : 2, A(PInk, .3f)); At(b.rectTransform, x, y, w, 32); t.transform.SetParent(b.transform, false); At(t.rectTransform, 8, 0, w - 8, 32);
                var dt = Box(b.transform, "Dot", 4, tabs[i].col); At(dt.rectTransform, 9, 12, 8, 8); Press(b, () => tab?.Invoke(k)); x += w + 6;
            }
            y += 42;
        }
        { var p = Pic(ct, "Plot", plot); At(p.rectTransform, px, y, iw, iw); y += iw + 10; }
        {   // .chartstats
            float sw = iw / Mathf.Max(1, stats.Count);
            for (int i = 0; i < stats.Count; i++)
            {
                var v = Txt(ct, "V", fDisp, 18, PInk, TextAnchor.MiddleCenter); v.text = stats[i].v; At(v.rectTransform, px + i * sw, y, sw, 22);
                var l = Txt(ct, "L", fBody, 11, PMuted, TextAnchor.MiddleCenter); l.text = stats[i].l; At(l.rectTransform, px + i * sw, y + 22, sw, 14);
            }
            y += 46;
        }
        {
            var bb = Box(ct, "TextBtn", 0, Color.clear); At(bb.rectTransform, (cw - 160) / 2, y, 160, 34); var bt = Txt(bb.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 160, 34); bt.text = "Close";
            float tw = bt.preferredWidth; var ul = Box(bb.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 25, tw, 1.5f); Press(bb, () => { HidePaper(); close?.Invoke(); }); y += 40;
        }
        float ch = y + 4; At(paperCard, (W - cw) / 2, Mathf.Max(STop + 8, (Hh - ch) / 2), cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
    // the plot (rangeChart's SVG): green, rings every 10 / 20 / 30 / 50 yd, the target's green and flag, each ball (the last in gold)
    public Texture2D ChartPlot(float ext, float r, Color flagC, List<Vector2> balls)
    {
        const float N = 320; float S = 150 / ext; var green = Hex("#2f6b3a"); var tg = Hex("#5fae4f"); var tgE = Hex("#8fd27a"); var ink = Hex("#12283b");
        return Tex(N, N, (x, y) =>
        {
            float dx = x - 160, dy = y - 160; float rr = Mathf.Sqrt(dx * dx + dy * dy);
            var c = Over(Color.clear, green, Cov(SdBox(x, y, 160, 160, 160, 160, 16)));
            foreach (float ring in new[] { 10f, 20f, 30f, 50f }) if (ring < ext) { float d = Mathf.Abs(rr - ring * S) - .6f; float ang = Mathf.Atan2(dy, dx); if (Mathf.Repeat(ang * ring * S / 8, 1) < .5f) c = Over(c, new Color(1, 1, 1, .22f), Cov(d)); }
            { float e = Mathf.Sqrt(dx * dx / (r * S * r * S) + dy * dy / (r * .8f * S * r * .8f * S)); float de = (e - 1) * r * .8f * S; c = Over(c, tg, Cov(de)); c = Over(c, tgE, Cov(Mathf.Abs(de) - .6f)); }
            if (Mathf.Abs(dx) < 1 && dy < 0 && dy > -14) c = Over(c, Color.white, 1);
            if (dx >= 0 && dx < 9 && dy > -14 && dy < -8 && Mathf.Abs(dy + 11) < 3 * (1 - dx / 9)) c = Over(c, flagC, 1);
            for (int i = 0; i < balls.Count; i++)
            {
                bool me = i == balls.Count - 1; var p = new Vector2(160 + balls[i].x * S, 160 - balls[i].y * S); float d = Vector2.Distance(new Vector2(x, y), p), rad = me ? 6 : 4.5f;
                c = Over(c, ink, Cov(d - rad - 1.5f)); c = Over(c, me ? Sun : Color.white, Cov(d - rad));
            }
            return c;
        });
    }
}
