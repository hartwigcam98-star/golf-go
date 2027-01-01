using System;
using System.Collections.Generic;
using UnityEngine;

/* What the bag screen shows and does (drawn by HudBag.cs, its 3D by BagStage.cs). Opened from the Me tab only, never mid-round. The
   gear and the 14 clubs are saved as before ("bag", "bag14"), so a bag set up in an older build carries over. */
public partial class HoleTest
{
    Hud.BagView bagV; BagStage bagS; string bagSel, bagTry, bagShown; float bagVel, bagMoved; Vector2? bagAt; bool bagDirty;
    /* each model against Standard, in percent: what Sim/CharMods.cs (BCarry, BErr, BWin, BCurve, BSpin, Roll, SgLie, PuttB, PuttM...)
       does, more always meaning better for you. Change them together. */
    static readonly (string n, string id, float[] v)[][] BagStats = {
        new[] { ("Carry", "carry", new[] { 0, 5f, -3.5f, 0 }), ("Straightness", "", new[] { 0, -10f, 15, 0 }), ("Forgiveness", "", new[] { 0, 0, 50f, 0 }), ("Shaping", "", new[] { 0, 0, 0, 40f }), ("Perfect window", "", new[] { 0, 0, 0, -10f }), ("Roll-out", "", new[] { 0, 10f, 0, 0 }) },
        new[] { ("Carry", "carry", new[] { 0, 3f, -2, 0 }), ("Forgiveness", "", new[] { 0, 30f, 0, -20 }), ("Shaping", "", new[] { 0, -20f, 15, 35 }), ("Stopping", "", new[] { 0, -25f, 15, 0 }), ("Perfect window", "", new[] { 0, 0, 0, -8f }), ("Perfect bite", "", new[] { 0, 0, 0, 100f }) },
        new[] { ("Bunker window", "", new[] { 0, 15f, -15, 0 }), ("From the rough", "", new[] { 0, 40f, -40, 0 }), ("Flop & spinner", "", new[] { 0, -20f, 20, 0 }), ("Backspin", "", new[] { 0, 0, 10f, 30 }), ("Chip check", "", new[] { 0, 0, 0, 30f }), ("Mishit safety", "", new[] { 0, 0, 0, -20f }) },
        new[] { ("Line, in 12 ft", "", new[] { 0, -15f, 10, 20 }), ("Line, 12–30 ft", "", new[] { 0, -15f, 10, 0 }), ("Line, 30 ft+", "", new[] { 0, -15f, 10, -15 }), ("Pace, in 30 ft", "", new[] { 0, 15f, -25, 0 }), ("Pace, 30 ft+", "", new[] { 0, 15f, -25, -40 }) },
        new[] { ("Carry", "carry", new[] { 0, 2f, -2, 0 }), ("Backspin", "", new[] { 0, -15f, 15, 0 }), ("Stopping", "", new[] { 0, 0, 10f, -20 }), ("Chip check", "", new[] { 0, -25f, 15, -10 }), ("Holds in wind", "", new[] { 0, -5f, 0, 20 }), ("Shaping", "", new[] { 0, 0, 0, -30f }) } };
    static int BagSlot(GolfGo.Sim.Club c) => c == null ? 4 : c.putter ? 3 : c.kind == "wood" ? 0 : c.kind == "wedge" ? 2 : 1;
    GolfGo.Sim.Club BagClub() => bagSel == null || bagSel == "ball" ? null : AllClubs().Find(c => c.id == bagSel);
    // the gear on show: the bag's, with the model being tried
    string[] BagTry() { var q = (string[])BagNow().Clone(); if (bagTry != null && bagSel != null) q[BagSlot(BagClub())] = bagTry; return q; }
    GolfGo.Sim.CharMods BagMods(string[] q) => GolfGo.Sim.CharMods.For(golferId).WithBag(q[0], q[1], q[2], q[3], q[4]);
    (double carry, double total) BagYards(GolfGo.Sim.Club c, GolfGo.Sim.CharMods m)
    {
        double sf = SH != null && SH.SURF.TryGetValue("fairway", out var fv) ? fv : 1.08, ca = c.carry * m.Carry(c); return (ca, ca + ca * c.roll * sf * m.Roll(c, "full"));
    }

    void BagMenu()
    {
        bagV = new Hud.BagView { ev = BagEvent, drag = BagDrag, dragEnd = BagDragEnd }; bagSel = bagTry = bagShown = null; bagEdit = null; bagVel = 0; bagAt = null;
        Try("bag stage", () => { bagS?.Close(); bagS = new BagStage(); }); BagDraw();
    }
    void BagClose()
    {
        bagV = null; bagEdit = null; bagSel = bagTry = bagShown = null; bagS?.Close(); bagS = null;
    }
    void BagEvent(string e)
    {
        if (bagV == null) return; SFX?.Tick();
        if (e == "back") { BagClose(); hud.HidePaper(); if (homeUp) RefreshHome(true); return; }
        if (e.StartsWith("tab:")) { bagV.tab = e.Substring(4); bagV.listY = 0; bagEdit = null; }
        else if (e == "whole") bagSel = bagTry = null;
        else if (e.StartsWith("club:")) BagPick(e.Substring(5));
        else if (e.StartsWith("gear:"))
        {
            int s = int.Parse(e.Substring(5)); if (s == 4) BagPick("ball");
            else { var l = BagClubs().FindAll(c => BagSlot(c) == s); var c0 = s == 1 ? l.Find(c => c.id == "7I") ?? (l.Count > 0 ? l[0] : null) : l.Count == 0 ? null : s == 2 ? l[l.Count - 1] : l[0]; if (c0 != null) BagPick(c0.id); else hud.Toast("NONE IN THE BAG", "Add one under Clubs", Hud.Cream); }
        }
        else if (e.StartsWith("model:")) { var id = e.Substring(6); bagTry = id == BagNow()[BagSlot(BagClub())] ? null : id; }
        else if (e == "use" && bagTry != null)
        {
            PlayerPrefs.SetString("bag", string.Join(",", BagTry())); PlayerPrefs.Save(); bagTry = null; BallColour(); if (SK != null) SK.Cm = GolferMods(golferId);
        }
        else if (e.StartsWith("edit:"))
        {
            var c = AllClubs().Find(q => BagKey(q) == int.Parse(e.Substring(5))); if (bagEdit == null) bagEdit = BagIds(); if (c == null) return;
            if (bagEdit.Contains(c.id)) bagEdit.Remove(c.id); else if (bagEdit.Count < 14) bagEdit.Add(c.id); else { BagDraw(true); return; }
            if (bagEdit.Count == 14)
            {
                PlayerPrefs.SetString("bag14", string.Join(",", bagEdit)); PlayerPrefs.Save(); ApplyClubs(); bagShown = null; if (bagSel != null && bagSel != "ball" && !bagEdit.Contains(bagSel)) bagSel = bagTry = null;
            }
        }
        BagDraw();
    }
    int BagKey(GolfGo.Sim.Club c) => AllClubs().FindIndex(q => q.id == c.id);
    void BagPick(string id)
    {
        bagSel = id; bagTry = null; var l = BagClubs(); int k = id == "ball" ? l.Count : l.FindIndex(c => c.id == id); bagV.stripX = 12 + k * 60 + 27 - hud.W / 2;   // (the strip brings it to the middle)
    }

    void BagDraw(bool full = false)
    {
        var d = bagV; if (d == null) return; var now = BagNow(); var q = BagTry(); var m = BagMods(q); var clubs = BagClubs(); var sel = BagClub();
        string Yd(double v) => Mathf.RoundToInt((float)v).ToString();
        d.strip.Clear(); foreach (var c in clubs) d.strip.Add((c.id, ClubShort(c), c.putter ? "putt" : Yd(BagYards(c, m).carry), bagSel == c.id)); d.strip.Add(("ball", "●", "ball", bagSel == "ball"));
        d.title = d.big = d.use = d.note = null; d.hint = "Tap a club, or drag to turn the bag";
        d.gear = new List<(string, string, string)>(); for (int i = 0; i < 5; i++) { int i0 = i; var md = Array.Find(BAG_SLOTS[i].m, x => x.id == now[i0]); d.gear.Add((i.ToString(), i == 1 ? "Irons & hybrids" : BAG_SLOTS[i].name, md.name ?? "Standard")); }
        if (bagSel != null)
        {
            int s = BagSlot(sel); var Sl = BAG_SLOTS[s]; int on = Mathf.Max(0, Array.FindIndex(Sl.m, x => x.id == q[s])), mine = Mathf.Max(0, Array.FindIndex(Sl.m, x => x.id == now[s]));
            d.title = sel == null ? "Ball" : sel.putter ? "Putter" : ClubLabel(sel); d.sub = sel == null ? "Plays on every club" : sel.putter ? "Plays on every putt" : sel.deg + "° loft · " + d.gear[s].Item2;
            if (sel != null && !sel.putter) { var (ca, to) = BagYards(sel, m); d.big = Yd(ca); d.bigSub = "carry · " + Yd(to) + " total"; }
            d.models = new (string, string, bool, bool)[Sl.m.Length]; for (int i = 0; i < Sl.m.Length; i++) d.models[i] = (Sl.m[i].id, Sl.m[i].id == "max" ? "Max forgive" : Sl.m[i].name, i == on, i == mine);
            d.stats = new List<(string, float, float, int, string)>();
            foreach (var st in BagStats[s])
            {
                float Pos(float v) => Mathf.Clamp(.5f + v * (st.id == "carry" ? .07f : .0095f), .06f, .97f); float df = st.v[on] - st.v[mine];
                d.stats.Add((st.n, Pos(st.v[on]), on != mine ? Pos(st.v[mine]) : -1, df > 0 ? 1 : df < 0 ? -1 : 0, df == 0 ? null : (df > 0 ? "+" : "−") + Mathf.Abs(df).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%"));
            }
            if (on != mine) d.use = "Use " + Sl.m[on].name; else d.note = "Tap another model to compare it with yours";
        }
        if (d.tab == "yards")
        {
            d.yards = new List<(string, float, float, string, string, string, bool)>(); var l = clubs.FindAll(c => !c.putter);
            for (int i = 0; i < l.Count; i++)
            {
                var (ca, to) = BagYards(l[i], m); string gap = null; bool warn = false;
                if (i + 1 < l.Count) { int g = Mathf.RoundToInt((float)ca) - Mathf.RoundToInt((float)BagYards(l[i + 1], m).carry); bool big = g >= (l[i + 1].kind == "wedge" ? 16 : 20), small = g <= 6; warn = big || small; gap = g + " yd" + (big ? " · big gap" : small ? " · nearly the same club" : ""); }
                d.yards.Add((ClubShort(l[i]), (float)ca, (float)to, Yd(ca), Yd(to), gap, warn));
            }
            d.yardNote = "Full swing from the fairway, no wind, with the gear in your bag.";
        }
        if (d.tab == "edit")
        {
            var ids = bagEdit ?? BagIds(); int n = ids.Count; var all = AllClubs(); d.editHead = n + " of 14 clubs"; d.editWarn = full || n < 14;
            d.editNote = full ? "The bag is full: take a club out first" : n < 14 ? "Pick " + (14 - n) + " more, or your last full bag is kept" : "Tap a club to take it out, then pick another";
            all.Sort((a, b) => a.deg.CompareTo(b.deg)); d.groups = new List<(string, List<Hud.BagItem>)>();
            foreach (var (h, k) in new[] { ("Woods", "wood"), ("Hybrids", "hybrid"), ("Irons", "iron"), ("Wedges", "wedge") })
            {
                var items = new List<Hud.BagItem>(); foreach (var c in all) if (!c.putter && c.kind == k) items.Add(new Hud.BagItem { label = ClubShort(c), sub = Yd(BagYards(c, m).carry), on = ids.Contains(c.id), idx = BagKey(c) });
                if (items.Count > 0) d.groups.Add((h, items));
            }
        }
        // the 3D: made again only when what it shows changed
        if (d.tab == "bag") Try("bag picture", () =>
        {
            if (bagS == null) return; bagS.Size(Mathf.RoundToInt(hud.W * hud.K), Mathf.RoundToInt(hud.BagStageH * hud.K)); d.pic = bagS.Pic;
            string key = (bagSel ?? "bag") + "|" + string.Join(",", q);
            if (key != bagShown)
            {
                bool same = bagShown != null && bagShown.StartsWith((bagSel ?? "bag") + "|"); bagShown = key;
                if (bagSel == null) bagS.ShowBag(clubs, q); else if (sel == null) bagS.ShowBall(q[4]); else bagS.ShowClub(sel, q);
                if (!same) { bagVel = 0; bool w = sel != null && sel.kind == "wood", pt = sel != null && sel.putter; bagS.rotY = bagSel == null ? -.25f : w ? 2.6f : pt ? 2.5f : -.35f; bagS.rotX = bagSel == null ? 0 : w || pt ? .5f : .12f; }
            }
            bagS.Draw();
        });
        hud.ShowBagScreen(d);
    }
    void BagDrag(Vector2 p)
    {
        if (bagS == null) return; if (bagAt == null) { bagAt = p; bagMoved = 0; bagVel = 0; return; }
        var v = (p - bagAt.Value) / hud.K; bagAt = p; bagMoved += Mathf.Abs(v.x) + Mathf.Abs(v.y); bagVel = v.x * .011f; bagS.rotY += bagVel; if (bagSel != null) bagS.rotX = Mathf.Clamp(bagS.rotX - v.y * .009f, -1.3f, 1.3f); bagDirty = true;   // (the screen's y runs up, the web page's down)
    }
    void BagDragEnd()
    {
        if (bagAt == null) return; var p = bagAt.Value; bagAt = null; if (bagMoved > 9 || bagSel != null || bagS == null) return;
        float h = hud.BagStageH * hud.K, top = Screen.height - hud.BagStageTop * hud.K; string id = bagS.Pick(new Vector2(p.x / Screen.width, (p.y - (top - h)) / h), 34 * hud.K); if (id != null) BagEvent("club:" + id);
    }
    void BagTick(float dt)
    {
        if (bagV == null) return; if (!hud.BagUp) { BagClose(); return; }   // (another card took its place)
        if (bagV.tab != "bag" || bagS == null) return;
        if (bagAt == null)
        {
            if (Mathf.Abs(bagVel) > .0004f) { bagS.rotY += bagVel * dt * 60; bagVel *= Mathf.Pow(.94f, dt * 60); bagDirty = true; } else bagVel = 0;
            if (bagSel != null && Mathf.Abs(bagVel) < .003f) { bagS.rotY += .24f * dt; bagDirty = true; }
        }
        if (bagDirty) { bagDirty = false; bagS.Draw(); }
    }
}
