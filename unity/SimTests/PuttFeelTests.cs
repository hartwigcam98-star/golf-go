using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GolfGo.Sim;

/* The test putting (SimHole.PF): on a few real greens, 20-ft and 40-ft putts all round the cup, each aimed for its break, then struck with a
   little too much or a badly timed tap. Prints the median feet left (a ball past the cup by that much), how many are holed and how many
   leave the green, today against 12, 13 and 14. Fails if the ball never stops, if the flag is off the meter, or if a chip changes. */
static class PuttFeelTests
{
    public static int Run(string root, Tuning T)
    {
        int bad = 0;
        foreach (var (cid, hn) in new[] { ("troy", 1), ("stoneridge", 9), ("troy", 10), ("georgiapines", 9), ("clifton", 8), ("monarchbeach", 3) })
        {
            string nn = hn.ToString("00"), dir = Directory.Exists(Path.Combine(root, $"Assets/Courses/{cid}")) ? $"Assets/Courses/{cid}" : $"Assets/Resources/{cid}";
            if (!File.Exists(Path.Combine(root, $"{dir}/h{nn}_sim.json"))) { Console.WriteLine($"putt feel: no {cid} {hn}"); continue; }
            var C = new Course(File.ReadAllText(Path.Combine(root, $"{dir}/h{nn}.json"))); var H = new SimHole(File.ReadAllText(Path.Combine(root, $"{dir}/h{nn}_sim.json"))); var S = new Strike(T, C);
            double px = C.pin[0], py = C.pin[1];
            foreach (double st in new double[] { 0, 12, 13, 14 })
            {
                H.PF = st > 0 ? new PuttFeel(st, H, C, T.Num("STIMP")) : null; var P = new Putt(S, H, C); var line = $"putt feel {cid} {hn} " + (st > 0 ? $"new {st} (plays {H.PF.stimp:F1}, slope {H.PF.steep * 100:F1}%)" : "today");
                foreach (double ft in new double[] { 20, 40 })
                {
                    var res = new Dictionary<string, List<double>>(); int holed = 0, off = 0, n = 0; double maxT = 0; var flags = new List<double>();
                    for (int k = 0; k < 16; k++)
                    {
                        double a0 = k * Math.PI / 8, bx = px + Math.Cos(a0) * ft / 3, by = py + Math.Sin(a0) * ft / 3; if (H.Lie(bx, by) != "green") continue; n++;
                        double max = P.Max(bx, by, "green"), fp = P.FlagPower(bx, by, "green", max).Value; flags.Add(fp); if (!(fp > .03 && fp <= .98)) { if (st > 0) { bad++; Console.WriteLine($"  flag at {fp:F2}"); } }
                        (double x, double y, double t, Outcome o) Go(double aim, double pw, double e) { var h = P.Hit(bx, by, aim, "green", max, pw, e, false, 7); var B = new Ball(H, C, S) { flagOut = true }; B.LaunchRoll(bx, by, h.vx, h.vy, 11, true); int i = 0; while (B.Moving && i < 2400) { B.Step(1 / 60.0); i++; } if (B.Moving) bad++; return (B.x, B.y, i / 60.0, B.outcome); }
                        double Left((double x, double y, double t, Outcome o) r) => r.o != null && r.o.kind == "holed" && !r.o.gimme ? 0 : M.Hypot(r.x - px, r.y - py) * 3;
                        // aim for the break: the line whose ball at the flag's pace ends nearest
                        double at = Math.Atan2(px - bx, -(py - by)), best = at, bd = 1e9;
                        for (double da = -.5; da <= .5; da += .02) { double l = Left(Go(at + da, fp, 0)); if (l < bd) { bd = l; best = at + da; } }
                        { double c0 = best; for (double da = -.02; da <= .02; da += .002) { double l = Left(Go(c0 + da, fp, 0)); if (l < bd) { bd = l; best = c0 + da; } } }
                        foreach (var (nm, dp, e) in new[] { ("flag", 0.0, 0.0), ("+3", .03, 0), ("+6", .06, 0), ("+10", .1, 0), ("-6", -.06, 0), ("early", 0, .05), ("late", 0, -.05) })
                        {
                            var r = Go(best, Math.Min(1, fp + dp), e); if (!res.ContainsKey(nm)) res[nm] = new List<double>(); res[nm].Add(Left(r)); if (nm == "flag" && Left(r) == 0) holed++; if (nm == "+10" && H.Lie(r.x, r.y) != "green") off++; maxT = Math.Max(maxT, r.t);
                        }
                    }
                    if (n == 0) continue; double Med(List<double> v) { v.Sort(); return v[v.Count / 2]; }
                    line += $"\n    {ft} ft ({n}): " + string.Join("  ", res.Select(q => $"{q.Key} {Med(q.Value):F1}")) + $"  holed {holed}  +10 off the green {off}  longest {maxT:F1}s  flag {flags.Min():F2}-{flags.Max():F2}";
                }
                Console.WriteLine(line);
            }
            // a chip's run-out and a ball that isn't a putt: the same with the test putting on
            double[] Run1(PuttFeel f) { H.PF = f; var B = new Ball(H, C, S); B.LaunchRoll(px + 4, py + 3, -1.2, .4, 5); for (int i = 0; i < 2400 && B.Moving; i++) B.Step(1 / 60.0); return new[] { B.x, B.y }; }
            var u = Run1(null); var w = Run1(new PuttFeel(13, H, C, 9)); if (u[0] != w[0] || u[1] != w[1]) { bad++; Console.WriteLine("  a chip changed"); } H.PF = null;
        }
        Console.WriteLine($"putt feel: {(bad == 0 ? "ok" : bad + " problems")}"); return bad;
    }
}
