using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* Drawing the Clubhouse tab (Clubhouse.cs fills ClubData): your player card, the Players / Course records switch, then the list. */
public partial class Hud
{
    public class ClubRow { public int id; public string rank, name, sub, value; public bool me; }
    public class ClubCourse { public string id, name, town, who, score; public bool me, open; }
    public class ClubData
    {
        public bool loading, err, recLoading; public string mineLine; public (string v, string l, bool dark)[] mineTiles;
        public int who = -1;   // the holder whose records alone are listed (its place in holders)
        public int tab, sort, split; public string valueHead, splitNote, query;       // split: the rows from here on aren't ranked
        public List<ClubRow> rows = new List<ClubRow>(); public List<(int id, string name, string held, bool me)> holders = new List<(int, string, string, bool)>(); public List<ClubCourse> courses = new List<ClubCourse>();
    }
    InputField clubIn; RectTransform clubRes;
    public bool ClubTyping => clubIn && clubIn.isFocused;
    float ClubTab(RectTransform ct, RectTransform view, float px, float y, float iw, float cw, ClubData d)
    {
        // your player card
        float mh = d.mineTiles != null ? 116 : 58;
        var lp = Box(ct, "Lip", 16, PInk); At(lp.rectTransform, px, y + 3, iw, mh);
        var m = Box(ct, "Mine", 16, Color.white, 2.5f, PInk); m.sprite = Round(16, 2.5f, PInk, Color.white); At(m.rectTransform, px, y, iw, mh); Tap(m, "club:mine");
        Badge(m.transform, 10, 10, 38, "card");
        var mn = Txt(m.transform, "N", fDisp, 19, PInk); At(mn.rectTransform, 60, 8, iw - 100, 24); mn.text = "Your player card";
        var ms = Txt(m.transform, "S", fBody, 13, PMuted); At(ms.rectTransform, 60, 32, iw - 100, 16); ms.text = d.mineLine ?? ""; FitText(ms, iw - 100);
        var mc = Txt(m.transform, "C", fBody, 26, PInk, TextAnchor.MiddleCenter); At(mc.rectTransform, iw - 36, 0, 26, 58); mc.text = "›";
        if (d.mineTiles != null) StatTiles(m.transform, 10, 56, iw - 20, d.mineTiles, 0, 3);
        y += mh + 3 + 14;
        // Players | Course records
        var tr = Box(ct, "Switch", 16, HowBg); At(tr.rectTransform, px, y, iw, 50); float sw = (iw - 10) / 2;
        for (int i = 0; i < 2; i++)
        {
            bool on = d.tab == i; var b = Box(tr.transform, "S" + i, 13, on ? PInk : Color.clear); At(b.rectTransform, 3 + i * (sw + 4), 3, sw, 44); if (!on) Tap(b, "club:tab:" + i);
            var t = Txt(b.transform, "T", fDisp, 17, on ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, sw, 44); t.text = i == 0 ? "Players" : "Course records";
        }
        y += 50 + 14;
        if (d.err)
        {
            var e = Txt(ct, "Err", fBody, 16, PInk, TextAnchor.MiddleCenter); e.horizontalOverflow = HorizontalWrapMode.Wrap; At(e.rectTransform, px, y, iw, 44); e.text = "Couldn’t load the Clubhouse. Check your connection."; y += 52;
            var r = Box(ct, "Retry", 14, Color.clear, 2, PInk); At(r.rectTransform, px, y, iw, 46); Tap(r, "club:retry"); var rt = Txt(r.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(rt.rectTransform, 0, 0, iw, 46); rt.text = "Try again";
            return y + 46 + 12;
        }
        return d.tab == 0 ? ClubPlayers(ct, px, y, iw, d) : ClubRecords(ct, view, px, y, iw, cw, d);
    }
    float ClubPlayers(RectTransform ct, float px, float y, float iw, ClubData d)
    {
        string[] names = { "Average", "Best round", "Birdies" }; float bw = (iw - 12) / 3;
        for (int i = 0; i < 3; i++)
        {
            bool on = d.sort == i; var b = Box(ct, "Sort", 12, Color.white, 2, PInk); b.sprite = Round(12, 2, PInk, on ? Sun : PaperC); At(b.rectTransform, px + i * (bw + 6), y, bw, 44); if (!on) Tap(b, "club:sort:" + i);
            var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, bw, 44); t.text = names[i];
        }
        y += 44 + 8;
        var h1 = Txt(ct, "H1", fBold, 12, PMuted); At(h1.rectTransform, px + 10, y, 120, 16); h1.text = "Player";
        var h2 = Txt(ct, "H2", fBold, 12, PMuted, TextAnchor.MiddleRight); At(h2.rectTransform, px + iw - 170, y, 160, 16); h2.text = d.valueHead; y += 20;
        if (d.loading) { var sk = RT("Skeleton", ct); At(sk, px, y, iw, 8 * 46); SkeletonRows(sk, iw, 46, 8); return y + 8 * 46 + 12; }
        if (d.rows.Count == 0) { var e = Txt(ct, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = "No rounds posted yet"; return y + 56; }
        var bg = Box(ct, "List", 14, A(PInk, .05f)); float top = y; y += 4;
        for (int i = 0; i < d.rows.Count && i < 200; i++)
        {
            if (i == d.split) { var n = Txt(ct, "Split", fBold, 12, PMuted); At(n.rectTransform, px + 12, y + 8, iw - 24, 18); n.text = d.splitNote; y += 32; }
            var r = d.rows[i]; Color fc = r.me ? Cream : PInk, sc = r.me ? A(Cream, .8f) : PMuted;
            var b = Box(ct, "Row", 10, r.me ? PInk : Color.clear); At(b.rectTransform, px + 4, y, iw - 8, 46); Tap(b, "club:p:" + r.id);
            var k = Txt(b.transform, "K", fDisp, 18, sc, TextAnchor.MiddleCenter); At(k.rectTransform, 0, 0, 36, 46); k.text = r.rank;
            var nm = Txt(b.transform, "N", fBody, 17, fc); nm.text = r.name; float nw = Mathf.Min(Mathf.Ceil(nm.preferredWidth) + 1, iw - 8 - 38 - 170); At(nm.rectTransform, 38, 0, nw, 46); FitText(nm, nw);
            var s = Txt(b.transform, "S", fBody, 13, sc); At(s.rectTransform, 38 + nw + 6, 1, 90, 46); s.text = "· " + r.sub;
            var v = Txt(b.transform, "V", fDisp, 19, r.me ? Sun : PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 8 - 24 - 62, 0, 62, 46); v.text = r.value;
            var c = Txt(b.transform, "C", fBody, 20, sc, TextAnchor.MiddleCenter); At(c.rectTransform, iw - 8 - 22, -1, 18, 46); c.text = "›";
            y += 46;
        }
        y += 4; At(bg.rectTransform, px, top, iw, y - top); return y + 14;
    }
    float ClubRecords(RectTransform ct, RectTransform view, float px, float y, float iw, float cw, ClubData d)
    {
        if (d.courses.Count == 0)
        {
            if (d.recLoading) { var sk = RT("Skeleton", ct); At(sk, px, y, iw, 8 * 46); SkeletonRows(sk, iw, 46, 8); return y + 8 * 46 + 12; }
            var e = Txt(ct, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = "Couldn’t load the course records"; return y + 56;
        }
        if (d.holders.Count > 0)
        {
            var hd = Txt(ct, "HH", fBold, 13, PCoral); At(hd.rectTransform, px, y, iw, 16); hd.text = d.who >= 0 ? d.holders[d.who].name + "’s course records" : "Most records held";
            if (d.who >= 0) { var al = Box(ct, "All", 0, Color.clear); At(al.rectTransform, px + iw - 110, y - 14, 110, 38); Tap(al, "club:who:-1"); var at = Txt(al.transform, "T", fBold, 14, PInk, TextAnchor.MiddleRight); At(at.rectTransform, 0, 2, 110, 38); at.text = "Show all"; }
            y += 24; float bw = (iw - 16) / 3;
            for (int i = 0; i < d.holders.Count; i++)
            {
                var q = d.holders[i]; bool on = i == d.who; var b = Box(ct, "Holder", 14, Color.white, 2, PInk); b.sprite = Round(14, 2, PInk, on ? PInk : i == 0 && d.who < 0 ? Sun : Color.white); At(b.rectTransform, px + i * (bw + 8), y, bw, 58); if (q.id >= 0) Tap(b, "club:who:" + q.id);
                var n = Txt(b.transform, "N", fBold, 13, on ? Cream : PInk); At(n.rectTransform, 11, 7, bw - 18, 17); n.text = (i + 1) + " · " + q.name; FitText(n, bw - 18);
                var v = Txt(b.transform, "V", fDisp, 21, on ? Sun : PInk); At(v.rectTransform, 11, 26, bw - 18, 26); v.text = q.held;
            }
            y += 58 + 14;
        }
        // find a course: the list narrows as you type
        var box = Box(ct, "Search", 14, Color.white, 2, PInk); At(box.rectTransform, px, y, iw, 44); box.raycastTarget = true;
        var ln = Pic(box.transform, "Lens", Lens()); At(ln.rectTransform, 11, 11, 22, 22);
        var tx = Txt(box.transform, "Text", fBody, 17, PInk); At(tx.rectTransform, 42, 0, iw - 54, 44); tx.supportRichText = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        var ph = Txt(box.transform, "Ph", fBody, 17, PMuted); At(ph.rectTransform, 42, 0, iw - 54, 44); ph.text = "Find a course";
        var inp = box.gameObject.AddComponent<InputField>(); inp.transition = Selectable.Transition.None; inp.targetGraphic = box; inp.textComponent = tx; inp.placeholder = ph;
        inp.characterLimit = 40; inp.lineType = InputField.LineType.SingleLine; inp.caretColor = PInk; inp.customCaretColor = true; inp.selectionColor = A(Sun, .45f); inp.shouldHideMobileInput = false;
        var nav = inp.navigation; nav.mode = Navigation.Mode.None; inp.navigation = nav; inp.text = d.query ?? ""; clubIn = inp; y += 44 + 8;
        clubRes = RT("Courses", ct); float ry = y;
        inp.onValueChanged.AddListener(s => { onHome?.Invoke("club:q:" + s); ct.sizeDelta = new Vector2(cw, ClubCourses(view, px, ry, iw, cw, d.courses, s) + 14); });
        return ClubCourses(view, px, ry, iw, cw, d.courses, d.query);
    }
    // the courses under the search; returns where they end
    float ClubCourses(RectTransform view, float px, float ry, float iw, float cw, List<ClubCourse> all, string q)
    {
        for (int i = clubRes.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(clubRes.GetChild(i).gameObject);
        q = (q ?? "").Trim().ToLowerInvariant(); var L = q == "" ? all : all.FindAll(c => c.name.ToLowerInvariant().Contains(q) || c.town.ToLowerInvariant().Contains(q));
        var bg = Box(clubRes, "List", 14, A(PInk, .05f)); float y = 4; var lazy = bg.gameObject.AddComponent<LazyPics>(); lazy.view = view;
        if (L.Count == 0) { var e = Txt(clubRes, "E", fBody, 15, PMuted, TextAnchor.MiddleCenter); At(e.rectTransform, px, y, iw, 44); e.text = "No course matches"; y += 44; }
        foreach (var c in L)
        {
            var b = Box(clubRes, "Course", 12, c.me ? PInk : Color.clear); At(b.rectTransform, px + 4, y, iw - 8, 58); Tap(b, "club:course:" + c.id); Color fc = c.me ? Cream : PInk, sc = c.me ? A(Cream, .8f) : PMuted;
            var p = Pic(b.transform, "Pic", null); p.color = A(PInk, .12f); At(p.rectTransform, 6, 7, 72, 44); p.uvRect = new Rect(.04f, 0, .92f, 1); lazy.pics.Add((p, c.id + "/hero"));
            var n = Txt(b.transform, "N", fBold, 16, fc); At(n.rectTransform, 88, 9, iw - 8 - 88 - 82, 20); n.text = c.name; FitText(n, iw - 8 - 88 - 82);
            var w = Txt(b.transform, "W", fBody, 13, sc); At(w.rectTransform, 88, 30, iw - 8 - 88 - 82, 17); w.text = c.who; FitText(w, iw - 8 - 88 - 82);
            var v = Txt(b.transform, "V", fDisp, 19, c.me ? Sun : PInk, TextAnchor.MiddleRight); At(v.rectTransform, iw - 8 - 24 - 56, 0, 56, 58); v.text = c.score;
            var g = Txt(b.transform, "C", fBody, 20, sc, TextAnchor.MiddleCenter); At(g.rectTransform, iw - 8 - 22, -1, 18, 58); g.text = "›";
            y += 58;
        }
        y += 4; At(bg.rectTransform, px, 0, iw, y); At(clubRes, 0, ry, cw, y); return ry + y;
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
