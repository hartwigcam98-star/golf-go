using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The web game's online sheets, on the same paper card as the hole intro:
     ShowForm   the name card of the daily round (#dName), Feedback (#pFbView: Bug / Idea / Course / Other, the note, the screenshot)
                and Request a course (#reqM: the course, the town, a note, "already in the game", your requests). Text fields are
                UI InputFields, so the phone's own keyboard comes up. Buttons don't close the card: the game decides (a send can fail).
     ShowBoard  the daily leaderboard (#dBoard): the day with ‹ ›, a row per golfer (rank, name, to par, strokes; yours marked),
                a status line and the buttons. The list scrolls.
   Both use the paper slot, so ChoiceOpen covers them and HidePaper closes them. */
public partial class Hud
{
    public class Field { public string label, placeholder, value; public bool multi; public int max = 80; public Action<string> changed; }
    public class Form
    {
        public string eyebrow, title, note, info;
        public string[] seg; public int segOn;              // a segmented choice (Bug / Idea / Course / Other)
        public List<Field> fields = new List<Field>();
        public Texture2D shot; public bool shotOn;          // a screenshot with an Attach toggle
        public string[] buttons;                            // "!Primary", "~Ghost", "_Text"
    }
    public class FormView
    {
        public int seg; public bool shotOn; public readonly List<InputField> inputs = new List<InputField>();
        internal Text status, hint; internal Hud hud; internal List<Image> btns = new List<Image>(); internal Action hintTap;
        public string Value(int i) => i < inputs.Count && inputs[i] ? inputs[i].text : "";
        public void Clear(int i) { if (i < inputs.Count && inputs[i]) inputs[i].text = ""; }
        public void Status(string s, int kind = 0) { if (!status) return; status.text = s ?? ""; status.color = kind < 0 ? PCoral : kind > 0 ? Hex("#2f7d4a") : PMuted; }
        public void Hint(string s, Action tap) { if (!hint) return; hint.text = s ?? ""; hintTap = tap; hint.raycastTarget = tap != null; }
        public void Busy(bool b) { foreach (var im in btns) if (im) { var cg = im.GetComponent<CanvasGroup>() ?? im.gameObject.AddComponent<CanvasGroup>(); cg.alpha = b ? .45f : 1; cg.blocksRaycasts = !b; } }
        public bool Alive => status != null;
    }
    // pick(k, view): a button; the card stays until the game closes it
    public FormView ShowForm(Form f, Action<int, FormView> pick)
    {
        HideChoice(); HidePaper();
        var v = new FormView { hud = this, seg = f.segOn, shotOn = f.shotOn && f.shot != null };
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .5f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 24, 420), px = 20, iw = cw - px * 2;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 20;
        if (!string.IsNullOrEmpty(f.eyebrow)) { var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = f.eyebrow.ToUpperInvariant(); At(eb.rectTransform, px, y, iw, 16); y += 20; }
        if (!string.IsNullOrEmpty(f.title)) { var h1 = Txt(ct, "H1", fDisp, 34, PInk, TextAnchor.UpperLeft); h1.text = f.title; h1.horizontalOverflow = HorizontalWrapMode.Wrap; float hh = Mathf.Max(36, TextH(h1, iw)); At(h1.rectTransform, px, y, iw, hh); y += hh + 4; }
        if (!string.IsNullOrEmpty(f.note)) Para(ct, f.note, fBody, 15, PMuted, px, ref y, iw, 12);
        if (f.seg != null)
        {   // .pseg: ink outline, the chosen one filled
            float sw = iw / f.seg.Length; var segs = new List<(Image b, Text t)>();
            var wrap = Box(ct, "Seg", 12, Color.clear, 2, PInk); At(wrap.rectTransform, px, y, iw, 38);
            for (int i = 0; i < f.seg.Length; i++)
            {
                int k = i; var b = Box(ct, "S" + i, 10, PInk); At(b.rectTransform, px + 3 + i * sw, y + 3, sw - 6, 32);
                var t = Txt(b.transform, "T", fBold, 15, PaperC, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, sw - 6, 32); t.text = f.seg[i]; segs.Add((b, t));
                b.raycastTarget = true; Press(b, () => { v.seg = k; for (int j = 0; j < segs.Count; j++) { segs[j].b.color = j == k ? PInk : Color.clear; segs[j].t.color = j == k ? PaperC : PInk; } });
            }
            for (int j = 0; j < segs.Count; j++) { segs[j].b.color = j == v.seg ? PInk : Color.clear; segs[j].t.color = j == v.seg ? PaperC : PInk; }
            y += 38 + 12;
        }
        foreach (var fd in f.fields)
        {
            if (!string.IsNullOrEmpty(fd.label)) { var lb = Txt(ct, "L", fBold, 13, PInk); lb.text = fd.label; At(lb.rectTransform, px, y, iw, 18); y += 20; }
            float fh = fd.multi ? 96 : 44;
            var box = Box(ct, "Field", 12, Color.white, 2, PInk); At(box.rectTransform, px, y, iw, fh); box.raycastTarget = true;
            var tx = Txt(box.transform, "Text", fBody, 17, PInk, fd.multi ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft); At(tx.rectTransform, 12, fd.multi ? 9 : 0, iw - 24, fd.multi ? fh - 18 : fh);
            tx.horizontalOverflow = fd.multi ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Truncate; tx.supportRichText = false;
            var ph = Txt(box.transform, "Ph", fBody, 17, A(PMuted, .8f), fd.multi ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft); At(ph.rectTransform, 12, fd.multi ? 9 : 0, iw - 24, fd.multi ? fh - 18 : fh);
            ph.horizontalOverflow = HorizontalWrapMode.Wrap; ph.text = fd.placeholder ?? "";
            var inp = box.gameObject.AddComponent<InputField>(); inp.transition = Selectable.Transition.None; inp.targetGraphic = box; inp.textComponent = tx; inp.placeholder = ph;
            inp.characterLimit = fd.max; inp.lineType = fd.multi ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine; inp.caretColor = PInk; inp.customCaretColor = true;
            inp.selectionColor = A(Sun, .45f); inp.text = fd.value ?? ""; inp.shouldHideMobileInput = false;
            var nav = inp.navigation; nav.mode = Navigation.Mode.None; inp.navigation = nav;
            if (fd.changed != null) { var cb = fd.changed; inp.onValueChanged.AddListener(s => cb(s)); }
            v.inputs.Add(inp); y += fh + 12;
        }
        {   // the line that answers what's typed ("already in the game"), tappable when it offers something
            var hn = Txt(ct, "Hint", fBold, 14, PInk, TextAnchor.UpperLeft); hn.horizontalOverflow = HorizontalWrapMode.Wrap; At(hn.rectTransform, px, y - 4, iw, 40); v.hint = hn;
            var hb = hn.gameObject.AddComponent<Button>(); hb.transition = Selectable.Transition.None; hb.targetGraphic = hn; hb.onClick.AddListener(() => v.hintTap?.Invoke()); hn.raycastTarget = false;
            y += 36;
        }
        if (f.shot != null)
        {   // .fbshot: the screenshot, a tick box, "Attach this screenshot"
            float th = 74, tw = Mathf.Round(th * f.shot.width / Mathf.Max(1, f.shot.height));
            var row = Box(ct, "Shot", 12, HowBg); At(row.rectTransform, px, y, iw, th + 16); row.raycastTarget = true;
            var pic = Pic(row.transform, "Img", f.shot); At(pic.rectTransform, 8, 8, Mathf.Min(tw, iw * .45f), th);
            var tick = Box(row.transform, "Tick", 6, Color.white, 2, PInk); float tx0 = 8 + Mathf.Min(tw, iw * .45f) + 12; At(tick.rectTransform, tx0, 8 + th / 2 - 12, 24, 24);
            var mark = Txt(tick.transform, "M", fBold, 18, PInk, TextAnchor.MiddleCenter); At(mark.rectTransform, 0, 0, 24, 24); mark.text = v.shotOn ? "✓" : "";
            var lt = Txt(row.transform, "T", fBody, 15, PInk); At(lt.rectTransform, tx0 + 32, 8, iw - tx0 - 40, th); lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.text = "Attach this screenshot";
            Press(row, () => { v.shotOn = !v.shotOn; mark.text = v.shotOn ? "✓" : ""; });
            y += th + 16 + 12;
        }
        if (f.buttons != null)
            for (int i = 0; i < f.buttons.Length; i++)
            {
                int k = i; string lb = f.buttons[i]; char kind = lb[0]; string label = lb.Substring(1);
                if (kind == '!')
                {
                    var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 54);
                    var t = Txt(b.transform, "T", fDisp, 24, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 54); t.text = label;
                    Press(b, () => pick?.Invoke(k, v)); v.btns.Add(b); y += 54 + 10;
                }
                else if (kind == '~')
                {
                    var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46);
                    var t = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 46); t.text = label;
                    Press(b, () => pick?.Invoke(k, v)); v.btns.Add(b); y += 46 + 10;
                }
                else
                {
                    var b = Box(ct, "TextBtn", 0, Color.clear); At(b.rectTransform, (cw - 160) / 2, y, 160, 34);
                    var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, 160, 34); t.text = label;
                    float tw = t.preferredWidth; var ul = Box(b.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 25, tw, 1.5f);
                    Press(b, () => pick?.Invoke(k, v)); y += 34;
                }
            }
        {
            var stt = Txt(ct, "Status", fBold, 14, PMuted, TextAnchor.UpperCenter); stt.horizontalOverflow = HorizontalWrapMode.Wrap; At(stt.rectTransform, px, y + 2, iw, 40); v.status = stt; y += 30;
        }
        if (!string.IsNullOrEmpty(f.info)) { var it = Para(ct, f.info, fBody, 14, PInk, px, ref y, iw, 8, true); }
        float ch = y + 16, cy = Mathf.Max(12 + STop, Mathf.Min((Hh - ch) / 2, STop + 24));   // (near the top: the keyboard comes up from below)
        At(paperCard, (W - cw) / 2, cy, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
        return v;
    }

    // .dtabs: a row of pills, the chosen one filled
    float Tabs(Transform ct, string[] tabs, int on, float px, float y, float iw, Action<string> ev)
    {
        SegGlide(ct, px, y, iw, 34, tabs, on, new SegStyle { pad = 0, gap = 6, radius = 12, size = 14, track = false, outline = true }, k => ev?.Invoke("tab:" + k));   // (HudCraft 4)
        return y + 34 + 10;
    }
    /* the daily calendar (#dCal, calDraw / calDetail): a month of days, each with its course's picture (a "?" for the days ahead) and
       your score; the picked day's picture, when, course and how it went; Leaderboard / Play */
    public class CalCell { public string day; public int n; public Texture2D pic; public bool mystery, today, sel, off; public string score; }
    public class Cal { public string eyebrow, title, month; public bool prevOn, nextOn; public string[] tabs; public int tabOn; public List<CalCell> cells = new List<CalCell>(); public int wd0; public Texture2D dPic; public bool dMystery; public string dWhen, dName, dInfo; public string[] buttons; }
    public void ShowCalendar(Cal d, Action<string> ev)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 24, 440), px = 16, iw = cw - 32;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform; card.raycastTarget = true;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 16;
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = (d.eyebrow ?? "").ToUpperInvariant(); At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = Txt(ct, "H1", fDisp, 30, PInk); h1.text = d.title ?? ""; At(h1.rectTransform, px, y, iw, 36); y += 38;
        if (d.tabs != null) y = Tabs(ct, d.tabs, d.tabOn, px, y, iw, ev);
        {   // the month: ‹ November 2026 ›
            void Nav(string s, float x, bool on, string e) { var b = Box(ct, "Nav", 12, Color.clear, 2, on ? PInk : A(PInk, .25f)); At(b.rectTransform, x, y, 40, 32); var t = Txt(b.transform, "T", fBody, 22, on ? PInk : A(PInk, .25f), TextAnchor.MiddleCenter); At(t.rectTransform, 0, -2, 40, 32); t.text = s; if (on) Press(b, () => ev?.Invoke(e)); }
            Nav("‹", px, d.prevOn, "prev"); Nav("›", px + iw - 40, d.nextOn, "next");
            var mt = Txt(ct, "M", fBold, 16, PInk, TextAnchor.MiddleCenter); mt.text = d.month; At(mt.rectTransform, px + 44, y, iw - 88, 32); y += 38;
        }
        float cwid = iw / 7, chh = Mathf.Round(cwid * .8f);
        string[] wd = { "S", "M", "T", "W", "T", "F", "S" };
        for (int i = 0; i < 7; i++) { var t = Txt(ct, "Wd", fBold, 12, PMuted, TextAnchor.MiddleCenter); t.text = wd[i]; At(t.rectTransform, px + i * cwid, y, cwid, 15); }
        y += 16;
        int col = d.wd0, row = 0;
        foreach (var c in d.cells)
        {
            float x = px + col * cwid + 1.5f, yy = y + row * (chh + 3); var cc = c;
            var b = Box(ct, "Day", 8, c.sel ? PInk : c.today ? A(Sun, .45f) : A(PInk, c.off ? .03f : .07f)); At(b.rectTransform, x, yy, cwid - 3, chh);
            if (!c.off)
            {
                if (c.mystery) { var q = Txt(b.transform, "Q", fDisp, 18, Sun, TextAnchor.MiddleCenter); q.text = "?"; var mb = Box(b.transform, "MB", 6, Hex("#1d3a52")); At(mb.rectTransform, 3, 14, cwid - 9, chh - 17); q.transform.SetParent(mb.transform, false); At(q.rectTransform, 0, 0, cwid - 9, chh - 17); }
                else if (c.pic) { var pc = Pic(b.transform, "P", c.pic); At(pc.rectTransform, 3, 14, cwid - 9, chh - 17); float uh = Mathf.Clamp01(((cwid - 9) / (chh - 17)) > 0 ? (chh - 17) / (cwid - 9) * c.pic.width / c.pic.height : 1); pc.uvRect = new Rect(0, (1 - uh) / 2, 1, uh); }
                Press(b, () => ev?.Invoke("day:" + cc.day));
            }
            var n = Txt(b.transform, "N", fBold, 12, c.sel ? Sun : PInk); n.text = c.n.ToString(); At(n.rectTransform, 4, 1, cwid - 8, 15);
            if (!string.IsNullOrEmpty(c.score)) { var sb = Box(b.transform, "SB", 5, PCoral); At(sb.rectTransform, cwid - 3 - 26, chh - 15, 24, 13); var st = Txt(sb.transform, "S", fBold, 9, Color.white, TextAnchor.MiddleCenter); st.text = c.score; At(st.rectTransform, 0, 0, 24, 13); }
            col++; if (col == 7) { col = 0; row++; }
        }
        y += (row + (col > 0 ? 1 : 0)) * (chh + 3) + 10;
        {   // the picked day
            float ih = Hh - STop > 900 ? Mathf.Round(iw * .34f) : 0;   // (a shorter phone: no picture, so the card fits)
            if (ih > 0) { var hb = Box(ct, "Hero", 12, d.dMystery ? Hex("#1d3a52") : PInk); At(hb.rectTransform, px, y, iw, ih);
            if (d.dMystery) { var q = Txt(hb.transform, "Q", fDisp, 60, Sun, TextAnchor.MiddleCenter); q.text = "?"; At(q.rectTransform, 0, 0, iw, ih); }
            else if (d.dPic) { var pc = Pic(hb.transform, "P", d.dPic); At(pc.rectTransform, 0, 0, iw, ih); float uh = Mathf.Clamp01(.34f * d.dPic.width / d.dPic.height); pc.uvRect = new Rect(0, (1 - uh) / 2, 1, uh); }
            y += ih + 8; }
            var w = Txt(ct, "W", fBold, 12, PCoral); w.text = (d.dWhen ?? "").ToUpperInvariant(); At(w.rectTransform, px, y, iw, 16); y += 18;
            var nm = Txt(ct, "Nm", fDisp, 24, PInk); nm.text = d.dName ?? ""; At(nm.rectTransform, px, y, iw, 28); FitText(nm, iw); y += 30;
            if (!string.IsNullOrEmpty(d.dInfo)) Para(ct, d.dInfo, fBody, 14, PMuted, px, ref y, iw, 8);
        }
        if (d.buttons != null)
            for (int i = 0; i < d.buttons.Length; i++)
            {
                int k = i; string lb = d.buttons[i]; char kind = lb[0]; string label = lb.Substring(1);
                if (kind == '!') { var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 50); var t = Txt(b.transform, "T", fDisp, 22, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 50); t.text = label; Press(b, () => ev?.Invoke("btn:" + k)); y += 58; }
                else if (kind == '~') { var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 44); var t = Txt(b.transform, "T", fDisp, 18, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 44); t.text = label; Press(b, () => ev?.Invoke("btn:" + k)); y += 52; }
                else { var b = Box(ct, "TextBtn", 0, Color.clear); At(b.rectTransform, (cw - 160) / 2, y, 160, 32); var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, 160, 32); t.text = label; float tw = t.preferredWidth; var ul = Box(b.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 24, tw, 1.5f); Press(b, () => ev?.Invoke("btn:" + k)); y += 34; }
            }
        float ch = y + 10, top = Mathf.Max(STop + 8, (Hh - ch) / 2);
        At(paperCard, (W - cw) / 2, top, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }

    public class Board
    {
        public string eyebrow, title, date, status, empty, tally;   // (tally: a line of its own under the status, the course records you hold)
        public bool prevOn, nextOn, nav = true;   // nav: the ‹ › day row (off: the date line alone)
        public string[] tabs; public int tabOn;   // (the daily's Day / Calendar / All-time: "tab:<i>")
        public string head;                       // a header row over the list (the all-time columns)
        public List<(string rank, string name, string toPar, string strokes, bool me, bool tap)> rows = new List<(string, string, string, string, bool, bool)>();
        public string[] buttons;
    }
    // ev: "prev", "next", "row:<i>", "btn:<k>"
    public void ShowBoard(Board d, Action<string> ev)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        var sa = Screen.safeArea; float sBot = sa.yMin / K;
        float cw = Mathf.Min(W - 24, 440), px = 18, iw = cw - 36, top = STop + 12, ch = Hh - top - sBot - 12;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 18;
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = (d.eyebrow ?? "").ToUpperInvariant(); At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = Txt(ct, "H1", fDisp, 32, PInk); h1.text = d.title ?? ""; At(h1.rectTransform, px, y, iw, 38); FitText(h1, iw); y += 40;
        if (d.tabs != null) { y = Tabs(ct, d.tabs, d.tabOn, px, y, iw, ev); }
        {   // the day: ‹ Today · Nov 28 ›
            void Nav(string s, float x, bool on, string e)
            {
                var b = Box(ct, "Nav", 14, Color.clear, 2, on ? PInk : A(PInk, .25f)); At(b.rectTransform, x, y, 44, 36);
                var t = Txt(b.transform, "T", fBody, 24, on ? PInk : A(PInk, .25f), TextAnchor.MiddleCenter); At(t.rectTransform, 0, -2, 44, 36); t.text = s;
                if (on) Press(b, () => ev?.Invoke(e));
            }
            if (d.nav) { Nav("‹", px, d.prevOn, "prev"); Nav("›", px + iw - 44, d.nextOn, "next"); }
            var dt = Txt(ct, "Date", fBold, 16, PInk, TextAnchor.MiddleCenter); At(dt.rectTransform, px + 50, y, iw - 100, 36); dt.text = d.date ?? "";
            y += 36 + 10;
        }
        float btnH = 0; if (d.buttons != null) foreach (var b in d.buttons) btnH += b[0] == '!' ? 64 : b[0] == '~' ? 56 : 34;
        float listH = Mathf.Max(120, ch - y - 44 - btnH - 16 - (string.IsNullOrEmpty(d.tally) ? 0 : 26));
        {   // the list
            if (d.head != null) { var hd = Txt(ct, "Head", fBold, 12, PMuted); hd.text = d.head; At(hd.rectTransform, px + 8, y - 2, iw - 16, 15); y += 15; listH -= 15; }
            var lw = Box(ct, "List", 14, A(PInk, .05f)); At(lw.rectTransform, px, y, iw, listH); lw.raycastTarget = true; lw.gameObject.AddComponent<RectMask2D>();
            var lc = RT("Rows", lw.transform); var sr = lw.gameObject.AddComponent<ScrollRect>(); sr.content = lc; sr.viewport = lw.rectTransform; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.decelerationRate = .12f;
            float ry = 4, rh = 40, meY = -1;
            // (HudCraft 5: while it loads, placeholder rows shimmer; the rows that replace them fade in)
            bool skel = d.rows.Count == 0 && d.empty == "Loading…", handoff = !skel && boardSkel && Time.unscaledTime - boardSkelT < 20; boardSkel = false;
            var rowRTs = new List<RectTransform>();
            if (skel) { SkeletonRows(lc, iw, rh, 8); ry = 4 + 8 * rh; }
            else if (d.rows.Count == 0) { var e = Txt(lc, "Empty", fBody, 15, PMuted, TextAnchor.MiddleCenter); e.horizontalOverflow = HorizontalWrapMode.Wrap; At(e.rectTransform, 12, 12, iw - 24, 60); e.text = d.empty ?? ""; ry = 84; if (handoff) rowRTs.Add(e.rectTransform); }
            for (int i = 0; i < d.rows.Count; i++)
            {
                var r = d.rows[i]; int k = i;
                var rb = Box(lc, "Row", 10, r.me ? PInk : (i % 2 == 0 ? Color.clear : A(PInk, .04f))); At(rb.rectTransform, 4, ry, iw - 8, rh - 2); rowRTs.Add(rb.rectTransform);
                Color fc = r.me ? Sun : PInk, mc = r.me ? A(Cream, .8f) : PMuted;
                var rk = Txt(rb.transform, "Rk", fDisp, 18, mc, TextAnchor.MiddleCenter); At(rk.rectTransform, 2, 0, 34, rh - 2); rk.text = r.rank;
                var nm = Txt(rb.transform, "Nm", fBody, 17, r.me ? Cream : PInk); At(nm.rectTransform, 40, 0, iw - 8 - 40 - 110, rh - 2); nm.text = r.name; FitText(nm, iw - 8 - 40 - 112);
                var tp = Txt(rb.transform, "Tp", fDisp, 18, fc, TextAnchor.MiddleRight); At(tp.rectTransform, iw - 8 - 110, 0, 56, rh - 2); tp.text = r.toPar;
                var sk = Txt(rb.transform, "St", fBody, 15, mc, TextAnchor.MiddleRight); At(sk.rectTransform, iw - 8 - 50, 0, 40, rh - 2); sk.text = r.strokes;
                if (r.tap)
                {
                    rb.raycastTarget = true; var bt = rb.gameObject.AddComponent<Button>(); bt.transition = Selectable.Transition.None; bt.targetGraphic = rb;
                    var nav = bt.navigation; nav.mode = Navigation.Mode.None; bt.navigation = nav; bt.onClick.AddListener(() => ev?.Invoke("row:" + k));
                }
                if (r.me) meY = ry;
                ry += rh;
            }
            At(lc, 0, 0, iw, ry + 4);
            if (handoff) { riseSkipUntil = Time.unscaledTime + .3f; RowsIn(rowRTs); }
            if (meY > listH * .6f) lc.anchoredPosition = new Vector2(0, Mathf.Min(meY - listH / 2 + rh / 2, ry + 4 - listH));
            y += listH + 6;
        }
        var stt = Txt(ct, "Status", fBody, 13, PMuted, TextAnchor.UpperCenter); stt.horizontalOverflow = HorizontalWrapMode.Wrap; At(stt.rectTransform, px, y, iw, 36); stt.text = d.status ?? ""; y += 38;
        if (!string.IsNullOrEmpty(d.tally)) { var tb = Box(ct, "Tally", 10, Color.clear); At(tb.rectTransform, px, y - 8, iw, 34); var tl = Txt(tb.transform, "T", fBold, 14, Hex("#2f7d4a"), TextAnchor.MiddleCenter); At(tl.rectTransform, 0, 0, iw, 34); tl.text = d.tally; Press(tb, () => ev?.Invoke("tally")); y += 26; }
        if (d.buttons != null)
            for (int i = 0; i < d.buttons.Length; i++)
            {
                int k = i; string lb = d.buttons[i]; char kind = lb[0]; string label = lb.Substring(1);
                if (kind == '!')
                {
                    var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 54);
                    var t = Txt(b.transform, "T", fDisp, 24, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 54); t.text = label; Press(b, () => ev?.Invoke("btn:" + k)); y += 64;
                }
                else if (kind == '~')
                {
                    var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46);
                    var t = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 46); t.text = label; Press(b, () => ev?.Invoke("btn:" + k)); y += 56;
                }
                else
                {
                    var b = Box(ct, "TextBtn", 0, Color.clear); At(b.rectTransform, (cw - 160) / 2, y, 160, 34);
                    var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, 160, 34); t.text = label;
                    float tw = t.preferredWidth; var ul = Box(b.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 25, tw, 1.5f);
                    Press(b, () => ev?.Invoke("btn:" + k)); y += 34;
                }
            }
        At(paperCard, (W - cw) / 2, top, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
}

public partial class Hud
{
    /* the bag (#bagM, openBag): tap the club's name for every club at once, grouped (woods and hybrid, irons, wedges, putter), each
       with its carry from this lie; the one in hand filled, the suggested one outlined in gold, the ones you can't hit dimmed */
    public class BagItem { public string label, sub; public bool on, rec, off; public int idx; }
    public void ShowBag(string lieLine, List<(string head, List<BagItem> items)> groups, Action<int> pick, string note = null, string doneLabel = null, Action done = null, Action closed = null, bool instant = false)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .5f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        Press(dim, () => { HidePaper(); closed?.Invoke(); });   // (a tap outside closes it, as #bagM)
        float cw = Mathf.Min(W - 24, 420), px = 16, iw = cw - px * 2; int cols = 4; float gap = 8, bw = (iw - gap * (cols - 1)) / cols, bh = 52;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform; card.raycastTarget = true;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 16;
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = lieLine.ToUpperInvariant(); At(eb.rectTransform, px, y, iw - 40, 16);
        var x = Box(ct, "Close", 14, Color.clear); At(x.rectTransform, cw - 46, 6, 40, 36); var xt = Txt(x.transform, "T", fBody, 26, PInk, TextAnchor.MiddleCenter); At(xt.rectTransform, 0, 0, 40, 36); xt.text = "×";
        Press(x, () => { HidePaper(); closed?.Invoke(); }); y += 24;
        if (note != null) { var nt = Txt(ct, "Note", fBody, 13, PMuted); nt.text = note; At(nt.rectTransform, px, y, iw, 18); FitText(nt, iw); y += 24; }
        foreach (var g in groups)
        {
            var h = Txt(ct, "Kind", fBold, 12, PCoral); h.text = g.head.ToUpperInvariant(); At(h.rectTransform, px, y, iw, 15); y += 19;
            for (int i = 0; i < g.items.Count; i++)
            {
                var it = g.items[i]; int c = i % cols; if (i > 0 && c == 0) y += bh + gap;
                var b = Box(ct, "Club", 12, it.on ? PInk : Color.white, it.on ? 0 : 2, it.rec && !it.on ? Hex("#e0a526") : A(PInk, it.off ? .2f : .55f));
                At(b.rectTransform, px + c * (bw + gap), y, bw, bh);
                var t1 = Txt(b.transform, "L", fDisp, 20, it.on ? Sun : A(PInk, it.off ? .3f : 1), TextAnchor.MiddleCenter); At(t1.rectTransform, 0, 5, bw, 26); t1.text = it.label;
                var t2 = Txt(b.transform, "S", fBody, 12, it.on ? A(Cream, .85f) : A(PMuted, it.off ? .5f : 1), TextAnchor.MiddleCenter); At(t2.rectTransform, 0, 30, bw, 16); t2.text = it.sub;
                if (!it.off) { int k = it.idx; Press(b, () => { HidePaper(); pick?.Invoke(k); }); }
            }
            y += bh + 12;
        }
        if (doneLabel != null)
        {
            var db = Box(ct, "Done", 14, PInk); At(db.rectTransform, px, y, iw, 48); var dt = Txt(db.transform, "T", fDisp, 20, Sun, TextAnchor.MiddleCenter); At(dt.rectTransform, 0, 0, iw, 48); dt.text = doneLabel;
            Press(db, () => done?.Invoke()); y += 48 + 12;
        }
        float ch = y + 4, cy = Mathf.Max(STop + 12, Hh - BotH - ch + 40);
        At(paperCard, (W - cw) / 2, Mathf.Min(cy, Hh - ch - 12), cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(instant ? 1 : 0);
    }
}

public partial class Hud
{
    /* the golfer screen (#charM, renderChars): the golfers' pictures; the one picked: name, nickname, blurb, six stat bars out of ten,
       strengths and weaknesses, the signature trait; Play as / Keep */
    public class GolferInfo { public string id, name, nick, blurb, trait, traitD; public int[] st; public Texture2D pic; }
    static readonly string[] StatN = { "Power", "Control", "Impact", "Short game", "Putting", "Spin" };
    static readonly string[] StatUp = { "Long hitter", "Keeps it in play", "Pure striker", "Short-game wizard", "Elite putter", "Spin master" };
    static readonly string[] StatDn = { "Short off the tee", "Wild when he misses", "Tight timing window", "Shaky around the greens", "Streaky putter", "Little spin" };
    public void ShowGolfers(List<GolferInfo> L, string sel, string cur, Action<string> go, Action back)
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .5f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 24, 420), px = 18, iw = cw - 36;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform; card.raycastTarget = true;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 18;
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = "GOLFER"; At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = Txt(ct, "H1", fDisp, 30, PInk); h1.text = "Who's playing?"; At(h1.rectTransform, px, y, iw, 36); y += 42;
        float gw = (iw - 16) / 3, gh = gw * 1.12f + 24;
        for (int i = 0; i < L.Count; i++)
        {
            var g = L[i]; bool on = g.id == sel; string gid = g.id;
            var b = Box(ct, "G", 14, on ? PInk : Color.white, on ? 0 : 2, A(PInk, .35f)); At(b.rectTransform, px + i * (gw + 8), y, gw, gh);
            if (g.pic) { var pic = Pic(b.transform, "Pic", g.pic); At(pic.rectTransform, 5, 5, gw - 10, gw * 1.12f - 10); }
            var t = Txt(b.transform, "N", fBold, 15, on ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, gh - 26, gw, 22); t.text = g.name + (g.id == cur ? " ✓" : "");
            Press(b, () => ShowGolfers(L, gid, cur, go, back));
        }
        y += gh + 14;
        var c = L.Find(x => x.id == sel) ?? L[0];
        var nm = Txt(ct, "Nm", fDisp, 28, PInk); nm.text = c.name; At(nm.rectTransform, px, y, iw, 32); y += 32;
        var nk = Txt(ct, "Nk", fBold, 14, PCoral); nk.text = c.nick; At(nk.rectTransform, px, y, iw, 18); y += 24;
        Para(ct, c.blurb, fBody, 15, PInk, px, ref y, iw, 10);
        for (int k = 0; k < 6 && k < c.st.Length; k++)
        {   // .chstats: a bar of ten, gold at 9 and over
            var sn = Txt(ct, "S", fBody, 13, PMuted); sn.text = StatN[k]; At(sn.rectTransform, px, y, 92, 16);
            float bw = (iw - 96) / 10;
            for (int j = 0; j < 10; j++) { var cell = Box(ct, "C", 3, j < c.st[k] ? (c.st[k] >= 9 ? Hex("#e0a526") : PInk) : A(PInk, .12f)); At(cell.rectTransform, px + 96 + j * bw, y + 3, bw - 3, 11); }
            y += 20;
        }
        y += 4;
        {   // .chtags
            var tags = new List<(string, bool)>(); for (int k = 0; k < 6 && k < c.st.Length; k++) { if (c.st[k] >= 8) tags.Add((StatUp[k], true)); else if (c.st[k] <= 3) tags.Add((StatDn[k], false)); }
            float x = px;
            foreach (var (tx, up) in tags)
            {
                var tt = Txt(ct, "Tg", fBold, 12, up ? Hex("#2f7d4a") : PCoral, TextAnchor.MiddleCenter); tt.text = (up ? "▲ " : "▼ ") + tx; float tw = tt.preferredWidth + 18;
                if (x + tw > px + iw) { x = px; y += 30; }
                var tb = Box(ct, "TgB", 12, A(up ? Hex("#2f7d4a") : PCoral, .12f)); At(tb.rectTransform, x, y, tw, 24); tt.transform.SetParent(tb.transform, false); At(tt.rectTransform, 0, 0, tw, 24);
                x += tw + 6;
            }
            y += 34;
        }
        {   // .chtrait
            var tb = Box(ct, "Trait", 12, HowBg); float th0 = y; var tt = Txt(ct, "Tr", fBody, 14, PInk, TextAnchor.UpperLeft); tt.supportRichText = true; tt.horizontalOverflow = HorizontalWrapMode.Wrap;
            tt.text = "<b>" + c.trait + "</b>  " + c.traitD; float h = TextH(tt, iw - 24) + 18; At(tb.rectTransform, px, y, iw, h); At(tt.rectTransform, px + 12, y + 9, iw - 24, h - 18); tb.transform.SetSiblingIndex(tt.transform.GetSiblingIndex()); y += h + 14;
        }
        {
            var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 54); var t = Txt(b.transform, "T", fDisp, 24, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 54);
            t.text = c.id == cur ? "Keep " + c.name : "Play as " + c.name; string cid = c.id; Press(b, () => { HidePaper(); go?.Invoke(cid); }); y += 64;
            var bb = Box(ct, "TextBtn", 0, Color.clear); At(bb.rectTransform, (cw - 160) / 2, y, 160, 34); var bt = Txt(bb.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 160, 34); bt.text = "Back";
            float tw2 = bt.preferredWidth; var ul = Box(bb.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw2) / 2, 25, tw2, 1.5f); Press(bb, () => { HidePaper(); back?.Invoke(); }); y += 40;
        }
        float ch = y + 4, cy = Mathf.Max(STop + 10, (Hh - ch) / 2);
        if (ch > Hh - STop - 20)
        {   // taller than the screen: scroll
            ch = Mathf.Min(ch, y + 4);
        }
        At(paperCard, (W - cw) / 2, Mathf.Max(STop + 8, Mathf.Min(cy, Hh - ch - 8)), cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
}

public partial class Hud
{
    /* Help & FAQ (#helpM): the questions, each opening to its answer when tapped (one at a time), in a scrolling card */
    public void ShowFaq(List<(string q, string a)> L, int open, Action<int> tap, Action feedback, Action close, string ebT = "HELP", string titleT = "Help & FAQ", string closeT = "Close")
    {
        HideChoice(); HidePaper();
        var dim = Box(root, "Modal", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .55f)); paper = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        var sa = Screen.safeArea; float sBot = sa.yMin / K;
        float cw = Mathf.Min(W - 24, 440), px = 18, iw = cw - 36, top = STop + 12, ch = Hh - top - sBot - 12;
        paperCard = RT("Holder", paper); var card = Box(paperCard, "Card", 22, PaperC); var ct = card.transform; card.raycastTarget = true;
        paperCG = paper.gameObject.AddComponent<CanvasGroup>();
        float y = 18;
        var eb = Txt(ct, "Eb", fBold, 12, PCoral); eb.text = ebT; At(eb.rectTransform, px, y, iw, 16); y += 20;
        var h1 = Txt(ct, "H1", fDisp, 30, PInk); h1.text = titleT; At(h1.rectTransform, px, y, iw, 36); y += 44;
        float listH = ch - y - 100;
        var lw = Box(ct, "List", 14, A(PInk, .04f)); At(lw.rectTransform, px, y, iw, listH); lw.raycastTarget = true; lw.gameObject.AddComponent<RectMask2D>();
        var lc = RT("Rows", lw.transform); var sr = lw.gameObject.AddComponent<ScrollRect>(); sr.content = lc; sr.viewport = lw.rectTransform; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.decelerationRate = .12f;
        float ry = 6, openY = -1;
        for (int i = 0; i < L.Count; i++)
        {
            int k = i; bool on = i == open;
            var qb = Box(lc, "Q", 10, on ? PInk : Color.clear); var qt = Txt(qb.transform, "T", fBold, 15, on ? Sun : PInk, TextAnchor.MiddleLeft); qt.horizontalOverflow = HorizontalWrapMode.Wrap; qt.text = (on ? "▾  " : "▸  ") + L[i].q;
            float qh = Mathf.Max(38, TextH(qt, iw - 36) + 16); At(qb.rectTransform, 6, ry, iw - 12, qh); At(qt.rectTransform, 10, 0, iw - 32, qh);
            qb.raycastTarget = true; var bt = qb.gameObject.AddComponent<Button>(); bt.transition = Selectable.Transition.None; bt.targetGraphic = qb; var nav = bt.navigation; nav.mode = Navigation.Mode.None; bt.navigation = nav; bt.onClick.AddListener(() => tap?.Invoke(k == open ? -1 : k));
            if (on) openY = ry;
            ry += qh + 4;
            if (on) { var at = Txt(lc, "A", fBody, 15, PInk, TextAnchor.UpperLeft); at.horizontalOverflow = HorizontalWrapMode.Wrap; at.text = L[i].a; float ah = TextH(at, iw - 32); At(at.rectTransform, 16, ry + 2, iw - 32, ah + 4); ry += ah + 16; }
            var ln = Box(lc, "Ln", 0, A(PInk, .1f)); At(ln.rectTransform, 12, ry - 2, iw - 24, 1);
        }
        At(lc, 0, 0, iw, ry + 6);
        if (openY > 0) lc.anchoredPosition = new Vector2(0, Mathf.Max(0, Mathf.Min(openY - 10, ry + 6 - listH)));
        y += listH + 14;
        {
            if (feedback != null) { var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 44); var t = Txt(b.transform, "T", fDisp, 18, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 44); t.text = "Still stuck? Send feedback"; Press(b, () => { HidePaper(); feedback?.Invoke(); }); y += 50; }
            var bb = Box(ct, "TextBtn", 0, Color.clear); At(bb.rectTransform, (cw - 160) / 2, y, 160, 32); var bt = Txt(bb.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 160, 32); bt.text = closeT;
            float tw = bt.preferredWidth; var ul = Box(bb.transform, "U", 0, PInk); At(ul.rectTransform, (160 - tw) / 2, 24, tw, 1.5f); Press(bb, () => { HidePaper(); close?.Invoke(); });
        }
        At(paperCard, (W - cw) / 2, top, cw, ch); At(card.rectTransform, 0, 0, cw, ch); Drop(paperCard, card.rectTransform, 22, 8, new Color(0, 0, 0, .28f));
        paperY = paperCard.anchoredPosition.y; paperT = 0; PaperTick(0);
    }
}
