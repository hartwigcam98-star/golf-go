using System;

namespace GolfGo.Sim
{
    /* Stage 4: putting (state.js, save-file.js). What a putt needs to finish just past the cup on this ground (puttNeed: friction
       along the line, the rise or fall, plus a little), the meter's length sized so the flag sits where PUTT_FLAG puts it for the
       distance (calcPuttMax; off the green it's cut to fit), where the flag sits (puttTargetPower), the stroke itself (strikeShot's
       putter branch: the window, a miss pulls or pushes and comes up short), when the flag comes out (inside 15 ft), and whether a
       ball off the green can be putted (puttLineClean). The ball then rolls on Ball.LaunchRoll like every other roll. */
    public class Putt
    {
        readonly Strike S; readonly SimHole H; readonly Course C;
        public Putt(Strike s, SimHole h, Course c) { S = s; H = h; C = c; }
        static readonly double[][] FLAG = { new[] { 4.0, .6 }, new[] { 10.0, .64 }, new[] { 25.0, .69 }, new[] { 60.0, .75 } };   // (PUTT_FLAG, Nov 30 2026: the flag 60% up at 4 ft, 75% from 60 ft)
        double Mu(string L) => H.MU.TryGetValue(L, out var m) && m != 0 ? m : H.MU["fairway"];
        double MuGreen => H.MU["green"];

        // puttFlagAt: how far up the meter the flag sits for a putt of this many feet (log-interpolated)
        public static double FlagAt(double ft)
        {
            var P = FLAG; if (ft <= P[0][0]) return P[0][1];
            for (int i = 1; i < P.Length; i++) if (ft <= P[i][0]) { double a = Math.Log(P[i - 1][0]), b = Math.Log(P[i][0]), t = (Math.Log(ft) - a) / (b - a); return P[i - 1][1] + (P[i][1] - P[i - 1][1]) * t; }
            return P[P.Length - 1][1];
        }
        // puttNeed: yards of flat-ground roll that finish just past the cup
        public (double d, double need) Need(double bx, double by, string lie)
        {
            var p = C.pin; double d = M.Hypot(p[0] - bx, p[1] - by);
            int n = Math.Max(4, (int)Math.Ceiling(d / .5)); double work = 0;
            for (int i = 0; i < n; i++) { double t = (i + .5) / n; string L = H.Lie(bx + (p[0] - bx) * t, by + (p[1] - by) * t); work += Mu(L) * d / n; }
            double mu0 = Mu(lie), dz = C.HAt(p[0], p[1]) - C.HAt(bx, by);
            return (d, (work + H.GACC * dz + MuGreen * .45) / mu0);
        }
        /* The test putting (SimHole.PF, Dec 27 2026): the meter sets the ball's SPEED, not its distance, and is sized for a FLAT putt of this
           length, so the flag drops for a downhill one and a little too much there runs a long way. The flag is the speed that finishes about
           7 in past the cup, found by rolling the line out. An early tap runs long, a late one comes up short. */
        public class Pace { public double bx, by, top, v, max; public PuttFeel pf; }
        Pace pace;
        public Pace PaceAt(double bx, double by)
        {
            var F = H.PF; if (pace != null && pace.bx == bx && pace.by == by && pace.pf == F) return pace;
            double d = M.Hypot(C.pin[0] - bx, C.pin[1] - by), v = Reach(bx, by, d, false), k = S.Cm.PuttM(d);
            double top = M.Clamp(Reach(bx, by, d, true) / (FlagAt(d * 3) * .72) * Math.Sqrt(k), v / .9, v / .2);
            return pace = new Pace { bx = bx, by = by, pf = F, top = top, v = v, max = FlatRoll(top) };
        }
        // the slowest start that gets .2 yd past the cup along the straight line (flat: as if there were no slope)
        double Reach(double bx, double by, double d, bool flat)
        {
            if (d < .05) return .4; double ux = (C.pin[0] - bx) / d, uy = (C.pin[1] - by) / d, T = d + .2; int n = (int)(T * 10) + 2;
            var pull = new double[n]; var L = new string[n]; for (int i = 0; i < n; i++) { double x = bx + ux * i * .1, y = by + uy * i * .1; L[i] = H.Lie(x, y); if (!flat) { var (gx, gy) = C.Grad(x, y); pull[i] = -H.PF.g * (gx * ux + gy * uy); } }
            double lo = .05, hi = 30;
            for (int q = 0; q < 20; q++)
            {
                double v0 = (lo + hi) / 2, v = v0, s = 0;
                for (int i = 0; i < 5000 && s < T; i++) { int j = Math.Min(n - 1, (int)(s * 10)); v += (pull[j] - H.PMuRoll(L[j], v)) / 120; if (v < .1) break; s += v / 120; }
                if (s >= T) hi = v0; else lo = v0;
            }
            return hi;
        }
        // how far a flat green lets this speed run, in yards (the meter's numbers)
        public double FlatRoll(double v) { double s = 0; for (int i = 0; i < 6000 && v >= .1; i++) { v -= H.PMuRoll("green", v) / 120; s += Math.Max(0, v) / 120; } return s; }
        Stroke HitPace(double bx, double by, double aim, double power, double? e0, int seed)
        {
            var R = new Rng(seed); var Q = PaceAt(bx, by); bool miss = e0 == null; int perfect = 0; double missBy = 0, e;
            if (miss) { e = (R.Next() < .5 ? -1 : 1) * (.09 + R.Next() * .1); power *= .3 + R.Next() * .15; missBy = .06; }
            else
            {
                e = e0.Value; double w = Window(false), ae = Math.Abs(e);
                if (ae <= w) { perfect = ae <= w * .5 ? 2 : 1; e = perfect == 1 ? M.Sign(e) * (ae - w * .5) * .45 : 0; }
                else { missBy = ae - w; e = M.Sign(e) * (.018 + (ae - w) * 2.6) + (R.Next() - .5) * (ae - w) * 1.4; }
            }
            double k = miss || e0.Value < 0 ? 1 - Math.Min(.3, missBy * 2.4 * S.Cm.PuttD) : 1 + Math.Min(.5, missBy * 3.5 * S.Cm.PuttD);   // (of the distance; + early runs on, - late dies)
            double v = Math.Max(.25, Q.top * power * Math.Sqrt(k)), a = aim - e * 1.45 * S.Cm.PuttB(M.Hypot(bx - C.pin[0], by - C.pin[1])); var (dx, dy) = M.Dir(a);
            return new Stroke { vx = dx * v, vy = dy * v, D = FlatRoll(v), missBy = missBy, perfect = perfect, miss = miss };
        }
        // calcPuttMax: the meter's full stroke in yards of roll
        public double Max(double bx, double by, string lie)
        {
            if (H.PF != null) return PaceAt(bx, by).max;
            var q = Need(bx, by, lie); double n = Math.Max(0, q.need), k = S.Cm.PuttM(q.d);
            double b = lie == "green" ? M.Clamp(n / FlagAt(q.d * 3), 1, 80) : M.Clamp(n * 1.4 + .1, .3, 80);
            return k == 1 ? b : Math.Max(b * k, n * 1.12 + .2);   // v103: a blade putter's meter is finer
        }
        // puttTargetPower: where the flag sits on the meter (null inside a foot)
        public double? TargetPower(double bx, double by, string lie, double puttMax) { var q = Need(bx, by, lie); if (q.d < .3) return null; return Math.Max(0, q.need / puttMax); }
        // puttFlagPower (Dec 11 2026): the flag the player sees, for a stroke that finishes about 7 in past (0.2 yd) rather than
        // TargetPower's 0.45 yd. The rival keeps TargetPower; the meter's length is unchanged.
        public double? FlagPower(double bx, double by, string lie, double puttMax) { if (H.PF != null) { if (M.Hypot(C.pin[0] - bx, C.pin[1] - by) < .3) return null; var Q = PaceAt(bx, by); return Q.v / Q.top; } var q = Need(bx, by, lie); if (q.d < .3) return null; return Math.Max(0, (q.need - MuGreen * (.45 - .2) / Mu(lie)) / puttMax); }
        public static bool FlagOut(string lie, double pinDist) => lie == "green" && pinDist <= 5;
        // puttLineClean: off the green, a putt only when the whole line is mown grass
        public bool LineClean(double bx, double by)
        {
            var p = C.pin;
            for (int i = 1; i < 20; i++) { double t = i / 20.0; string L = H.Lie(bx + (p[0] - bx) * t, by + (p[1] - by) * t); if (L != "green" && L != "fairway" && L != "tee" && L != "cut") return false; }
            return true;
        }
        public double Window(bool aiTurn) => .026 * (aiTurn ? 1 : .8) * S.Cm.WinPutt;

        public class Stroke { public double vx, vy, D, missBy; public int perfect; public bool miss; }
        // the putter's strike (strikeShot): the same dice as a full swing's timing, then the distance and the line
        public Stroke Hit(double bx, double by, double aim, string lie, double puttMax, double power, double? e0, bool aiTurn, int seed)
        {
            if (H.PF != null && !aiTurn) return HitPace(bx, by, aim, power, e0, seed);
            var R = new Rng(seed); bool HARSH = !aiTurn, miss = e0 == null; int perfect = 0; double missBy = 0, e;
            if (miss) { e = (R.Next() < .5 ? -1 : 1) * (HARSH ? .09 + R.Next() * .1 : .07 + R.Next() * .08); power *= HARSH ? .3 + R.Next() * .15 : .45; missBy = HARSH ? .06 : 0; }
            else
            {
                e = e0.Value; double w = Window(aiTurn), ae = Math.Abs(e);
                if (ae <= w) { perfect = ae <= w * .5 ? 2 : 1; e = HARSH && perfect == 1 ? M.Sign(e) * (ae - w * .5) * .45 : 0; }
                else { missBy = ae - w; e = HARSH ? M.Sign(e) * (.018 + (ae - w) * 2.6) + (R.Next() - .5) * (ae - w) * 1.4 : M.Sign(e) * (.012 + (ae - w) * 1.6); }
            }
            double D = Math.Max(lie == "green" ? .3 : .05, puttMax * power * (HARSH ? 1 - Math.Min(.3, missBy * 2.4 * S.Cm.PuttD) : 1)), mu = Mu(lie);
            double a = aim - e * (HARSH ? 1.45 : 1.1) * S.Cm.PuttB(M.Hypot(bx - C.pin[0], by - C.pin[1])); var (dx, dy) = M.Dir(a); double v = Math.Sqrt(2 * mu * D);
            return new Stroke { vx = dx * v, vy = dy * v, D = D, missBy = missBy, perfect = perfect, miss = miss };
        }
    }
}
