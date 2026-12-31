using System.Collections.Generic;
using UnityEngine;

/* The mini-map's picture (HudMini.cs draws the panel and the marks): from the hole's own lie map and trees, turned so the green is
   straight up from the ball. It's painted once a shot, so it comes closer as the hole is played; if the fairway bends away, the picture
   slides over (and backs off a little if it must) to keep the bend in view. Looks only: nothing here changes a shot. */
public partial class HoleTest
{
    const float MINI_FOOT = 16, MINI_TOP = 20; const int MINI_X = 2;   // points kept under the ball and over the pin; texture pixels per point
    HoleData miniD; Vector2 miniB, miniP, miniU, miniR; float miniS, miniMid; bool miniFar; Texture2D miniT; Color32[] miniBuf, miniOut;
    static bool MiniOn => PlayerPrefs.GetInt("minimap", 1) == 1;
    static readonly Dictionary<string, Color32> MiniCol = new Dictionary<string, Color32> {
        { "ob", new Color32(90, 116, 60, 255) }, { "fescue", new Color32(104, 128, 66, 255) }, { "rough", new Color32(70, 122, 58, 255) }, { "cut", new Color32(98, 160, 74, 255) },
        { "fairway", new Color32(128, 192, 92, 255) }, { "tee", new Color32(128, 192, 92, 255) }, { "green", new Color32(190, 236, 150, 255) }, { "sand", new Color32(240, 226, 184, 255) },
        { "water", new Color32(74, 146, 206, 255) }, { "dirt", new Color32(168, 140, 100, 255) }, { "path", new Color32(200, 194, 180, 255) } };

    // game yards to the map's points (x right, y down)
    Vector2 MiniAt(Vector2 p) { var d = p - miniB; return new Vector2((Vector2.Dot(d, miniR) - miniMid) / miniS + Hud.MiniW / 2, Hud.MiniH - MINI_FOOT - Vector2.Dot(d, miniU) / miniS); }

    void MiniStep()
    {
        bool play = st == S.Aim || st == S.Power || st == S.Acc || st == S.Flight || st == S.Roll;
        bool show = play && MiniOn && D != null && D.lg != null && !rangeOn && !spec && !intro && !mapView && fc == null && drop == null && !C.putter && !hud.ChoiceOpen;
        if (show && st == S.Aim)
        {
            var pin = new Vector2(D.pin[0], D.pin[1]);
            if (miniD != D || Vector2.Distance(miniB, b) > .5f || Vector2.Distance(miniP, pin) > .5f)
            {
                miniD = D; miniB = b; miniP = pin; miniFar = Vector2.Distance(b, pin) >= 40 && Lie0 != "green";
                if (miniFar) MiniPaint();
            }
        }
        show &= miniFar && miniD == D;
        hud.SetMini(show, st == S.Aim);
        if (!show) return;
        bool up = st == S.Flight || st == S.Roll; var q = ball.position;
        hud.MiniMarks(MiniAt(miniB), MiniAt(landPt ?? miniB), MiniAt(miniP), MiniAt(up ? new Vector2(q.x, -q.z) : b), !up && landPt.HasValue);
    }

    void MiniPaint()
    {
        var g = D.lg; var names = D.lieNames; bool des = HoleDesert; int nx = g.nx, ny = g.ny; float w = Hud.MiniW, h = Hud.MiniH;
        float dist = Vector2.Distance(miniB, miniP); miniU = (miniP - miniB) / dist; miniR = new Vector2(-miniU.y, miniU.x);
        var pal = new Color32[names.Length]; var open = new bool[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            string n = names[i]; pal[i] = des && n == "fescue" ? new Color32(196, 164, 112, 255) : des && n == "ob" ? new Color32(184, 152, 104, 255) : MiniCol.TryGetValue(n, out var c) ? c : MiniCol["rough"];
            open[i] = n == "fairway" || n == "green";
        }
        Color32 bas = des ? new Color32(184, 152, 104, 255) : MiniCol["ob"];
        // follow the fairway back from the green: how far it swings to each side of the straight line
        float lo = 0, hi = 0, at = 0;
        for (float a = dist; a > 0; a -= 6)
        {
            float bestGap = 1e9f, b0 = 0, b1 = 0, run = 0; bool inRun = false;
            for (int k = -46; k <= 48; k++)
            {
                float c = at + k * 2; var p = miniB + miniU * a + miniR * c; int i = Mathf.RoundToInt(p.x - g.x0), j = Mathf.RoundToInt(p.y - g.y0), v = i >= 0 && j >= 0 && i < nx && j < ny ? g.data[j * nx + i] : -1;
                bool f = k < 48 && v >= 0 && v < open.Length && open[v];
                if (f && !inRun) { inRun = true; run = c; }
                else if (!f && inRun) { inRun = false; float gap = run <= at && at <= c - 2 ? 0 : Mathf.Min(Mathf.Abs(run - at), Mathf.Abs(c - 2 - at)); if (gap < bestGap) { bestGap = gap; b0 = run; b1 = c - 2; } }
            }
            if (bestGap < 40) { lo = Mathf.Min(lo, b0); hi = Mathf.Max(hi, b1); at = (b0 + b1) / 2; }
        }
        float s = Mathf.Max(110, dist) / (h - MINI_FOOT - MINI_TOP); s = Mathf.Min(Mathf.Max(s, (hi - lo) / (w - 12)), s * 1.3f);
        float lim = (w / 2 - 16) * s, mid = Mathf.Clamp((lo + hi) / 2, -lim, lim), slack = Mathf.Max(0, (w - 12) * s - (hi - lo)) / 2;
        miniMid = mid > 0 ? Mathf.Max(0, mid - slack) : Mathf.Min(0, mid + slack); miniS = s;   // (no further over than it takes)

        // twice the texture's size each way, then averaged down: smooth edges
        int W2 = Mathf.RoundToInt(w * MINI_X * 2), H2 = Mathf.RoundToInt(h * MINI_X * 2), Wt = W2 / 2, Ht = H2 / 2; float q = s / (MINI_X * 2);
        if (miniBuf == null) { miniBuf = new Color32[W2 * H2]; miniOut = new Color32[Wt * Ht]; }
        var buf = miniBuf; float ux = miniU.x, uy = miniU.y, rx = miniR.x, ry = miniR.y; var data = g.data;
        for (int j = 0; j < H2; j++)
        {   // (row 0 is the foot, as the texture's rows run)
            float a = (j + .5f) * q - MINI_FOOT * s, c0 = (.5f - W2 / 2f) * q + miniMid, x = miniB.x + ux * a + rx * c0 - g.x0 + .5f, y = miniB.y + uy * a + ry * c0 - g.y0 + .5f, sx = rx * q, sy = ry * q;
            for (int i = 0; i < W2; i++, x += sx, y += sy)
            {
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), cx = ix < 0 ? 0 : ix >= nx ? nx - 1 : ix, cy = iy < 0 ? 0 : iy >= ny ? ny - 1 : iy, v = data[cy * nx + cx];
                var col = v >= 0 && v < pal.Length ? pal[v] : bas;
                if (ix != cx || iy != cy) { float ox = ix - cx, oy = iy - cy; col = Color32.Lerp(col, bas, Mathf.Sqrt(ox * ox + oy * oy) / 18); }   // (past the hole's own ground: fades out over 18 yd)
                buf[j * W2 + i] = col;
            }
        }
        var T = D.trees; var tc = new Color32(36, 70, 38, 255);
        if (T != null) for (int t = 0; t + 6 < T.Length; t += 7)
        {
            float dx = T[t] - miniB.x, dy = T[t + 1] - miniB.y, X = (dx * rx + dy * ry - miniMid) / q + W2 / 2f, Y = (dx * ux + dy * uy + MINI_FOOT * s) / q, r = Mathf.Max(2, T[t + 2] / q);
            if (X < -r || Y < -r || X > W2 + r || Y > H2 + r) continue;
            int x0 = Mathf.Max(0, Mathf.CeilToInt(X - r)), x1 = Mathf.Min(W2 - 1, Mathf.FloorToInt(X + r)), y0 = Mathf.Max(0, Mathf.CeilToInt(Y - r)), y1 = Mathf.Min(H2 - 1, Mathf.FloorToInt(Y + r));
            for (int j = y0; j <= y1; j++) for (int i = x0; i <= x1; i++) if ((i - X) * (i - X) + (j - Y) * (j - Y) <= r * r) buf[j * W2 + i] = Color32.Lerp(buf[j * W2 + i], tc, .8f);
        }
        for (int j = 0; j < Ht; j++) for (int i = 0; i < Wt; i++)
        {
            int k = 2 * j * W2 + 2 * i; Color32 A = buf[k], B = buf[k + 1], E = buf[k + W2], F = buf[k + W2 + 1];
            // the corners, 12 points round
            float px = (i + .5f) / MINI_X, py = (j + .5f) / MINI_X, ex = Mathf.Max(0, Mathf.Abs(px - w / 2) - w / 2 + 12), ey = Mathf.Max(0, Mathf.Abs(py - h / 2) - h / 2 + 12), al = ex > 0 && ey > 0 ? Mathf.Clamp01(.5f - (Mathf.Sqrt(ex * ex + ey * ey) - 12) * MINI_X) : 1;
            miniOut[j * Wt + i] = new Color32((byte)((A.r + B.r + E.r + F.r) / 4), (byte)((A.g + B.g + E.g + F.g) / 4), (byte)((A.b + B.b + E.b + F.b) / 4), (byte)(255 * al));
        }
        if (miniT == null) miniT = new Texture2D(Wt, Ht, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        miniT.SetPixels32(miniOut); miniT.Apply(false); hud.MiniPic(miniT);
    }
}
