using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GolfGo.Sim;

/* The player's stats (Sim/Stats.cs): what a hole's swings say, that nothing is counted twice, and that damaged files do no harm. */
static class StatsTests
{
    static int n, bad;
    static void Eq<T>(string what, T got, T want) { n++; if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"stats: {what}: got {got}, want {want}"); } }
    const int O = StatShot.Other, F = StatShot.Fairway, G = StatShot.Green;
    static StatShot A(int s, int end, double yd = 100, int pen = 0) => new StatShot { s = s, end = end, yd = yd, pen = pen };
    static StatShot P(int s, double ft, bool holed = false, bool gimme = false) => new StatShot { s = s, end = G, yd = ft / 3, fromGreen = true, holed = holed, gimme = gimme };
    static StatShot Cup(int s, double yd) => new StatShot { s = s, end = O, yd = yd, holed = true };
    static string H(int par, int score, params StatShot[] q) { var h = Stats.Detail(par, score, q.ToList()); return $"{h.fw} {h.gir} {h.putts} {h.drive} {h.putt}"; }   // fairway, green, putts, drive yards, putt feet
    static int[] Fill(int v, int k = 18) => Enumerable.Repeat(v, k).ToArray();
    static string Dir() { var d = Path.Combine(Path.GetTempPath(), "ggstats-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }
    static Stats Open(string d) { var s = new Stats(d); s.Load(); return s; }

    public static int Run(string root)
    {
        // ---- one hole ----
        Eq("par 4, two putts", H(4, 4, A(1, F, 250), A(2, G), P(3, 20), P(4, 3, true)), "1 1 2 250 3");
        Eq("gimme is a putt", H(4, 4, A(1, F, 250), A(2, G), P(3, 20, false, true)), "1 1 2 250 0");
        Eq("approach to gimme range", H(4, 3, A(1, F, 250), new StatShot { s = 2, end = G, yd = 150, gimme = true }), "1 1 1 250 0");
        Eq("missed fairway, missed green, up and down", H(4, 4, A(1, O, 240), A(2, O), A(3, G), P(4, 9, true)), "0 0 1 240 9");
        Eq("par 3 has no fairway", H(3, 3, A(1, G, 160), P(2, 30), P(3, 2, true)), "-1 1 2 0 2");
        Eq("ace", H(3, 1, Cup(1, 170)), "-1 1 0 0 0");
        Eq("driven par 4", H(4, 3, A(1, G, 300), P(2, 40), P(3, 5, true)), "1 1 2 300 5");
        Eq("hole-out for eagle is a green hit", H(4, 2, A(1, F, 250), Cup(2, 140)), "1 1 0 250 0");
        Eq("chip-in for par isn't", H(4, 4, A(1, F, 250), A(2, O), A(3, O), Cup(4, 8)), "1 0 0 250 0");
        Eq("par 5 on in three", H(5, 5, A(1, F, 260), A(2, F), A(3, G), P(4, 12), P(5, 4, true)), "1 1 2 260 4");
        Eq("tee shot in the water", H(4, 6, A(1, O, 200, 1), A(3, O), A(4, G), P(5, 10), P(6, 4, true)), "0 0 2 0 4");
        Eq("OB, then the fairway from the tee again: the first one counts", H(4, 6, A(1, O, 260, 1), A(3, F, 250), A(4, G), P(5, 10), P(6, 4, true)), "0 0 2 0 4");
        Eq("putt from off the green isn't a putt", H(4, 4, A(1, F, 250), A(2, O), A(3, G), P(4, 1.5, true)), "1 0 1 250 2");
        Eq("picked up at 10", H(4, 10, Enumerable.Range(1, 10).Select(i => A(i, O, 50)).ToArray()), "0 0 0 50 0");
        Eq("picked up after a penalty made it 11", H(4, 10, Enumerable.Range(1, 9).Select(i => A(i, O, 50)).Append(A(10, O, 5, 1)).ToArray()), "0 0 0 50 0");
        Eq("holed for 11 by a gimme", H(4, 11, Enumerable.Range(1, 9).Select(i => A(i, O, 50)).Append(new StatShot { s = 10, end = G, gimme = true }).ToArray()), "0 0 1 50 0");
        Eq("a missing swing: unknown", H(4, 4, A(2, G), P(3, 20), P(4, 3, true)), "-1 -1 -1 0 0");
        Eq("a gap: unknown", H(4, 5, A(1, F), A(3, G), P(4, 20), P(5, 3, true)), "-1 -1 -1 0 0");
        Eq("swings that don't add up to the score: unknown", H(4, 5, A(1, F), A(2, G), P(3, 20), P(4, 3, true)), "-1 -1 -1 0 0");
        Eq("no swings: unknown", H(4, 4), "-1 -1 -1 0 0");

        // ---- a round, closed and reopened, with every sort of repeat ----
        string d = Dir(); var S = Open(d); int[] sc = new int[18], pr = new int[18];
        void Par4(string key, int hole, bool twice)
        {
            var q = new[] { A(1, hole % 2 == 0 ? F : O, 250 + hole), A(2, G), P(3, 20), P(4, 3, true) };
            foreach (var x in q) { S.Shot(key, hole, x); if (twice) { S = Open(d); S.Shot(key, hole, x); } }   // (closed mid-swing: the same swing is played again)
            sc[hole] = 4; pr[hole] = 4; S.Hole(key, "troy", false, 0, 18, hole, sc, pr, 1000);
            if (twice) { S = Open(d); foreach (var x in q.Skip(3)) S.Shot(key, hole, x); S.Hole(key, "troy", false, 0, 18, hole, sc, pr, 1000); }   // (closed before the game saved the hole: its last swing and the hole again)
        }
        for (int k = 0; k < 17; k++) Par4("r:troy|1", k, k % 3 == 0);
        var a = S.Sum(); Eq("not finished: no round", a.rounds, 0); Eq("not finished: 17 holes", a.holes, 17); Eq("no average yet", a.full, 0); Eq("no best yet", a.best == null, true);
        Par4("r:troy|1", 17, false); a = S.Sum();
        Eq("finished: one round", a.rounds, 1); Eq("18 holes", a.holes, 18); Eq("pars", a.pars, 18); Eq("average", a.avgToPar, 0.0); Eq("putts a round", a.puttsRound, 36.0);
        Eq("fairways", a.fwHit + "/" + a.fwN, "9/18"); Eq("greens", a.girHit + "/" + a.girN, "18/18"); Eq("scrambling: none missed", a.scrN, 0); Eq("long drive", a.longDrive + " hole " + a.driveHole, "267 hole 18"); Eq("par 4 average", a.parSum[4] / (double)a.parN[4], 4.0);
        string json = S.Json();
        // the finished round again: a resumed last hole, the card reopened, another score
        S.Shot("r:troy|1", 17, P(4, 3, true)); S.Hole("r:troy|1", "troy", false, 0, 18, 17, sc, pr, 5000); var sc2 = (int[])sc.Clone(); sc2[17] = 3; S.Hole("r:troy|1", "troy", false, 0, 18, 17, sc2, pr, 5000);
        Eq("a finished round never changes", S.Json(), json); S = Open(d); Eq("the same after a restart", S.Json(), json);

        // ---- closed partway through a hole: the swings are kept ----
        S.Shot("d:2026-12-24", 0, A(1, F, 280)); S = Open(d); S.Shot("r:keller|9", 0, A(1, O, 200)); S.Shot("d:2026-12-24", 0, A(2, G)); S.Shot("d:2026-12-24", 0, P(3, 33, true));
        sc = new int[18]; pr = new int[18]; sc[0] = 3; pr[0] = 4; S.Hole("d:2026-12-24", "keller", true, 0, 18, 0, sc, pr, 2000); a = S.Sum();
        Eq("a hole across a restart, another round between", $"{a.birdies} {a.longPutt} {a.longDrive} {a.puttCid}", "1 33 280 keller");
        // ---- the daily started over (the owner's reset, or the course changed): the old holes go ----
        sc[1] = 4; pr[1] = 4; S.Hole("d:2026-12-24", "keller", true, 0, 18, 1, sc, pr, 2000); Eq("two holes", S.Sum().holes, 20);
        sc = new int[18]; pr = new int[18]; sc[0] = 5; pr[0] = 4; S.Hole("d:2026-12-24", "keller", true, 0, 18, 0, sc, pr, 2000); a = S.Sum(); Eq("started over", a.holes + " " + a.birdies + " " + a.bogeys, "19 0 1");
        S.Hole("d:2026-12-24", "troy", true, 0, 18, 0, sc, pr, 2000); Eq("another course that day", S.Sum().holes, 19);

        // ---- a round begun before the stats: its earlier holes come in as scores ----
        var B = new Stats(null); sc = Fill(5); pr = Fill(4); sc[17] = 0; B.Hole("r:x|1", "x", false, 0, 18, 16, sc, pr, 1); Eq("17 scores, not done", B.Sum().holes + " " + B.Sum().rounds, "17 0");
        sc[17] = 4; foreach (var q in new[] { A(1, F, 250), A(2, G), P(3, 20), P(4, 3, true) }) B.Shot("r:x|1", 17, q); B.Hole("r:x|1", "x", false, 0, 18, 17, sc, pr, 1); a = B.Sum();
        Eq("only the tracked hole has putts", $"{a.rounds} {a.puttHoles} {a.fwN} {a.puttRounds} {a.avgToPar}", "1 1 1 0 17");

        // ---- short courses, tees, best ----
        B = new Stats(null); B.Hole("r:sandbox|1", "sandbox", false, 0, 17, 16, Fill(3), Fill(3), 1); a = B.Sum(); Eq("17 par 3s", $"{a.rounds} {a.full} {a.holes} {a.fwN} {a.best == null}", "1 0 17 0 True");
        B.Hole("r:nine|1", "nine", false, 0, 9, 8, Fill(4, 9), Fill(4, 9), 1); Eq("9 holes: finished, not in the average", B.Sum().rounds + " " + B.Sum().full, "2 0");
        B.Hole("r:a|1", "a", false, 2, 18, 17, Fill(3), Fill(4), 2); Eq("forward tees: averaged, never the best", (B.Sum().best == null) + " " + B.Sum().avgToPar, "True -18");
        B.Hole("r:a|2", "a", false, 0, 18, 17, Fill(4), Fill(4), 3); a = B.Sum(); Eq("best from the back tees", a.best.key + " " + a.courses + " " + a.recent[0].key, "r:a|2 3 r:a|2");

        // ---- the rounds posted before the stats ----
        var one = Fill(4); one[3] = 1; int tot = one.Sum();
        Eq("a posted round", B.Import("r:b|7", "b", false, Fill(4), one, tot, tot - 72, 5), true);
        Eq("the same key", B.Import("r:b|7", "b", false, Fill(4), one, tot, tot - 72, 5), false); Eq("posted twice, no seed", B.Import("p:b|x", "b", false, Fill(4), one, tot, tot - 72, 6), false);
        Eq("played here", B.Import("p:a|x", "a", false, Fill(4), Fill(4), 72, 0, 6), false); Eq("pars that don't fit", B.Import("p:c|x", "c", false, Fill(5), one, tot, tot - 72, 6), false);
        Eq("a hole missing", B.Import("p:c|y", "c", false, Fill(4), Fill(0), 0, -72, 6), false); a = B.Sum(); Eq("an ace on a par 4 is also an albatross, not an eagle", a.aces + " " + a.albatrosses + " " + a.eagles, "1 1 0"); Eq("no putts made up", a.puttHoles, 0);

        // ---- damaged files ----
        string f = Path.Combine(d, "stats.json"), good = File.ReadAllText(f); int rounds = S.Sum().rounds, holes = S.Sum().holes;
        for (int cut = 0; cut < good.Length; cut += 97) { File.WriteAllText(f, good.Substring(0, cut)); File.Delete(f + ".bad"); File.WriteAllText(f + ".tmp", good); var C = Open(d); if (C.Sum().holes != holes) { Eq("cut at " + cut, C.Sum().holes, holes); break; } }
        File.Delete(f); File.WriteAllText(f + ".tmp", good); Eq("stopped between the two renames", Open(d).Sum().holes, holes);
        File.Delete(f + ".tmp"); File.WriteAllText(f + ".bak", good); File.WriteAllText(f, "\0\0\0"); S = Open(d); Eq("falls back to the copy", S.Sum().rounds, rounds); Eq("the damaged one is put aside", File.Exists(f + ".bad"), true);
        S.Save(); Eq("and saves again", Open(d).Sum().holes, holes);
        foreach (var x in Directory.GetFiles(d)) File.WriteAllText(x, "{{{"); S = Open(d); Eq("everything damaged: empty, still works", S.Sum().rounds, 0); S.Hole("r:z|1", "z", false, 0, 18, 17, Fill(4), Fill(4), 1); Eq("and records", Open(d).Sum().rounds, 1);
        string newer = "{\"v\":2,\"imp\":0,\"rounds\":[],\"end\":1}"; File.WriteAllText(f, newer); S = Open(d); S.Hole("r:z|2", "z", false, 0, 18, 17, Fill(4), Fill(4), 1); Eq("a newer app's file is left alone", File.ReadAllText(f), newer);
        S = new Stats(Path.Combine(d, "nowhere", "at-all")); S.Load(); S.Hole("r:z|2", "z", false, 0, 18, 17, Fill(4), Fill(4), 1); Eq("can't write: no throw", S.Sum().rounds + (S.note != "" ? " noted" : ""), "1 noted");
        var big = new Stats(null); for (int k = 0; k < 1000; k++) big.Hole("r:z|" + k, "z", false, 0, 18, 17, Fill(4), Fill(4), k); Console.WriteLine($"stats: 1000 rounds = {big.Json().Length / 1024} KB");
        try { Directory.Delete(d, true); } catch { }

        // ---- a hole from a posted replay (FromReplay): swings "from>to" in yards along the hole; p a putt, * holed ----
        string RH(int par, int score, string shots)
        {
            var L = new List<Stats.RepShot>(); double was = 0;
            foreach (var w in shots.Split(' ')) { bool pt = w[0] == 'p', ho = w.EndsWith("*"); var a = w.Trim('p', '*').Split('>').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (a.Length == 1) a = new[] { was, a[0] }; L.Add(new Stats.RepShot { putt = pt, holed = ho, x0 = a[0], x1 = a[1] }); was = a[1]; }
            var h = Stats.FromReplay(par, score, L); return $"{h.fw} {h.gir} {h.putts} {h.drive} {h.putt}";
        }
        Eq("replay: par 4, two putts", RH(4, 4, "0>250 390 p397 p400*"), "-1 1 2 250 9");
        Eq("replay: a gimme, the app's way (says holed)", RH(4, 4, "0>250 390 p399*"), "-1 1 2 250 0");
        Eq("replay: a gimme, the web's way", RH(4, 4, "0>250 390 p399"), "-1 1 2 250 0");
        Eq("replay: approach to gimme range", RH(4, 3, "0>250 399*"), "-1 1 1 250 0");
        Eq("replay: up and down", RH(4, 4, "0>250 380 397 p400*"), "-1 0 1 250 9");
        Eq("replay: ace", RH(3, 1, "0>170*"), "-1 1 0 0 0");
        Eq("replay: hole-out for eagle", RH(4, 2, "0>250 400*"), "-1 1 0 250 0");
        Eq("replay: chip-in for par", RH(4, 4, "0>250 370 390 400*"), "-1 0 0 250 0");
        Eq("replay: water off the tee, a drop", RH(4, 5, "0>200 180>390 p397 p400*"), "-1 0 2 0 9");
        Eq("replay: water off the tee, a drop, a gimme", RH(4, 5, "0>200 180>390 p399*"), "-1 0 2 0 0");
        Eq("replay: out of bounds, again from the tee", RH(4, 6, "0>260 0>250 390 p397 p400*"), "-1 0 2 0 9");
        Eq("replay: water by the green on a par 5, on in four", RH(5, 6, "0>260 480 470>497 p499 p500*"), "-1 0 2 260 3");
        Eq("replay: free relief from a path, no penalty", RH(4, 4, "0>250 253>390 p397 p400*"), "-1 1 2 250 9");
        Eq("replay: a short move and one stroke more: a drop or a gimme, can't tell", RH(4, 5, "0>250 253>390 p397 p399*"), "-1 -1 -1 0 0");
        Eq("replay: a short move and two more: both", RH(4, 5, "0>250 253>390 p399*"), "-1 0 2 0 0");
        Eq("replay: a swing missing", RH(4, 5, "0>250 390 p399*"), "-1 -1 -1 0 0");
        Eq("replay: a swing twice", RH(4, 3, "0>250 390 p397 p400*"), "-1 -1 -1 0 0");
        // with the course's map: each swing's lie from and to, f fairway g green o other
        string RL(int par, int score, string shots, string lies)
        {
            var L = new List<Stats.RepShot>(); double was = 0; int k = 0; int Kd(char c) => c == 'f' ? LieMap.Fairway : c == 'g' ? LieMap.Green : LieMap.Other;
            foreach (var w in shots.Split(' ')) { var a = w.Trim('p', '*').Split('>').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (a.Length == 1) a = new[] { was, a[0] }; L.Add(new Stats.RepShot { putt = w[0] == 'p', holed = w.EndsWith("*"), x0 = a[0], x1 = a[1], lies = true, from = Kd(lies[k]), end = Kd(lies[k + 1]) }); was = a[1]; k++; }
            var h = Stats.FromReplay(par, score, L); return $"{h.fw} {h.gir} {h.putts} {h.drive} {h.putt}";
        }
        Eq("lies: fairway, green, two putts", RL(4, 4, "0>250 390 p397 p400*", "ofggg"), "1 1 2 250 9");
        Eq("lies: putter from the fringe, then a putt", RL(4, 4, "0>250 390 p397 p400*", "ofogg"), "1 0 1 250 9");
        Eq("lies: putter from the fringe to a gimme", RL(4, 4, "0>250 390 p399*", "ofogg"), "1 0 1 250 0");
        Eq("lies: holed with the putter from the fringe: no putts", RL(4, 3, "0>250 390 p400*", "ofogg"), "1 0 0 250 0");
        Eq("lies: missed fairway", RL(4, 4, "0>250 390 p397 p400*", "ooggg"), "0 1 2 250 9");
        Eq("lies: par 3 has no fairway", RL(3, 3, "0>170 p177 p180*", "oggg"), "-1 1 2 0 9");
        Eq("lies: out of bounds off the tee", RL(4, 6, "0>260 0>250 390 p397 p400*", "ofggg".Insert(1, "o")), "0 0 2 0 9");
        // the packed map against a course's own grid
        {
            var map = new LieMap(File.ReadAllBytes(Path.Combine(root, "Assets", "Resources", "lies.bytes"))); int cells = 0, wrong = 0;
            foreach (var hole in new[] { 0, 6, 17 })
            {
                var j = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(Path.Combine(root, "Assets", "Resources", "troy", $"h{hole + 1:00}_sim.json"))); var g = (Dictionary<string, object>)j["lg"]; var nm = (List<object>)j["lieNames"]; var gd = (List<object>)g["data"];
                int gx = Convert.ToInt32(g["x0"]), gy = Convert.ToInt32(g["y0"]), gnx = Convert.ToInt32(g["nx"]);
                for (int q = 0; q < gd.Count; q++) { string nmq = (string)nm[Convert.ToInt32(gd[q])]; cells++; if (map.At("troy", hole, gx + q % gnx + .3, gy + q / gnx - .3) != (nmq == "fairway" ? 1 : nmq == "green" ? 2 : 0)) wrong++; }
            }
            Eq("lie map: every cell of three holes", wrong, 0); Eq("lie map: off the map, no such course", map.At("troy", 0, 1e6, 0) + " " + map.At("nope", 0, 0, 0), "0 -1");
            Console.WriteLine($"stats: lie map: {map.Courses} courses, {cells} cells checked");
        }
        var other = new Stats(null); other.Import("d:2026-12-01", "z", true, Fill(4), Fill(4), 72, 0, 1);
        var R0 = other.Find("d:2026-12-01"); for (int k = 0; k < 18; k++) R0.h[k] = Stats.FromReplay(4, 4, new List<Stats.RepShot> { new Stats.RepShot { x1 = 240 + k }, new Stats.RepShot { x0 = 240 + k, x1 = 390 }, new Stats.RepShot { putt = true, x0 = 390, x1 = 398 }, new Stats.RepShot { putt = true, holed = true, x0 = 398, x1 = 400 } });
        var oa = other.Sum(); Eq("replay round: putts a round", oa.puttsRound, 36.0); Eq("replay round: greens", oa.girHit + "/" + oa.girN, "18/18"); Eq("replay round: no fairways", oa.fwN, 0); Eq("replay round: longest drive", oa.longDrive, 257);

        // ---- one golfer, this phone and the web (Merge) ----
        Stats Set(params (string k, string c, int s)[] q) { var t = new Stats(null); foreach (var x in q) { var sc = Fill(4); sc[0] = x.s; t.Import(x.k, x.c, x.k[0] == 'd', Fill(4), sc, 68 + x.s, x.s - 4, 1); } return t; }
        string MG(Stats a, Stats b) { var m = Stats.Merge(a, b); return string.Join(" ", m.rounds.Select(x => x.key + "=" + x.Strokes)); }
        var ph = Set(("d:1", "z", 5), ("r:z|1", "z", 6));
        Eq("merge: both sides' rounds", MG(ph, Set(("d:2", "y", 4), ("p:y|a", "y", 3))), "d:1=73 r:z|1=74 d:2=72 p:y|a=71");
        Eq("merge: a better daily elsewhere", MG(ph, Set(("d:1", "z", 3))), "d:1=71 r:z|1=74");
        Eq("merge: a worse daily elsewhere", MG(ph, Set(("d:1", "z", 7))), "d:1=73 r:z|1=74");
        Eq("merge: the same round posted twice", MG(ph, Set(("p:z|b", "z", 6))), "d:1=73 r:z|1=74");
        Eq("merge: this phone's rounds unchanged", ph.rounds.Count + " " + ph.Find("d:1").Strokes, "2 73");
        var dt = Set(("p:z|b", "z", 6)); for (int k = 0; k < 18; k++) dt.rounds[0].h[k] = new StatHole { fw = -1, gir = 1, putts = 2 };
        Eq("merge: greens and putts filled in from the posted copy", Stats.Merge(ph, dt).Sum().putts + " " + ph.Sum().puttHoles, "36 0");
        ph.rounds[1].h[0] = new StatHole { fw = 1, gir = 0, putts = 1 }; Eq("merge: a hole this phone knows is kept", Stats.Merge(ph, dt).Sum().putts, 35);
        var going = new Stats(null); var part = Fill(0); part[0] = 4; going.Hole("d:1", "z", true, 0, 18, 0, part, Fill(4), 1);
        Eq("merge: finished elsewhere, unfinished here", MG(going, Set(("d:1", "z", 5))), "d:1=73");
        Console.WriteLine($"stats: {n - bad}/{n} checks passed"); return bad;
    }
}
