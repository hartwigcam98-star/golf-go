using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/* UI craft (Dec 20 2026, Cam: "implement these features where they make sense in the UI", from a list of ten transitions; iPhone
   app only). What went where:
   1 Toggle squash + 4 Tap pill glide: every segmented choice (Settings rows, the home tabs, the leaderboard tabs) has one ink thumb
     that glides to the tapped option, stretching and squashing on the way, before the tap counts; the shot-type row's sun pill glides
     between shot types the same way.
   2 Hold to confirm: New round over a saved round, End on a round in progress, Delete on a saved shot (HoldFill.cs); a progress bar
     along the foot shows the hold running (Dec 22).
   5 Skeleton handoff: a loading leaderboard shows placeholder rows that shimmer; the real rows fade in over them.
   6 Button to progress: Download (a new course) and Post to records fill like a progress bar inside the button, then turn into a check.
   7 Origin-aware menus: a paper card opened by a tap grows out of the place that was tapped.
   8 Search expand: a search button on the Courses tab opens into a search field; results as you type.
   9 Velocity tilt: the course cards lean with the speed of the scroll.
   10 Liquid heart: favourite courses; the heart fills like a liquid, squashes and splashes.
   3 Magnetic button: left out (it follows a mouse pointer; phones have none). */
public partial class Hud
{
    // ---------- the little animation runner (Tick) ----------
    readonly List<Func<float, bool>> juice = new List<Func<float, bool>>();
    void JuiceTick(float dt)
    {
        for (int i = juice.Count - 1; i >= 0; i--)
        {
            if (i >= juice.Count) continue;
            var f = juice[i]; bool keep;
            try { keep = f(dt); } catch (Exception e) { Debug.LogWarning("[juice] " + e.Message); keep = false; }
            if (!keep) { int k = juice.IndexOf(f); if (k >= 0) juice.RemoveAt(k); }
        }
    }
    // runs f(0..1) over dur seconds, then done; stops quietly once guard is destroyed
    void Juice(float dur, Action<float> f, Action done = null, UnityEngine.Object guard = null, float delay = 0)
    {
        float t = -delay; bool g = guard != null;
        juice.Add(dt =>
        {
            if (g && guard == null) return false;
            t += dt; if (t < 0) return true;
            float u = Mathf.Clamp01(t / Mathf.Max(.0001f, dur)); f(u);
            if (u >= 1) { done?.Invoke(); return false; }
            return true;
        });
    }
    // runs every frame until it returns false or guard goes
    void JuiceLoop(Func<float, bool> f, UnityEngine.Object guard)
    {
        juice.Add(dt => guard != null && f(dt));
    }
    static float EOut(float u) => 1 - Mathf.Pow(1 - u, 3);
    static float EInOut(float u) => u < .5f ? 4 * u * u * u : 1 - Mathf.Pow(-2 * u + 2, 3) / 2;
    static float EBack(float u, float k = 1.5f) { float c3 = k + 1, v = u - 1; return 1 + c3 * v * v * v + k * v * v; }

    // ---------- 7: where the last tap was, for cards that grow out of it ----------
    static Vector2 tapPx; static float tapT = -9;
    public static void NoteTap(Vector2 screenPx) { tapPx = screenPx; tapT = Time.unscaledTime; }
    float riseSkipUntil = -1;   // a card rebuilt in place (a setting changed, the rows came in) appears without the rise
    Vector2? paperFrom;
    void PaperOrigin()
    {
        paperFrom = null;
        if (Time.unscaledTime < riseSkipUntil) return;
        if (Time.unscaledTime - tapT < .45f) paperFrom = new Vector2(tapPx.x / K, -(Screen.height - tapPx.y) / K);
    }

    // ---------- 1 + 4: a segmented choice with a gliding, squashing thumb ----------
    public class SegStyle
    {
        public float pad = 3, gap = 0, radius = 8, size = 13; public bool track = true, outline = false, display = false, button = false;
        public Color trackC = Hex("#e3dccb");
    }
    void SegGlide(Transform ct, float x, float y, float w, float h, string[] labels, int on, SegStyle s, Action<int> pick)
    {
        int n = labels.Length; float bw = (w - 2 * s.pad - s.gap * (n - 1)) / n, bh = h - 2 * s.pad;
        float OX(int i) => x + s.pad + i * (bw + s.gap);
        if (s.track) { var tr = Box(ct, "Seg", s.radius + 2, s.trackC); At(tr.rectTransform, x, y, w, h); }
        if (s.outline) for (int i = 0; i < n; i++) { var ob = Box(ct, "Tab", s.radius, Color.clear, 2, PInk); At(ob.rectTransform, OX(i), y + s.pad, bw, bh); }
        Image thumb = null;
        if (on >= 0) { thumb = Box(ct, "Thumb", s.radius, PInk); At(thumb.rectTransform, OX(on), y + s.pad, bw, bh); }
        var tx = new Text[n]; Font f = s.display ? fDisp : fBold;
        for (int i = 0; i < n; i++)
        {
            tx[i] = PTxt(ct, f, Mathf.RoundToInt(s.size), i == on ? Sun : PInk, labels[i]); tx[i].resizeTextForBestFit = true; tx[i].resizeTextMinSize = 12; tx[i].resizeTextMaxSize = Mathf.RoundToInt(s.size);
            At(tx[i].rectTransform, OX(i) + 3, y + s.pad, bw - 6, bh);
        }
        int cur = on; bool busy = false;
        for (int i = 0; i < n; i++)
        {
            int k = i; var hit = Box(ct, "Hit", 0, Color.clear); At(hit.rectTransform, OX(i), y, bw, h);
            void Go()
            {
                if (busy) return;
                if (thumb == null || k == cur) { if (k != cur || on < 0) pick(k); return; }
                busy = true; float x0 = OX(cur), x1 = OX(k), yy = y + s.pad; var rt = thumb.rectTransform;
                Juice(.26f, u =>
                {
                    float e = EInOut(u), sq = Mathf.Sin(Mathf.PI * u), cx = Mathf.Lerp(x0, x1, e) + bw / 2;
                    float ww = bw * (1 + .32f * sq), hh = bh * (1 - .16f * sq);   // stretched along the way, squashed top to bottom
                    At(rt, cx - ww / 2, yy + (bh - hh) / 2, ww, hh);
                    for (int j = 0; j < n; j++) { float ov = Mathf.Clamp01(1 - Mathf.Abs(cx - (OX(j) + bw / 2)) / (bw + s.gap)); tx[j].color = Color.Lerp(PInk, Sun, ov); }
                }, () => { cur = k; busy = false; riseSkipUntil = Time.unscaledTime + .6f; pick(k); }, thumb);
            }
            if (s.button) { hit.raycastTarget = true; var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = hit; var nv = b.navigation; nv.mode = Navigation.Mode.None; b.navigation = nv; b.onClick.AddListener(Go); }
            else Press(hit, Go);
        }
    }

    // ---------- 4 (in play): the shot-type row's pill glides ----------
    Image shotSel; RectTransform shotSelTarget; float shotSelX = -1, shotSelW, shotSelV, shotSelA;
    readonly Dictionary<string, Color> shotOff = new Dictionary<string, Color>();
    void ShotSelTick(float dt)
    {
        if (shotSel == null) return;
        bool show = shotSelTarget != null && shotSelTarget.gameObject.activeInHierarchy;
        shotSelA = Mathf.MoveTowards(shotSelA, show ? 1 : 0, dt * 6);
        if (show)
        {
            float tx = shotSelTarget.anchoredPosition.x, tw = shotSelTarget.sizeDelta.x;
            if (shotSelX < 0) { shotSelX = tx; shotSelW = tw; }
            float k = 1 - Mathf.Exp(-dt * 16), nx = Mathf.Lerp(shotSelX, tx, k);
            shotSelV = dt > 0 ? (nx - shotSelX) / dt : 0; shotSelX = nx; shotSelW = Mathf.Lerp(shotSelW, tw, k);
        }
        float st = Mathf.Clamp(Mathf.Abs(shotSelV) * .012f, 0, 10), sq = Mathf.Clamp(Mathf.Abs(shotSelV) * .00045f, 0, .18f);
        float w = shotSelW + st, h = 30 * (1 - sq);
        At(shotSel.rectTransform, shotSelX - st / 2, 3 + (30 - h) / 2, w, h);
        var c = Sun; c.a = shotSelA; shotSel.color = c;
        float cx = shotSelX + shotSelW / 2;
        foreach (var kv in shotBtns)
        {
            if (!kv.Value.bg.gameObject.activeSelf) continue;
            var r = kv.Value.bg.rectTransform; float ov = shotSelA * Mathf.Clamp01(1 - Mathf.Abs(cx - (r.anchoredPosition.x + r.sizeDelta.x / 2)) / Mathf.Max(8, r.sizeDelta.x));
            if (!shotOff.TryGetValue(kv.Key, out var off)) off = A(Cream, .85f);
            kv.Value.t.color = Color.Lerp(off, Ink, ov);
        }
    }

    // ---------- 2: a button that has to be held ----------
    RectTransform HoldButton(Transform ct, float x, float y, float w, float h, string label, Font f, int size, Color ink, Color fillC, float radius, float secs, Action done, Action tap)
    {
        float lipH = h >= 40 ? 5 : 3; var lp = Box(ct, "HoldLip", radius, PInk); At(lp.rectTransform, x, y + lipH, w, h);   // (HudLook: a paper button with its lip)
        var b = Box(ct, "Hold", radius, PaperC, 2.5f, ink == PCoral ? PInk : ink); b.sprite = Round(radius, 2.5f, PInk, PaperC); b.color = Color.white; At(b.rectTransform, x, y, w, h); b.raycastTarget = true;
        var fill = Box(b.transform, "Fill", radius, fillC); At(fill.rectTransform, 0, 0, 0, h);
        var t = PTxt(b.transform, f, size, ink, label); At(t.rectTransform, 4, 0, w - 8, h); t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
        // the progress bar along the foot (HoldFill): a faint track and a solid bar in the button's ink, hidden until it's pressed
        bool big = h >= 40; float bi = big ? 12 : 6, bhh = big ? 6 : 3, bw = w - bi * 2;
        var tr = Box(b.transform, "HoldTrack", bhh / 2, A(ink == PCoral ? PCoral : PInk, .18f)); At(tr.rectTransform, bi, h - bhh - (big ? 7 : 4), bw, bhh); tr.raycastTarget = false;
        var bar = Box(tr.transform, "HoldBar", bhh / 2, ink == PCoral ? PCoral : PInk); At(bar.rectTransform, 0, 0, 0, bhh); bar.raycastTarget = false; tr.gameObject.SetActive(false);
        var hf = b.gameObject.AddComponent<HoldFill>(); hf.secs = big ? Mathf.Max(secs, 1.2f) : secs; hf.fill = fill.rectTransform; hf.fullW = w; hf.onDone = done; hf.onTap = tap; hf.target = b.rectTransform;
        hf.track = tr; hf.bar = bar.rectTransform; hf.barW = bw; hf.label = t; hf.text = label; if (!big) hf.holdText = "Hold…";
        lastHold = hf; return b.rectTransform;
    }
    HoldFill lastHold;
    // the tile-wide bar for a held button on a tile (the round rows' End): a coral sweep behind the tile's text, clipped so its right edge stays straight
    RectTransform TileBar(Transform row, float w, float h, float radius, Color c)
    {
        var clip = new GameObject("TileBar", typeof(RectTransform)).GetComponent<RectTransform>(); clip.SetParent(row, false); clip.gameObject.AddComponent<RectMask2D>(); At(clip, 0, 0, 0, h);
        var f = Box(clip, "Sweep", radius, c); f.sprite = Round(radius, 0, c, c); f.color = Color.white; At(f.rectTransform, 0, 0, w, h); f.raycastTarget = false;
        return clip;
    }

    // ---------- 5: placeholder rows while a board loads, the real rows faded in after ----------
    bool boardSkel; float boardSkelT = -9;
    void SkeletonRows(RectTransform lc, float iw, float rh, int count)
    {
        var bars = new List<Image>();
        for (int i = 0; i < count; i++)
        {
            float ry = 4 + i * rh;
            var rk = Box(lc, "SkR", 9, A(PInk, .09f)); At(rk.rectTransform, 10, ry + 10, 22, 18); bars.Add(rk);
            var nm = Box(lc, "SkN", 7, A(PInk, .09f)); At(nm.rectTransform, 44, ry + 12, (iw - 8 - 160) * (.55f + .4f * ((i * 37) % 10) / 10f), 14); bars.Add(nm);
            var tp = Box(lc, "SkT", 7, A(PInk, .09f)); At(tp.rectTransform, iw - 8 - 96, ry + 12, 36, 14); bars.Add(tp);
            var sk = Box(lc, "SkS", 7, A(PInk, .09f)); At(sk.rectTransform, iw - 8 - 44, ry + 12, 26, 14); bars.Add(sk);
        }
        float t = 0;
        JuiceLoop(dt =>
        {
            t += dt;
            for (int j = 0; j < bars.Count; j++) { if (bars[j] == null) return false; int row = j / 4; float a = .07f + .07f * (.5f + .5f * Mathf.Sin(t * 4.2f - row * .55f)); bars[j].color = A(PInk, a); }
            return true;
        }, lc);
        boardSkel = true; boardSkelT = Time.unscaledTime;
    }
    // the rows that replace the placeholders: each fades in and settles, top to bottom
    void RowsIn(List<RectTransform> rows)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var cg = r.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0; float y0 = r.anchoredPosition.y;
            Juice(.28f, u => { cg.alpha = EOut(u); r.anchoredPosition = new Vector2(r.anchoredPosition.x, y0 - 6 * (1 - EOut(u))); }, null, r, Mathf.Min(i, 12) * .03f);
        }
    }

    // ---------- 6: a button that turns into its own progress bar ----------
    RectTransform pbtn, pbtnFill; Text pbtnT; float pbtnW, pbtnF, pbtnShown; bool pbtnOn;
    public bool PaperBtnBusy => pbtnOn && pbtn != null;
    // (the paper card's '%' button: tapping it starts this; the game ends it with PaperBtnDone)
    void ProgressStart(RectTransform b, RectTransform fill, Text t, float w, string label, bool creep)
    {
        pbtn = b; pbtnFill = fill; pbtnT = t; pbtnW = w; pbtnF = 0; pbtnShown = 0; pbtnOn = true; t.text = label;
        JuiceLoop(dt =>
        {
            if (!pbtnOn) return false;
            if (creep) pbtnF = Mathf.Max(pbtnF, Mathf.Min(.86f, pbtnF + dt * .55f * (.9f - pbtnF)));   // no real figure: it creeps towards 86%
            pbtnShown = Mathf.Lerp(pbtnShown, pbtnF, 1 - Mathf.Exp(-dt * 10));
            pbtnFill.sizeDelta = new Vector2(Mathf.Max(0, pbtnW * pbtnShown), pbtnFill.sizeDelta.y);
            return true;
        }, b);
    }
    public void PaperBtnDone(bool ok, string label, Action after)
    {
        if (!PaperBtnBusy) { after?.Invoke(); return; }
        pbtnOn = false; var b = pbtn; var fill = pbtnFill; var t = pbtnT; float w = pbtnW, f0 = pbtnShown;
        if (!ok)
        {   // drains back out; the button works again
            t.text = label; Juice(.3f, u => fill.sizeDelta = new Vector2(w * f0 * (1 - EOut(u)), fill.sizeDelta.y), () => { pbtnRetry?.Invoke(); }, b);
            return;
        }
        Juice(.22f, u => fill.sizeDelta = new Vector2(Mathf.Lerp(w * f0, w, EOut(u)), fill.sizeDelta.y), () =>
        {
            t.text = label;
            Juice(.3f, u => { float s = 1 + .06f * Mathf.Sin(Mathf.PI * u); b.localScale = new Vector3(s, s, 1); }, null, b);
            Juice(.55f, _ => { }, () => after?.Invoke(), null);
        }, b);
    }
    Action pbtnRetry;

    // ---------- 8 + 10: icons ----------
    static bool InHeart(float x, float y)
    {   // (x²+y²−1)³ − x²y³ ≤ 0, in a 24-unit square
        float X = (x - 12) / 9.2f, Y = -(y - 12.6f) / 9.2f * 1.08f + .12f; float a = X * X + Y * Y - 1; return a * a * a - X * X * Y * Y * Y <= 0;
    }
    float HeartCov(float x, float y, float scale)
    {
        int n = 0; float d = .25f / K * 24f / 24f;
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { float sx = x + (i - 1.5f) * d, sy = y + (j - 1.5f) * d; if (InHeart(12 + (sx - 12) / scale, 12.6f + (sy - 12.6f) / scale)) n++; }
        return n / 16f;
    }
    Texture2D heartLine, heartFill, lensIcon;
    Texture2D HeartLine() => heartLine ? heartLine : heartLine = Tex(24, 24, (x, y) => A(PInk, Mathf.Clamp01(HeartCov(x, y, 1) - HeartCov(x, y, .78f))));
    Texture2D HeartFill() => heartFill ? heartFill : heartFill = Tex(24, 24, (x, y) => A(Coral, HeartCov(x, y, 1)));
    Texture2D Lens() => lensIcon ? lensIcon : lensIcon = Tex(24, 24, (x, y) =>
    {
        float ring = Mathf.Abs(Mathf.Sqrt((x - 10) * (x - 10) + (y - 10) * (y - 10)) - 6.2f) - 1.2f, handle = SdSeg(x, y, 14.6f, 14.6f, 20, 20) - 1.5f;
        return A(PInk, Cov(Mathf.Min(ring, handle)));
    });
    static Sprite SpriteOf(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
    readonly Dictionary<Texture2D, Sprite> spriteOf = new Dictionary<Texture2D, Sprite>();
    Sprite Spr(Texture2D t) { if (!spriteOf.TryGetValue(t, out var s)) spriteOf[t] = s = SpriteOf(t); return s; }

    // ---------- 10: the heart ----------
    public HashSet<string> favs = new HashSet<string>();
    public Action<string, bool> onFav;
    void Heart(Transform p, float x, float y, float sz, string id, bool onDark = false)
    {
        var hit = Box(p, "Heart", sz / 2, onDark ? A(Color.black, .25f) : A(PaperC, .92f)); At(hit.rectTransform, x, y, sz, sz); hit.raycastTarget = true;
        float isz = sz * .64f, io = (sz - isz) / 2;
        var holder = RT("H", hit.transform); At(holder, io, io, isz, isz); holder.pivot = new Vector2(.5f, .5f); holder.anchoredPosition = new Vector2(io + isz / 2, -(io + isz / 2));
        var fill = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>(); fill.transform.SetParent(holder, false); fill.raycastTarget = false; fill.material = UiMat;
        fill.sprite = Spr(HeartFill()); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical; fill.fillOrigin = (int)Image.OriginVertical.Bottom;
        At(fill.rectTransform, 0, 0, isz, isz);
        var line = Pic(holder, "Line", HeartLine()); At(line.rectTransform, 0, 0, isz, isz);
        if (onDark) line.color = new Color(1, 1, 1, 1);
        bool on = favs.Contains(id); fill.fillAmount = on ? 1 : 0;
        var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = hit; var nv = b.navigation; nv.mode = Navigation.Mode.None; b.navigation = nv;
        b.onClick.AddListener(() =>
        {
            on = !on; if (on) favs.Add(id); else favs.Remove(id); onFav?.Invoke(id, on);
            if (on)
            {   // the liquid rises with a slosh, the heart squashes and springs, drops splash out
                Juice(.42f, u => fill.fillAmount = Mathf.Clamp01(EOut(u) * 1.04f + .03f * Mathf.Sin(u * 18) * (1 - u)), null, fill);
                Juice(.55f, u =>
                {
                    float sx = 1 + .28f * Mathf.Sin(Mathf.PI * Mathf.Min(1, u * 2.2f)) * (1 - u) - .1f * Mathf.Sin(u * 14) * (1 - u), sy = 1 - .2f * Mathf.Sin(Mathf.PI * Mathf.Min(1, u * 2.2f)) * (1 - u) + .12f * Mathf.Sin(u * 14) * (1 - u);
                    holder.localScale = new Vector3(sx, sy, 1);
                }, () => holder.localScale = Vector3.one, holder);
                for (int i = 0; i < 6; i++)
                {
                    float ang = (i / 6f) * Mathf.PI * 2 + .3f; var dot = Box(hit.transform, "Drop", 3, Coral); var dr = dot.rectTransform; At(dr, sz / 2 - 3, sz / 2 - 3, 6, 6);
                    Juice(.45f, u =>
                    {
                        float r = sz * (.3f + .55f * EOut(u)), s = 1 - u; dr.anchoredPosition = new Vector2(sz / 2 - 3 + Mathf.Cos(ang) * r, -(sz / 2 - 3) + Mathf.Sin(ang) * r);
                        dr.localScale = new Vector3(s, s, 1); dot.color = A(Coral, 1 - u * u);
                    }, () => { if (dot) UnityEngine.Object.Destroy(dot.gameObject); }, dot, .08f);
                }
            }
            else
            {
                Juice(.22f, u => fill.fillAmount = 1 - EOut(u), null, fill);
                Juice(.25f, u => { float s = 1 - .14f * Mathf.Sin(Mathf.PI * u); holder.localScale = new Vector3(s, s, 1); }, () => holder.localScale = Vector3.one, holder);
            }
        });
    }

    // ---------- 8: the search field and its results ----------
    public class SearchItem { public string id, name, town, state; }
    RectTransform srchRes; InputField srchIn; List<SearchItem> srchAll;
    // builds the open search field at y; the results go below it, rebuilt as you type; returns where the results start
    float SearchOpen(Transform ct, RectTransform content, float px, float y, float iw, float cw, List<SearchItem> all, string q, bool animate)
    {
        srchAll = all;
        var box = Box(ct, "Search", 22, Color.white, 2, PInk); var br = box.rectTransform; At(br, px + iw - 44, y, 44, 44); box.raycastTarget = true;
        var lens = Pic(box.transform, "Lens", Lens()); At(lens.rectTransform, 11, 11, 22, 22);
        var tx = Txt(box.transform, "Text", fBody, 18, PInk); At(tx.rectTransform, 42, 0, iw - 42 - 48, 44); tx.supportRichText = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        var ph = Txt(box.transform, "Ph", fBody, 18, A(PMuted, .8f)); At(ph.rectTransform, 42, 0, iw - 42 - 48, 44); ph.text = "Search " + all.Count + " courses or towns";
        var x = Box(box.transform, "X", 15, A(PInk, .08f)); At(x.rectTransform, iw - 40, 7, 30, 30);
        var xt = PTxt(x.transform, fBody, 20, PInk, "×"); At(xt.rectTransform, 0, -1, 30, 30);
        Tap(x, "search:close");
        var inp = box.gameObject.AddComponent<InputField>(); inp.transition = Selectable.Transition.None; inp.targetGraphic = box; inp.textComponent = tx; inp.placeholder = ph;
        inp.characterLimit = 40; inp.lineType = InputField.LineType.SingleLine; inp.caretColor = PInk; inp.customCaretColor = true; inp.selectionColor = A(Sun, .45f); inp.shouldHideMobileInput = false;
        var nav = inp.navigation; nav.mode = Navigation.Mode.None; inp.navigation = nav; inp.text = q ?? ""; srchIn = inp;
        float ry = y + 44 + 12;
        srchRes = RT("Results", ct); At(srchRes, 0, ry, cw, 10);
        inp.onValueChanged.AddListener(s => { onHome?.Invoke("search-q:" + s); SearchFill(content, px, iw, cw, ry, s); });
        SearchFill(content, px, iw, cw, ry, q);
        lens.color = A(Color.white, 1); tx.color = PInk;
        if (animate)
        {   // the round button opens out to the left into the field
            ph.color = A(PMuted, 0); x.color = A(PInk, 0); xt.color = A(PInk, 0);
            Juice(.34f, u =>
            {
                float e = EBack(u, 1.1f), w = Mathf.Lerp(44, iw, e); At(br, px + iw - w, y, w, 44);
                ph.color = A(PMuted, .8f * Mathf.Clamp01(u * 2 - .6f)); x.color = A(PInk, .08f * Mathf.Clamp01(u * 2 - 1)); xt.color = A(PInk, Mathf.Clamp01(u * 2 - 1));
                At(x.rectTransform, w - 40, 7, 30, 30);
                srchRes.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(u * 1.6f - .4f);
            }, () => { At(br, px, y, iw, 44); inp.ActivateInputField(); }, box);
        }
        else { At(br, px, y, iw, 44); At(x.rectTransform, iw - 40, 7, 30, 30); }
        return ry;
    }
    void SearchFill(RectTransform content, float px, float iw, float cw, float ry, string q)
    {
        if (srchRes == null) return;
        for (int i = srchRes.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(srchRes.GetChild(i).gameObject);
        var cg = srchRes.GetComponent<CanvasGroup>(); if (cg == null) cg = srchRes.gameObject.AddComponent<CanvasGroup>();
        q = (q ?? "").Trim().ToLowerInvariant(); float y = 0;
        var hits = new List<SearchItem>();
        if (q.Length > 0) foreach (var c in srchAll) if (c.name.ToLowerInvariant().Contains(q) || (c.town ?? "").ToLowerInvariant().Contains(q) || (c.state ?? "").ToLowerInvariant() == q) hits.Add(c);
        if (q.Length == 0)
        {
            var hn = Txt(srchRes, "Hint", fBody, 14, PMuted, TextAnchor.MiddleCenter); At(hn.rectTransform, px, y, iw, 24); hn.text = "Type part of a course's name or its town"; y += 32;
        }
        else if (hits.Count == 0)
        {
            var hn = Txt(srchRes, "Hint", fBody, 14, PMuted, TextAnchor.MiddleCenter); At(hn.rectTransform, px, y, iw, 24); hn.text = "No course matches “" + q + "”"; y += 28;
            var rq = Box(srchRes, "Req", 0, Color.clear); At(rq.rectTransform, px, y, iw, 30); Tap(rq, "request");
            var rt = Txt(rq.transform, "T", fBold, 15, PInk, TextAnchor.MiddleCenter); At(rt.rectTransform, 0, 0, iw, 30); rt.text = "Request it"; y += 38;
        }
        for (int i = 0; i < hits.Count && i < 40; i++)
        {
            var c = hits[i];
            var row = Box(srchRes, "Hit", 14, A(PInk, .05f), 2, A(PInk, .16f)); At(row.rectTransform, px, y, iw, 54); Tap(row, "course:" + c.id);
            var n = Txt(row.transform, "N", fBody, 17, PInk); At(n.rectTransform, 14, 6, iw - 70, 24); n.text = c.name; FitText(n, iw - 70);
            var l = Txt(row.transform, "L", fBody, 12, PMuted); At(l.rectTransform, 14, 29, iw - 70, 16); l.text = c.town;
            Heart(row.transform, iw - 46, 9, 36, c.id);
            y += 54 + 8;
        }
        At(srchRes, 0, -srchRes.anchoredPosition.y, cw, y);
        if (content) content.sizeDelta = new Vector2(cw, -srchRes.anchoredPosition.y + y + 24);
    }
}

// 9: the course cards lean with the scroll's speed (left column one way, right the other), springing back as it slows
public class TiltOnScroll : MonoBehaviour
{
    public ScrollRect sr; public readonly List<(RectTransform rt, float side)> cards = new List<(RectTransform, float)>();
    float ang, vel;
    void LateUpdate()
    {
        if (sr == null) return;
        float target = Mathf.Clamp(sr.velocity.y * .0016f, -4.5f, 4.5f), dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        // a damped spring towards the target, so it overshoots a little when a fling stops
        vel += ((target - ang) * 140f - vel * 16f) * dt; ang += vel * dt;
        float sq = 1 - Mathf.Min(.035f, Mathf.Abs(ang) * .008f);
        foreach (var c in cards) if (c.rt) { c.rt.localEulerAngles = new Vector3(0, 0, ang * c.side); c.rt.localScale = new Vector3(1, sq, 1); }
    }
}
