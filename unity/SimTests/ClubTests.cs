using System;
using System.Collections.Generic;
using System.Linq;
using GolfGo.Sim;

/* The Clubhouse's sums (Sim/Club.cs). */
static class ClubTests
{
    static int n, bad, clock;
    static void Eq<T>(string what, T got, T want) { n++; if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"clubhouse: {what}: got {got}, want {want}"); } }
    // a round: whose, the course, strokes over 72 (all on the last holes), a daily's date, an ace on this hole
    static ClubRound R(string k, string c, int d, string day = null, int ace = 0)
    {
        var h = Enumerable.Repeat(4, 18).ToArray(); if (ace > 0) h[ace - 1] = 1; int left = d - (h.Sum() - 72); for (int i = 17; left != 0; i--) { if (i == ace - 1) continue; int s = Math.Max(-2, Math.Min(2, left)); h[i] += s; left -= s; }
        return new ClubRound { key = k, cid = c, day = day, strokes = 72 + d, toPar = d, holes = h, at = "2026-12-01T" + (clock++).ToString("000000") };
    }
    static string News(ClubBook c) => string.Join(" ", c.news.Select(e => e.r.key + ":" + e.kind + ":" + e.r.cid + (e.still ? "!" : "")));
    static string Week(ClubBook c, string m) => string.Join(" ", c.Week(m).Select(w => w.key + w.pts + "/" + string.Concat(w.place)));

    public static int Run()
    {
        var c = new ClubBook(new[] { R("cam", "x", 0), R("og", "x", -1), R("og", "x", -3), R("cam", "x", -3), R("cam", "x", -4), R("pap", "y", 2) });
        Eq("news", News(c), "pap:First:y! cam:Took:x! og:Lowered:x og:Took:x cam:First:x"); Eq("a tie doesn't take it", c.rec["x"].toPar, -4);
        Eq("held", string.Join(" ", c.Held().OrderBy(q => q.Key).Select(q => q.Key + q.Value)), "cam1 pap1"); Eq("beaten record", c.news[1].was.key, "og");
        // the order they're handed over in doesn't matter
        var L = new List<ClubRound> { R("cam", "x", 0), R("og", "x", -2), R("cam", "x", -5) }; string a1 = News(new ClubBook(L)); L.Reverse(); Eq("any order", News(new ClubBook(L)), a1);
        // a daily cut short counts for nothing; one with 18 holes can take a record
        var cut = R("og", "x", -9, "2026-12-28"); cut.holes[17] = 0; Eq("unfinished daily", new ClubBook(new[] { R("cam", "x", 0), cut }).rec["x"].key, "cam"); Eq("daily record", new ClubBook(new[] { R("cam", "x", 0), R("og", "x", -1, "2026-12-28") }).rec["x"].key, "og");
        // an ace is news, unless the round took somebody's record; a best round needs five before it
        Eq("ace", News(new ClubBook(new[] { R("cam", "x", 0), R("og", "x", 3, null, 7) })), "og:Ace:x cam:First:x!"); Eq("ace's hole", new ClubBook(new[] { R("og", "x", 3, null, 7) }).news[0].hole, 7);
        Eq("record beats ace", News(new ClubBook(new[] { R("cam", "x", 0), R("og", "x", -1, null, 7) })), "og:Took:x! cam:First:x");
        var B = new List<ClubRound> { R("cam", "z", -20) }; for (int i = 0; i < 5; i++) B.Add(R("og", "z", 1)); B.Add(R("og", "z", 0)); Eq("best round", News(new ClubBook(B)), "og:Best:z cam:First:z!"); B.RemoveAt(1); Eq("too soon for a best", News(new ClubBook(B)), "cam:First:z!");
        // the week: Mondays, places, ties, the better of two rounds in a day
        Eq("monday of a thursday", ClubBook.Monday("2026-12-31"), "2026-12-28"); Eq("monday of a sunday", ClubBook.Monday("2027-01-03"), "2026-12-28"); Eq("monday of a monday", ClubBook.Monday("2026-12-28"), "2026-12-28");
        c = new ClubBook(new[] { R("cam", "x", 0, "2026-12-28"), R("og", "x", -1, "2026-12-28"), R("pap", "x", 5, "2026-12-28"), R("new", "x", 9, "2026-12-28"), R("cam", "y", -2, "2027-01-03"), R("pap", "y", -2, "2027-01-03"), R("og", "y", 0, "2027-01-03"), R("cam", "y", 7, "2027-01-03"), R("og", "y", 0, "2027-01-04") });
        Eq("week", Week(c, "2026-12-28"), "cam5/2000001 og4/1000003 pap4/3000001 new0/4000000"); Eq("next week", Week(c, "2027-01-04"), "og3/1000000"); Eq("empty week", c.Week("2026-11-30").Count, 0);
        // the months: each on its own, the champion on points, then dailies won, or shared
        Eq("months", string.Join(" ", c.Months()), "2027-01 2026-12"); Eq("december", string.Join(" ", c.Month("2026-12").Select(q => q.key + q.pts)), "og3 cam2 pap1 new0"); Eq("december's days", c.Month("2026-12")[0].place.Length, 31);
        Eq("december's champion", string.Join(" ", ClubBook.Champions(c.Month("2026-12"))), "og"); Eq("a month nobody played", ClubBook.Champions(c.Month("2026-10")).Count, 0);
        c = new ClubBook(new[] { R("cam", "x", 0, "2026-11-01"), R("og", "x", 0, "2026-11-30") }); Eq("shared", string.Join(" ", ClubBook.Champions(c.Month("2026-11"))), "cam og");
        c = new ClubBook(new[] { R("cam", "x", 0, "2026-11-01"), R("og", "x", 1, "2026-11-01"), R("cam", "x", 2, "2026-11-02"), R("og", "x", 1, "2026-11-03"), R("pap", "x", 0, "2026-11-03"), R("pap", "x", 0, "2026-11-02") }); Eq("more dailies won", string.Join(" ", ClubBook.Champions(c.Month("2026-11"))), "pap");
        c = new ClubBook(new[] { R("og", "x", 1, "2026-11-01"), R("pap", "x", 0, "2026-11-01"), R("og", "x", 1, "2026-11-02"), R("cam", "x", 0, "2026-11-02"), R("cam", "x", 3, "2026-11-03"), R("pap", "x", 2, "2026-11-03"), R("new", "x", 1, "2026-11-03"), R("og", "x", 9, "2026-11-03") });
        Eq("level on points", string.Join(" ", c.Month("2026-11").Select(q => q.key + q.pts + "/" + q.Wins)), "pap5/1 cam4/1 og4/0 new3/1");
        // the records to go for
        c = new ClubBook(new[] { R("og", "a", -5), R("cam", "a", -4), R("og", "b", -5), R("cam", "b", -5), R("og", "c", -5), R("cam", "c", 2), R("og", "d", 1), R("cam", "e", 0), R("pap", "f", 3) });
        Eq("to win", string.Join(" ", c.ToWin("cam").Select(g => g.cid + (g.mine == null ? "-" : g.Shots.ToString()))), "b0 a1 c7 f- d-"); Eq("nobody yet", c.ToWin("who").Count, 6);
        // one against another
        c = new ClubBook(new[] { R("cam", "x", 0, "2026-12-28"), R("og", "x", -1, "2026-12-28"), R("cam", "x", -2), R("og", "x", -3), R("cam", "y", 0, "2026-12-29"), R("og", "y", 4, "2026-12-29"), R("cam", "z", 0, "2026-12-30"), R("og", "z", 0, "2026-12-30"), R("cam", "w", 0, "2026-12-31"), R("camille", "x", -9) });
        var v = c.Versus("cam", "og", 2); Eq("dailies", v.dayA + "-" + v.dayB + "-" + v.dayTied, "1-1-1"); Eq("courses", v.betterA + "-" + v.betterB + "-" + v.betterTied, "1-1-1"); Eq("fought over", v.hotCid + v.swaps, "x3"); Eq("last", string.Join(" ", v.last.Select(q => q.day)), "2026-12-30 2026-12-29");
        var w = c.Versus("og", "cam", 2); Eq("the other way round", w.dayA + "-" + w.betterB + "-" + w.swaps, "1-1-3"); Eq("strangers", c.Versus("cam", "nobody").last.Count, 0); Eq("nobody", new ClubBook(new ClubRound[0]).news.Count, 0);
        Console.WriteLine($"clubhouse: {n - bad}/{n} checks passed"); return bad;
    }
}
