using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* Drawing the Clubhouse tab (Clubhouse.cs fills ClubData): the front page (the week, the months' champions, the news, the players, the way to the course records), and the pages
   behind it: every course's record, the rankings, all the news, and a golfer (you against them; the records they hold). */
public partial class Hud
{
    public class ClubRow { public int id; public string rank, name, sub, value; public bool me; }
    public class ClubCourse { public string id, name, town, who, score, sub; public bool me, open, play; }
    public class ClubWeek { public int id, pts; public string name; public int[] place; public bool me; }
    public class ClubMonth { public string month, who, pts; public bool me; public List<ClubRow> rows; }   // rows: everyone's points that month
    public class ClubItem { public string cid, text, sub, btn, ev, open; public bool hot; }
    public class ClubData
    {
        public string page = ""; public bool loading, err; public int sort, seg, recSort; public string query, none;
        // the front
        public List<ClubWeek> week = new List<ClubWeek>(); public int today; public string weekLeft, weekNote;
        public List<ClubItem> news = new List<ClubItem>(); public string recNote, monthNote; public List<ClubMonth> months = new List<ClubMonth>(); public List<ClubRow> rows = new List<ClubRow>();   // rows: the players (the front: sub is their records, value their average)
        // the rankings
        public int split; public string valueHead, splitNote;       // split: the rows from here on aren't ranked
        // the records, and a golfer's
        public List<(int id, string name, int n)> share = new List<(int, string, int)>(); public int shareMore, winN, yoursN;
        public List<ClubCourse> courses = new List<ClubCourse>(); public Dictionary<int, string> heads = new Dictionary<int, string>();   // heads: a heading before the course at this place
        // a golfer
        public string who; public bool own, versus; public List<(string label, string a, string b, float f)> bars = new List<(string, string, string, float)>();
        public List<(string course, string day, string a, string b, int cmp)> days = new List<(string, string, string, string, int)>(); public (string cid, string name, string sub) hot;
    }
    static readonly Color ClubBlue = Hex("#4c93b8"), ClubBlueT = Hex("#1f6284"), ClubSecond = Hex("#d6e4ea"), ClubThird = Hex("#e2cf9d"), ClubLine = new Color(18 / 255f, 40 / 255f, 59 / 255f, .12f);
    InputField clubIn; RectTransform clubRes;
    public void HomeScroll(float y) { if (homeContent) homeContent.anchoredPosition = new Vector2(homeContent.anchoredPosition.x, y); }   // (the look check's pictures)
    public bool ClubTyping => clubIn && clubIn.isFocused;

    // ---- the pieces ----
    void ClubHead(Transform ct, float px, ref float y, float iw, string s, string right = null, string ev = null)
    {
        var h = Txt(ct, "H", fDisp, 20, PInk); At(h.rectTransform, px, y, iw - (right == null ? 0 : 124), 28); h.text = s; FitText(h, iw - (right == null ? 0 : 124));
        if (right != null)
        {
            var b = Box(ct, "More", 0, Color.clear); At(b.rectTransform, px + iw - 120, y - 8, 120, 44); if (ev != null) Tap(b, ev);
            var t = Txt(b.transform, "T", ev != null ? fBold : fBody, 15, ev != null ? PInk : PMuted, TextAnchor.MiddleRight); At(t.rectTransform, 0, 0, 120, 44); t.text = right + (ev != null ? "  ›" : ""); FitText(t, 120);
        }
        y += 28 + 8;
    }
    // a button: hot (ink, sun words), sun (sun, ink words) or plain (white, an ink edge)
    void ClubBtn(Transform p, float x, float y, float w, float h, string s, string ev, int kind, float size = 15)
    {
        var b = Box(p, "Btn", 12, Color.white, 2, PInk); b.sprite = Round(12, 2, PInk, kind == 0 ? PInk : kind == 1 ? Sun : Color.white); At(b.rectTransform, x, y, w, h); Tap(b, ev);
        var t = Txt(b.transform, "T", kind == 1 ? fDisp : fBold, size, kind == 0 ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 4, 0, w - 8, h); t.text = s; FitText(t, w - 8);
    }
    float BtnW(string s) { var t = Txt(homeContent, "Measure", fBold, 15, PInk); t.text = s; float w = Mathf.Ceil(t.preferredWidth) + 26; t.gameObject.SetActive(false); UnityEngine.Object.Destroy(t.gameObject); return w; }
    void ClubSeg(Transform ct, float px, ref float y, float iw, string[] names, int on)
    {
        var tr = Box(ct, "Switch", 16, HowBg); At(tr.rectTransform, px, y, iw, 50); int n = names.Length; float sw = (iw - 6 - 4 * (n - 1)) / n;
        for (int i = 0; i < n; i++)
        {
            if (names[i] == null) continue; bool o = on == i; var b = Box(tr.transform, "S" + i, 13, o ? PInk : Color.clear); At(b.rectTransform, 3 + i * (sw + 4), 3, sw, 44); if (!o) Tap(b, "club:seg:" + i);
            var t = Txt(b.transform, "T", fBold, 16, o ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 2, 0, sw - 4, 44); t.text = names[i]; FitText(t, sw - 4);
        }
        y += 50 + 14;
    }
    void ClubPic(LazyPics lazy, Transform p, string cid, float x, float y, float w, float h) { var i = Pic(p, "Pic", null); i.color = A(PInk, .12f); At(i.rectTransform, x, y, w, h); i.uvRect = new Rect(.04f, 0, .92f, 1); lazy.pics.Add((i, cid + "/hero")); }
    void ClubRule(Transform ct, float px, float y, float iw) { var l = Box(ct, "Line", 0, ClubLine); At(l.rectTransform, px, y, iw, 1); }

    float ClubTab(RectTransform ct, RectTransform view, float px, float y, float iw, float cw, ClubData d)
    {
        var lazy = ct.gameObject.AddComponent<LazyPics>(); lazy.view = view;
        if (d.page != "")
        {   // a page behind the front: back, and its name
            var bk = Box(ct, "Back", 12, Color.white, 2, PInk); At(bk.rectTransform, px, y, 44, 44); Tap(bk, "club:back"); var bt = Txt(bk.transform, "T", fBody, 28, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, -3, 44, 44); bt.text = "‹";
            var h = Txt(ct, "Title", fDisp, 26, PInk); At(h.rectTransform, px + 56, y, iw - 56, 44); h.text = d.page == "records" ? "Course records" : d.page == "rankings" ? "Rankings" : d.page == "news" ? "Latest" : d.page == "months" ? "Monthly champions" : d.own ? "Your page" : d.who; FitText(h, iw - 56); y += 44 + 16;
        }
        if (d.err)
        {
            var e = Txt(ct, "Err", fBody, 16, PInk, TextAnchor.MiddleCenter); e.horizontalOverflow = HorizontalWrapMode.Wrap; At(e.rectTransform, px, y, iw, 44); e.text = "Couldn’t load the Clubhouse. Check your connection."; y += 52;
            ClubBtn(ct, px, y, iw, 46, "Try again", "club:retry", 2, 17); return y + 46 + 12;
        }
        if (d.loading) { var sk = RT("Skeleton", ct); At(sk, px, y, iw, 9 * 46); SkeletonRows(sk, iw, 46, 9); return y + 9 * 46 + 12; }
        if (d.page == "records") return ClubRecords(ct, view, px, y, iw, cw, d);
        if (d.page == "rankings") return ClubRankings(ct, px, y, iw, d);
        if (d.page == "news") return ClubNewsList(ct, lazy, px, y, iw, d) + 14;
        if (d.page == "months") return ClubMonths(ct, px, y, iw, d);
        if (d.page == "player") return ClubPlayer(ct, lazy, px, y, iw, d);
        return ClubFront(ct, lazy, px, y, iw, d);
    }

    // ---- the front ----
    float ClubFront(RectTransform ct, LazyPics lazy, float px, float y, float iw, ClubData d)
    {
        // this week: a row a golfer, a square a day with the place they came
        ClubHead(ct, px, ref y, iw, "This week", d.weekLeft); y -= 2;
        if (d.week.Count == 0) { var bg = Box(ct, "None", 14, HowBg); At(bg.rectTransform, px, y, iw, 54); Tap(bg, "tab:daily"); var t = Txt(bg.transform, "T", fBody, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 8, 0, iw - 16, 54); t.text = "Nobody has played yet. Take the lead in today’s daily  ›"; FitText(t, iw - 16); y += 54 + 8; }
        else
        {
            float nameW = 74, ptW = 38, sq = Mathf.Min(28, Mathf.Floor((iw - 12 - 18 - nameW - ptW) / 7) - 4), gx = px + 6 + 9 + nameW, top = y; var bg = Box(ct, "Week", 16, HowBg); y += 8;
            for (int i = 0; i < 7; i++) { var t = Txt(ct, "D", fBold, 13, i == d.today ? PInk : PMuted, TextAnchor.MiddleCenter); At(t.rectTransform, gx + i * (sq + 4), y, sq, 16); t.text = "MTWTFSS".Substring(i, 1); }
            var pt = Txt(ct, "P", fBold, 13, PMuted, TextAnchor.MiddleRight); At(pt.rectTransform, px + iw - 6 - 9 - ptW, y, ptW, 16); pt.text = "Pts"; y += 18;
            foreach (var w in d.week)
            {
                var row = Box(ct, "Row", 10, w.me ? Color.white : Color.clear); At(row.rectTransform, px + 6, y, iw - 12, 44); if (w.id >= 0) Tap(row, "club:p:" + w.id);
                var n = Txt(row.transform, "N", fDisp, 17, PInk); At(n.rectTransform, 9, 0, nameW - 6, 44); n.text = w.name; FitText(n, nameW - 6);
                for (int i = 0; i < 7; i++)
                {
                    int p = w.place[i]; var c = Box(row.transform, "Day", 7, Color.white); At(c.rectTransform, 9 + nameW + i * (sq + 4), (44 - sq) / 2, sq, sq);
                    if (p == 0) { c.sprite = Round(7, 1.5f, A(PInk, i == d.today ? .55f : .16f), Color.clear); continue; }
                    c.color = p == 1 ? Sun : p == 2 ? ClubSecond : p == 3 ? ClubThird : A(PInk, .08f); var t = Txt(c.transform, "T", fBold, 14, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, sq, sq); t.text = p.ToString();
                }
                var v = Txt(row.transform, "V", fDisp, 21, PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 12 - 9 - ptW, 0, ptW, 44); v.text = w.pts.ToString(); y += 46;
            }
            y += 4; At(bg.rectTransform, px, top, iw, y - top); y += 8;
        }
        Para(ct, d.weekNote, fBody, 13, PMuted, px, ref y, iw, 22);
        if (d.months.Count > 0)
        {   // the last three months' champions, the latest first
            ClubHead(ct, px, ref y, iw, "Monthly champions", "See all", "club:months"); float w = (iw - 16) / 3, h = 92;
            for (int i = 0; i < d.months.Count && i < 3; i++)
            {
                var q = d.months[i]; var b = Box(ct, "Month", 14, i == 0 ? Sun : HowBg); At(b.rectTransform, px + i * (w + 8), y, w, h); Tap(b, "club:months");
                var m = Txt(b.transform, "M", fBold, 14, i == 0 ? PInk : PMuted, TextAnchor.MiddleCenter); At(m.rectTransform, 4, 10, w - 8, 18); m.text = q.month; FitText(m, w - 8);
                var n = Txt(b.transform, "N", fDisp, 21, PInk, TextAnchor.MiddleCenter); At(n.rectTransform, 5, 30, w - 10, 28); n.text = q.who; FitText(n, w - 10);
                var p = Txt(b.transform, "P", fBody, 14, i == 0 ? PInk : PMuted, TextAnchor.MiddleCenter); At(p.rectTransform, 4, 61, w - 8, 18); p.text = q.pts;
            }
            y += h + 8; Para(ct, d.monthNote, fBody, 13, PMuted, px, ref y, iw, 22);
        }
        if (d.news.Count > 0) { ClubHead(ct, px, ref y, iw, "Latest", "See all", "club:news"); y = ClubNewsList(ct, lazy, px, y, iw, d) + 18; }
        // the players
        ClubHead(ct, px, ref y, iw, "Players", "Rankings", "club:rankings"); { float top = y; var bg = Box(ct, "Players", 16, HowBg); y += 8;
            var h1 = Txt(ct, "H1", fBold, 13, PMuted); At(h1.rectTransform, px + 16, y, 100, 16); h1.text = "All time"; var h2 = Txt(ct, "H2", fBold, 13, PMuted, TextAnchor.MiddleRight); At(h2.rectTransform, px + iw - 6 - 100 - 80, y, 80, 16); h2.text = "Records";
            var h3 = Txt(ct, "H3", fBold, 13, PMuted, TextAnchor.MiddleRight); At(h3.rectTransform, px + iw - 6 - 28 - 70, y, 70, 16); h3.text = "Average"; y += 18;
            foreach (var r in d.rows)
            {
                var b = Box(ct, "Row", 10, r.me ? Color.white : Color.clear); At(b.rectTransform, px + 6, y, iw - 12, 46); Tap(b, "club:p:" + r.id);
                var n = Txt(b.transform, "N", fBold, 18, PInk); At(n.rectTransform, 10, 0, iw - 12 - 10 - 170, 46); n.text = r.name; FitText(n, iw - 12 - 10 - 170);
                var s = Txt(b.transform, "S", fBody, 17, PInk, TextAnchor.MiddleRight); At(s.rectTransform, iw - 12 - 100 - 60, 0, 60, 46); s.text = r.sub;
                var v = Txt(b.transform, "V", fDisp, 18, PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 12 - 28 - 62, 0, 62, 46); v.text = r.value; FitText(v, 62);
                var c = Txt(b.transform, "C", fBody, 20, PMuted, TextAnchor.MiddleCenter); At(c.rectTransform, iw - 12 - 24, -1, 18, 46); c.text = "›"; y += 46;
            }
            if (d.rows.Count == 0) { var e = Txt(ct, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 40); e.text = "No rounds posted yet"; y += 40; }
            y += 6; At(bg.rectTransform, px, top, iw, y - top); y += 12; }
        // the way to every course's record
        var cr = Box(ct, "Records", 14, Color.white, 2, PInk); At(cr.rectTransform, px, y, iw, 58); Tap(cr, "club:records");
        var c1 = Txt(cr.transform, "N", fDisp, 18, PInk); At(c1.rectTransform, 16, 8, iw - 56, 24); c1.text = "Course records"; var c2 = Txt(cr.transform, "S", fBody, 14, PMuted); At(c2.rectTransform, 16, 32, iw - 56, 18); c2.text = d.recNote; FitText(c2, iw - 56);
        var c3 = Txt(cr.transform, "C", fBody, 22, PInk, TextAnchor.MiddleCenter); At(c3.rectTransform, iw - 36, -1, 24, 58); c3.text = "›"; y += 58;
        return y + 14;
    }
    // the news: what happened, how long ago, and Watch (or Win it back)
    float ClubNewsList(RectTransform ct, LazyPics lazy, float px, float y, float iw, ClubData d)
    {
        if (d.news.Count == 0) { var e = Txt(ct, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = "Nothing yet. Finish a round to get it started."; return y + 44; }
        foreach (var q in d.news)
        {
            ClubRule(ct, px, y, iw); var row = Box(ct, "Item", 8, Color.clear); if (q.open != null) Tap(row, q.open); float bw = q.btn != null ? BtnW(q.btn) : 0, tw = iw - 74 - (bw > 0 ? bw + 10 : 0), ty = 9;
            Para(row.transform, q.text, fBold, 16, PInk, 74, ref ty, tw, 1); Para(row.transform, q.sub, fBody, 13, PMuted, 74, ref ty, tw, 9); float h = Mathf.Max(64, ty); At(row.rectTransform, px, y, iw, h);
            ClubPic(lazy, row.transform, q.cid, 0, Mathf.Round((h - 48) / 2), 64, 48); if (q.btn != null) ClubBtn(row.transform, iw - bw, Mathf.Round((h - 44) / 2), bw, 44, q.btn, q.ev, q.hot ? 0 : 2); y += h;
        }
        return y;
    }

    // ---- every month: its champion, and everyone's points ----
    float ClubMonths(RectTransform ct, float px, float y, float iw, ClubData d)
    {
        foreach (var q in d.months)
        {
            ClubHead(ct, px, ref y, iw, q.month, q.who); var bg = Box(ct, "Month", 16, HowBg); float top = y; y += 8;
            var h1 = Txt(ct, "H1", fBold, 13, PMuted, TextAnchor.MiddleRight); At(h1.rectTransform, px + iw - 12 - 74 - 100, y, 100, 16); h1.text = "Dailies won"; var h2 = Txt(ct, "H2", fBold, 13, PMuted, TextAnchor.MiddleRight); At(h2.rectTransform, px + iw - 16 - 60, y, 60, 16); h2.text = "Points"; y += 18;
            foreach (var r in q.rows)
            {
                var b = Box(ct, "Row", 10, r.me ? Color.white : Color.clear); At(b.rectTransform, px + 6, y, iw - 12, 44); if (r.id >= 0) Tap(b, "club:p:" + r.id);
                var k = Txt(b.transform, "K", fDisp, 17, PMuted, TextAnchor.MiddleCenter); At(k.rectTransform, 0, 0, 34, 44); k.text = r.rank; var n = Txt(b.transform, "N", fBold, 17, PInk); At(n.rectTransform, 36, 0, iw - 12 - 36 - 140, 44); n.text = r.name; FitText(n, iw - 12 - 36 - 140);
                var s = Txt(b.transform, "S", fBody, 17, PInk, TextAnchor.MiddleRight); At(s.rectTransform, iw - 12 - 74 - 54, 0, 48, 44); s.text = r.sub; var v = Txt(b.transform, "V", fDisp, 19, PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 12 - 10 - 56, 0, 56, 44); v.text = r.value; y += 44;
            }
            y += 6; At(bg.rectTransform, px, top, iw, y - top); y += 20;
        }
        Para(ct, "The daily scores 3, 2 and 1. Level on points, the most dailies won takes the month.", fBody, 13, PMuted, px, ref y, iw, 14); return y;
    }

    // ---- the rankings ----
    float ClubRankings(RectTransform ct, float px, float y, float iw, ClubData d)
    {
        string[] names = { "Average", "Best round", "Birdies" }; float bw = (iw - 12) / 3;
        for (int i = 0; i < 3; i++)
        {
            bool on = d.sort == i; var b = Box(ct, "Sort", 12, Color.white, 2, PInk); b.sprite = Round(12, 2, PInk, on ? Sun : PaperC); At(b.rectTransform, px + i * (bw + 6), y, bw, 44); if (!on) Tap(b, "club:sort:" + i);
            var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, bw, 44); t.text = names[i];
        }
        y += 44 + 8;
        var h1 = Txt(ct, "H1", fBold, 13, PMuted); At(h1.rectTransform, px + 10, y, 120, 16); h1.text = "Player";
        var h2 = Txt(ct, "H2", fBold, 13, PMuted, TextAnchor.MiddleRight); At(h2.rectTransform, px + iw - 170, y, 160, 16); h2.text = d.valueHead; y += 20;
        if (d.rows.Count == 0) { var e = Txt(ct, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = "No rounds posted yet"; return y + 56; }
        var bg = Box(ct, "List", 14, HowBg); float top = y; y += 4;
        for (int i = 0; i < d.rows.Count && i < 200; i++)
        {
            if (i == d.split) { var n = Txt(ct, "Split", fBold, 13, PMuted); At(n.rectTransform, px + 12, y + 8, iw - 24, 18); n.text = d.splitNote; y += 32; }
            var r = d.rows[i]; var b = Box(ct, "Row", 10, r.me ? Color.white : Color.clear); At(b.rectTransform, px + 4, y, iw - 8, 46); Tap(b, "club:p:" + r.id);
            var k = Txt(b.transform, "K", fDisp, 18, PMuted, TextAnchor.MiddleCenter); At(k.rectTransform, 0, 0, 36, 46); k.text = r.rank;
            var nm = Txt(b.transform, "N", fBody, 17, PInk); nm.text = r.name; float nw = Mathf.Min(Mathf.Ceil(nm.preferredWidth) + 1, iw - 8 - 38 - 170); At(nm.rectTransform, 38, 0, nw, 46); FitText(nm, nw);
            var s = Txt(b.transform, "S", fBody, 13, PMuted); At(s.rectTransform, 38 + nw + 6, 1, 90, 46); s.text = "· " + r.sub;
            var v = Txt(b.transform, "V", fDisp, 19, PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 8 - 24 - 62, 0, 62, 46); v.text = r.value;
            var c = Txt(b.transform, "C", fBody, 20, PMuted, TextAnchor.MiddleCenter); At(c.rectTransform, iw - 8 - 22, -1, 18, 46); c.text = "›"; y += 46;
        }
        y += 4; At(bg.rectTransform, px, top, iw, y - top); return y + 14;
    }

    // ---- every course's record ----
    float ClubRecords(RectTransform ct, RectTransform view, float px, float y, float iw, float cw, ClubData d)
    {
        int all = d.shareMore; foreach (var q in d.share) all += q.n;
        if (all > 0)
        {   // who holds how many: one bar, and their names under it
            Color[] bar = { PInk, ClubBlue, PCoral }, txt = { PInk, ClubBlueT, PCoral }; float x = px, k = (iw - 2 * d.share.Count) / all, nw = iw / Mathf.Max(1, d.share.Count); var tr = Box(ct, "Share", 7, A(PInk, .15f)); At(tr.rectTransform, px, y, iw, 14);
            for (int i = 0; i < d.share.Count; i++)
            {
                var q = d.share[i]; var b = Box(ct, "Part", 5, bar[i]); At(b.rectTransform, x, y, Mathf.Max(10, q.n * k), 14); x += Mathf.Max(10, q.n * k) + 2;
                var hit = Box(ct, "Name", 0, Color.clear); At(hit.rectTransform, px + i * nw, y + 14, nw, 40); if (q.id >= 0) Tap(hit, "club:p:" + q.id);
                var t = Txt(hit.transform, "T", fBold, 16, txt[i], i == 0 ? TextAnchor.MiddleLeft : i == d.share.Count - 1 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, nw, 40); t.text = q.name + " " + q.n + "  ›"; FitText(t, nw - 4);
            }
            y += 14 + 40 + 6;
        }
        ClubSeg(ct, px, ref y, iw, new[] { "To win · " + d.winN, "Yours · " + d.yoursN, "All" }, d.seg);
        if (d.seg != 2) { clubRes = RT("Courses", ct); return ClubCourses(view, px, y, iw, cw, d, ""); }
        // all of them: find a course, the list narrows as you type
        var box = Box(ct, "Search", 14, Color.white, 2, PInk); At(box.rectTransform, px, y, iw, 44); box.raycastTarget = true;
        var ln = Pic(box.transform, "Lens", Lens()); At(ln.rectTransform, 11, 11, 22, 22);
        var tx = Txt(box.transform, "Text", fBody, 17, PInk); At(tx.rectTransform, 42, 0, iw - 54, 44); tx.supportRichText = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        var ph = Txt(box.transform, "Ph", fBody, 17, PMuted); At(ph.rectTransform, 42, 0, iw - 54, 44); ph.text = "Find a course";
        var inp = box.gameObject.AddComponent<InputField>(); inp.transition = Selectable.Transition.None; inp.targetGraphic = box; inp.textComponent = tx; inp.placeholder = ph;
        inp.characterLimit = 40; inp.lineType = InputField.LineType.SingleLine; inp.caretColor = PInk; inp.customCaretColor = true; inp.selectionColor = A(Sun, .45f); inp.shouldHideMobileInput = false;
        var nav = inp.navigation; nav.mode = Navigation.Mode.None; inp.navigation = nav; inp.text = d.query ?? ""; clubIn = inp; y += 44 + 10;
        clubRes = RT("Courses", ct); float ry = y;
        inp.onValueChanged.AddListener(s => { onHome?.Invoke("club:q:" + s); ct.sizeDelta = new Vector2(cw, ClubCourses(view, px, ry, iw, cw, d, s) + 14); });
        return ClubCourses(view, px, ry, iw, cw, d, d.query);
    }
    // a list of courses, with its headings; returns where it ends
    float ClubCourses(RectTransform view, float px, float ry, float iw, float cw, ClubData d, string q)
    {
        for (int i = clubRes.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(clubRes.GetChild(i).gameObject);
        q = (q ?? "").Trim().ToLowerInvariant(); var L = q == "" ? d.courses : d.courses.FindAll(c => c.name.ToLowerInvariant().Contains(q) || c.town.ToLowerInvariant().Contains(q));
        var hold = RT("Lazy", clubRes); var lazy = hold.gameObject.AddComponent<LazyPics>(); lazy.view = view; float y = 0;
        if (L.Count == 0) { var e = Txt(clubRes, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = q != "" ? "No course matches" : d.none ?? "No records yet"; y += 44; }
        for (int i = 0; i < L.Count; i++)
        {
            // a tap on the row opens the course's records; Play goes straight to a round there (Cam: from any of these lists)
            var c = L[i]; if (q == "" && d.heads.TryGetValue(i, out var hd)) { if (i > 0) y += 16; ClubHead(clubRes, px, ref y, iw, hd); }
            ClubRule(clubRes, px, y, iw); var b = Box(clubRes, "Course", 8, Color.clear); At(b.rectTransform, px, y, iw, 62); Tap(b, "club:course:" + c.id);
            const float pw = 58, sw = 62; bool col = !c.play && !string.IsNullOrEmpty(c.score);   // col: the score has its own column (the ones to win say it in words)
            ClubPic(lazy, b.transform, c.id, 0, 8, 62, 46); string s2 = c.play && !string.IsNullOrEmpty(c.score) ? c.who + " · " + c.score : c.who; float tw = iw - 72 - pw - 8 - (col ? sw + 6 : 0);
            var n = Txt(b.transform, "N", fBold, 17, PInk); At(n.rectTransform, 72, 11, tw, 20); n.text = c.name; FitText(n, tw);
            var w = Txt(b.transform, "W", c.me ? fBold : fBody, 14, c.me ? PInk : PMuted); At(w.rectTransform, 72, 33, tw, 18); w.text = s2; FitText(w, tw);
            if (col)
            {
                float x = iw - pw - 10 - sw; var v = Txt(b.transform, "V", fDisp, 20, PInk, TextAnchor.MiddleRight); At(v.rectTransform, x, c.sub != null ? 9 : 0, sw, c.sub != null ? 24 : 62); v.text = c.score;
                if (c.sub != null) { var u = Txt(b.transform, "U", fBody, 14, PMuted, TextAnchor.MiddleRight); At(u.rectTransform, x, 33, sw, 18); u.text = c.sub; FitText(u, sw); }
            }
            ClubBtn(b.transform, iw - pw, 9, pw, 44, "Play", "club:play:" + c.id, 1, 16);
            y += 62;
        }
        At(hold, 0, 0, 1, 1); At(clubRes, 0, ry, cw, y); return ry + y + 14;
    }

    // ---- a golfer ----
    float ClubPlayer(RectTransform ct, LazyPics lazy, float px, float y, float iw, ClubData d)
    {
        string recs = "Records · " + d.yoursN;
        if (d.versus) ClubSeg(ct, px, ref y, iw, new[] { "You v them", recs, "Stats" }, d.seg);
        else
        {   // (your own page, or with no rounds of yours to compare: records and stats)
            var tr = Box(ct, "Switch", 16, HowBg); At(tr.rectTransform, px, y, iw, 50); float sw = (iw - 10) / 2;
            for (int i = 0; i < 2; i++) { bool o = i == 0; var b = Box(tr.transform, "S" + i, 13, o ? PInk : Color.clear); At(b.rectTransform, 3 + i * (sw + 4), 3, sw, 44); if (!o) Tap(b, "club:seg:2"); var t = Txt(b.transform, "T", fBold, 16, o ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 2, 0, sw - 4, 44); t.text = o ? recs : "Stats"; }
            y += 50 + 14;
        }
        if (d.seg == 0)
        {
            var yu = Txt(ct, "You", fBold, 14, PInk); At(yu.rectTransform, px, y, iw / 2, 18); yu.text = "You"; var th = Txt(ct, "Them", fBold, 14, ClubBlueT, TextAnchor.MiddleRight); At(th.rectTransform, px + iw / 2, y, iw / 2, 18); th.text = d.who; FitText(th, iw / 2 - 8); y += 22;
            foreach (var q in d.bars)
            {
                var a = Txt(ct, "A", fDisp, 21, PInk); At(a.rectTransform, px, y, 64, 26); a.text = q.a; var b = Txt(ct, "B", fDisp, 21, ClubBlueT, TextAnchor.MiddleRight); At(b.rectTransform, px + iw - 64, y, 64, 26); b.text = q.b;
                var l = Txt(ct, "L", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(l.rectTransform, px + 64, y + 1, iw - 128, 26); l.text = q.label; FitText(l, iw - 132); y += 29;
                float w = Mathf.Clamp(iw * q.f, 0, iw); if (w > 0) { var p1 = Box(ct, "P1", 5, PInk); At(p1.rectTransform, px, y, Mathf.Max(10, w - 1), 10); } if (iw - w > 0) { var p2 = Box(ct, "P2", 5, ClubBlue); float w2 = Mathf.Max(10, iw - w - 1); At(p2.rectTransform, px + iw - w2, y, w2, 10); } y += 10 + 14;
            }
            y += 6;
            if (d.days.Count > 0)
            {
                ClubHead(ct, px, ref y, iw, "Last dailies"); y -= 2;
                foreach (var q in d.days)
                {
                    ClubRule(ct, px, y, iw); var n = Txt(ct, "N", fBold, 16, PInk); At(n.rectTransform, px, y, iw - 108, 44); n.text = q.course; float nw = Mathf.Min(Mathf.Ceil(n.preferredWidth) + 1, iw - 108 - 58); At(n.rectTransform, px, y, nw, 44); FitText(n, nw);
                    var s = Txt(ct, "S", fBody, 14, PMuted); At(s.rectTransform, px + nw + 8, y + 1, 50, 44); s.text = q.day;
                    for (int i = 0; i < 2; i++) { bool win = i == 0 ? q.cmp < 0 : q.cmp > 0; var b = Box(ct, "Sc", 8, win ? Sun : Color.clear); At(b.rectTransform, px + iw - 100 + i * 52, y + 7, 48, 30); var t = Txt(b.transform, "T", fDisp, 18, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, 48, 30); t.text = i == 0 ? q.a : q.b; }
                    y += 44;
                }
                y += 18;
            }
            if (d.hot.cid != null)
            {
                var bg = Box(ct, "Hot", 16, HowBg); At(bg.rectTransform, px, y, iw, 88); Tap(bg, "club:course:" + d.hot.cid); ClubPic(lazy, bg.transform, d.hot.cid, 12, 12, 84, 64); float tw = iw - 108 - 84, ty = 12;
                var n = Txt(bg.transform, "N", fDisp, 18, PInk); At(n.rectTransform, 108, ty, tw, 24); n.text = d.hot.name; FitText(n, tw); ty += 25; Para(bg.transform, d.hot.sub, fBody, 14, PMuted, 108, ref ty, tw, 0);
                ClubBtn(bg.transform, iw - 76, 22, 64, 44, "Play", "club:play:" + d.hot.cid, 1, 16); y += 88 + 14;
            }
            return y;
        }
        if (d.courses.Count > 1)
        {
            string[] names = { "Easiest to take", "Newest", "A to Z" }; int i0 = d.versus ? 0 : 1, sel = !d.versus && d.recSort == 0 ? 1 : d.recSort; float bw = (iw - 6 * (2 - i0)) / (3 - i0);
            for (int i = i0; i < 3; i++) { bool on = sel == i; var b = Box(ct, "Sort", 12, Color.white, 2, PInk); b.sprite = Round(12, 2, PInk, on ? Sun : PaperC); At(b.rectTransform, px + (i - i0) * (bw + 6), y, bw, 44); if (!on) Tap(b, "club:recsort:" + i); var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 3, 0, bw - 6, 44); t.text = names[i]; FitText(t, bw - 6); }
            y += 44 + 12;
        }
        clubRes = RT("Courses", ct); return ClubCourses(lazy.view, px, y, iw, iw + 2 * px, d, "");
    }
}

// pictures in a long scrolling list, loaded as they come near the screen (one a frame), so 90 courses don't all load at once
public class LazyPics : MonoBehaviour
{
    public RectTransform view; public readonly List<(RawImage im, string path)> pics = new List<(RawImage, string)>();
    readonly Vector3[] a = new Vector3[4], b = new Vector3[4];
    void LateUpdate()
    {
        if (!view || pics.Count == 0) return; view.GetWorldCorners(a); float pad = (a[1].y - a[0].y) * .4f;
        for (int i = 0; i < pics.Count; i++)
        {
            var im = pics[i].im; if (!im) { pics.RemoveAt(i--); continue; }
            im.rectTransform.GetWorldCorners(b); if (b[1].y < a[0].y - pad || b[0].y > a[1].y + pad) continue;
            var t = Resources.Load<Texture2D>(pics[i].path); if (t) { im.texture = t; im.color = Color.white; } pics.RemoveAt(i); return;
        }
    }
}
