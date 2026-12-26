using System;
using System.Collections.Generic;

namespace GolfGo.Sim
{
    /* A round's pin sheet (terrain-height.js pinPickV4, the same picks): 18 cards, two for each of the nine parts of the green (front,
       middle, back x left, centre, right), shuffled by the round's seed, so six front, six middle and six back pins with the sides
       mixed. The hole takes a spot in its card's part; if it has none there, one at that depth, or the depth nearest. */
    public static class PinSheet
    {
        // P: the hole's spots, each x, y and its part (0-8)
        public static int Pick(double[][] P, int seed, int i)
        {
            unchecked
            {
                var r = new Rng(seed ^ 0x5bd1e995); var D = new int[18]; for (int k = 0; k < 18; k++) D[k] = k % 9;
                for (int k = 17; k > 0; k--) { int j = (int)Math.Floor(r.Next() * (k + 1)), t = D[k]; D[k] = D[j]; D[j] = t; }
                int c = D[i % 18], d = c / 3, b = 99; var L = new List<int>();
                for (int k = 0; k < P.Length; k++)
                {
                    int z = (int)P[k][2], dz = z / 3, v = z == c ? 0 : dz == d ? 1 : 2 + Math.Abs(dz - d);
                    if (v < b) { b = v; L.Clear(); L.Add(k); } else if (v == b) L.Add(k);
                }
                return L[(int)Math.Floor(new Rng(seed + i * 7919).Next() * L.Count) % L.Count];
            }
        }
    }
}
