using System;
using System.Collections.Generic;
using UnityEngine;

/* Hole locations v4 (Dec 26 2026, Cam: "still lacking a bit compared to the actual variety on real courses"). The spots come from the
   web's placePinV4 (Resources/pins_v4.json, export_pins4.js); the round's sheet is Sim/PinSheet.cs. A new Quick play round also looks
   at the last few rounds on that course and takes a sheet whose pins are far from theirs, the way a course moves its holes each day. */
public partial class HoleTest
{
    // the first daily round with v4 pins: the web's PIN_V4_DAY (terrain-height.js) must say the same day
    static readonly int PIN_V4_DAY = DailyNum("2099-01-01");
    static Dictionary<string, object> pins4;
    static double[][] Pins4(string cid, int hole)
    {
        try
        {
            if (pins4 == null) { var ta = Resources.Load<TextAsset>("pins_v4"); pins4 = ta != null ? (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text) : new Dictionary<string, object>(); }
            if (cid == null || !pins4.TryGetValue(cid, out var co) || !(co is List<object> holes) || hole < 0 || hole >= holes.Count || !(holes[hole] is List<object> L) || L.Count == 0) return null;
            var P = new double[L.Count][]; var ci = System.Globalization.CultureInfo.InvariantCulture;
            for (int k = 0; k < L.Count; k++) { var q = (List<object>)L[k]; P[k] = new[] { Convert.ToDouble(q[0], ci), Convert.ToDouble(q[1], ci), Convert.ToDouble(q[2], ci) }; }
            return P;
        }
        catch { return null; }
    }
    // a new round's seed: of 24, the one whose pins are farthest from the last three rounds' here (the last round counts most)
    int FreshSeed()
    {
        int seed = UnityEngine.Random.Range(1, 1000000000); string key = "pins:" + CourseId; var old = new List<int>();
        try
        {
            foreach (var s in PlayerPrefs.GetString(key, "").Split(',')) if (int.TryParse(s, out int v)) old.Add(v);
            var P = new double[18][][]; for (int i = 0; i < 18; i++) P[i] = Pins4(CourseId, i);
            if (old.Count > 0)
            {
                double best = -1;
                for (int t = 0; t < 24; t++)
                {
                    int s = UnityEngine.Random.Range(1, 1000000000); double sum = 0;
                    for (int i = 0; i < 18; i++)
                    {
                        if (P[i] == null) continue; var a = P[i][GolfGo.Sim.PinSheet.Pick(P[i], s, i)];
                        for (int o = 0; o < old.Count; o++) { var q = P[i][GolfGo.Sim.PinSheet.Pick(P[i], old[o], i)]; sum += Math.Min(12, Math.Sqrt((a[0] - q[0]) * (a[0] - q[0]) + (a[1] - q[1]) * (a[1] - q[1]))) / (o + 1); }
                    }
                    if (sum > best) { best = sum; seed = s; }
                }
            }
            old.Insert(0, seed); if (old.Count > 3) old.RemoveRange(3, old.Count - 3);
            PlayerPrefs.SetString(key, string.Join(",", old));
        }
        catch (Exception e) { Debug.Log("[pins] " + e.Message); }
        return seed;
    }
}
