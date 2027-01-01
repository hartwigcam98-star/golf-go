using System;
using System.Collections.Generic;
using System.Globalization;

namespace GolfGo.Sim
{
    /* The Clubhouse's sums (Clubhouse.cs fills it, HudClub.cs draws it): who holds each course's record and how it got there, the news, the
       week's race, the records you're closest to, and one golfer against another. All from the rounds already posted; no Unity here, so
       SimTests/ClubTests.cs can check it.
         a record  the fewest strokes on the course, in the order the rounds were played; a tie doesn't take it (Records.cs RecTally) */
    public class ClubRound
    {
        public string key, cid, day, at, id, pid, name;   // key: whose; day: the daily's date (null: Quick play); at: when it was posted
        public int strokes, toPar; public int[] holes, par;
        public bool Full { get { if (holes == null || holes.Length < 18) return false; for (int i = 0; i < 18; i++) if (holes[i] <= 0) return false; return true; } }
        public bool Counts => strokes > 0 && !string.IsNullOrEmpty(cid) && (day == null || Full);   // (a daily counts for the records when it's a full 18)
    }
    public enum ClubNews { Ace, Took, First, Lowered, Best }
    public class ClubEvent { public ClubNews kind; public ClubRound r, was; public int hole; public bool still; }   // was: the record it beat; hole: the ace's; still: r is the record now
    public class ClubWeekRow { public string key; public int[] place; public int pts, played; public int Wins { get { int n = 0; foreach (int p in place) if (p == 1) n++; return n; } } }
    public class ClubGap { public string cid; public ClubRound rec, mine; public int Shots => mine == null ? int.MaxValue : mine.strokes - rec.strokes; }
    public class ClubVersus
    {
        public int dayA, dayB, dayTied, betterA, betterB, betterTied, swaps; public string hotCid;   // the dailies both played; their bests on the courses both played; the course whose record has gone between them most
        public List<(string day, ClubRound a, ClubRound b)> last = new List<(string, ClubRound, ClubRound)>();
    }
    public class ClubBook
    {
        public readonly List<ClubRound> rounds; public readonly Dictionary<string, ClubRound> rec = new Dictionary<string, ClubRound>();
        public readonly List<ClubEvent> news = new List<ClubEvent>();   // the latest first
        readonly Dictionary<string, List<ClubRound>> chain = new Dictionary<string, List<ClubRound>>();   // each course's records, in order
        readonly Dictionary<string, ClubRound> best = new Dictionary<string, ClubRound>();   // key + course: their best round there
        readonly Dictionary<string, Dictionary<string, ClubRound>> days = new Dictionary<string, Dictionary<string, ClubRound>>();   // day → key → their round that day (the better, if there are two)
        const int BestAfter = 5;   // a best round is news once there are this many before it

        public ClubBook(IEnumerable<ClubRound> all)
        {
            rounds = new List<ClubRound>(all); var idx = new Dictionary<ClubRound, int>(); for (int i = 0; i < rounds.Count; i++) idx[rounds[i]] = i;
            rounds.Sort((a, b) => { int c = string.CompareOrdinal(a.at, b.at); return c != 0 ? c : idx[a].CompareTo(idx[b]); });
            var low = new Dictionary<string, int>(); var count = new Dictionary<string, int>();
            foreach (var r in rounds)
            {
                if (r.day != null && r.strokes > 0)
                {
                    if (!days.TryGetValue(r.day, out var D)) days[r.day] = D = new Dictionary<string, ClubRound>();
                    if (!D.TryGetValue(r.key, out var d0) || r.strokes < d0.strokes) D[r.key] = r;
                }
                ClubEvent e = null;
                if (r.Counts)
                {
                    string k = r.key + "|" + r.cid; if (!best.TryGetValue(k, out var b0) || r.strokes < b0.strokes) best[k] = r;
                    rec.TryGetValue(r.cid, out var was);
                    if (was == null || r.strokes < was.strokes)
                    {
                        rec[r.cid] = r; if (!chain.TryGetValue(r.cid, out var C)) chain[r.cid] = C = new List<ClubRound>(); C.Add(r);
                        e = new ClubEvent { kind = was == null ? ClubNews.First : was.key == r.key ? ClubNews.Lowered : ClubNews.Took, r = r, was = was };
                    }
                }
                if (r.Full)
                {
                    count.TryGetValue(r.key, out int n); if (e == null && n >= BestAfter && r.toPar < low[r.key]) e = new ClubEvent { kind = ClubNews.Best, r = r };
                    low[r.key] = n == 0 ? r.toPar : Math.Min(low[r.key], r.toPar); count[r.key] = n + 1;
                    int ace = Array.FindIndex(r.holes, h => h == 1); if (ace >= 0 && (e == null || e.kind != ClubNews.Took)) e = new ClubEvent { kind = ClubNews.Ace, r = r, was = e?.was, hole = ace + 1 };
                }
                if (e != null) news.Add(e);
            }
            foreach (var e in news) e.still = rec.TryGetValue(e.r.cid, out var now) && ReferenceEquals(now, e.r);
            news.Reverse();
        }
        public ClubRound Best(string key, string cid) => key != null && best.TryGetValue(key + "|" + cid, out var r) ? r : null;
        public Dictionary<string, int> Held() { var o = new Dictionary<string, int>(); foreach (var r in rec.Values) o[r.key] = o.TryGetValue(r.key, out int n) ? n + 1 : 1; return o; }
        public List<ClubRound> HeldBy(string key) { var L = new List<ClubRound>(); foreach (var r in rec.Values) if (r.key == key) L.Add(r); return L; }

        // ---- the week ----
        static DateTime Day(string d) => DateTime.ParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        static string Str(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static string Monday(string day) { var d = Day(day); return Str(d.AddDays(-(((int)d.DayOfWeek + 6) % 7))); }
        // the week from this Monday: 3, 2 and 1 for the day's first three (a tie shares the place, and its points), most points first
        public List<ClubWeekRow> Week(string monday) => Race(Day(monday), 7);
        // a month ("2026-12"), scored the same way
        public List<ClubWeekRow> Month(string month) { var m = Day(month + "-01"); return Race(m, DateTime.DaysInMonth(m.Year, m.Month)); }
        // the months somebody has played a daily in, the latest first
        public List<string> Months() { var L = new List<string>(); foreach (var d in days.Keys) { string m = d.Substring(0, 7); if (!L.Contains(m)) L.Add(m); } L.Sort(string.CompareOrdinal); L.Reverse(); return L; }
        // who won it: the most points, then the most dailies won; still level, they share it
        public static List<string> Champions(List<ClubWeekRow> race) { var o = new List<string>(); foreach (var w in race) if (w.pts > 0 && w.pts == race[0].pts && w.Wins == race[0].Wins) o.Add(w.key); return o; }
        List<ClubWeekRow> Race(DateTime m, int n)
        {
            var by = new Dictionary<string, ClubWeekRow>();
            for (int i = 0; i < n; i++)
            {
                if (!days.TryGetValue(Str(m.AddDays(i)), out var D)) continue;
                foreach (var kv in D)
                {
                    int place = 1; foreach (var o in D.Values) if (o.strokes < kv.Value.strokes) place++;
                    if (!by.TryGetValue(kv.Key, out var w)) by[kv.Key] = w = new ClubWeekRow { key = kv.Key, place = new int[n] }; w.place[i] = place; w.pts += Math.Max(0, 4 - place); w.played++;
                }
            }
            var L = new List<ClubWeekRow>(by.Values);
            L.Sort((a, b) => a.pts != b.pts ? b.pts.CompareTo(a.pts) : a.Wins != b.Wins ? b.Wins.CompareTo(a.Wins) : string.CompareOrdinal(a.key, b.key)); return L;
        }

        // ---- records to go for ----
        // every record somebody else holds: the closest first (your best there against it), then the ones not played yet, the newest record first
        public List<ClubGap> ToWin(string key)
        {
            var L = new List<ClubGap>(); foreach (var r in rec.Values) if (r.key != key) L.Add(new ClubGap { cid = r.cid, rec = r, mine = Best(key, r.cid) });
            L.Sort((a, b) => a.Shots != b.Shots ? a.Shots.CompareTo(b.Shots) : string.CompareOrdinal(b.rec.at, a.rec.at)); return L;
        }

        // ---- one against another ----
        public ClubVersus Versus(string a, string b, int last = 3)
        {
            var v = new ClubVersus(); var ds = new List<string>(days.Keys); ds.Sort(string.CompareOrdinal); ds.Reverse();
            foreach (var d in ds)
            {
                if (!days[d].TryGetValue(a, out var ra) || !days[d].TryGetValue(b, out var rb)) continue;
                if (ra.strokes < rb.strokes) v.dayA++; else if (rb.strokes < ra.strokes) v.dayB++; else v.dayTied++; if (v.last.Count < last) v.last.Add((d, ra, rb));
            }
            foreach (var kv in best)
            {
                if (!kv.Key.StartsWith(a + "|", StringComparison.Ordinal) || kv.Value.key != a) continue; var o = Best(b, kv.Value.cid); if (o == null) continue;
                if (kv.Value.strokes < o.strokes) v.betterA++; else if (o.strokes < kv.Value.strokes) v.betterB++; else v.betterTied++;
            }
            string at = "";
            foreach (var kv in chain)
            {
                int n = 0; string newest = "";
                for (int i = 1; i < kv.Value.Count; i++) { string p = kv.Value[i - 1].key, q = kv.Value[i].key; if ((p == a && q == b) || (p == b && q == a)) { n++; newest = kv.Value[i].at; } }
                if (n >= 2 && (n > v.swaps || (n == v.swaps && string.CompareOrdinal(newest, at) > 0))) { v.swaps = n; v.hotCid = kv.Key; at = newest; }
            }
            return v;
        }
    }
}
