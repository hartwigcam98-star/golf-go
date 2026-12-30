using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GolfGo.Sim
{
    /* The player's own stats, kept on this phone (Me tab). No UnityEngine here, so SimTests covers it.
         stats.json        every round, hole by hole: par, score, and (for holes tracked shot by shot) fairway, green in regulation,
                           putts, tee shot length, the putt holed. Written when a hole is finished.
         stats-live.json   the shots of the hole being played, per round, so a hole carries on after the app is closed.
       Nothing is ever added up in the files: every number is worked out from the rounds, and a round and a hole each have one place
       (the round's key and the hole's number), so recording the same thing twice changes nothing.
       The files are separate from the saved round: if they can't be read or written, only the stats suffer. */

    // one swing on the hole. s: its stroke number (penalties before it counted); end: where it finished
    public class StatShot
    {
        public const int Other = 0, Fairway = 1, Green = 2;
        public int s, end, pen; public bool fromGreen, holed, gimme; public double yd;   // pen: penalty strokes it cost; yd: straight line, where it was struck to where it finished
    }
    // a finished hole. -1: not known, or doesn't apply (a par 3 has no fairway); 0 yards / feet: none
    public struct StatHole { public int fw, gir, putts, drive, putt; public static StatHole Unknown => new StatHole { fw = -1, gir = -1, putts = -1 }; }
    public class StatRound
    {
        public string key, cid; public bool daily, done; public int tee, n; public long t;   // t: when it finished (unix ms); n: the course's holes
        public int[] par, score; public StatHole[] h;
        public int Strokes { get { int a = 0; foreach (var s in score) a += s; return a; } }
        public int ToPar { get { int a = 0; for (int i = 0; i < n; i++) if (score[i] > 0) a += score[i] - par[i]; return a; } }
        public StatRound(string key, string cid, int n) { this.key = key; this.cid = cid; this.n = n; par = new int[n]; score = new int[n]; h = new StatHole[n]; for (int i = 0; i < n; i++) h[i] = StatHole.Unknown; }
    }
    // everything the Me tab and the stats card show
    public class StatSum
    {
        public int rounds, full, holes, courses;                  // finished rounds; those of 18 holes; holes finished (any round)
        public double avgToPar, puttsRound; public int puttRounds;  // over 18-hole rounds; the rounds with every hole's putts known
        public StatRound best;                                    // 18 holes, back tees
        public int fwHit, fwN, girHit, girN, scrMade, scrN, putts, puttHoles;
        public int aces, albatrosses, eagles, birdies, pars, bogeys, doubles;  // albatrosses: three under or better; an ace is counted again under its score to par
        public int[] parN = new int[7], parSum = new int[7];      // by the hole's par
        public int longDrive, longPutt, driveHole, puttHole; public string driveCid, puttCid;
        public List<StatRound> recent = new List<StatRound>();    // finished rounds, the latest first
    }

    public class Stats
    {
        public const int Version = 1;
        public readonly List<StatRound> rounds = new List<StatRound>();
        public bool imported;            // the rounds posted before the stats began have been read in
        public bool readOnly;            // the file is there but isn't ours to replace (a newer app's, or it couldn't be opened)
        public string note = "";         // what went wrong, for the log
        class Live { public int hole; public List<StatShot> shots = new List<StatShot>(); }
        readonly Dictionary<string, Live> live = new Dictionary<string, Live>();
        readonly string file, liveFile;
        public Stats(string dir) { file = dir == null ? null : Path.Combine(dir, "stats.json"); liveFile = dir == null ? null : Path.Combine(dir, "stats-live.json"); }

        // ---------- recording ----------
        public StatRound Find(string key) => rounds.Find(r => r.key == key);
        // a swing has finished. The same stroke again (a swing replayed after the app closed) takes the place of the first
        public void Shot(string key, int hole, StatShot q)
        {
            var R = Find(key); if (R != null && R.done) return;
            if (!live.TryGetValue(key, out var L) || L.hole != hole) live[key] = L = new Live { hole = hole };
            L.shots.RemoveAll(x => x.s >= q.s); L.shots.Add(q); SaveLive();
        }
        /* a hole is finished (scores and pars: the game's own card, this hole on it). A round already finished never changes; a hole
           recorded again is replaced; holes the card doesn't have (the round was started over) go, and holes it has that aren't here
           (played before the stats began) come in as scores only. The round is finished when every hole has a score. */
        public void Hole(string key, string cid, bool daily, int tee, int n, int hole, int[] scores, int[] pars, long now)
        {
            if (n < 1 || hole < 0 || hole >= n || scores == null || pars == null || scores.Length < n || pars.Length < n || scores[hole] <= 0) return;
            var R = Find(key); if (R != null && R.done) return;
            if (R != null && (R.cid != cid || R.n != n)) { rounds.Remove(R); R = null; }   // (the day's course was changed)
            if (R == null) { R = new StatRound(key, cid, n); rounds.Add(R); }
            R.daily = daily; R.tee = tee; R.t = now;
            bool all = true, again = R.score[hole] == scores[hole] && R.par[hole] == pars[hole]; var was = R.h[hole];
            for (int k = 0; k < n; k++)
            {
                if (scores[k] <= 0) all = false;
                if (k == hole || R.score[k] != scores[k] || R.par[k] != pars[k]) { R.score[k] = Math.Max(0, scores[k]); R.par[k] = scores[k] > 0 ? pars[k] : 0; R.h[k] = StatHole.Unknown; }
            }
            if (live.TryGetValue(key, out var L) && L.hole == hole) R.h[hole] = Detail(pars[hole], scores[hole], L.shots);
            if (again && R.h[hole].putts < 0) R.h[hole] = was;   // (the app closed before the game saved the hole: only its last swing is played again, and the first record knew them all)
            R.done = all; Save();
            if (live.Remove(key)) SaveLive();
        }
        // what the swings say about a hole; Unknown unless they account for every stroke of the score
        public static StatHole Detail(int par, int score, List<StatShot> S)
        {
            var o = StatHole.Unknown; if (S == null || S.Count == 0) return o;
            int next = 1, putts = 0, on = 0, made = 0; bool inCup = false;
            foreach (var q in S)
            {
                if (q.s != next || inCup) return o;
                next = q.s + 1 + q.pen + (q.gimme ? 1 : 0); inCup = q.holed || q.gimme;
                if (q.fromGreen) putts++; if (q.gimme) putts++;   // (a conceded putt is a stroke on the card, so it's a putt)
                if (on == 0 && q.pen == 0 && (q.holed || q.gimme || q.end == StatShot.Green)) on = q.s;
                if (q.holed && q.fromGreen) made = (int)Math.Round(q.yd * 3);
            }
            int strokes = next - 1; if (inCup ? strokes != score : !(score == 10 && strokes >= 10)) return o;   // (not in the hole: only right if it was picked up at 10)
            o.putts = putts; o.putt = made; o.gir = on > 0 && on <= par - 2 ? 1 : 0;
            if (par >= 4) { var d = S[0]; o.fw = d.pen == 0 && (d.holed || d.end != StatShot.Other) ? 1 : 0; o.drive = d.pen == 0 ? (int)Math.Round(d.yd) : 0; }
            return o;
        }
        // a swing in a posted replay (yards on the hole's map): where it was struck from and where the ball stopped
        public struct RepShot
        {
            public bool putt, holed; public double x0, y0, x1, y1;
            public int from, end; public bool lies;   // what it was struck from and stopped on (LieMap's kinds), when lies: the course's map is there
            public bool OnGreen => putt && (!lies || from == LieMap.Green);   // (the putter from the fringe isn't a putt)
            public double Yd => Dist(x0, y0, x1, y1);
        }
        static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        /* a hole from a posted round's replay (another golfer's stats, or this golfer's from the web). The replay has the swings but
           not the strokes without one: penalties and the conceded putt. "holed" can't tell them apart (the app says it of a gimme too,
           the web doesn't), so they come from where the ball was: a penalty moves it between swings (back where it was struck from:
           stroke and distance; or well away from where it stopped: a drop), a gimme is at the end and moves nothing. A short move may
           be a drop by the water or free relief from a cart path. The hole is known only when one reading makes the score.
           The lies come from the course's map (LieMap): the fairway, the green reached, and which strokes with the putter were putts.
           Without it, every stroke with the putter is taken as one from the green, and the fairway isn't known. */
        public static StatHole FromReplay(int par, int score, List<RepShot> S)
        {
            var o = StatHole.Unknown; int n = S?.Count ?? 0, extra = score - n; if (n == 0 || score <= 0 || extra < 0) return o;
            const double Same = .7, Far = 8; var move = new int[n];   // after each swing: 0 none, 1 a short move, 2 surely a penalty
            int sure = 0, maybe = 0;
            for (int i = 0; i + 1 < n; i++)
            {
                var a = S[i]; var q = S[i + 1]; double d = Dist(a.x1, a.y1, q.x0, q.y0); if (d <= Same) continue;
                move[i] = d > Far || Dist(a.x0, a.y0, q.x0, q.y0) <= Same ? 2 : 1; if (move[i] == 2) sure++; else maybe++;
            }
            int ways = 0, pens = 0; bool gim = false;
            for (int g = 0; g <= 1; g++) { int p = extra - g; if (p >= sure && p <= sure + maybe) { ways++; pens = p; gim = g == 1; } }
            if (ways != 1 || (pens != sure && pens != sure + maybe)) return o;   // (which moves were penalties must be known too)
            int least = pens == sure ? 2 : 1, putts = gim ? 1 : 0, on = 0, strokes = 0;
            for (int i = 0; i < n; i++)
            {
                if (S[i].OnGreen) { putts++; if (on == 0) on = strokes; }   // (the stroke that reached the green: the one before the first putt)
                strokes++; if (move[i] >= least) strokes++; else if (on == 0 && S[i].lies && S[i].end == LieMap.Green) on = strokes;
            }
            if (on == 0) on = strokes;   // (holed from off the green, or straight to gimme range)
            o.putts = putts; o.gir = on <= par - 2 ? 1 : 0;
            if (par >= 4 && move[0] < least && !S[0].putt) o.drive = (int)Math.Round(S[0].Yd);
            if (par >= 4 && S[0].lies) o.fw = move[0] < least && (S[0].end != LieMap.Other || n == 1) ? 1 : 0;   // (as Detail: the fairway, or the green)
            var z = S[n - 1]; if (!gim && z.holed && z.OnGreen) o.putt = (int)Math.Round(z.Yd * 3);
            return o;
        }
        /* a finished round posted before the stats began (scores only). False when it's already here: the same key, or the same
           course with the same score on every hole (a post without its seed, or one sent twice). */
        public bool Import(string key, string cid, bool daily, int[] pars, int[] scores, int strokes, int toPar, long t)
        {
            if (pars == null || scores == null || scores.Length < pars.Length || pars.Length < 1 || Find(key) != null) return false;
            int n = pars.Length, a = 0, p = 0; for (int k = 0; k < n; k++) { if (scores[k] <= 0 || pars[k] <= 0) return false; a += scores[k]; p += pars[k]; }
            if (a != strokes || a - p != toPar) return false;   // (the course's pars have changed since, or the row isn't whole)
            foreach (var x in rounds) if (x.cid == cid && x.done && x.n == n) { bool same = true; for (int k = 0; k < n && same; k++) same = x.score[k] == scores[k]; if (same) return false; }
            var R = new StatRound(key, cid, n) { daily = daily, done = true, t = t }; Array.Copy(scores, R.score, n); Array.Copy(pars, R.par, n); rounds.Add(R); return true;
        }

        /* this phone's rounds and the same golfer's posted ones (the web, another phone, and this one's own), as one set to add up:
           neither is changed. A daily is one round a day: the better finished score, as on the leaderboard. A round that's in both
           (its day, or the same course and the same score on every hole) counts once: as this phone has it, with the holes this phone
           knows only the score of filled in from the posted replay. */
        public static Stats Merge(Stats mine, Stats other)
        {
            var o = new Stats(null); o.rounds.AddRange(mine.rounds);
            foreach (var R in other.rounds)
            {
                if (!R.done) continue; int i = o.rounds.FindIndex(x => x.key == R.key);
                if (i < 0) i = o.rounds.FindIndex(x => x.done && x.cid == R.cid && SameScores(x.score, R.score));
                if (i < 0) { o.rounds.Add(R); continue; }
                var M = o.rounds[i];
                if (!M.done || R.Strokes < M.Strokes) { o.rounds[i] = R; continue; }
                if (M.cid != R.cid || !SameScores(M.score, R.score) || !Array.Exists(M.h, h => h.putts < 0)) continue;
                var F = new StatRound(M.key, M.cid, M.n) { daily = M.daily, done = true, tee = M.tee, t = M.t, par = M.par, score = M.score };
                for (int k = 0; k < M.n; k++) F.h[k] = M.h[k].putts < 0 ? R.h[k] : M.h[k];
                o.rounds[i] = F;
            }
            return o;
        }
        static bool SameScores(int[] a, int[] b) { if (a.Length != b.Length) return false; for (int k = 0; k < a.Length; k++) if (a[k] != b[k]) return false; return true; }

        // ---------- the numbers ----------
        public StatSum Sum()
        {
            var o = new StatSum(); var seen = new HashSet<string>(); int tp = 0, pr = 0;
            foreach (var R in rounds)
            {
                int rp = 0; bool rpAll = true;
                for (int k = 0; k < R.n; k++)
                {
                    int s = R.score[k], p = R.par[k]; if (s <= 0) continue; int d = s - p; var h = R.h[k];
                    o.holes++; if (p >= 3 && p < o.parN.Length) { o.parN[p]++; o.parSum[p] += s; }
                    if (s == 1) o.aces++;
                    if (d <= -3) o.albatrosses++; else if (d == -2) o.eagles++; else if (d == -1) o.birdies++; else if (d == 0) o.pars++; else if (d == 1) o.bogeys++; else o.doubles++;
                    if (h.fw >= 0) { o.fwN++; o.fwHit += h.fw; }
                    if (h.gir >= 0) { o.girN++; o.girHit += h.gir; if (h.gir == 0) { o.scrN++; if (d <= 0) o.scrMade++; } }
                    if (h.putts >= 0) { o.puttHoles++; o.putts += h.putts; rp += h.putts; } else rpAll = false;
                    if (h.drive > o.longDrive) { o.longDrive = h.drive; o.driveCid = R.cid; o.driveHole = k + 1; }
                    if (h.putt > o.longPutt) { o.longPutt = h.putt; o.puttCid = R.cid; o.puttHole = k + 1; }
                }
                if (!R.done) continue;
                o.rounds++; seen.Add(R.cid); o.recent.Add(R);
                if (R.n != 18) continue;   // (a short course's total can't sit beside 18 holes)
                o.full++; tp += R.ToPar; if (rpAll) { o.puttRounds++; pr += rp; }
                if (R.tee == 0) { var b = o.best; if (b == null || R.ToPar < b.ToPar || (R.ToPar == b.ToPar && (R.Strokes < b.Strokes || (R.Strokes == b.Strokes && R.t < b.t)))) o.best = R; }
            }
            o.courses = seen.Count; if (o.full > 0) o.avgToPar = tp / (double)o.full; if (o.puttRounds > 0) o.puttsRound = pr / (double)o.puttRounds;
            o.recent.Sort((a, b) => b.t.CompareTo(a.t)); return o;
        }

        // ---------- the files ----------
        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        static string Arr(int n, Func<int, int> f) { var sb = new StringBuilder("["); for (int i = 0; i < n; i++) { if (i > 0) sb.Append(','); sb.Append(f(i).ToString(CultureInfo.InvariantCulture)); } return sb.Append(']').ToString(); }
        public string Json()
        {
            var sb = new StringBuilder("{\"v\":" + Version + ",\"imp\":" + (imported ? 1 : 0) + ",\"rounds\":[");
            for (int i = 0; i < rounds.Count; i++)
            {
                var R = rounds[i]; if (i > 0) sb.Append(",\n");
                sb.Append("{\"k\":").Append(Q(R.key)).Append(",\"c\":").Append(Q(R.cid)).Append(",\"d\":").Append(R.daily ? 1 : 0).Append(",\"f\":").Append(R.done ? 1 : 0).Append(",\"tee\":").Append(R.tee).Append(",\"t\":").Append(R.t.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"p\":").Append(Arr(R.n, k => R.par[k])).Append(",\"s\":").Append(Arr(R.n, k => R.score[k]));
                if (Array.Exists(R.h, h => h.putts >= 0)) sb.Append(",\"fw\":").Append(Arr(R.n, k => R.h[k].fw)).Append(",\"gir\":").Append(Arr(R.n, k => R.h[k].gir)).Append(",\"pt\":").Append(Arr(R.n, k => R.h[k].putts))
                    .Append(",\"dr\":").Append(Arr(R.n, k => R.h[k].drive)).Append(",\"pm\":").Append(Arr(R.n, k => R.h[k].putt));
                sb.Append('}');
            }
            return sb.Append("],\"end\":1}").ToString();   // (end: the file is whole)
        }
        static int I(object o) => Convert.ToInt32(o, CultureInfo.InvariantCulture);
        static int[] Ints(Dictionary<string, object> j, string k, int n)
        {
            if (!j.TryGetValue(k, out var v) || !(v is List<object> L) || L.Count != n) return null; var a = new int[n]; for (int i = 0; i < n; i++) a[i] = I(L[i]); return a;
        }
        // null: it can't be read (cut short, or not ours); v: the version it says it is
        static List<StatRound> Read(string text, out int v, out bool imp)
        {
            v = 0; imp = false;
            try
            {
                if (!(MiniJson.Parse(text) is Dictionary<string, object> j) || !j.ContainsKey("end")) return null;
                v = I(j["v"]); imp = I(j["imp"]) == 1; var L = new List<StatRound>(); var keys = new HashSet<string>();
                foreach (var o in (List<object>)j["rounds"])
                    try
                    {
                        var r = (Dictionary<string, object>)o; int n = ((List<object>)r["s"]).Count; if (n < 1 || n > 18) continue;
                        var R = new StatRound((string)r["k"], (string)r["c"], n) { daily = I(r["d"]) == 1, done = I(r["f"]) == 1, tee = I(r["tee"]), t = Convert.ToInt64(r["t"], CultureInfo.InvariantCulture) };
                        var p = Ints(r, "p", n); var s = Ints(r, "s", n); if (p == null || s == null || !keys.Add(R.key)) continue; R.par = p; R.score = s;
                        int[] fw = Ints(r, "fw", n), gir = Ints(r, "gir", n), pt = Ints(r, "pt", n), dr = Ints(r, "dr", n), pm = Ints(r, "pm", n);
                        if (fw != null && gir != null && pt != null && dr != null && pm != null) for (int k = 0; k < n; k++) R.h[k] = new StatHole { fw = fw[k], gir = gir[k], putts = pt[k], drive = dr[k], putt = pm[k] };
                        L.Add(R);
                    }
                    catch { }   // (one bad round doesn't take the rest with it)
                return L;
            }
            catch { return null; }
        }
        /* stats.json, or if it's missing or damaged the copy being written when the app stopped (.tmp), or the one before it (.bak).
           A damaged file is put aside as .bad, never written over. */
        public void Load()
        {
            rounds.Clear(); live.Clear(); imported = false; readOnly = false; note = ""; if (file == null) return;
            foreach (var f in new[] { file, file + ".tmp", file + ".bak" })
            {
                string text; try { if (!File.Exists(f)) continue; text = File.ReadAllText(f); } catch (Exception e) { note = "can't open " + Path.GetFileName(f) + ": " + e.Message; readOnly = true; return; }
                var L = Read(text, out int v, out bool imp);
                if (L != null && v > Version) { note = "made by a newer version"; readOnly = true; return; }
                if (L != null) { rounds.AddRange(L); imported = imp; if (f != file) note = "read from " + Path.GetFileName(f); break; }
                note = Path.GetFileName(f) + " is damaged";
                if (f == file) try { File.Delete(f + ".bad"); File.Move(f, f + ".bad"); } catch { readOnly = true; }
            }
            try
            {
                if (!File.Exists(liveFile)) return;
                foreach (var kv in (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(liveFile)))
                {
                    var a = (List<object>)kv.Value; var L = new Live { hole = I(a[0]) };
                    for (int i = 1; i < a.Count; i++) { var q = (List<object>)a[i]; L.shots.Add(new StatShot { s = I(q[0]), fromGreen = I(q[1]) == 1, end = I(q[2]), yd = Convert.ToDouble(q[3], CultureInfo.InvariantCulture), pen = I(q[4]), holed = I(q[5]) == 1, gimme = I(q[6]) == 1 }); }
                    live[kv.Key] = L;
                }
            }
            catch { live.Clear(); }   // (the hole in progress is then kept as a score only)
        }
        public void Save() { if (!readOnly) Write(file, Json()); }
        void SaveLive()
        {
            if (readOnly) return; var sb = new StringBuilder("{"); bool first = true;
            foreach (var kv in live)
            {
                if (!first) sb.Append(','); first = false; sb.Append(Q(kv.Key)).Append(":[").Append(kv.Value.hole);
                foreach (var q in kv.Value.shots) sb.Append(",[").Append(q.s).Append(',').Append(q.fromGreen ? 1 : 0).Append(',').Append(q.end).Append(',').Append(q.yd.ToString("0.###", CultureInfo.InvariantCulture)).Append(',').Append(q.pen).Append(',').Append(q.holed ? 1 : 0).Append(',').Append(q.gimme ? 1 : 0).Append(']');
                sb.Append(']');
            }
            Write(liveFile, sb.Append('}').ToString());
        }
        // the whole file beside the old one, then swapped in: at every moment a whole copy is on the disk
        void Write(string f, string text)
        {
            if (f == null) return;
            try
            {
                using (var s = new FileStream(f + ".tmp", FileMode.Create, FileAccess.Write)) { var b = new UTF8Encoding(false).GetBytes(text); s.Write(b, 0, b.Length); s.Flush(true); }
                if (File.Exists(f)) { File.Delete(f + ".bak"); File.Move(f, f + ".bak"); }
                File.Move(f + ".tmp", f);
            }
            catch (Exception e) { note = "can't write " + Path.GetFileName(f) + ": " + e.Message; }
        }
    }
}
