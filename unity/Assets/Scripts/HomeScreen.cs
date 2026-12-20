using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* The home screen (the web game's #menuM, home-screen.js), the Courses tab: a paper card over the dark page, scrolling, with
     the golfer row (portrait, name, trait: change golfer), the course picture with its line (course · tees · par) and name,
     the US map with the states that have courses (the current course's state in coral) and a badge per state; tap a badge for that
     state's courses (a picture card each, the current one dark), then New round / Continue round / Play a hole (a grid of the 18).
   The pictures are the web's own (export_home.js: the map, rendered by the web game; COURSE_IMG; CHAR_PIC). Buttons fire on release
   (UI Button), so the card can be scrolled with a finger on them. What a tap means is up to the game: onHome("state:MN") etc. */
public partial class Hud
{
    public class HomeData
    {
        public string golferName, golferSub; public Texture golferPic; public string bagLine;
        public Texture hero; public string heroLine, heroName;
        public string curState;                 // the current course's state (coral on the map)
        public int dreamN;                      // how many Dream courses (state "DR", pipeline/dream): a card under the map
        public string state;                    // the state whose courses are shown (null: the map)
        public List<(string id, string name, string town, Texture pic, bool on, string tag)> courses;   // tag: a round in progress there ("Hole 14")
        public List<(string id, string name, string line)> rounds;   // rounds going at other courses (Rounds in progress)
        public int[] holePars, holeYards;       // the hole picker (null: the main buttons), each hole's par and yards
        public string saveNote, warn; public bool hasSave;
        public string footer;
        public int saved;                       // how many saved shots (Saved shots (n) under the course buttons when there are any)
        public string tab = "courses";          // "courses" or "daily" (the web's Courses / Daily tabs)
        public Texture dailyHero; public string dailyName, dailyBtn, dailySub, dailyNote;
        public bool dailyHold;                  // the owner's phone: holding Daily round for 2.5 s clears today's round here
    }
    public Action<string> onHome;
    RectTransform home, homeContent;
    public bool HomeOpen => home != null;
    [Serializable] class MapState { public string name; public float[] box; }
    Dictionary<string, float[]> mapBoxes; float mapW = 330, mapH = 198;
    void LoadMap()
    {
        if (mapBoxes != null) return; mapBoxes = new Dictionary<string, float[]>();
        var ta = Resources.Load<TextAsset>("home/map"); if (ta == null) return;
        var j = (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text);
        mapW = Convert.ToSingle(j["w"]); mapH = Convert.ToSingle(j["h"]);
        foreach (var kv in (Dictionary<string, object>)j["states"])
        {
            var b = (List<object>)((Dictionary<string, object>)kv.Value)["box"]; var f = new float[4]; for (int i = 0; i < 4; i++) f[i] = Convert.ToSingle(b[i]); mapBoxes[kv.Key] = f;
        }
    }
    public void HideHome() { if (home) UnityEngine.Object.Destroy(home.gameObject); home = null; homeContent = null; }
    static Texture2D heroShade;
    // a button that fires on release (scrolling over it doesn't press it)
    void Tap(Graphic g, string ev)
    {
        g.raycastTarget = true; var b = g.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = g;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav; b.onClick.AddListener(() => onHome?.Invoke(ev));
    }
    void HoldOn(GameObject g, string ev)
    {
        var h = g.AddComponent<HoldPress>(); h.onHold = () => onHome?.Invoke(ev);
        var b = g.GetComponent<Button>(); if (b) { b.onClick.RemoveAllListeners(); b.onClick.AddListener(() => { if (h.Used) { h.Used = false; return; } onHome?.Invoke("daily"); }); }
    }
    public void ShowHome(HomeData d, bool keepScroll = false)
    {
        float keepY = keepScroll && homeContent ? homeContent.anchoredPosition.y : 0;
        HideChoice(); HidePaper(); HideHome(); LoadMap();
        var bg = Box(root, "Home", 0, Hex("#0b1b28")); home = At(bg.rectTransform, 0, 0, W, Hh); bg.raycastTarget = true;
        var sa = Screen.safeArea; float sBot = sa.yMin / K;
        float cw = Mathf.Min(W - 24, 440), top = STop + 12, ch = Hh - top - sBot - 12;
        var card = Box(home, "Card", 22, PaperC); At(card.rectTransform, (W - cw) / 2, top, cw, ch); card.raycastTarget = true;
        card.gameObject.AddComponent<RectMask2D>();
        // (Dec 2026: the round's buttons stay at the bottom of the card, so the course's options are never a scroll away)
        bool bar = d.tab != "daily" && d.holePars == null; float barH = bar ? 12 + (string.IsNullOrEmpty(d.saveNote) ? 0 : 22) + 54 + (string.IsNullOrEmpty(d.warn) ? 0 : 22) + 14 : 0;
        var view = RT("View", card.transform); At(view, 0, 0, cw, ch - barH); view.gameObject.AddComponent<RectMask2D>();
        var ct = RT("Content", view); homeContent = ct;
        var sr = card.gameObject.AddComponent<ScrollRect>(); sr.content = ct; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 20; sr.inertia = true; sr.decelerationRate = .12f;
        float px = 18, iw = cw - 36, y = 18;

        // the title
        var tt = Txt(ct, "Title", fDisp, 30, PInk); At(tt.rectTransform, px, y, iw, 36); tt.text = "Golf Go"; y += 36 + 10;
        {   // the tabs (.mtabs): Courses · Daily round
            string[] tl = { "Courses", "Daily round" }, te = { "courses", "daily" }; float tw = (iw - 8) / 2;
            for (int i = 0; i < 2; i++)
            {
                bool on = d.tab == te[i]; var tb = Box(ct, "Tab", 14, on ? PInk : Color.clear, on ? 0 : 2, PInk); if (on) tb.color = PInk;
                At(tb.rectTransform, px + i * (tw + 8), y, tw, 40); Tap(tb, "tab:" + te[i]);
                var t = Txt(tb.transform, "T", fDisp, 18, on ? Sun : PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, tw, 40); t.text = tl[i];
            }
            y += 40 + 12;
        }

        // the golfer row (#mGolfer)
        {
            var row = Box(ct, "Golfer", 14, PaperC, 2, PInk); At(row.rectTransform, px, y, iw, 62); Tap(row, "golfer");
            if (d.golferPic) { var pic = Pic(row.transform, "Pic", (Texture2D)d.golferPic); At(pic.rectTransform, 8, 8, 46, 46); }
            var nm = Txt(row.transform, "Name", fBody, 19, PInk); At(nm.rectTransform, 64, 9, iw - 100, 24); nm.text = d.golferName;
            var sb = Txt(row.transform, "Sub", fBody, 13, PMuted); At(sb.rectTransform, 64, 33, iw - 100, 18); sb.text = d.golferSub;
            var ch2 = Txt(row.transform, "Chev", fBody, 26, PMuted, TextAnchor.MiddleCenter); At(ch2.rectTransform, iw - 34, 0, 26, 62); ch2.text = "›";
            y += 62 + 8;
        }
        if (d.bagLine != null)
        {   // the bag row: the 14 clubs and the models (picked here only, not mid-round)
            var row = Box(ct, "Bag", 14, PaperC, 2, A(PInk, .5f)); At(row.rectTransform, px, y, iw, 48); Tap(row, "bag");
            var nm = Txt(row.transform, "Name", fBold, 15, PInk); At(nm.rectTransform, 14, 6, iw - 60, 20); nm.text = "Your bag";
            var sb = Txt(row.transform, "Sub", fBody, 12, PMuted); At(sb.rectTransform, 14, 26, iw - 60, 16); sb.text = d.bagLine; FitText(sb, iw - 60);
            var ch2 = Txt(row.transform, "Chev", fBody, 24, PMuted, TextAnchor.MiddleCenter); At(ch2.rectTransform, iw - 34, 0, 26, 48); ch2.text = "›";
            y += 48 + 12;
        }
        if (d.tab != "daily" && d.holePars == null && d.rounds != null && d.rounds.Count > 0)
        {   // Rounds in progress (at other courses): tap one to carry on there
            var hd = Txt(ct, "RH", fBold, 12, PCoral); At(hd.rectTransform, px, y, iw, 16); hd.text = "ROUNDS IN PROGRESS"; y += 20;
            foreach (var r in d.rounds)
            {
                var row = Box(ct, "Round", 14, A(PInk, .06f), 2, A(PInk, .18f)); At(row.rectTransform, px, y, iw, 50); Tap(row, "resume:" + r.id);
                var n = Txt(row.transform, "N", fBody, 17, PInk); At(n.rectTransform, 14, 5, iw - 200, 24); n.text = r.name; FitText(n, iw - 200);
                var l = Txt(row.transform, "L", fBody, 12, PMuted); At(l.rectTransform, 14, 27, iw - 200, 16); l.text = r.line;
                var go = Txt(row.transform, "G", fBold, 14, PInk, TextAnchor.MiddleRight); At(go.rectTransform, iw - 112, 0, 98, 50); go.text = "Continue ›";
                // End: the round goes (asked first)
                var end = Box(row.transform, "End", 10, A(PCoral, .1f), 1.5f, A(PCoral, .45f)); At(end.rectTransform, iw - 176, 11, 56, 28); Tap(end, "endround:" + r.id);
                var et = Txt(end.transform, "T", fBold, 13, PCoral, TextAnchor.MiddleCenter); At(et.rectTransform, 0, 0, 56, 28); et.text = "End";
                y += 50 + 8;
            }
            y += 6;
        }
        void Link(string label, string ev)
        {   // .reqlink / .textbtn: underlined, centred
            var b = Box(ct, "Link", 0, Color.clear); At(b.rectTransform, px, y, iw, 34); Tap(b, ev);
            var t = Txt(b.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 34); t.text = label;
            float lw = t.preferredWidth; var ul = Box(b.transform, "U", 0, PInk); At(ul.rectTransform, (iw - lw) / 2, 25, lw, 1.5f); y += 36;
        }
        void Primary(string label, string ev)
        {
            var b = Box(ct, "Primary", 16, PInk); At(b.rectTransform, px, y, iw, 54); Drop(ct, b.rectTransform, 16, 4, Hex("#050e16")); Tap(b, ev);
            var t = Txt(b.transform, "T", fDisp, 24, Sun, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 54); t.text = label; FitText(t, iw - 16); y += 54 + 12;
        }
        void Ghost(string label, string ev)
        {
            var b = Box(ct, "Ghost", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46); Tap(b, ev);
            var t = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(t.rectTransform, 0, 0, iw, 46); t.text = label; y += 46 + 10;
        }
        void Sub(string text, Color c)
        {
            var w = Txt(ct, "Sub", fBody, 13, c, TextAnchor.UpperCenter); w.horizontalOverflow = HorizontalWrapMode.Wrap; w.text = text;
            float h3 = TextH(w, iw); At(w.rectTransform, px, y - 4, iw, h3 + 2); y += h3 + 10;
        }
        if (d.tab == "daily")
        {   // the Daily tab (#tabP): today's course, Daily round, the line under it, the leaderboard
            float hh = Mathf.Round(iw * .42f);
            var hb = Box(ct, "Hero", 14, PInk); At(hb.rectTransform, px, y, iw, hh);
            if (d.dailyHero) { var hp = Pic(hb.transform, "Img", (Texture2D)d.dailyHero); At(hp.rectTransform, 0, 0, iw, hh); float uh = Mathf.Clamp01(.42f * d.dailyHero.width / d.dailyHero.height); hp.uvRect = new Rect(0, (1 - uh) / 2, 1, uh); }   // (the 16:9 picture, cropped to the shorter box)
            if (heroShade == null) heroShade = Tex(4, 64, (x, yy) => new Color(0, 0, 0, Mathf.SmoothStep(0, .62f, (yy / 64f - .35f) / .65f)));
            var sh = Pic(hb.transform, "Shade", heroShade); At(sh.rectTransform, 0, 0, iw, hh);
            var eb = Txt(hb.transform, "Line", fBold, 12, Sun); At(eb.rectTransform, 14, hh - 58, iw - 28, 16); eb.text = "TODAY’S COURSE";
            var nm = Txt(hb.transform, "Name", fBody, 28, Cream); At(nm.rectTransform, 14, hh - 42, iw - 28, 36); nm.text = d.dailyName ?? ""; FitText(nm, iw - 28);
            y += hh + 14;
            Primary(d.dailyBtn ?? "Daily round", "daily");
            if (d.dailyHold) for (int ci2 = ct.childCount - 1; ci2 >= 0; ci2--) if (ct.GetChild(ci2).name == "Primary") { HoldOn(ct.GetChild(ci2).gameObject, "daily-hold"); break; }   // (the owner's hold: nothing on screen hints at it)
            if (!string.IsNullOrEmpty(d.dailySub)) Sub(d.dailySub, PMuted);
            Ghost("Leaderboard", "board");
            if (!string.IsNullOrEmpty(d.dailyNote)) Sub(d.dailyNote, PMuted);
        }
        // the course's picture (#mHeroImg) with its line and name
        if (d.tab != "daily")
        {
            float hh = Mathf.Round(iw * .5625f);
            var hb = Box(ct, "Hero", 14, PInk); At(hb.rectTransform, px, y, iw, hh);
            if (d.hero) { var hp = Pic(hb.transform, "Img", (Texture2D)d.hero); At(hp.rectTransform, 0, 0, iw, hh); }
            if (heroShade == null) heroShade = Tex(4, 64, (x, yy) => new Color(0, 0, 0, Mathf.SmoothStep(0, .62f, (yy / 64f - .35f) / .65f)));
            var sh = Pic(hb.transform, "Shade", heroShade); At(sh.rectTransform, 0, 0, iw, hh);
            var eb = Txt(hb.transform, "Line", fBold, 12, Sun); At(eb.rectTransform, 14, hh - 58, iw - 28, 16); eb.text = (d.heroLine ?? "").ToUpperInvariant();
            var nm = Txt(hb.transform, "Name", fBody, 30, Cream); At(nm.rectTransform, 14, hh - 42, iw - 28, 36); nm.text = d.heroName;
            y += hh + 14;
        }
        if (d.tab == "daily") { }
        else if (d.holePars != null)
        {   // Play a hole (#mHoles): the 18 in a grid, each with its par
            var back = Box(ct, "Back", 16, PaperC, 2, PInk); At(back.rectTransform, px, y, 78, 32); Tap(back, "holes-back");
            var bt = Txt(back.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 78, 32); bt.text = "‹ Back";
            var hdr = Txt(ct, "H", fBody, 22, PInk); At(hdr.rectTransform, px + 90, y, iw - 90, 32); hdr.text = "Play a hole"; y += 32 + 12;
            int cols = 6; bool hy = d.holeYards != null && d.holeYards.Length >= d.holePars.Length; float gw = (iw - (cols - 1) * 8) / cols, gh = hy ? 66 : 54;
            for (int i = 0; i < d.holePars.Length; i++)
            {
                float x = px + (i % cols) * (gw + 8), yy = y + (i / cols) * (gh + 8);
                var c = Box(ct, "Hole", 12, PaperC, 2, PInk); At(c.rectTransform, x, yy, gw, gh); Tap(c, "hole:" + i);
                var n = Txt(c.transform, "N", fDisp, 22, PInk, TextAnchor.MiddleCenter); At(n.rectTransform, 0, 4, gw, 28); n.text = (i + 1).ToString();
                var p = Txt(c.transform, "P", fBody, 11, PMuted, TextAnchor.MiddleCenter); At(p.rectTransform, 0, 31, gw, 15); p.text = d.holePars[i] > 0 ? "Par " + d.holePars[i] : "";
                if (hy) { var yt = Txt(c.transform, "Y", fBody, 11, PMuted, TextAnchor.MiddleCenter); At(yt.rectTransform, 0, 45, gw, 15); yt.text = d.holeYards[i] + "y"; }
            }
            y += Mathf.Ceil(d.holePars.Length / (float)cols) * (gh + 8) + 8;
            var nt = Txt(ct, "Note", fBody, 13, PMuted, TextAnchor.UpperCenter); At(nt.rectTransform, px, y, iw, 36); nt.horizontalOverflow = HorizontalWrapMode.Wrap;
            nt.text = "Practice: one hole, no score kept. Your saved round stays as it is."; y += 40;
        }
        else
        {
            if (d.state == null)
            {   // the map (#usMap): the states with courses, a badge each to tap
                float mh = Mathf.Round(iw * mapH / mapW);
                var mt = Resources.Load<Texture2D>("home/map_" + (d.curState ?? "none")) ?? Resources.Load<Texture2D>("home/map_none");
                var mp = Pic(ct, "Map", mt); At(mp.rectTransform, px, y, iw, mh);
                foreach (var kv in mapBoxes)
                {
                    var f = kv.Value; float bx = px + f[0] * iw, by = y + f[1] * mh, bw = f[2] * iw, bh = f[3] * mh;
                    var hit = Box(ct, "Badge" + kv.Key, 0, Color.clear); At(hit.rectTransform, bx - 10, by - 10, bw + 20, bh + 20); Tap(hit, "state:" + kv.Key);
                }
                y += mh + 4;
                var cap = Txt(ct, "Cap", fBody, 13, PMuted, TextAnchor.MiddleCenter); At(cap.rectTransform, px, y, iw, 20); cap.text = "Tap a state to see its courses"; y += 20 + 4;
                if (d.dreamN > 0)
                {   // the Dream courses (state "DR"): holes from the other courses, played as one course
                    var row = Box(ct, "Dream", 14, A(PInk, .06f), 2, A(PInk, .18f)); At(row.rectTransform, px, y, iw, 50); Tap(row, "state:DR");
                    var n = Txt(row.transform, "N", fBody, 17, PInk); At(n.rectTransform, 14, 5, iw - 60, 24); n.text = "Dream courses · " + d.dreamN;
                    var l = Txt(row.transform, "L", fBody, 12, PMuted); At(l.rectTransform, 14, 27, iw - 60, 16); l.text = "The best holes in the game, played as one course";
                    var go = Txt(row.transform, "G", fBody, 24, PMuted, TextAnchor.MiddleCenter); At(go.rectTransform, iw - 34, 0, 26, 50); go.text = "›";
                    y += 50 + 8;
                }
                Link("Don’t see your course? Request it", "request"); y += 8;
            }
            else
            {   // a state's courses (#stateView): ‹ Map, the state, how many; a picture card per course
                var back = Box(ct, "Back", 16, PaperC, 2, PInk); At(back.rectTransform, px, y, 70, 32); Tap(back, "map");
                var bt = Txt(back.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 70, 32); bt.text = "‹ Map";
                var sn = Txt(ct, "State", fBody, 24, PInk); At(sn.rectTransform, px + 82, y - 2, iw - 180, 36); sn.text = d.state;
                var cn = Txt(ct, "Count", fBold, 13, PMuted, TextAnchor.MiddleRight); At(cn.rectTransform, px + iw - 100, y, 100, 32);
                cn.text = d.courses.Count + (d.courses.Count == 1 ? " course" : " courses"); y += 32 + 12;
                float gw = (iw - 10) / 2, ph = Mathf.Round((gw - 12) * .5625f), gh = 6 + ph + 6 + 22 + 16 + 8;
                for (int i = 0; i < d.courses.Count; i++)
                {
                    var c0 = d.courses[i]; float x = px + (i % 2) * (gw + 10), yy = y + (i / 2) * (gh + 10);
                    var c = Box(ct, "Course", 14, c0.on ? PInk : PaperC, 2, PInk); At(c.rectTransform, x, yy, gw, gh); Tap(c, "course:" + c0.id);
                    if (c0.pic) { var pc = Pic(c.transform, "Pic", (Texture2D)c0.pic); At(pc.rectTransform, 6, 6, gw - 12, ph); }
                    var n = Txt(c.transform, "N", fBody, 17, c0.on ? Cream : PInk, TextAnchor.MiddleCenter); At(n.rectTransform, 4, 6 + ph + 4, gw - 8, 22); n.text = c0.name;
                    var tw = Txt(c.transform, "T", fBody, 12, c0.on ? A(Cream, .75f) : PMuted, TextAnchor.MiddleCenter); At(tw.rectTransform, 4, 6 + ph + 26, gw - 8, 16); tw.text = c0.town;
                    FitText(n, gw - 8);
                    if (!string.IsNullOrEmpty(c0.tag))
                    {   // a round in progress here
                        var tg = Box(c.transform, "Tag", 8, PCoral); var tt2 = Txt(tg.transform, "T", fBold, 11, Color.white, TextAnchor.MiddleCenter); tt2.text = "IN PROGRESS · " + c0.tag.ToUpperInvariant();
                        float tw2 = Mathf.Ceil(tt2.preferredWidth) + 14; At(tg.rectTransform, 12, 12, Mathf.Min(tw2, gw - 24), 20); At(tt2.rectTransform, 0, 0, Mathf.Min(tw2, gw - 24), 20);
                    }
                }
                y += Mathf.Ceil(d.courses.Count / 2f) * (gh + 10) + 2;
                Link("Request a course", "request"); y += 6;
            }
            Ghost("Play a hole", "holes");
            Ghost("Course records", "records");
            if (d.saved > 0) Ghost("Saved shots (" + d.saved + ")", "saved");
        }
        y += 6; Link("Settings", "settings"); Link("Help & FAQ", "help"); Link("What’s new", "news"); Link("Send feedback", "feedback");
        if (!string.IsNullOrEmpty(d.footer)) { var ft = Txt(ct, "Foot", fBody, 12, PMuted, TextAnchor.MiddleCenter); At(ft.rectTransform, px, y + 4, iw, 18); ft.text = d.footer; y += 26; }
        At(ct, 0, 0, cw, y + 18);
        if (keepY > 0) ct.anchoredPosition = new Vector2(0, Mathf.Min(keepY, Mathf.Max(0, y + 18 - (ch - barH))));
        if (bar)
        {   // the round's buttons (#mMain), always in reach: Continue round + New round for this course's saved round, else Start round
            var bb = Box(card.transform, "Bar", 0, PaperC); At(bb.rectTransform, 0, ch - barH, cw, barH); bb.raycastTarget = true;
            var ln = Box(bb.transform, "Line", 0, A(PInk, .12f)); At(ln.rectTransform, 0, 0, cw, 1.5f);
            float by = 12; var bt = bb.transform;
            if (!string.IsNullOrEmpty(d.saveNote)) { var sn2 = Txt(bt, "Save", fBold, 13, PInk, TextAnchor.MiddleCenter); sn2.text = d.saveNote; At(sn2.rectTransform, px, by, iw, 18); FitText(sn2, iw); by += 22; }
            if (!string.IsNullOrEmpty(d.warn)) { var w = Txt(bt, "Warn", fBold, 12, PCoral, TextAnchor.MiddleCenter); w.text = d.warn; At(w.rectTransform, px, by, iw, 18); FitText(w, iw); by += 22; }
            float pw2 = d.hasSave ? Mathf.Round(iw * .64f) : iw;
            var pb = Box(bt, "Primary", 16, PInk); At(pb.rectTransform, px, by, pw2, 54); Drop(bt, pb.rectTransform, 16, 4, Hex("#050e16")); Tap(pb, d.hasSave ? "continue" : "new");
            var pt = Txt(pb.transform, "T", fDisp, 22, Sun, TextAnchor.MiddleCenter); At(pt.rectTransform, 0, 0, pw2, 54); pt.text = d.hasSave ? "Continue round" : "Start round"; FitText(pt, pw2 - 12);
            if (d.hasSave)
            {
                float gx = px + pw2 + 8, gw2 = iw - pw2 - 8;
                var gb = Box(bt, "Ghost", 14, Color.clear, 2, PInk); At(gb.rectTransform, gx, by, gw2, 54); Tap(gb, "new");
                var gt = Txt(gb.transform, "T", fDisp, 17, PInk, TextAnchor.MiddleCenter); At(gt.rectTransform, 0, 0, gw2, 54); gt.text = "New round"; FitText(gt, gw2 - 8);
            }
        }
    }
    // the download overlay (the web's #cdlM): the course, a bar, what's come in, Cancel
    RectTransform load; RectTransform loadBar; Text loadT; float loadW;
    public bool LoadOpen => load != null;
    public void ShowLoad(string title, string sub, Action cancel)
    {
        HideLoad();
        var dim = Box(root, "Load", 0, new Color(6 / 255f, 18 / 255f, 28 / 255f, .6f)); load = At(dim.rectTransform, 0, 0, W, Hh); dim.raycastTarget = true;
        float cw = Mathf.Min(W - 32, 380), px = 20, iw = cw - 40, y = 22;
        var card = Box(load, "Card", 22, PaperC); var ct = card.transform;
        var h = Txt(ct, "T", fDisp, 26, PInk); At(h.rectTransform, px, y, iw, 32); h.text = title; y += 32 + 6;
        var sb = Txt(ct, "S", fBody, 14, PMuted, TextAnchor.UpperLeft); sb.horizontalOverflow = HorizontalWrapMode.Wrap; sb.text = sub; float sh = TextH(sb, iw); At(sb.rectTransform, px, y, iw, sh + 2); y += sh + 14;
        var track = Box(ct, "Track", 6, A(PInk, .12f)); At(track.rectTransform, px, y, iw, 12); loadW = iw;
        loadBar = Box(track.transform, "Bar", 6, PInk).rectTransform; At(loadBar, 0, 0, 12, 12); y += 12 + 8;
        loadT = Txt(ct, "P", fBold, 13, PInk); At(loadT.rectTransform, px, y, iw, 18); loadT.text = "Starting…"; y += 18 + 14;
        var b = Box(ct, "Cancel", 14, Color.clear, 2, PInk); At(b.rectTransform, px, y, iw, 46);
        var bt = Txt(b.transform, "T", fDisp, 19, PInk, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, iw, 46); bt.text = "Cancel"; Press(b, () => cancel?.Invoke()); y += 46 + 20;
        At(card.rectTransform, (W - cw) / 2, Mathf.Max(STop + 16, (Hh - y) / 2), cw, y);
    }
    public void SetLoad(float f, string text) { if (load == null) return; loadBar.sizeDelta = new Vector2(Mathf.Max(12, loadW * Mathf.Clamp01(f)), 12); Set(loadT, text); }
    public void HideLoad() { if (load) UnityEngine.Object.Destroy(load.gameObject); load = null; }
    // shrink a one-line label until it fits (long course names on the cards)
    void FitText(Text t, float w) { for (int s = t.fontSize; s > 11 && t.preferredWidth > w; s--) t.fontSize = s - 1; }
}
