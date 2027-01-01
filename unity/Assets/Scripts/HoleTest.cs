using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/* Golf Go, Unity test (Nov 2026): one real hole (Troy Burne 1) from the web game's own data, to measure how smoothly a native
   build runs on the same phones. Ground (heights + painted course map), measured trees, a golfer, a two-tap swing, ball flight
   with the web game's drag curve, roll with slopes, putting, holing out. 120 Hz where the screen allows it; the FPS readout
   is top left. Everything is built in code, hole by hole, from Resources/troy/hNN*.json, hNN_ground.jpg and hNN_light.png. */
public partial class HoleTest : MonoBehaviour
{
    GolfGo.Sim.Tuning TU; GolfGo.Sim.Course CO; GolfGo.Sim.Strike SK; GolfGo.Sim.Flight FL; GolfGo.Sim.SimHole SH; GolfGo.Sim.Ball SB; GolfGo.Sim.Short SG; GolfGo.Sim.Putt PT; GolfGo.Sim.Round RD; float simAcc; int evSeen;
    // stage 5: the round (Troy Burne's 18), the hole being played, scores, the round's seed (pins and wind), the hole's objects
    readonly List<UnityEngine.Object> holeAssets = new List<UnityEngine.Object>();
    // stage 6: the web game's golfer (recorded body and swing), the swing's clock from the strike, how far back he went
    WaterReflect WR; Material waterMat;
    Golfer GF; string golferId; float swingClock = -1, swingBack = 1, launchAt, swingPre;
    /* Swing: With meter (the backswing follows the meter, the default) or After taps (daily-round.js swAfter / SWT: he stands at address
       through the taps, then makes the whole swing; the ball leaves .25 + .35 × the backswing later). Putts always follow the meter. */
    static bool SwAfterSet => PlayerPrefs.GetInt("swt", 0) == 1;
    bool SwAfter => SwAfterSet && !C.putter;
    // the golfer's own game with the bag the player built (Cam, Nov 25: "bring back the build your bag")
    // the clouds' shade at the golfer (GolfGo/CloudPoint into 1 x 1, read back a quarter second later; his colours ease to it)
    Material cpMat; RenderTexture cpRT; float cpT, cpK = 1, cpWant = 1; bool cpBusy;
    void CloudShade(float dt)
    {
        if (GF == null) return;
        cpK += (cpWant - cpK) * (1 - Mathf.Exp(-dt * 2)); GF.Shade(cpK);
        if (cpBusy || (cpT -= dt) > 0 || !SystemInfo.supportsAsyncGPUReadback) return; cpT = .25f;
        if (cpMat == null) { cpMat = M("CloudPoint"); if (cpMat == null || cpMat.shader == null || !cpMat.shader.isSupported) { cpT = 1e9f; return; } }
        if (cpRT == null) { cpRT = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); cpRT.Create(); }
        var p = HoleData.U(b.x, b.y, D != null ? D.H(b.x, b.y) + 1 : 1);
        cpMat.SetVector("_GGPt", new Vector4(p.x, p.y, -p.z, 0)); Graphics.Blit(null, cpRT, cpMat); cpBusy = true;
        UnityEngine.Rendering.AsyncGPUReadback.Request(cpRT, 0, TextureFormat.RGBA32, r =>
        {
            cpBusy = false; if (r.hasError) return; var px = r.GetData<Color32>(); if (px.Length == 0) return;
            float sh = px[0].r / 255f; cpWant = 1 - .65f * (1 - sh);   // (sun share of his light: under a cloud the sun is 60% less)
        });
    }
    void GearOn(string kind) { if (GF == null) return; var q = BagNow(); GF.clubKind = kind ?? ""; GF.gDrv = q[0]; GF.gIrn = q[1]; GF.gWdg = q[2]; GF.gPtr = q[3]; }   // (the head drawn for this club and bag: Golfer.KitBuild)
    static string[] BagNow() { var q = PlayerPrefs.GetString("bag", "std,std,std,std,std").Split(','); return q.Length == 5 ? q : new[] { "std", "std", "std", "std", "std" }; }
    static GolfGo.Sim.CharMods GolferMods(string id) { var q = BagNow(); return GolfGo.Sim.CharMods.For(id).WithBag(q[0], q[1], q[2], q[3], q[4]); }
    // BAG_SLOTS (golfers.js): each slot's models, with what each gains (+) and gives up (−)
    static readonly (string k, string name, (string id, string name, string[] g, string[] c)[] m)[] BAG_SLOTS = {
        ("drv", "Driver & woods", new[] { ("std", "Standard", new string[0], new string[0]),
            ("bomb", "Bomber", new[] { "+5% carry with woods", "Rolls out a little more" }, new[] { "Wood misses stray 10% wider" }),
            ("max", "Max forgiveness", new[] { "Wood misses stray 15% less", "Mistimed woods lose half the distance" }, new[] { "\u22123.5% carry with woods" }),
            ("shape", "Shaper", new[] { "Draws and fades 40% stronger with woods" }, new[] { "Perfect window 10% smaller with woods" }) }),
        ("irn", "Irons & hybrid", new[] { ("std", "Standard", new string[0], new string[0]),
            ("cav", "Cavity back", new[] { "+3% carry", "Mistimed shots lose 30% less" }, new[] { "Rolls out 25% more on greens", "Shaping 20% weaker" }),
            ("forged", "Forged", new[] { "Checks up 15% more", "Shaping 15% stronger" }, new[] { "\u22122% carry" }),
            ("blade", "Blades", new[] { "Perfect strikes bite twice as hard", "Shaping 35% stronger" }, new[] { "Perfect window 8% smaller", "Mistimed shots lose 20% more" }) }),
        ("wdg", "Wedges", new[] { ("std", "Standard", new string[0], new string[0]),
            ("high", "High bounce", new[] { "Bunker shot window 15% bigger", "Rough and fescue hurt chips and pitches 40% less" }, new[] { "Flop and spinner windows 20% smaller" }),
            ("low", "Low bounce", new[] { "Flop and spinner windows 20% bigger", "A little more backspin" }, new[] { "Bunker window 15% smaller", "Rough and fescue hurt chips and pitches 40% more" }),
            ("milled", "Milled spin", new[] { "Chips and pitches check 30% more", "Backspin 30% stronger" }, new[] { "Mishit chips and pitches go 20% further wrong" }) }),
        ("ptr", "Putter", new[] { ("std", "Standard", new string[0], new string[0]),
            ("blade", "Blade", new[] { "Finer putting meter: the same tap misses the pace 15% less" }, new[] { "Line wanders 15% more" }),
            ("mallet", "Mallet", new[] { "Line wanders 10% less" }, new[] { "Coarser putting meter: pace misses 25% more" }),
            ("lock", "Arm-lock", new[] { "Inside 12 ft the line wanders 20% less" }, new[] { "Beyond 30 ft: line 15% wider, pace misses 40% more" }) }),
        ("ball", "Ball", new[] { ("std", "Standard", new string[0], new string[0]),
            ("dist", "Distance", new[] { "+2% carry on every club" }, new[] { "Chips and pitches release 25% more", "Less backspin, wind moves it 5% more" }),
            ("ure", "Tour urethane", new[] { "Approaches roll 10% less, short game checks 15% more", "More backspin" }, new[] { "\u22122% carry on every club" }),
            ("low", "Low spin", new[] { "Wind moves it 20% less" }, new[] { "Shaping 30% weaker", "Approaches roll out 20% more, chips 10% more" }) }) };
    static string GearLine((string id, string name, string[] g, string[] c) m) => m.id == "std" ? "Balanced: no strengths, no weaknesses" : string.Join(" \u00b7 ", System.Linq.Enumerable.Concat(System.Linq.Enumerable.Select(m.g, t => "+ " + t), System.Linq.Enumerable.Select(m.c, t => "\u2212 " + t)));
    // the bag panel (renderBag): each slot and its model; tap a slot to pick another
    string BagSummary() { var q = BagNow(); var n = new List<string>(); for (int i = 0; i < 5; i++) if (q[i] != "std") n.Add(System.Array.Find(BAG_SLOTS[i].m, m => m.id == q[i]).name); return n.Count == 0 ? "Standard bag" : string.Join(" \u00b7 ", n); }
    // drawBallGear: Distance is optic yellow, Low spin orange, the rest white (the urethane's red band is left out)
    void BallColour() { var q = BagNow(); var c = q[4] == "dist" ? new Color(1, .93f, .28f) : q[4] == "low" ? new Color(1, .52f, .14f) : Color.white; var r = ball.GetComponent<MeshRenderer>(); r.sharedMaterial.color = c; }   // (the web's ball: tint 1,1,1 on its gloss material)
    // club swaps (CLUB_ALT): slot -> club id, saved as "3W:MD;LW:64"
    static Dictionary<string, string> Swaps()
    {
        var d = new Dictionary<string, string>();
        foreach (var p in PlayerPrefs.GetString("swaps", "").Split(';')) { var q = p.Split(':'); if (q.Length == 2 && GolfGo.Sim.Tuning.ALT.ContainsKey(q[0])) d[q[0]] = q[1]; }
        return d;
    }
    static readonly string[] SwapSlots = { "3W", "5W", "4H", "5I", "GW", "SW", "LW" };
    static string ClubLabel(GolfGo.Sim.Club c) => c.id == "1W" ? "Driver" : c.id == "MD" ? "Mini driver" : c.id == "DI" ? "Driving iron" : c.name;
    void ApplyClubs()
    {
        string cur = C.id; Clubs = BagClubs(); RD?.SetClubs(Clubs);
        int k = Clubs.FindIndex(c => c.id == cur); if (k >= 0) ci = k; ci = Mathf.Clamp(ci, 0, Clubs.Count - 1);
        if (st == S.Aim) PrepareShot(false);
    }
    /* the bag (Dec 2 2026, Cam: "the entire bag can be adjusted and just need to be 14 clubs total"): any 13 clubs from the whole
       set (stock and the old swaps' clubs) and the putter, saved as "bag14" (ids); picked from the home screen only. The clubs run
       longest first, the putter last (the shot types' club lists go by that order). The old per-slot swaps carry over once. */
    List<GolfGo.Sim.Club> AllClubs()
    {
        var l = TU.Clubs(); foreach (var kv in GolfGo.Sim.Tuning.ALT) foreach (var c in kv.Value) if (!l.Exists(q => q.id == c.id)) l.Add(c);
        return l;
    }
    List<string> BagIds()
    {
        var all = AllClubs(); var ids = new List<string>();
        foreach (var id in PlayerPrefs.GetString("bag14", "").Split(',')) if (id.Length > 0 && !ids.Contains(id) && all.Exists(c => c.id == id)) ids.Add(id);
        if (ids.Count != 14 || !ids.Exists(id => all.Find(c => c.id == id).putter)) { ids.Clear(); foreach (var c in TU.ClubSet(Swaps())) ids.Add(c.id); }
        return ids;
    }
    List<GolfGo.Sim.Club> BagClubs()
    {
        var ids = BagIds(); var l = AllClubs().FindAll(c => ids.Contains(c.id));
        l.Sort((a, b) => a.putter != b.putter ? (a.putter ? 1 : -1) : b.carry != a.carry ? b.carry.CompareTo(a.carry) : a.deg.CompareTo(b.deg));
        return l;
    }
    static string ClubShort(GolfGo.Sim.Club c) => c.id == "1W" ? "DR" : c.putter ? "PT" : char.IsDigit(c.id[0]) && c.id.Length == 2 && c.kind == "wedge" ? c.id + "\u00b0" : c.id;
    // the bag editor: every club as a chip, the 14 in the bag dark; tap to put one in or take it out; Save at 14
    List<string> bagEdit;
    void BagClubsMenu(bool instant = false)
    {
        if (bagEdit == null) bagEdit = BagIds();
        var all = AllClubs(); all.Sort((a, b) => a.deg.CompareTo(b.deg));
        var heads = new[] { ("Woods", "wood"), ("Hybrids", "hybrid"), ("Irons", "iron"), ("Wedges", "wedge") };
        var groups = new List<(string, List<Hud.BagItem>)>();
        foreach (var (h, k) in heads)
        {
            var items = new List<Hud.BagItem>();
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; if (c.putter || (c.kind == "wedge" ? "wedge" : c.kind) != k) continue;
                items.Add(new Hud.BagItem { label = ClubShort(c), sub = Mathf.RoundToInt((float)(c.carry * (SK != null ? SK.Cm.Carry(c) : 1))) + "y", on = bagEdit.Contains(c.id), idx = i });
            }
            if (items.Count > 0) groups.Add((h, items));
        }
        int n = bagEdit.Count; string note = n == 14 ? "14 clubs with the putter: tap one to swap it out" : n < 14 ? "Pick " + (14 - n) + " more (" + n + " of 14 with the putter)" : "Take out " + (n - 14) + " (" + n + " of 14 with the putter)";
        hud.ShowBag("Your bag \u00b7 " + n + " of 14 clubs", groups, k =>
        {
            var c = all[k]; SFX?.Tick();
            if (bagEdit.Contains(c.id)) bagEdit.Remove(c.id);
            else if (bagEdit.Count >= 14) hud.Toast("BAG IS FULL", "Take a club out first: 14 is the limit", Hud.Cream);
            else bagEdit.Add(c.id);
            BagClubsMenu(true);
        }, note, n == 14 ? "Save bag" : "Needs 14 clubs", () =>
        {
            if (bagEdit.Count != 14) { hud.Toast("14 CLUBS", "Pick exactly 14 with the putter", Hud.Cream); return; }
            PlayerPrefs.SetString("bag14", string.Join(",", bagEdit)); PlayerPrefs.Save(); bagEdit = null; ApplyClubs(); hud.HidePaper(); BagMenu();
        }, () => { bagEdit = null; BagMenu(); }, instant);
    }
    // openBag / pickClub: every club with its carry from this lie; tap one to play it
    void OpenBag()
    {
        if (st != S.Aim || hud.ChoiceOpen || pendRes) return;
        if (fc != null) LookEnd();
        SFX?.Tick(); bool green = Lie0 == "green", tee = Lie0 == "tee";
        int rec = -1; try { rec = RD.Prepare(b.x, b.y, buried, windA, windMph).club; } catch { }
        var groups = new List<(string, List<Hud.BagItem>)>(); string last = null;
        for (int i = 0; i < Clubs.Count; i++)
        {
            var c = Clubs[i]; string head = c.putter ? "Putter" : c.kind == "wood" || c.kind == "hybrid" ? "Woods & hybrid" : c.kind == "iron" ? "Irons" : "Wedges";
            if (head != last) { groups.Add((head, new List<Hud.BagItem>())); last = head; }
            bool dvr = c.id == "1W" && !tee;
            string lbl = c.id == "1W" ? "DR" : char.IsDigit(c.id[0]) && c.id.Length == 2 && c.kind == "wedge" ? c.id + "°" : c.id;
            string sub = c.putter ? "Putt" : dvr ? "Tee only" : Mathf.RoundToInt((float)(c.carry * SK.Cm.Carry(c) * SK.LieMul(c, Lie0, "full", strokes == 0))) + "y";
            groups[groups.Count - 1].Item2.Add(new Hud.BagItem { label = lbl, sub = sub, on = i == ci, rec = i == rec, off = (green && !c.putter) || dvr, idx = i });
        }
        string ln = LieNm(Lie0, true).ToLowerInvariant();
        hud.ShowBag("Your bag · from the " + ln + (Lie0 == "tee" || Lie0 == "fairway" || green ? "" : " (carries adjusted)"), groups, k =>
        {
            if (st != S.Aim) return; SFX?.Tick(); ci = Mathf.Clamp(k, 0, Clubs.Count - 1);
            if (C.putter) pshot = false; else if (!SG.ShotOK(stype, ci)) stype = "full";
            PrepareShot(false);
        });
    }
    void BagMenu()
    {
        var q = BagNow(); var opts = new List<(string, string, bool)>();
        for (int i = 0; i < 5; i++) { var Sl = BAG_SLOTS[i]; var cur = System.Array.Find(Sl.m, m => m.id == q[i]); if (cur.name == null) cur = Sl.m[0]; opts.Add((Sl.name + " \u00b7 " + cur.name, GearLine(cur), false)); }
        opts.Add(("Your 14 clubs", BagClubsLine(), false));
        opts.Add(("Clubs & yardages", "Carry, total and the gaps through your bag", false));
        opts.Add(("Done", "", true));
        hud.ShowChoice("Your bag", "Build your bag", "Every model trades a strength for a weakness.", opts, k => { hud.HideChoice(); if (k < 5) SlotMenu(k); else if (k == 5) BagClubsMenu(); else if (k == 6) Yardages(BagMenu); else { if (homeUp) RefreshHome(true); } });
    }
    // bagYardages / renderBag's table: each club with this golfer and bag, full swing, no wind, on the fairway: loft, carry, total, gap
    void Yardages(System.Action back = null)
    {
        var Cm = SK != null ? SK.Cm : GolferMods(golferId);   // (opened from the home screen before any hole is loaded)
        double sf = SH != null && SH.SURF.TryGetValue("fairway", out var fv) ? fv : .7;
        var Y = new List<(GolfGo.Sim.Club c, double carry, double total)>();
        foreach (var c in Clubs) { if (c.putter) continue; double ca = c.carry * Cm.Carry(c); Y.Add((c, ca, ca + ca * c.roll * sf * Cm.Roll(c, "full"))); }
        var bd = new Hud.Board { eyebrow = "Your bag", title = "Clubs & yardages", nav = false, date = (System.Array.Find(Golfers, g => g[0] == golferId)?[1] ?? "Your golfer") + " with this bag", head = "Loft · club (gap to the next) · carry · total",
            status = "Full swing, no wind, on the fairway. The gap to the next club in brackets: 20+ yards is a big gap, 6 or less a small one.", buttons = new[] { "_Back" } };
        for (int i = 0; i < Y.Count; i++)
        {
            var y = Y[i]; int gap = i + 1 < Y.Count ? Mathf.RoundToInt((float)(y.carry - Y[i + 1].carry)) : -1;
            bd.rows.Add((y.c.deg + "°", ClubLabel(y.c) + (gap >= 0 ? "  (" + gap + (gap >= 20 ? " !" : "") + ")" : ""), Mathf.RoundToInt((float)y.carry).ToString(), Mathf.RoundToInt((float)y.total).ToString(), false, false));
        }
        hud.ShowBoard(bd, ev => { SFX?.Tick(); hud.HidePaper(); (back ?? BagMenu)(); });
    }
    string BagClubsLine() { var l = BagClubs(); var n = new List<string>(); foreach (var c in l) if (!c.putter) n.Add(ClubShort(c)); return string.Join(" ", n) + " PT"; }
    string BagRowLine() { var b = BagSummary(); return "14 clubs" + (b == "Standard bag" ? "" : " \u00b7 " + b) + " \u00b7 " + BagClubsLine(); }
    void SlotMenu(int i)
    {
        var Sl = BAG_SLOTS[i]; var q = BagNow(); var opts = new List<(string, string, bool)>();
        foreach (var m in Sl.m) opts.Add((m.name, GearLine(m), m.id == q[i]));
        hud.ShowChoice("Your bag", Sl.name, null, opts, k =>
        {
            q[i] = Sl.m[k].id; PlayerPrefs.SetString("bag", string.Join(",", q)); BallColour();
            if (SK != null) { SK.Cm = GolferMods(golferId); if (st == S.Aim) PrepareShot(false); }
            hud.HideChoice(); BagMenu();
        });
    }
    // each golfer's trait (golfers.js), shown when picking
    static string Trait(string id) => id == "ch06" ? "Pure striker: irons and hybrids stray 15% less" : id == "ch28" ? "Pro swing: driver and woods stray 15% less" : id == "ch42" ? "Range rat: perfect strikes +5% with woods, irons bite harder" : "";
    static readonly string[][] Golfers = { new[] { "ch06", "Dex" }, new[] { "ch28", "Andre" }, new[] { "ch42", "Danny" } };
    int hi, roundSeed, roundDiff, holesDone; readonly int[] scores = new int[18], pars = new int[18]; Transform holeRoot; Dictionary<string, object> lightB;
    double puttMax = 10; bool flagOut;   // stage 4: the putter meter's length (yards of roll), the flag out inside 15 ft
    List<GolfGo.Sim.Club> Clubs;
    string stype = "full"; double swMax; bool buried;   // stage 3: the shot type, the short-game meter's size, a plugged lie
    const float IMPACT = .12f; float mpos, mdir = 1, mPower; double windA, windMph;
    Vector2 imp; int traj;   // the strike point (x: draw − / fade +, y: topspin + / backspin −) and the shot height (−1 low, 0, 1 high)
    Hud hud; bool pshot, mapView; float tapMark = -1, aimHeld; bool tapGood;
    static readonly Dictionary<string, float> Mu = new Dictionary<string, float> { { "green", .667f }, { "fairway", 1.2f }, { "tee", 1.2f }, { "cut", 2.4f }, { "rough", 11 }, { "sand", 28 }, { "fescue", 17 } };
    static readonly Dictionary<string, float> Surf = new Dictionary<string, float> { { "green", .9f }, { "fairway", 1.08f }, { "tee", 1.08f }, { "cut", .8f }, { "rough", .35f }, { "sand", .05f }, { "fescue", .15f } };
    const float GACC = 10.7f, CUP = .059f, DRAG = 1.1f;
    static readonly float DRAG_N = 1 - Mathf.Exp(-DRAG);

    HoleData D;
    Camera cam; Transform ball, golfer, club, flag; Mesh ground;
    Vector2 b, prev; float bY; float aim; int ci, strokes;
    enum S { Aim, Power, Acc, Flight, Roll, Holed, Replay } S st = S.Aim;
    float meter, meterDir = 1; // swing meter
    // flight
    Vector2 fs, fd; float fCarry, fApex, fLat, fT, fu, fRollMul; bool fPutt;
    Vector2 rv; // roll velocity
    float swingT = -1;
    // fps
    int fN; float fAcc, fMax; readonly List<float> win = new List<float>();
    Vector3 camPos, camLook;

    // ---------- what went wrong, on screen (a TestFlight build has no console): the first errors, in red over the top of the picture ----------
    static readonly List<string> errs = new List<string>();
    static void OnLog(string msg, string stack, LogType t)
    {
        if (t != LogType.Error && t != LogType.Exception && t != LogType.Assert) return;
        string line = msg + (string.IsNullOrEmpty(stack) ? "" : " @ " + string.Join(" < ", System.Linq.Enumerable.Take(System.Linq.Enumerable.Where(stack.Split('\n'), l => l.Trim().Length > 0), 3)));   // (three frames: where, and from where)
        if (errs.Count < 6 && !errs.Contains(line)) errs.Add(line);
    }
    GUIStyle errStyle;
    const bool ShowErrs = false;
    void OnGUI()
    {
        if (errs.Count == 0 || !ShowErrs) return;   // (never on screen now, Dec 3 2026: errors go with feedback and the performance report)
        errStyle ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 70), wordWrap = true, normal = { textColor = new Color(1, .35f, .3f) } };
        GUI.Label(new Rect(10, Screen.height * .2f, Screen.width - 20, Screen.height * .5f), "Errors:\n" + string.Join("\n", errs), errStyle);
    }
    // a step that may fail on the phone: it logs (and so shows) what went wrong, and the game carries on
    static void Try(string what, System.Action a) { try { a(); } catch (System.Exception e) { Debug.LogError(what + ": " + e.GetType().Name + " " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0]); } }
    void Awake()
    {
        Application.logMessageReceived += OnLog;
        Application.targetFrameRate = Fps120 ? 120 : 60; QualitySettings.vSyncCount = 0;   // (60 by default since Dec: 120 doubled the work and warmed the phone until iOS held it at 30)
        Screen.sleepTimeout = SleepTimeout.NeverSleep;   // (the phone stays awake; it had ended up inside the comment above)
        QualitySettings.shadowDistance = 160; QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.StableFit; GfxFirst(); ApplyGfx(PlayerPrefs.GetInt("gfx", 1));
        // the game's own mechanics (GolfGo.Sim, checked shot for shot against the web game) and its numbers
        TU = new GolfGo.Sim.Tuning(Resources.Load<TextAsset>("tuning").text); GolfGo.Sim.SimHole.UseTuning(TU); Clubs = BagClubs();
        SetCourse(PlayerPrefs.GetString("course", "troy"));
        BuildWorld(); BuildHud();
        golferId = PlayerPrefs.GetString("golfer", "ch06"); LoadGolfer(golferId); BallColour();
        // the home screen first (home-screen.js), the saved round (or the course's 1st tee) loaded quietly behind it
        var args = System.Environment.GetCommandLineArgs(); int ai = System.Array.IndexOf(args, "-ggshots"); bool shots = ai >= 0 && ai + 1 < args.Length, setup = !shots && SetupNeeded();
        var sv = LoadSave(CourseId); if (!setup && sv != null && CourseStore.Ready(sv.course)) { SetCourse(sv.course); ResumeRound(sv, false); }   // (a round on a course not downloaded yet: Continue asks for it. With no saved round no hole is loaded yet: D is null until one starts)
        ShowHome();
        StartCoroutine(SchedFetch()); DailyOwed(); Try("owed round", OwedRescue); StartCoroutine(RecOwed());   // the daily round: the newest schedule; a finished round that couldn't post yet
        // the look check on GitHub's Mac (unity-test.yml): -ggshots <folder> saves pictures of a few holes, then quits
        if (shots) StartCoroutine(Shots(args[ai + 1])); else if (setup) StartCoroutine(SetupRun(null));   // (Setup.cs: the first launch after an install or an update)
    }
    // the view drawn at k of a phone's size, then brought up to it, with FSR or without
    void ShotFsr(string dir, string file, float k, bool on)
    {
        ApplyGfx(false); int w = Mathf.CeilToInt(590 * k), h = Mathf.CeilToInt(1278 * k);
        var lo = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var hi = new RenderTexture(590, 1278, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); hi.Create();
        var keep = cam.targetTexture; bool keepF = GolfGoLook.Fsr; var was = RenderTexture.active;
        try
        {
            GolfGoLook.Fsr = on; GolfGoLook.UpTo = hi; cam.targetTexture = lo; cam.Render();
            Debug.Log("GGSHOT " + file + " · FSR ran: " + GolfGoLook.FsrRan);
            RenderTexture.active = hi; var t = new Texture2D(590, 1278, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 590, 1278), 0, 0); t.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), t.EncodeToPNG()); Destroy(t);
        }
        finally { cam.targetTexture = keep; GolfGoLook.UpTo = null; GolfGoLook.Fsr = keepF; RenderTexture.active = was; lo.Release(); hi.Release(); Destroy(lo); Destroy(hi); ApplyGfx(true); }
    }
    // the 3D view alone at a phone's size (590 x 1278, the window's shape: the same framing), off screen
    void Shot3D(string dir, string file, bool enh)
    {
        ApplyGfx(enh);
        var rt = new RenderTexture(590, 1278, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var keep = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = keep;
        var was = RenderTexture.active; RenderTexture.active = rt;
        var t2 = new Texture2D(590, 1278, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 590, 1278), 0, 0); t2.Apply(); RenderTexture.active = was;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), t2.EncodeToPNG()); Destroy(t2); rt.Release(); Destroy(rt); ApplyGfx(true);
    }
    /* Graphics (the menu): Enhanced, more than the web runs on a phone: ambient occlusion and sun shafts (GolfGoLook), four shadow
       cascades on a 4096 map (crisp shadows near you), the web's High grass density; Web, the web's own phone level: two cascades
       (the near one over the first 30%: the golfer's shadow about as sharp as the web's, 2048 over 200 yd), grass .7 */
    /* Low (Dec 3 2026, Cam: "an even lower graphic setting than web"): for older phones and battery: a third of the grass, one short
       shadow cascade at medium size, no water mirror, no multisampling, simpler trees sooner (LOD bias), and the picture drawn at
       85% (the dynamic resolution's ceiling). gfx: 1 Enhanced, 0 Web, 2 Low */
    public static bool GfxLow;
    // a new install starts on Standard (0): Enhanced ran at 44 fps on first-time phones, at the lowest resolution (Dec 24 2026). A phone that
    // had the app before keeps what it had: Enhanced (1) when Graphics was never touched. ("course" is set at every launch, after this.)
    static void GfxFirst()
    {
        if (PlayerPrefs.HasKey("gfx")) return;
        bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ggshots") >= 0;   // (the look check's pictures stay on Enhanced)
        PlayerPrefs.SetInt("gfx", PlayerPrefs.HasKey("course") || shots ? 1 : 0);
    }
    static void ApplyGfx(bool enh) => ApplyGfx(enh ? 1 : 0);
    static void ApplyGfx(int g)
    {
        bool enh = g == 1, low = g == 2; GfxLow = low;
        GolfGoLook.Enhanced = enh; Grass.K = enh ? 1 : low ? .35f : .7f;
        QualitySettings.shadowCascades = enh ? 4 : low ? 1 : 2; QualitySettings.shadowCascade2Split = .3f;
        QualitySettings.shadowCascade4Split = new Vector3(.067f, .2f, .467f);
        QualitySettings.shadowResolution = low ? ShadowResolution.Medium : ShadowResolution.High;   // (Enhanced keeps its four cascades; Very High maps cost more than they showed)
        QualitySettings.shadowDistance = low ? 80 : 160; QualitySettings.lodBias = low ? .55f : 1;
        DynMax = low ? .85f : 1; GolfGoLook.Inst?.DepthMode();
        var c = Camera.main; if (c) c.allowMSAA = !low;
    }
    // sunny (the web screenshots' weather), the tee view on four holes in the lower camera, then the higher one and the green from the look camera
    System.Collections.IEnumerator Shots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir); Application.targetFrameRate = 30; newsChecked = true;
        yield return SetupRun(dir); newsChecked = true;
        HideHome(); SetCourse("troy"); practice = false;
        if (gLook != null && gLook.Ok) Try("weather", () => gLook.Weather(0));
        foreach (int h in new[] { 0, 4, 9, 13 })
        {
            LoadHole(h); CAMV = 1; hud.HidePaper(); intro = false; mapView = false;   // (past the intro card: the tee view)
            for (int view = 0; view < 3; view++)
            {
                if (view == 1) CAMV = 0;
                if (view == 2) { CAMV = 1; Try("look", LookGreen); }
                yield return new WaitForSecondsRealtime(view == 0 ? 3.5f : 2.5f);
                // the build Mac draws about one frame a second: put the camera where it's going instead of waiting for it to ease there
                camPos = Vector3.zero; if (fc != null) { fc.fly = null; fc.dist = fc.distT; }
                for (int fr = 0; fr < 3; fr++) yield return null;
                yield return new WaitForEndOfFrame();
                var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply();   // (the ScreenCapture module isn't in the build)
                var name = "h" + (h + 1).ToString("00") + "_" + new[] { "tee", "tee_high", "green" }[view] + ".png";
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name), t.EncodeToPNG()); Destroy(t);
                // the 3D view alone at a phone's size (590 x 1278, the same shape as the window: the same framing), off screen
                // (Enhanced as _3d, then the web's level as _3dw, to put side by side)
                foreach (bool enh in new[] { true, false }) Try("hi-res", () => Shot3D(dir, name.Replace(".png", enh ? "_3d.png" : "_3dw.png"), enh));
                // (the old haze, from the depth texture, in the same frame: _3do, to compare with _3dw)
                // (drawn at 62%, then made full size: _fsr with FSR, _fsr0 plainly stretched, to compare with _3dw)
                foreach (bool on in new[] { true, false }) Try("fsr", () => ShotFsr(dir, name.Replace(".png", on ? "_fsr.png" : "_fsr0.png"), .62f, on));
                Try("old haze", () => { GolfGoLook.OldHaze = true; Shot3D(dir, name.Replace(".png", "_3do.png"), false); }); GolfGoLook.OldHaze = false;
                ApplyGfx(true);
                Debug.Log("GGSHOT " + name + " " + Screen.width + "x" + Screen.height + " · " + Diag() + (errs.Count > 0 ? " · errors: " + string.Join(" | ", errs) : ""));
            }
            if (fc != null) { Try("look end", LookEnd); yield return new WaitForSecondsRealtime(1.5f); }
        }
        // the buildings from the preview's views (BuiltLook.cs)
        foreach (var (h, nm, e, l) in new (int, string, Vector3, Vector3)[] { (17, "bld_club", new Vector3(330.3f, 7.5f, 454.4f), new Vector3(361.3f, 6.7f, 469.4f)), (17, "bld_entry", new Vector3(409.3f, 10.1f, 445.4f), new Vector3(365.3f, 7.1f, 475.4f)),
            (0, "bld_house", new Vector3(60, 6, 46), new Vector3(43, 3.2f, 72)), (0, "bld_front", new Vector3(33, 2.4f, 52), new Vector3(44, 2.2f, 71)) })
        {
            Try("buildings", () => { LoadHole(h); CAMV = 1; hud.HidePaper(); intro = false; mapView = false; }); yield return new WaitForSecondsRealtime(3);
            Try("buildings", () => { var p0 = cam.transform.position; var r0 = cam.transform.rotation;
                cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(l - e, Vector3.up)); Shot3D(dir, nm + "_new.png", false); cam.transform.SetPositionAndRotation(p0, r0); });
            ApplyGfx(true); Debug.Log("GGSHOT " + nm + (errs.Count > 0 ? " · errors: " + string.Join(" | ", errs) : ""));
        }
        // every other course: its 1st and 10th tees (the 3D view, Enhanced and Web), and the home screen once
        foreach (var co in Courses)
        {
            if (co.id == "troy" || !CourseStore.Ready(co.id)) continue; SetCourse(co.id);   // (the courses built this time)
            bool allH = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ggholes") >= 0;   // (a pictures-only run: every hole's tee view and the whole hole)
            foreach (int h in allH ? System.Linq.Enumerable.Range(0, NH).ToArray() : NH > 9 ? new[] { 0, 9 } : new[] { 0, 5 })
            {
                Try("course " + co.id, () => { LoadHole(h); CAMV = 1; hud.HidePaper(); intro = false; mapView = false; });
                yield return new WaitForSecondsRealtime(3.5f); camPos = Vector3.zero; for (int fr = 0; fr < 3; fr++) yield return null; yield return new WaitForEndOfFrame();
                var name = co.id + "_h" + (h + 1).ToString("00") + "_tee.png";
                var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name), t.EncodeToPNG()); Destroy(t);
                Try("hi-res", () => Shot3D(dir, name.Replace(".png", "_3d.png"), true));
                if (allH) { mapView = true; fc = null; yield return new WaitForSecondsRealtime(1.2f); camPos = Vector3.zero; for (int fr = 0; fr < 3; fr++) yield return null; Try("map", () => Shot3D(dir, name.Replace("_tee.png", "_map_3d.png"), true)); mapView = false; }
                Debug.Log("GGSHOT " + name + " · " + Diag() + (errs.Count > 0 ? " · errors: " + string.Join(" | ", errs) : ""));
            }
        }
        SetCourse("troy"); ShowHome(); for (int fr = 0; fr < 4; fr++) yield return null; yield return new WaitForEndOfFrame();
        { var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "home.png"), t.EncodeToPNG()); Destroy(t); }
        HomeEvent("state:AL"); for (int fr = 0; fr < 4; fr++) yield return null; yield return new WaitForEndOfFrame();
        { var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "home_al.png"), t.EncodeToPNG()); Destroy(t); }
        // the online sheets (nothing is sent): the Daily tab, yesterday's leaderboard (fetched), a request, feedback
        System.Collections.IEnumerator Snap(string file, float wait)
        {
            yield return new WaitForSecondsRealtime(wait); for (int fr = 0; fr < 3; fr++) yield return null; yield return new WaitForEndOfFrame();
            var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), t.EncodeToPNG()); Destroy(t);
            Debug.Log("GGSHOT " + file);
        }
        HomeEvent("map"); HomeEvent("tab:daily"); yield return Snap("home_daily.png", .2f);
        OpenBoard(DayShift(DailyDay(), -1)); yield return Snap("daily_board.png", 8);
        OpenCalendar(DailyDay()); yield return Snap("daily_cal.png", 6);
        OpenAllTime(); yield return Snap("daily_alltime.png", 7);
        hud.HidePaper(); OpenRecords("troy"); yield return Snap("records.png", 8);
        // the Clubhouse as Cam sees it (nobody plays on this machine, so the pictures borrow his name)
        clubAs = "n:cam"; hud.HidePaper(); HomeEvent("tab:club"); yield return Snap("club_front.png", 12); hud.HomeScroll(420); yield return Snap("club_front2.png", .8f); hud.HomeScroll(760); yield return Snap("club_front3.png", .8f);
        Debug.Log("GGSHOT clubhouse: " + (clubPlayers?.Count ?? -1) + " players, " + (clubRows?.Count ?? -1) + " rows, " + (book?.news.Count ?? -1) + " news, me " + (ClubMe()?.name ?? "none"));
        HomeEvent("club:news"); yield return Snap("club_news.png", 1.5f); HomeEvent("club:months"); yield return Snap("club_months.png", .8f); HomeEvent("club:records"); yield return Snap("club_towin.png", 1.5f); HomeEvent("club:seg:1"); yield return Snap("club_yours.png", 1.5f); HomeEvent("club:seg:2"); yield return Snap("club_all.png", 1.5f);
        HomeEvent("club:rankings"); yield return Snap("club_rankings.png", .8f);
        if (clubPlayers != null)
        {   // another golfer (the most rounds), then his own page
            ClubP o = null; var mine = ClubMe(); foreach (var q in clubPlayers) if (q != mine && (o == null || q.rounds > o.rounds)) o = q;
            if (o != null) { HomeEvent("club:p:" + clubPlayers.IndexOf(o)); yield return Snap("club_versus.png", 1.2f); HomeEvent("club:seg:1"); yield return Snap("club_theirs.png", 1.5f); HomeEvent("club:seg:2"); yield return Snap("club_card.png", 14); hud.HidePaper(); }
            if (mine != null) { HomeEvent("club:p:" + clubPlayers.IndexOf(mine)); yield return Snap("club_own.png", 1.5f); }
        }
        clubAs = null;
        HomeEvent("tab:me"); yield return Snap("home_me.png", 1); HomeEvent("tab:play"); yield return Snap("home_play.png", .6f);
        {   // watching a posted round: the first Troy Burne record with a replay, a few seconds into its first shot
            Spec W = null; bool got = false;
            if (recRows != null) foreach (var rr in recRows) { if (rr.id == null) continue; yield return SpecFetch("course_scores?select=shots&id=eq." + rr.id + "&limit=1", S2 => { W = S2; got = true; }); if (W != null) { Debug.Log("GGSHOT spectate: " + rr.name + " · " + W.s.Count + " shots on holes " + string.Join(",", W.holes)); SpecStart(W, "troy", null, rr.name, rr.holes, null); break; } }
            if (W != null) { yield return Snap("spectate_1.png", 3.2f); yield return Snap("spectate_2.png", 2.5f); SpecEnd(false); yield return new WaitForSecondsRealtime(.5f); }
            else Debug.Log("GGSHOT spectate: no Troy Burne record with a replay (" + got + ")");
        }
        {   // the golfer between shots (Life.cs): his tee routine on Troy Burne 1, then a reaction
            HideHome(); SetCourse("troy"); practice = true; resuming = true; LoadHole(0); resuming = false; intro = false; mapView = false; hud.HidePaper(); routineKey = null;
            yield return Snap("life_tee1.png", 1.6f); Debug.Log("GGSHOT routine: " + (lifeC != null ? lifeC.kind : "none"));
            yield return Snap("life_tee2.png", 4.5f);
            LifeEnd(); st = S.Holed; float rw = React("samba", 0); Debug.Log("GGSHOT react samba: " + rw);
            yield return Snap("life_react.png", 1.8f);
            lifeC = null; st = S.Aim; practice = false; ShowHome();
        }
        {   // Dec: what's new, tees, the bag's yardages, saved shots, the range (with a few made-up balls for its chart), the drop
            hud.HidePaper(); SetCourse("troy"); ShowHome(); OpenNews(false, 0); yield return Snap("news.png", .6f);
            hud.HidePaper(); PickTees(() => { }); yield return Snap("tees.png", .6f);
            hud.HideChoice(); Yardages(); yield return Snap("yardages.png", .6f);
            hud.HidePaper(); BagClubsMenu(); yield return Snap("bag14.png", .6f); bagEdit = null;
            hud.HidePaper(); OpenHl(); yield return Snap("saved.png", .6f);
            hud.HidePaper(); HideHome(); practice = false; daily = false; roundSeed = 1234; RangeGo(); camPos = Vector3.zero; yield return Snap("range_tee.png", 3);
            if (rg?.targets != null && rg.targets.Length > 2)
            {
                var t = rg.targets[2]; var rr = new System.Random(5);
                for (int k = 0; k < 9; k++) rgLog.Add(new RgLog { d = t.d, lo = (float)(rr.NextDouble() - .5) * 14, ri = (float)(rr.NextDouble() - .5) * 12, carry = t.d - 3 + k });
                tmHist.Add(new TmRow { club = "8 iron", bs = 112, cs = 84, carry = 148, tot = 152, side = "2.1R", spin = 7800, launch = "17.9" });
                hud.SetTm(new[] { "112", "84", "1.33", "17.9°", "7800", "92 ft", "148", "152", "2.1 R" }, new[] { "Ball speed", "Club speed", "Smash", "Launch", "Spin", "Apex", "Carry", "Total", "Side" });
                yield return Snap("range_tm.png", .8f); RangeChart(); yield return Snap("range_chart.png", 1.2f); hud.HidePaper(); RangeData(); yield return Snap("range_data.png", .6f); hud.HidePaper();
            }
            RangeLeave(); hud.HidePaper(); intro = false; mapView = false;
            {   // the drop: a lateral drop drawn 60 yd up the 1st hole
                var C0 = new[] { (double)D.tee[0] + 4, (double)D.tee[1] - 60 };
                DropStart(new GolfGo.Sim.Round.Relief { k = "lat", name = "Lateral drop", x = C0[0] + 1.5, y = C0[1] - .5, L = SH.Lie(C0[0] + 1.5, C0[1] - .5), C = C0, d = 300 });
                yield return Snap("drop.png", 2.5f); DropEnd();
                foreach (var (mh, up) in new[] { (4, .45f), (9, 0f), (0, .55f) })   // the mini-map: part way up a hole, and at the tee
                {
                    LoadHole(mh); CAMV = 1; hud.HidePaper(); intro = false; b = Vector2.Lerp(new Vector2(D.tee[0], D.tee[1]), new Vector2(D.pin[0], D.pin[1]), up); if (up > 0) strokes = 1; bY = D.H(b.x, b.y); PrepareShot(true); camPos = Vector3.zero;
                    yield return Snap("mini_" + (mh + 1) + ".png", 2.5f);
                }
            }
            foreach (var cid in new[] { "1W", "7I", "SW", "PT" })   // the Blender club heads close up: from the target, and from the player's eyes
            {
                int k = Clubs.FindIndex(c => c.id == cid); if (k < 0) continue; ci = k; PrepareShot(false);
                for (int v = 1; v <= 2; v++) { clubShot = v; yield return Snap("club_" + cid + "_" + v + ".png", .5f); }
                clubShot = 0;
            }
            {   // the pause card in the middle of the daily, and its leaderboard (yesterday's, so there are scores to see)
                hud.HidePaper(); hud.HideChoice(); st = S.Aim; bool dl0 = daily; string dd0 = dailyDayCur; daily = true; dailyDayCur = DailyDay(); Menu(); yield return Snap("pause_daily.png", .8f);
                hud.HidePaper(); OpenBoard(DayShift(DailyDay(), -1), () => { }); yield return Snap("pause_board.png", 8); hud.HidePaper(); daily = dl0; dailyDayCur = dd0; boardBack = null;
            }
            hud.HidePaper(); hud.HideChoice(); st = S.Aim; Menu(); yield return Snap("pause.png", .8f); Settings(); yield return Snap("settings.png", .8f); LabCard(false); yield return Snap("lab.png", .8f); hud.SetShort = 160; hud.SetScrollTo(null, 0); LabCard(false); yield return Snap("lab_short.png", .8f); hud.SetScrollTo("TEST SWITCHES", 999); LabCard(false); yield return Snap("lab_short_end.png", .8f); hud.SetShort = 0; hud.HidePaper();
            yield return PuttShots(Snap);
            ShowHome();
        }
        hud.HidePaper(); PickGolfer(); yield return Snap("golfers.png", .6f);
        hud.HidePaper(); OpenFaq(0); yield return Snap("faq.png", .6f);
        hud.HidePaper(); RequestForm(); yield return Snap("request.png", .6f);
        hud.HidePaper(); FeedbackForm(null, null); yield return Snap("feedback.png", .6f);
        hud.HidePaper(); HomeEvent("tab:courses");
        Debug.Log("GGSHOT done"); Application.Quit();
    }

    // ---------- world ----------
    Material M(string n) => Resources.Load<Material>("Mats/" + n);
    string HolePath(string suffix) => HoleCid + "/h" + HoleFile.ToString("00") + suffix;
    /* ---------- the courses (Resources/courses.json, made by export_home.js; each course's folder by export_all.sh) ----------
       CourseId: the course being played; what's kept per course (its tips, flag, ground textures, light bounds) is dropped on a change */
    static string CourseId = "troy";
    [System.Serializable] public class CourseInfo { public string id, name, town, state; }
    [System.Serializable] class CourseList { public CourseInfo[] courses; }
    static CourseInfo[] courseList;
    public static CourseInfo[] Courses => courseList ??= (Resources.Load<TextAsset>("courses") is TextAsset ta ? JsonUtility.FromJson<CourseList>(ta.text).courses : null) ?? new[] { new CourseInfo { id = "troy", name = "Troy Burne", town = "Hudson, WI", state = "WI" } };
    static CourseInfo CourseOf(string id) => System.Array.Find(Courses, c => c.id == id);
    static string CourseName => CourseOf(CourseId)?.name ?? Tips?.name ?? CourseId;
    void SetCourse(string id)
    {
        if (string.IsNullOrEmpty(id) || CourseOf(id) == null || !CourseStore.Ready(id)) id = "troy";
        if (id == CourseId && lightB != null) return;
        if (!CourseStore.Open(id)) { id = "troy"; CourseStore.Open(id); }   // (its downloaded file: the hole data, ground, trees and buildings come from it)
        CourseId = id; PlayerPrefs.SetString("course", id); tipsD = null; groundShared = null; flagMat = null;
        var lb = CourseStore.Load<TextAsset>(id + "/light_bounds"); lightB = lb != null ? (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(lb.text) : new Dictionary<string, object>();
    }
    // the hole's own objects: ground (heights + course map + baked light), trees, flag; built again for every hole
    void BuildHole()
    {
        if (holeRoot) Destroy(holeRoot.gameObject);
        foreach (var o in holeAssets) if (o) Destroy(o); holeAssets.Clear(); slopeMat = null; scOn = false; scCx = 1e9f;
        holeRoot = new GameObject("Hole " + (hi + 1)).transform;
        var g = D.hg; int nx = g.nx, ny = g.ny;
        var v = new Vector3[nx * ny]; var uv = new Vector2[nx * ny];
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
        {
            float x = g.x0 + i * g.st, y = g.y0 + j * g.st, h = g.data[j * nx + i]; if (CO.bk != null) h = (float)CO.bk.MeshH(x, y, h);
            v[j * nx + i] = HoleData.U(x, y, h);
            uv[j * nx + i] = new Vector2((x - D.tex.x0) / D.tex.w, 1 - (y - D.tex.y0) / D.tex.h);
        }
        var t = new int[(nx - 1) * (ny - 1) * 6]; int q = 0;
        for (int j = 0; j < ny - 1; j++) for (int i = 0; i < nx - 1; i++)
        { int a = j * nx + i, bb = a + 1, c = a + nx, d = c + 1; t[q++] = a; t[q++] = bb; t[q++] = c; t[q++] = bb; t[q++] = d; t[q++] = c; }
        ground = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, uv = uv, triangles = t };
        ground.RecalculateNormals(); ground.RecalculateBounds(); holeAssets.Add(ground);
        if (ground.normals.Length > 0 && ground.normals[nx * (ny / 2) + nx / 2].y < 0) { System.Array.Reverse(t); ground.triangles = t; ground.RecalculateNormals(); }
        {   // tangents along east (x), square to the normal: the ground shader's turf normal map and micro-relief use that frame (the web's Tt)
            var nn = ground.normals; var tg = new Vector4[nn.Length];
            for (int k = 0; k < nn.Length; k++) { var tv = (Vector3.right - nn[k] * nn[k].x).normalized; tg[k] = new Vector4(tv.x, tv.y, tv.z, 1); }
            ground.tangents = tg;
        }
        var go = new GameObject("Ground"); go.transform.SetParent(holeRoot); go.AddComponent<MeshFilter>().sharedMesh = ground; var mr = go.AddComponent<MeshRenderer>();
        look = LoadLook();
        var gm = GroundMat(); mr.sharedMaterial = gm; holeAssets.Add(gm);
        // the hole's Blender-baked light as the x2 detail map; its rect can differ from the ground texture's, so map one onto the other
        var lt = CourseStore.Load<Texture2D>(HolePath("_light")); Shader.SetGlobalFloat("_LightOn", 0); baked = false;
        if (lt != null && gm.shader.name == "GolfGo/Ground")
        {   // the web game's ground shader: the light map in its own rect
            float lx0 = D.tex.x0, ly0 = D.tex.y0, lw = D.tex.w, lh = D.tex.h;
            if (lightB != null && lightB.TryGetValue(hi.ToString(), out var lbo) && lbo is List<object> lb) { lx0 = System.Convert.ToSingle(lb[0]); ly0 = System.Convert.ToSingle(lb[1]); lw = System.Convert.ToSingle(lb[2]); lh = System.Convert.ToSingle(lb[3]); }
            gm.SetTexture("_Light", lt); gm.SetVector("_LB", new Vector4(lx0, ly0, lw, lh)); gm.SetFloat("_LightOn", 1);
            // (the grass blades read the same bake: globals, their shader has no such properties)
            Shader.SetGlobalTexture("_Light", lt); Shader.SetGlobalVector("_LB", new Vector4(lx0, ly0, lw, lh)); Shader.SetGlobalFloat("_LightOn", 1); baked = true;
        }
        else if (lt != null)
        {
            gm.SetTexture("_DetailAlbedoMap", lt); gm.EnableKeyword("_DETAIL_MULX2");
            float lx0 = D.tex.x0, ly0 = D.tex.y0, lw = D.tex.w, lh = D.tex.h;
            if (lightB != null && lightB.TryGetValue(hi.ToString(), out var lbo) && lbo is List<object> lb) { lx0 = System.Convert.ToSingle(lb[0]); ly0 = System.Convert.ToSingle(lb[1]); lw = System.Convert.ToSingle(lb[2]); lh = System.Convert.ToSingle(lb[3]); }
            float sx = D.tex.w / lw, sy = D.tex.h / lh;
            gm.SetTextureScale("_DetailAlbedoMap", new Vector2(sx, sy)); gm.SetTextureOffset("_DetailAlbedoMap", new Vector2((D.tex.x0 - lx0) / lw, 1 - sy - (D.tex.y0 - ly0) / lh));
        }
        mr.receiveShadows = true; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // (live shadows: the golfer's and the buildings'; the trees' only where there's no bake, as the web's r3Shadow)

        // trees: a trunk, and a crown of leaf cards from the web game's leaf atlas (clusters of cards round an ellipsoid, as the game
        // draws them), merged per tint so the whole course is a handful of draw calls
        var cyl = Prim(PrimitiveType.Cylinder); Material bark = M("Bark");
        // the web game's species trees when they're exported for this hole (Trees.cs); the old leaf-card crowns otherwise
        speciesTrees = null; Trees.Cast = !baked; Try("trees", () => speciesTrees = Trees.Available(HolePath("")) ? new Trees(HolePath(""), holeRoot) : null);
        var T = speciesTrees != null ? new float[0] : D.trees; var root = new GameObject("Trees").transform; root.SetParent(holeRoot); var rnd = new System.Random(77);
        var lists = new List<Vector3>[5]; var uvs = new List<Vector2>[5]; var nrm = new List<Vector3>[5];
        for (int z = 0; z < 5; z++) { lists[z] = new List<Vector3>(); uvs[z] = new List<Vector2>(); nrm[z] = new List<Vector3>(); }
        int[] broad = { 2, 3, 6, 7, 13, 15 }, pine = { 10, 11 };
        var trunks = new List<CombineInstance>();
        for (int k = 0; k + 6 < T.Length; k += 7)
        {
            float x = T[k], y = T[k + 1], r = Mathf.Max(.8f, T[k + 2]), gh = T[k + 3], top = Mathf.Max(3, T[k + 4]), cb = T[k + 5]; bool con = T[k + 6] > .5f;
            if (cb <= 0 || cb > top * .8f) cb = top * (con ? .15f : .35f);
            var p = HoleData.U(x, y, gh); float tw = Mathf.Clamp(r * .1f, .12f, .5f);
            trunks.Add(new CombineInstance { mesh = cyl, transform = Matrix4x4.TRS(p + Vector3.up * (cb * .5f + .2f), Quaternion.identity, new Vector3(tw, cb * .5f + .5f, tw)) });
            float ch = top - cb; var c0 = p + Vector3.up * (cb + ch * .5f);
            int tint = con ? 4 : rnd.Next(4), cards = Mathf.Clamp((int)(r * r * ch * .25f), 10, 90);
            for (int n = 0; n < cards; n++)
            {
                // a point on (and a little inside) the crown, facing out; cones for conifers
                var d = new Vector3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1).normalized;
                float k2 = .7f + .3f * (float)rnd.NextDouble();
                Vector3 c;
                if (con) { float h01 = (float)rnd.NextDouble(); float rr = r * (1 - h01) * k2; c = p + Vector3.up * (cb + h01 * ch) + new Vector3(d.x, 0, d.z).normalized * rr; d = new Vector3(d.x, .2f, d.z).normalized; }
                else c = c0 + new Vector3(d.x * r, d.y * ch * .5f, d.z * r) * k2;
                float sz = (con ? 1.2f : 1.6f) * Mathf.Clamp(r * .45f, .8f, 3.2f);
                var right = Vector3.Cross(d, Vector3.up); if (right.sqrMagnitude < 1e-4f) right = Vector3.right; right.Normalize();
                var up = Vector3.Cross(right, d).normalized;
                int cell = con ? pine[rnd.Next(pine.Length)] : broad[rnd.Next(broad.Length)];
                float u0 = (cell % 4) / 4f, v0 = 1 - (cell / 4 + 1) / 4f;
                var LV = lists[tint]; var U2 = uvs[tint]; var N = nrm[tint];
                Vector3 a1 = c - right * sz * .5f - up * sz * .5f, a2 = c + right * sz * .5f - up * sz * .5f, a3 = c + right * sz * .5f + up * sz * .5f, a4 = c - right * sz * .5f + up * sz * .5f;
                // both faces (the Standard shader draws one side)
                foreach (var s2 in new[] { 1f, -1f })
                {
                    LV.Add(a1); LV.Add(s2 > 0 ? a2 : a4); LV.Add(a3); LV.Add(s2 > 0 ? a4 : a2);
                    U2.Add(new Vector2(u0, v0)); U2.Add(s2 > 0 ? new Vector2(u0 + .25f, v0) : new Vector2(u0, v0 + .25f)); U2.Add(new Vector2(u0 + .25f, v0 + .25f)); U2.Add(s2 > 0 ? new Vector2(u0, v0 + .25f) : new Vector2(u0 + .25f, v0));
                    var nn = Vector3.Lerp(d * s2, Vector3.up, .4f).normalized; for (int z = 0; z < 4; z++) N.Add(nn);
                }
            }
        }
        var tm = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; tm.CombineMeshes(trunks.ToArray(), true, true); holeAssets.Add(tm);
        var tgo = new GameObject("Trunks"); tgo.transform.SetParent(root); tgo.AddComponent<MeshFilter>().sharedMesh = tm; tgo.AddComponent<MeshRenderer>().sharedMaterial = bark;
        string[] leafMats = { "Leaf0", "Leaf1", "Leaf2", "Leaf3", "Pine" };
        for (int z = 0; z < 5; z++)
        {
            if (lists[z].Count == 0) continue;
            var idx = new int[lists[z].Count / 4 * 6]; for (int i = 0, o = 0; i < lists[z].Count; i += 4) { idx[o++] = i; idx[o++] = i + 2; idx[o++] = i + 1; idx[o++] = i; idx[o++] = i + 3; idx[o++] = i + 2; }
            var lm = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; lm.SetVertices(lists[z]); lm.SetUVs(0, uvs[z]); lm.SetNormals(nrm[z]); lm.SetTriangles(idx, 0); lm.RecalculateBounds(); holeAssets.Add(lm);
            var lg = new GameObject(leafMats[z]); lg.transform.SetParent(root); lg.AddComponent<MeshFilter>().sharedMesh = lm; var lr = lg.AddComponent<MeshRenderer>(); lr.sharedMaterial = M(leafMats[z]);
        }
        // flag
        BuildWater(); BuildSkirt();
        Try("buildings", () => Built.Build(HolePath(""), holeRoot, holeAssets));   // the clubhouse, houses, structures, bridges and props (Built.cs)
        Try("stakes", () => { if (!rangeOn) Stakes.Build(CO, D, holeRoot, holeAssets); });   // red / yellow posts round the ponds, white on the OB line (Stakes.cs)
        Try("bunker faces", () => BkWalls.Build(HolePath(""), HoleCid, holeRoot, holeAssets, gm));
        Try("scenery", () => Scenery.Build(HolePath(""), holeRoot, holeAssets, D.tee != null ? new Vector2(D.tee[0], D.tee[1]) : Vector2.zero, new Vector2(D.pin[0], D.pin[1])));   // waterfalls, signs, cattails (Scenery.cs)
        // the grass blades (Grass.cs), on this hole's ground textures
        grass?.Dispose(); grass = null; far?.Dispose(); far = null; Try("far trees", () => far = new FarTrees(HolePath(""), holeRoot)); LabTreesApply();   // (the far trees: FarTrees.cs)
        if (slopeMat != null && slopeMat.shader.name == "GolfGo/Ground")
            Try("grass", () => grass = new Grass(D, slopeMat.GetTexture("_Surf"), slopeMat.GetTexture("_MainTex"), slopeMat.GetVector("_GSB"), slopeMat.GetVector("_GB"), slopeMat.GetVector("_TK")));
        float ph = D.H(D.pin[0], D.pin[1]); flag = new GameObject("Flag").transform; flag.SetParent(holeRoot); flag.position = HoleData.U(D.pin[0], D.pin[1], ph);
        Make(flag, cyl, M("White"), flag.position + Vector3.up * 1.2f, new Vector3(.03f, 1.2f, .03f));
        // the flag (r3FlagMesh): a 12 x 4 cloth in the course's colours and emblem (troy/flag.png, r3FlagCanvas), rippled every frame
        {   // (a new cloth with each hole, kept with the hole's things; the material once per course: SetCourse clears it)
            flagMesh = new Mesh { name = "Flag cloth" }; holeAssets.Add(flagMesh); flagMesh.MarkDynamic(); var fv = new Vector3[FLAG_N * 2]; var fuv = new Vector2[FLAG_N * 2]; var ft = new List<int>();
            for (int j = 0; j <= 4; j++) for (int i = 0; i <= 12; i++) { int k = j * 13 + i; fuv[k] = fuv[k + FLAG_N] = new Vector2(i / 12f, j / 4f); }
            for (int j = 0; j < 4; j++) for (int i = 0; i < 12; i++)
            {   // both faces (the web's DoubleSide): the back is its own copy, wound the other way, so its normals face out too
                int a = j * 13 + i, c = a + 13; ft.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 }); int A = a + FLAG_N, Cc = c + FLAG_N; ft.AddRange(new[] { A, A + 1, Cc, A + 1, Cc + 1, Cc });
            }
            flagMesh.vertices = fv; flagMesh.uv = fuv; flagMesh.SetTriangles(ft, 0);
        }
        if (flagMat == null)
        {
            var ftex = CourseStore.Load<Texture2D>(CourseTexPath("flag")); flagMat = new Material(Shader.Find("Standard")); flagMat.SetFloat("_Glossiness", .15f);
            if (ftex) flagMat.mainTexture = ftex; else flagMat.color = new Color(.12f, .31f, .24f);
        }
        else if (Mix) { var ftex = CourseStore.Load<Texture2D>(CourseTexPath("flag")); flagMat.mainTexture = ftex; flagMat.color = ftex ? Color.white : new Color(.12f, .31f, .24f); }   // (a Dream course: each hole's own course flag)
        var cloth = new GameObject("Cloth").transform; cloth.SetParent(flag, false); cloth.gameObject.AddComponent<MeshFilter>().sharedMesh = flagMesh;
        var clr = cloth.gameObject.AddComponent<MeshRenderer>(); clr.sharedMaterial = flagMat; clr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        Make(flag, cyl, M("Dark"), flag.position + Vector3.up * .005f, new Vector3(CUP * 2, .01f, CUP * 2));
    }
    // ---------- the ground's look (Stage 6) ----------
    Dictionary<string, object> look; static Texture2D[] groundShared;
    Dictionary<string, object> LoadLook() { var ta = CourseStore.Load<TextAsset>(HolePath("_look")); return ta == null ? null : (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text); }
    static Vector4 V4(Dictionary<string, object> L, string k, Vector4 d)
    {
        if (L == null || !L.TryGetValue(k, out var o) || !(o is List<object> a) || a.Count < 2) return d;
        float F(int i) => i < a.Count ? System.Convert.ToSingle(a[i]) : 0; return new Vector4(F(0), F(1), F(2), F(3));
    }
    // the hole's ground material: the web game's ground shader (GolfGo/Ground) when it's in the build, else the Standard ground
    Trees speciesTrees; Grass grass; FarTrees far; bool baked;
    /* the ball is drawn at least 2.6 px across its radius (immediate-mode-primitives.js: r = max(.024, 2.6/k)), so it can be followed
       in the air; and the tracer (r3Tracer): a glowing ribbon along the flight up to where it lands, fading once the next shot is set up */
    Mesh trMesh; Material trMat; GameObject trGo; float trFade; GolfGo.Sim.Flight trF; double trLand = 9;
    const int TRN = 160;
    Transform peg, pegCap;
    // pegFor: tee height in ball radii (driver and mini driver high, woods and hybrids middling, irons low)
    float PegFor() => C.putter ? 0 : C.id == "1W" || C.id == "MD" ? 1.5f : C.kind == "wood" || C.kind == "hybrid" ? .65f : .35f;
    void BallAndTracer(float dt)
    {
        Vector3 bc; if (st == S.Replay) bc = ReplayBall(); else bc = HoleData.U(b.x, b.y, bY);
        var sp = cam.WorldToScreenPoint(bc); float k = sp.z > .3f ? VfPx / sp.z / hud.K : 1e3f, r = Mathf.Max(.024f, 2.6f / k);
        // teed up (immediate-mode-primitives.js): the first shot from the tee box sits on a peg (driver high, irons low) until the club gets there
        bool pre = st == S.Flight && GF != null && swingClock >= 0 && swingClock < launchAt;
        float pk = Lie0 == "tee" && !mapView && ((strokes == 0 && AimingSt) || (pre && strokes == 1 && fromLie == "tee")) ? PegFor() : 0;
        ball.localScale = Vector3.one * r * 2; ball.position = bc + Vector3.up * (r + pk * r);
        if (peg == null)
        {
            var pm = new Material(Shader.Find("Standard")) { color = new Color(.957f, .945f, .91f) }; pm.SetFloat("_Glossiness", .35f);
            peg = Make(null, Prims.Get(PrimitiveType.Cylinder), pm, Vector3.zero, Vector3.one); pegCap = Make(null, Prims.Get(PrimitiveType.Cylinder), pm, Vector3.zero, Vector3.one);
        }
        peg.gameObject.SetActive(pk > 0); pegCap.gameObject.SetActive(pk > 0);
        if (pk > 0)
        {   // cylAB(ground - .01 to the ball's foot, r * .16) and a cup on top (r * .16 * 2.6 across, .9 of the peg's radius deep)
            float pr = r * .16f, ph = pk * r;
            peg.position = bc + Vector3.up * ((ph - .01f) / 2); peg.localScale = new Vector3(pr * 2, (ph + .01f) / 2, pr * 2);
            pegCap.position = bc + Vector3.up * (ph - pr * .45f); pegCap.localScale = new Vector3(pr * 5.2f, pr * .45f, pr * 5.2f);
        }
        // the tracer: the live shot's flight (not a putt), drawn up to where it lands
        if (trGo == null)
        {
            trMat = M("Tracer"); if (trMat == null) return;
            trMesh = new Mesh { name = "Tracer" }; trMesh.MarkDynamic(); var idx = new int[(TRN - 1) * 6];
            for (int i = 0; i < TRN - 1; i++) { int a = i * 2, o = i * 6; idx[o] = a; idx[o + 1] = a + 1; idx[o + 2] = a + 2; idx[o + 3] = a + 1; idx[o + 4] = a + 3; idx[o + 5] = a + 2; }
            trMesh.vertices = new Vector3[TRN * 2]; trMesh.uv = new Vector2[TRN * 2]; trMesh.triangles = idx; trMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            trGo = new GameObject("Tracer"); trGo.AddComponent<MeshFilter>().sharedMesh = trMesh; trGo.AddComponent<MeshRenderer>().sharedMaterial = trMat;
            trGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (st == S.Flight && SB.f != null && SB.f != trF && !fPutt)
        {   // a new flight: where it comes down (r3TvPlan's search)
            trF = SB.f; trFade = 1; trLand = 2.4;
            for (double u = .5; u < 2.4; u += .01) { var q = trF.Pos(u); if (q.Y <= D.H((float)q.x, (float)q.y) + .03) { trLand = u; break; } }
        }
        if (trF == null || st == S.Replay || mapView) { trGo.SetActive(false); return; }
        if (AimingSt) { trFade = Mathf.Max(0, trFade - dt * 1.5f); if (trFade <= 0) { trF = null; trGo.SetActive(false); return; } }
        double u1 = System.Math.Min(SB.f == trF ? SB.U : trLand, trLand); if (u1 < .01) { trGo.SetActive(false); return; }
        var P = new Vector3[TRN * 2]; var UV = new Vector2[TRN * 2]; var E = cam.transform.position;
        Vector3 F(double u) { var q = trF.Pos(u); return HoleData.U((float)q.x, (float)q.y, (float)q.Y); }
        for (int i = 0; i < TRN; i++)
        {
            double u = u1 * i / (TRN - 1); var p = F(u); var t = F(System.Math.Min(u1, u + .01)) - F(System.Math.Max(0, u - .01));
            var c = E - p; float cd = c.magnitude; if (cd < 1e-3f) cd = 1; var s = Vector3.Cross(t, c); float sl = s.magnitude; if (sl < 1e-6f) sl = 1;
            s *= Mathf.Max(.05f, cd * .0032f) / sl;
            P[i * 2] = p - s; P[i * 2 + 1] = p + s; UV[i * 2] = new Vector2(i / (float)(TRN - 1), 0); UV[i * 2 + 1] = new Vector2(i / (float)(TRN - 1), 1);
        }
        trMesh.vertices = P; trMesh.uv = UV; trMat.SetFloat("_Op", trFade); trGo.SetActive(true);
    }
    // Flight zoom (the web's pause menu: Standard, Closer, Closest): how close the camera frames the ball in flight
    static float TRZ => PlayerPrefs.GetFloat("trz", 1);
    Material slopeMat; float slFade; Vector2 slRotV = new Vector2(1, 0);
    // slopeWanted (webgl-ground.js): on the green, putting, a short shot within 40 yd, a putt rolling, or looking near the green
    bool SlopeWanted()
    {
        if (st == S.Holed && !inCup) return false; bool aiming = AimingSt && !mapView; var pin = new Vector2(D.pin[0], D.pin[1]);
        return Lie0 == "green" || (aiming && C.putter) || (aiming && !C.putter && Short && PinDist <= 40) || (st == S.Roll && fromLie == "green")
            || (fc != null && st == S.Aim && fc.dist < 120 && Vector2.Distance(new Vector2(fc.tx, fc.tz), pin) < 50) || (fc != null && st == S.Aim && fc.fly == null && !C.putter && fc.dist < 160);
    }
    void SlopeGrid(float dt)
    {
        if (slopeMat == null) return;
        slFade += ((SlopeWanted() ? 1 : 0) - slFade) * (1 - Mathf.Exp(-Mathf.Min(.5f, dt) * 7)); if (slFade < .003f) slFade = 0;
        bool moving = st == S.Flight || st == S.Roll || st == S.Holed; var o = st == S.Replay ? rp0 : moving ? prev : b;   // the grid runs ball-to-pin from where the shot was played
        var d = new Vector2(D.pin[0], D.pin[1]) - o; float l = d.magnitude; if (l > .3f) slRotV = d / l;
        slopeMat.SetFloat("_SlOn", slFade); slopeMat.SetVector("_SlRot", new Vector4(slRotV.x, slRotV.y, 0, 0)); slopeMat.SetFloat("_SlDk", PlayerPrefs.GetInt("grid", 0));
        // scouting a shot that lands off the green (post-chain.js r3ScoutSlope): the grid round the landing spot, 2-yd squares along the aim
        bool sc = ScoutSlope(), keep = !sc && scOn && slFade > 0 && !SlopeWanted();
        if ((sc || keep) && scTex) { slopeMat.SetTexture("_SlT", scTex); slopeMat.SetVector("_SLB", scR); var ad = Dir(aim); slopeMat.SetVector("_SlRot", new Vector4(ad.x, ad.y, 0, 0)); slopeMat.SetFloat("_SLG", 2); scOn = true; }
        else if (scOn) { scOn = false; slopeMat.SetTexture("_SlT", slGreenT); slopeMat.SetVector("_SLB", slGreenB); slopeMat.SetFloat("_SLG", 1); }
    }
    Texture2D scTex, slGreenT; Vector4 scR, slGreenB; bool scOn; float scCx = 1e9f, scCz;
    bool ScoutSlope()
    {
        if (fc == null || st != S.Aim || C.putter || fc.fly != null) return false;
        if (D.Lie(fc.tx, fc.tz) == "green") return false;
        const float RD = 20, ppy = 1.5f;
        if (scTex == null || Mathf.Sqrt((fc.tx - scCx) * (fc.tx - scCx) + (fc.tz - scCz) * (fc.tz - scCz)) > 4)
        {
            float cx = fc.tx, cz = fc.tz, x0 = cx - RD, y0 = cz - RD; int n = Mathf.RoundToInt(2 * RD * ppy); var px = new Color32[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float x = x0 + (i + .5f) / ppy, y = y0 + (j + .5f) / ppy; var g = D.Grad(x, y); float mg = g.magnitude;
                float dx = mg > .004f ? -g.x / mg : 0, dy = mg > .004f ? -g.y / mg : 0, k = Mathf.Clamp01((mg * 100 - 2) / (11 - 2)), r = Mathf.Sqrt((x - cx) * (x - cx) + (y - cz) * (y - cz)); var L = D.Lie(x, y);
                px[j * n + i] = new Color32((byte)Mathf.RoundToInt((dx * .5f + .5f) * 255), (byte)Mathf.RoundToInt((dy * .5f + .5f) * 255), (byte)Mathf.RoundToInt(k * 255), L == "water" || L == "ob" ? (byte)0 : (byte)Mathf.RoundToInt(Mathf.Clamp01((RD * .92f - r) / (RD * .4f)) * 255));
            }
            if (scTex == null) { scTex = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; }
            scTex.SetPixels32(px); scTex.Apply(false); scCx = cx; scCz = cz; scR = new Vector4(x0, y0, 2 * RD, 2 * RD);
        }
        return true;
    }
    Material GroundMat()
    {
        var gg = M("GroundG");
        if (gg == null || gg.shader == null || !gg.shader.isSupported)
        { var std = new Material(M("Ground")); std.mainTexture = CourseStore.Load<Texture2D>(HolePath("_ground")); return std; }
        var gm = new Material(gg);
        if (groundShared == null || Mix) groundShared = new[] { "det_short", "det_rough", "det_fescue", "det_sand", "turf_g", "turf_s", "surround", "turf_gn", "turf_sn" }.Select(n => CourseStore.Load<Texture2D>(CourseTexPath(n))).ToArray();
        gm.SetTexture("_MainTex", CourseStore.Load<Texture2D>(HolePath("_ground"))); gm.SetTexture("_Surf", CourseStore.Load<Texture2D>(HolePath("_surf")));
        string[] slots = { "_DS", "_DR", "_DF", "_DD", "_PG", "_PS", "_Surround", "_PGN", "_PSN" }; for (int k = 0; k < slots.Length; k++) if (groundShared[k]) gm.SetTexture(slots[k], groundShared[k]);
        gm.SetVector("_GB", V4(look, "gB", new Vector4(D.tex.x0, D.tex.y0, D.tex.w, D.tex.h))); gm.SetVector("_GSB", V4(look, "gSB", new Vector4(D.lg.x0, D.lg.y0, D.lg.nx, D.lg.ny)));
        gm.SetVector("_GSS", V4(look, "gSS", Vector4.zero)); gm.SetVector("_TK", V4(look, "tK", Vector4.one)); gm.SetVector("_RLS", V4(look, "rlS", Vector4.zero)); gm.SetVector("_RLG", V4(look, "rlG", Vector4.zero));
        gm.SetFloat("_POn", look != null && look.TryGetValue("pOn", out var po) && po is double pd ? (float)pd : 1); gm.SetFloat("_GMode", 1); gm.SetFloat("_LightOn", 0);
        // the green's slope map (export_slope.js: buildSlopeTex's own bytes)
        var sb = CourseStore.Load<TextAsset>(HolePath("_slope"));
        if (sb != null)
        {
            var by = sb.bytes; float x0 = System.BitConverter.ToSingle(by, 0), y0 = System.BitConverter.ToSingle(by, 4), sw = System.BitConverter.ToSingle(by, 8), sh = System.BitConverter.ToSingle(by, 12);
            int nx = System.BitConverter.ToInt32(by, 16), ny = System.BitConverter.ToInt32(by, 20);
            var st = new Texture2D(nx, ny, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var raw = new byte[nx * ny * 4]; System.Buffer.BlockCopy(by, 24, raw, 0, raw.Length); st.LoadRawTextureData(raw); st.Apply(false, true); holeAssets.Add(st);
            gm.SetTexture("_SlT", st); gm.SetVector("_SLB", new Vector4(x0, y0, sw, sh)); if (slopeMat == null) { slGreenT = st; slGreenB = new Vector4(x0, y0, sw, sh); } gm.SetFloat("_SLG", 1); gm.SetFloat("_SlOn", 0); if (slopeMat == null) slopeMat = gm;   // (the hole's ground, built first; the skirt shares the code)
        }
        return gm;
    }
    // the land round the hole (the web game's skirt, r3Surround): a 20-yd grid of the course's elevation, the hole's own rect cut out
    void BuildSkirt()
    {
        if (look == null || !(look.TryGetValue("skirt", out var so) && so is Dictionary<string, object> S)) return;
        float x0 = System.Convert.ToSingle(S["x0"]), y0 = System.Convert.ToSingle(S["y0"]), st = System.Convert.ToSingle(S["st"]); int nx = System.Convert.ToInt32(S["nx"]), ny = System.Convert.ToInt32(S["ny"]);
        var H = (List<object>)S["h"]; var v = new Vector3[nx * ny];
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) v[j * nx + i] = HoleData.U(x0 + i * st, y0 + j * st, System.Convert.ToSingle(H[j * nx + i]));
        float b0 = D.tex.x0, b1 = D.tex.y0, b2 = D.tex.x0 + D.tex.w, b3 = D.tex.y0 + D.tex.h;
        bool InB(float x, float y) => x > b0 + 4 && x < b2 - 4 && y > b1 + 4 && y < b3 - 4;
        var t = new List<int>();
        for (int j = 0; j < ny - 1; j++) for (int i = 0; i < nx - 1; i++)
        {
            float x = x0 + i * st, y = y0 + j * st; if (InB(x, y) && InB(x + st, y) && InB(x, y + st) && InB(x + st, y + st)) continue;
            int a = j * nx + i, bq = a + 1, c = a + nx, d = c + 1; t.Add(a); t.Add(bq); t.Add(c); t.Add(bq); t.Add(d); t.Add(c);   // (rewound for the mirror)
        }
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v }; m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); holeAssets.Add(m);
        if (m.normals.Length > 0 && m.normals[0].y < 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); }
        var go = new GameObject("Skirt"); go.transform.SetParent(holeRoot); go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>();
        var gm = GroundMat(); if (gm.shader.name == "GolfGo/Ground") { gm.SetFloat("_GMode", 0); gm.SetFloat("_LightOn", 0); } holeAssets.Add(gm);
        mr.sharedMaterial = gm; mr.receiveShadows = false; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    // the hole's water: the web game's own surface (hNN_look.json), mirrored into Unity's axes, on the Water layer, with its reflection
    void BuildWater()
    {
        if (WR != null) WR.on = false; var L = look; if (L == null) return;
        if (!(L.TryGetValue("water", out var wo) && wo is List<object> W) || W.Count < 9) return;
        int n = W.Count / 3; var v = new Vector3[n]; var t = new int[n];
        for (int i = 0; i < n; i++) v[i] = new Vector3(System.Convert.ToSingle(W[i * 3]), System.Convert.ToSingle(W[i * 3 + 1]), -System.Convert.ToSingle(W[i * 3 + 2]));
        for (int i = 0; i + 2 < n; i += 3) { t[i] = i; t[i + 1] = i + 2; t[i + 2] = i + 1; }   // (rewound for the mirror)
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); holeAssets.Add(m);
        var go = new GameObject("Water"); go.layer = WaterReflect.WaterLayer; go.transform.SetParent(holeRoot);
        go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>();
        if (waterMat == null) { var wm = M("Water"); if (wm != null) { waterMat = new Material(wm); WR = new WaterReflect(waterMat); } }
        if (waterMat == null) { Destroy(go); return; }
        mr.sharedMaterial = waterMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        float lv = L.TryGetValue("level", out var lo) && lo is double ld ? (float)ld : v[0].y; WR.SetLevel(lv); WR.SetWater(mr); WR.on = true;
    }
    void BuildWorld()
    {
        var cyl = Prim(PrimitiveType.Cylinder); var sph = Prim(PrimitiveType.Sphere);
        RenderSettings.skybox = M("Sky"); DynamicGI.UpdateEnvironment();
        // golfer (simple figure) and ball
        golfer = new GameObject("Golfer").transform;
        Make(golfer, Prim(PrimitiveType.Capsule), M("Shirt"), new Vector3(0, 1.15f, 0), new Vector3(.42f, .5f, .3f));
        Make(golfer, Prim(PrimitiveType.Capsule), M("Pants"), new Vector3(0, .45f, 0), new Vector3(.36f, .45f, .28f));
        Make(golfer, sph, M("Skin"), new Vector3(0, 1.85f, 0), Vector3.one * .26f);
        Make(golfer, Prim(PrimitiveType.Cylinder), M("Red"), new Vector3(0, 1.98f, 0), new Vector3(.28f, .04f, .28f));
        club = new GameObject("Club").transform; club.SetParent(golfer, false); club.localPosition = new Vector3(0, 1.3f, .1f);
        Make(club, cyl, M("Dark"), new Vector3(0, -.55f, .25f), new Vector3(.02f, .55f, .02f)).localRotation = Quaternion.Euler(25, 0, 0);
        ball = Make(null, sph, new Material(M("White")), Vector3.zero, Vector3.one * .06f);   // (its own material: the ball's colour follows the bag)
        ball.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        ball.GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_Glossiness", .78f);   // the web draws the ball with its gloss material (roughness .22): the sun's glint blooms
        // light and camera
        var L = new GameObject("Sun").AddComponent<Light>(); L.type = LightType.Directional; L.intensity = 1.15f; L.shadows = LightShadows.Soft;
        L.transform.rotation = Quaternion.Euler(48, -35, 0); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.62f, .72f, .86f); RenderSettings.ambientEquatorColor = new Color(.55f, .6f, .58f); RenderSettings.ambientGroundColor = new Color(.32f, .36f, .28f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 250; RenderSettings.fogEndDistance = 900; RenderSettings.fogColor = new Color(.74f, .82f, .9f);
        cam = Camera.main; if (!cam) { cam = new GameObject("Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
        if (CAMV < 0) CAMV = PlayerPrefs.GetInt("camv", 1);   // (Cam, Nov 25: the lower aiming view; the camera button cycles all three)
        cam.fieldOfView = 50; cam.nearClipPlane = .3f; cam.farClipPlane = 5000; cam.allowMSAA = !GfxLow;
        // the web game's sun, sky, clouds, weather and finish (GolfGoLook.cs); the old light and fog stay only if its shaders can't run
        Try("look", () => { gLook = cam.gameObject.AddComponent<GolfGoLook>(); gLook.sun = L; });
        SFX = new GameObject("Sound").AddComponent<SoundFX>();
        GolfGoLook.AfterPost = () => { if (FX != null && !mapView) Try("flames", () => FX.DrawFlames(cam, VfPx, hud.K)); };
        Try("weather", () => { if (gLook != null && gLook.Ok) { RenderSettings.fog = false; gLook.Weather(PlayerPrefs.GetInt("wx", 0)); } });
    }
    GolfGoLook gLook;
    // r3NewWx: each new round rolls its weather (Sunny, Partly cloudy, Cloudy, Overcast) and says so
    void NewWeather()
    {
        if (gLook == null || !gLook.Ok) return; int i = Random.Range(0, GolfGoLook.WX.Length); PlayerPrefs.SetInt("wx", i); Try("weather", () => gLook.Weather(i));
        wxToast = GolfGoLook.WX[i].n.ToUpperInvariant(); wxToastAt = Time.time + 1.4f;   // (a timer of its own: loading the hole cancels Invokes)
    }
    string wxToast; float wxToastAt = -1;
    static Mesh Prim(PrimitiveType t) => Prims.Get(t);   // (not CreatePrimitive: it adds a collider, and the build has no physics)
    static Transform Make(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
    {
        var o = new GameObject(mesh.name); if (parent) o.transform.SetParent(parent, true);
        o.transform.position = pos; o.transform.localScale = scale; o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        return o.transform;
    }
    static Mesh ConeMesh(int n)
    {
        var v = new List<Vector3> { new Vector3(0, 1, 0) }; var t = new List<int>();
        for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v.Add(new Vector3(Mathf.Cos(a) * .5f, 0, Mathf.Sin(a) * .5f)); }
        for (int i = 0; i < n; i++) { t.Add(0); t.Add(1 + (i + 1) % n); t.Add(1 + i); }
        var m = new Mesh { name = "Cone", vertices = v.ToArray(), triangles = t.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // ---------- HUD (Hud.cs: the web game's own HUD, rebuilt) ----------
    static readonly Dictionary<string, string> LieName = new Dictionary<string, string> { { "tee", "Tee box" }, { "fairway", "Fairway" }, { "cut", "First cut" }, { "rough", "Rough" }, { "sand", "Bunker" }, { "green", "Green" }, { "fescue", "Fescue" }, { "dirt", "Dirt & leaves" }, { "water", "Water" }, { "ob", "Out of bounds" }, { "path", "Cart path" } };
    // lieNm: "Bunker · plugged"; on desert courses the native area is "Desert"; the woods' floor by region (pine straw, bare dirt)
    string LieNm(string k, bool here = false)
    {
        if (k == "sand" && here && buried && st != S.Flight) return "Bunker · plugged";
        if (k == "fescue" && HoleDesert) return "Desert";
        if (k == "dirt" && HoleCover == 1) return "Pine straw"; if (k == "dirt" && HoleCover == 4) return "Bare dirt";
        return LieName.TryGetValue(k, out var ln) ? ln : Cap(k);
    }
    static readonly Dictionary<string, string> LieCol = new Dictionary<string, string> { { "tee", "#7cc257" }, { "fairway", "#6db14a" }, { "cut", "#5ea247" }, { "rough", "#3f7d35" }, { "sand", "#f4efe2" }, { "green", "#9ad873" }, { "fescue", "#c9b35f" }, { "dirt", "#9b7651" }, { "path", "#c9c4b8" } };
    void BuildHud()
    {
        hud = new Hud(IMPACT);
        hud.onSwing = () => { if (TouchSwing && (st == S.Power || st == S.Acc)) return; Swing(); }; hud.onMeter = () => { if ((st == S.Power || st == S.Acc) && !TouchSwing) Swing(); };   // (on a phone the swing's taps are read straight from the touches: SwingTouches)
        hud.onClub = d => { if (st != S.Aim || Lie0 == "green") return; SFX?.Tick(); ci = Mathf.Clamp(ci + d, 0, Clubs.Count - 1);
            if (C.id == "1W" && Lie0 != "tee") { hud.Toast("NO DRIVER", "Driver is off the tee only", Hud.Cream); ci = Mathf.Min(1, Clubs.Count - 1); }   // (pickClub: driverOK)
            if (C.putter) pshot = false; else if (!SG.ShotOK(stype, ci)) stype = "full"; PrepareShot(false); };
        hud.onBag = OpenBag;
        hud.onAimTap = d => { if (st != S.Aim) return; float Dd = Mathf.Max(MaxDist, 3); aim += d * Mathf.Max(.4f, Dd * .006f) / Dd; aimHeld = 0; PlaceGolfer(); };
        hud.onPower = () => { if (st != S.Aim || C.putter) return; if (!pshot && stype != "full") return; pshot = !pshot; SFX?.Tick(); if (pshot) hud.Toast("POWER SHOT", "+15% on a pure strike · faster impact", Hud.Hex("#ff9a3c")); RefreshHud(); };
        hud.onShotType = SetShot;
        hud.onSpin = () => { if (st != S.Aim || C.putter) return; hud.ShowImp(!hud.ImpOpen); RefreshHud(); };
        hud.onImp = v => { if (st != S.Aim || C.putter) return; imp = v; RefreshHud(); };
        hud.onTraj = t => { if (st != S.Aim || C.putter) return; traj = t; RefreshHud(); };
        hud.onFlag = () => { if (st != S.Aim || !C.putter) return; flagOut = !flagOut; ShowFlag(); };
        hud.onCam = () => { if (st != S.Aim) return; SFX?.Tick(); CAMV = (CAMV + 1) % 3; PlayerPrefs.SetInt("camv", CAMV); };
        hud.onLookBar = k => { if (k == 0) LookGreen(); else if (k == 1) LookRead(); else if (k == 2) LookLanding(); else LookEnd(); };
        hud.onHlSave = HlSave;
        hud.onFlyCam = () => { if (rangeOn) { rangeFollow = !rangeFollow; PlayerPrefs.SetString("rangecam", rangeFollow ? "trail" : "golfer"); SFX?.Tick(); return; } FlyTv = !FlyTv; tvF = null; tvCut = false; SFX?.Tick(); };
        hud.onFF = () => { if (FfActive) { ff = ff == 1 ? 2 : ff == 2 ? 4 : 1; if (rangeOn) rangeFF = ff; } };
        hud.onRangeLeave = RangeLeave; hud.onRangeChart = () => RangeChart(); hud.onRangeData = RangeData;
        hud.onReplay = () => { if (st == S.Aim && canReplay) StartReplay(); };
        hud.onImpReset = () => { imp = Vector2.zero; traj = 0; RefreshHud(); };
        hud.onMap = () => { if (st == S.Aim) { mapView = !mapView; if (mapView) fc = null; } };
        hud.onLook = () => { if (fc != null && !(fc.fly != null && fc.fly.dir < 0)) LookEnd(); else LookStart(); };
        hud.onMenu = () => StartCoroutine(ShotThenMenu()); hud.onHome = HomeEvent;
    }
    // the lie the shot is played from (shotLie): the turf, or the cart path where it shows
    string Lie0 => RD.ShotLie(b.x, b.y);
    bool Short => !C.putter && GolfGo.Sim.Strike.IsShort(stype);
    // the meter's power: the short game's meter is curved (power = meter^SG_K), so small swings are easier to judge
    double Power => Short ? SG.MeterToPower(mPower) : mPower;
    GolfGo.Sim.ShotIn Si(float? e = null) => new GolfGo.Sim.ShotIn { bx = b.x, by = b.y, aim = aim, power = Power, e = e, club = C.id, lie = Lie0, stype = C.putter ? "full" : stype, pshot = pshot && !C.putter, onTeeBox = strokes == 0, windA = windA, windMph = windMph, swMax = Short ? swMax : 0, buried = buried, sandRel = SH.sandRel, impX = imp.x, impY = imp.y, traj = traj };
    // setShot (input.js): bunker shots only in the sand by the green, only a blast from a plugged lie, the spinner from a clean lie;
    // a shot the club can't play moves to the nearest club that can
    void SetShot(string t)
    {
        if (st != S.Aim || C.putter) return;
        string why = SG.Why(t, Lie0, PinDist, buried); if (why != null) { var w = why.Split('·'); hud.Toast(w.Length > 1 ? w[0].Trim() : "", w[w.Length - 1].Trim(), Hud.Cream); return; }
        ci = SG.ClubFor(t, ci); stype = t; SizeShort(); RefreshHud(); PlaceGolfer();
    }
    bool ShotEnabled(string t) => !(GolfGo.Sim.Strike.BunkerT(t) && !GolfGo.Sim.Short.BunkerSide(Lie0, PinDist)) && !(buried && (t == "splash" || t == "pick"))
        && !(t == "spin" && !(Lie0 == "fairway" || Lie0 == "tee" || Lie0 == "cut"));
    void SizeShort() { swMax = 0; flagKey = null; if (Short) swMax = SG.SetMax(Si()); }
    // the flag on the meter: where the planned carry sits (shortPlan, worked out again only when the shot changes)
    string flagKey; double flagTp; GolfGo.Sim.Short.Plan planC;
    void ShortFlag()
    {
        if (!(st == S.Aim || st == S.Power || st == S.Acc)) { hud.SetFlag(-1, "", false); return; }
        if (C.putter)
        {   // puttTargetPower: the flag where a stroke finishes just past the cup (none inside a foot)
            var tp = PT.FlagPower(b.x, b.y, Lie0, puttMax);   // (about 7 in past the cup, Dec 11 2026)
            if (tp == null) { hud.SetFlag(-1, "", false); return; }
            bool po = tp.Value > 1; hud.SetFlag(IMPACT + Mathf.Min(1, (float)tp.Value) * (1 - IMPACT), po ? "Beyond max" : Mathf.RoundToInt(PinDist * 3) + " ft", po); return;
        }
        if (!Short || swMax <= 0) { hud.SetFlag(-1, "", false); return; }
        string key = ci + "|" + stype + "|" + aim.ToString("F4") + "|" + b.x.ToString("F2") + "|" + b.y.ToString("F2") + "|" + pshot + "|" + imp + "|" + traj;
        if (key != flagKey) { var s = Si(); planC = SG.PlanFor(s); flagTp = SG.FlagPower(s, planC); flagKey = key; }
        bool over = flagTp > 1; float pos = IMPACT + (float)SG.PowerToMeter(Mathf.Min(1, (float)flagTp)) * (1 - IMPACT);
        hud.SetFlag(pos, over ? "Beyond max" : Mathf.RoundToInt(PinDist) + " y", over);
    }
    float winC = .03f;
    float Win => C.putter ? (float)PT.Window(false) : (float)SK.PerfectWin(C, Si());
    void RefreshHud()
    {
        string lie = Lie0; float pd = PinDist;
        if (!rangeOn) hud.SetTop(D.course + " · " + (HoleTown ?? CourseOf(CourseId)?.town ?? ""), D.hole, "Par " + D.par + " · " + D.len + " yds", "Stroke " + (strokes + 1) + (practice ? " · Practice" : " · Round " + DiffStr(roundDiff)));
        hud.SetClub(C.id == "1W" ? "Driver" : char.IsDigit(C.id[0]) && C.id.Length == 2 && C.kind == "wedge" ? C.id + "\u00b0" : C.id, C.putter ? "Putter · " + Mathf.RoundToInt(MaxDist * 3) + " ft" : (C.id == "1W" ? (strokes == 0 ? "Off the tee" : "Off the deck") : C.name) + " · " + Mathf.RoundToInt(MaxDist) + "y", ci > 0, ci < Clubs.Count - 1);
        hud.SetLie(LieNm(lie, true), Hud.Hex(LieCol.TryGetValue(lie, out var lc) ? lc : "#6db14a"), lie == "green" || pd < 20 ? "Cup " + Mathf.RoundToInt(pd * 3) + " ft" : "Pin " + Mathf.RoundToInt(pd) + " yds" + PinRise());
        hud.SetShot(stype, C.putter, st == S.Aim, pshot && !C.putter, ShotEnabled, GolfGo.Sim.Short.BunkerSide(lie, pd)); winC = Win;
        // the meter's scale: carry yards along it (feet of roll for a putt on the green)
        bool pg = C.putter && lie == "green", pct = C.putter && !pg; float mx = C.putter ? MaxDist * 3 : MaxDist * (float)SK.ShotMods(C, Si()).carry;
        string L(float f) => pct ? Mathf.RoundToInt(f * 100).ToString() : pg && SH.PF != null ? Mathf.Max(1, Mathf.RoundToInt(3 * (float)PT.FlatRoll(PT.PaceAt(b.x, b.y).top * f))) + " ft" : Mathf.Max(1, Mathf.RoundToInt(mx * (Short ? (float)SG.MeterToPower(f) : f))) + (pg ? " ft" : "y");
        hud.SetLabels(L(.25f), L(.5f), L(.75f), pct ? "Max" : L(1));
        hud.SetImp(imp, traj, ImpName(false), ImpName(true), C.putter);   // off the green the putter's meter reads in percent
    }
    // impName / impShort (hud.js)
    string ImpName(bool shortN)
    {
        string h = traj > 0 ? "High" : traj < 0 ? "Low" : "";
        if (imp.magnitude < .15f) return h != "" ? (shortN ? h : h + " \u00b7 centre") : "Centre";
        var a = new List<string>(); if (h != "") a.Add(h);
        if (imp.y > .2f) a.Add(shortN ? "Top" : "Topspin"); else if (imp.y < -.2f) a.Add(shortN ? "Back" : "Backspin");
        if (imp.x < -.2f) a.Add("Draw"); else if (imp.x > .2f) a.Add("Fade");
        return a.Count > 0 ? string.Join(shortN ? " " : " \u00b7 ", a) : "Centre";
    }
    static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

    // ---------- play ----------
    GolfGo.Sim.Club C => spec && specClub != null ? specClub : Clubs[ci];   // (watching a round: the club they hit)
    // the pin's height over the ball, beside its distance: from 10 ft, where it starts to change the club (Dec 31 2026)
    string PinRise() { float ft = (D.H(D.pin[0], D.pin[1]) - D.H(b.x, b.y)) * 3; return rangeOn || Mathf.Abs(ft) < 10 ? "" : (ft > 0 ? " \u25b2" : " \u25bc") + Mathf.RoundToInt(Mathf.Abs(ft)) + " ft"; }
    float PinDist => Vector2.Distance(b, new Vector2(D.pin[0], D.pin[1]));
    void AimAtPin() { var d = new Vector2(D.pin[0], D.pin[1]) - b; aim = Mathf.Atan2(d.x, -d.y); }
    Vector2 Dir(float a) => new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
    // previewDist: the putt's reach, the short-game meter's size, or the club's natural distance from this lie with this shot
    float MaxDist => C.putter ? (float)puttMax : Short && swMax > 0 ? (float)swMax : (float)(C.carry * SK.Cm.Carry(C) * SK.LieMul(C, Lie0, stype, strokes == 0) * TU.ShotK(stype, "c"));

    void PrepareShot(bool pick)
    {
        if (RD == null) return;   // (the bag changed on the home screen before any hole is loaded)
        if (pick && strokes >= 10 && !inCup) { PickUp(); return; }   // prepareShot: the 10-stroke limit
        if (pick) SaveRound(false);
        string lie = Lie0;
        if (pick)
        {
            if (strokes > 0) { var w = GolfGo.Sim.Round.Shift(windA, windMph, daily ? DailyShiftRng() : () => Random.value); windA = w.a; windMph = w.mph; }   // the wind shifts once per stroke
            var o = RD.Prepare(b.x, b.y, buried, windA, windMph); aim = (float)o.aim; ci = o.club; stype = o.stype;   // prepareShot (round parity-tested)
            imp = Vector2.zero; traj = 0; pshot = false;   // each shot starts from the centre, normal height, no power shot
        }
        if (C.putter) stype = "full"; else if (!SG.ShotOK(stype, ci) && !GolfGo.Sim.Strike.BunkerT(stype)) stype = "full";
        SizeShort();
        PuttFeelSet(); if (C.putter) puttMax = PT.Max(b.x, b.y, Lie0);
        flagOut = GolfGo.Sim.Putt.FlagOut(Lie0, PinDist);   // inside 15 ft on the green the flag comes out (a ball needs less pace to drop)
        ShowFlag();
        st = S.Aim; mpos = IMPACT; mapView = false; swingBack0 = false; inCup = false; if (pick) landPt = null; hud.SetSwing("SWING", 0, true); RefreshHud();
        lastHint = null;
        PlaceGolfer(); swingT = -1;
    }
    void ShowFlag() { for (int k = 0; k < 2 && k < flag.childCount; k++) flag.GetChild(k).gameObject.SetActive(!flagOut); }
    void LoadGolfer(string id)
    {
        try { var g = new Golfer(id, M("Leaf0")); GF?.Destroy(); GF = g; golferId = id; PlayerPrefs.SetString("golfer", id); if (SK != null) { SK.Cm = GolferMods(id); if (st == S.Aim) PrepareShot(false); } golfer.gameObject.SetActive(false); }
        catch (System.Exception e) { Debug.LogError("[golfer] " + e); }   // (the simple figure stays if a golfer can't load)
    }
    void PlaceGolfer()
    {
        if (D == null) return;   // (a golfer picked on the home screen before any hole is loaded: LoadHole places him)
        if (GF != null)
        {   // the recorded golfer at the ball: the club and shot's own swing, at address
            if (Reacting) lifeC = null;   // (the next shot: his reaction is over)
            GearOn(C.kind); GF.Setup(C.id, C.putter, stype, C.tid); GF.Place(b.x, b.y, D.H(b.x, b.y), aim); if (st == S.Aim) GF.Backswing(0, 0, true); swingClock = -1; return;
        }
        var d = Dir(aim); var right = new Vector2(-d.y, d.x) * -1;
        var gp = b - right * (C.putter ? .55f : .75f);
        golfer.position = HoleData.U(gp.x, gp.y, D.H(gp.x, gp.y)); golfer.rotation = Quaternion.LookRotation(new Vector3(right.x, 0, -right.y));
        golfer.gameObject.SetActive(true);
    }

    // the web game's meter (loop.js / tap): Swing starts it rising from the impact line, a tap sets the power on the way up, a tap
    // on the way back down strikes it: how far from the white line that tap lands decides perfect, nice, hook or slice
    void Swing()
    {
        swingFrame = Time.frameCount;
        if (pendRes) return;   // (a swing from before the app closed is about to be played)
        if (Reacting && LifeTap()) return;   // (a tap ends a reaction)
        if (Routining) LifeEnd();   // (Swing during his walk-up or read cuts it short and starts the swing: the one tap counts)
        if (st == S.Aim && fc != null) { LookEnd(); return; }   // tap(): while looking, Swing flies the camera back first
        if (st == S.Aim) { SFX?.Tick(); Haptics.Warm(); st = S.Power; mpos = IMPACT; mdir = 1; mapView = false; tapMark = -1; hud.SetSwing("POWER", 1, true); hud.SetHint("Tap to set power"); RefreshHud(); return; }
        if (st == S.Power) { SFX?.Tick(); mPower = (mpos - IMPACT) / (1 - IMPACT); st = S.Acc; hud.SetSwing("IMPACT!", 2, true); hud.SetHint("Tap on the white line"); return; }
        if (st == S.Acc) StrikeNow(Mathf.Clamp(mpos - IMPACT, -.12f, .4f));
    }
    // the swing's taps on a phone (Dec 2 2026, Cam: taps on Swing sometimes not counted, a mishit): once the meter is running, any new
    // finger on the screen (below the top bar) is the tap, read from the touches themselves, before the needle moves that frame. The UI's
    // own events came a frame later at best, only on the button's exact rectangle, and a quick tap at a slow frame could reach the
    // touch list already ended (no Began) and be missed: a finger first seen in any phase counts too.
    readonly HashSet<int> swSeen = new HashSet<int>(); int swingFrame = -1;
    bool TouchSwing => Input.touchSupported && Application.isMobilePlatform;
    void SwingTouches()
    {
        if (!TouchSwing) return; bool fire = false;
        for (int n = 0; n < Input.touchCount; n++)
        {
            var t = Input.GetTouch(n); bool fresh = t.phase == TouchPhase.Began || !swSeen.Contains(t.fingerId);
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) swSeen.Remove(t.fingerId); else swSeen.Add(t.fingerId);
            if (fresh && t.phase != TouchPhase.Canceled && t.position.y < Screen.height * .86f) fire = true;
        }
        if (Input.touchCount == 0) swSeen.Clear();
        if (fire && (st == S.Power || st == S.Acc) && swingFrame != Time.frameCount && !hud.ChoiceOpen && !spec && !homeUp) Swing();
    }
    // meterSpeed (loop.js): the putter and the short game run slower
    float SpeedP => C.putter ? .7f : Short ? .85f : 1f;
    float SpeedA => C.putter ? .6f : Short ? .8f : .95f * (pshot ? 1.2f : 1);
    // the strike's contact for its sound (strikeShot's q): 1 inside half the window, .76-.86 inside it, falling to .06 beyond
    float StrikeQ(float? e)
    {
        if (!e.HasValue) return .05f; float w = Win, ae = Mathf.Abs(e.Value);
        return ae <= w * .5f ? 1 : ae <= w ? .86f - .1f * (ae - w * .5f) / (w * .5f) : Mathf.Clamp(.62f - (ae - w) / .06f * .55f, .06f, .62f);
    }
    SoundFX SFX;
    /* executeShot / pendSave (save-file.js): the swing is saved the moment it's struck (the tap, the power, the club and shot, the
       seed of its chance), before anything plays. Closing the app mid-shot doesn't give the stroke back: on the way back in the
       same swing is played again, to the same result (PendResume). Cleared by the next save (the next shot set up, or the hole's end). */
    [System.Serializable] public class Pend { public bool on, he, ps, fo, bur; public int s, c, seed; public float bx, by, p, e, aim, ix, iy, tr, wa, wm; public string st; }
    bool pendRes; Pend pendCur;
    bool PendResume(Pend P)
    {
        if (P == null || !P.on || st != S.Aim || strokes != P.s || (b - new Vector2(P.bx, P.by)).magnitude > .1f || P.c < 0 || P.c >= Clubs.Count) return false;
        pendCur = P; PendSet(); SaveRound(false, P);   // (loading the hole saved it without the swing: put it back)
        pendRes = true; hud.SetSwing("SWING", 0, false); hud.Toast("FINISHING YOUR SHOT", "Closing the game mid-shot doesn’t give you a mulligan", Hud.Cream);
        Invoke(nameof(PendFire), 1.2f); return true;
    }
    void PendSet()
    {
        var P = pendCur; windA = P.wa; windMph = P.wm; buried = P.bur; aim = P.aim; ci = P.c; stype = string.IsNullOrEmpty(P.st) ? "full" : P.st; imp = new Vector2(P.ix, P.iy); traj = Mathf.RoundToInt(P.tr); pshot = P.ps;
        PrepareShot(false); flagOut = P.fo; ShowFlag(); mPower = P.p; hud.SetSwing("SWING", 0, false);
    }
    void PendFire()
    {
        var P = pendCur; pendRes = false; if (P == null || st != S.Aim || strokes != P.s) return;
        if (fc != null) LookEnd(); hud.HideChoice(); hud.HidePaper(); intro = false; mapView = false;
        PendSet(); mpos = P.he ? IMPACT + P.e : 0; StrikeNow(P.he ? P.e : (float?)null, P.seed);
    }
    void StrikeNow(float? e, int? seed0 = null)
    {
        hud.HideShotCard();
        int seed = seed0 ?? Random.Range(1, int.MaxValue); var rs = new System.Random(seed);
        if (!practice) SaveRound(false, new Pend { on = true, s = strokes, bx = b.x, by = b.y, p = mPower, he = e.HasValue, e = e ?? 0, seed = seed, aim = aim, c = ci, st = stype, ix = imp.x, iy = imp.y, tr = traj, ps = pshot, fo = flagOut, bur = buried, wa = (float)windA, wm = (float)windMph });
        float win = Win; tapMark = e.HasValue ? IMPACT + e.Value : -1; tapGood = e.HasValue && Mathf.Abs(e.Value) <= win;
        meterRec = new[] { mPower, e.HasValue ? e.Value : -9f, SpeedP, SpeedA, win, SwAfter ? 1f : 0f };
        fromLie = Lie0; strokes++; prev = b; swingT = 0; shotRot = Dir(aim); shotAim = aim; ff = rangeOn ? rangeFF : 1;
        rec = new List<Vector4>(); recT = 0; recOn = true; canReplay = false;
        if (GF != null) { swingClock = 0; swingBack = Mathf.Max(.15f, (float)Power); launchAt = C.putter ? GF.PuttImpactT : GF.ImpactT; swingPre = 0; if (SwAfter) { swingPre = .25f + .35f * swingBack; launchAt += swingPre; } } hud.SetSwing("SWING", 0, false); hud.SetHint(""); hud.AimHide();
        if (C.putter)
        {
            // the web game's putter stroke (GolfGo.Sim.Putt): the window, a pull or push and a short miss, then the roll on the same ball
            var pst = PT.Hit(b.x, b.y, aim, Lie0, puttMax, mPower, e, false, rs.Next(1, int.MaxValue)); fPutt = true;
            if (!rangeOn) { FbStrike(e, null, 0, true); if (fbNow != null) { fbNow.perfect = pst.perfect; fbNow.miss = pst.miss; } }
            { float qp = StrikeQ(e); SFX?.After(launchAt, () => SFX.PuttQ(qp)); }
            lastPerf = pst.perfect; lastMiss = pst.miss; twirlOK = false;
            if (pst.miss) hud.Toast("MISHIT!", "Timing missed the impact line", Hud.Coral); else if (pst.perfect == 2) hud.Toast("PURE STROKE", "", Hud.Hex("#ffe27a"));
            SB.flagOut = flagOut; if (SH.PF != null) { if (!practice && !daily && !spec) RoundPuttMark(); if (!pst.miss && pst.perfect == 0 && pst.missBy > .008) { bool er = e > 0; hud.Toast(er ? "IT’S RUNNING" : "A TOUCH WEAK", er ? "Tapped early · pulled and long" : "Tapped late · pushed and short", Hud.Hex("#ffd2a8")); } }
            SB.LaunchRoll(b.x, b.y, pst.vx, pst.vy, rs.Next(1, int.MaxValue), true); simAcc = 0; rollWas = false; evSeen = 0; st = S.Roll; return;
        }
        strokes--; var si = Si(e); strokes++;   // (onTeeBox: the stroke being played is the first)
        int hseed = rs.Next(1, int.MaxValue); FL = SK.Hit(si, hseed); if (!rangeOn) FbStrike(e, si, hseed, false);
        // the web game's strike toasts (save-file.js strikeShot)
        float ev = e ?? 0;
        lastPerf = FL.perfect; lastMiss = FL.miss; twirlOK = FL.perfect == 2 && !Short && !(fromLie == "tee" && D.par >= 4);   // (G.twirl: a pure approach can end in the club twirl)
        if (FL.miss) hud.Toast("MISHIT!", "Timing missed the impact line", Hud.Coral);
        else if (FL.perfect == 2) hud.Toast("PERFECT!", (pshot ? "Full-power fireball" : "Dead centre") + (Short ? "" : C.kind == "wood" ? " · +" + Mathf.RoundToInt((float)(SK.Cm.Perf - 1) * 100) + "% carry" : " · bites on landing"), pshot ? Hud.Hex("#ff8a3c") : Hud.Hex("#7cc8ff"));
        else if (FL.perfect == 1) hud.Toast("NICE SHOT!", "", Hud.Sun);
        else if (FL.misKind != null && FL.misT >= .5) hud.Toast(FL.misKind == "chunk" ? "CHUNKED!" : "BLADED!", FL.misKind == "chunk" ? "Tapped early · caught it fat" : "Tapped late · caught it thin", Hud.Hex("#ff9b6a"));
        else if (FL.misKind != null) hud.Toast(FL.misKind == "chunk" ? "A TOUCH FAT" : "A TOUCH THIN", FL.misKind == "chunk" ? "A touch early" : "A touch late", Hud.Hex("#ffd2a8"));
        else if (FL.sgChunk) hud.Toast("GRABBED!", "The fescue caught the club", Hud.Hex("#ffb46a"));
        else if (Mathf.Abs(ev) > .035f) hud.Toast(ev > 0 ? "HOOK!" : "SLICE!", ev > 0 ? "Tapped early" : "Tapped late", Hud.Hex("#ff9b6a"));
        else if (ev != 0) hud.Toast(ev > 0 ? "PULLED" : "PUSHED", ev > 0 ? "A touch early" : "A touch late", Hud.Hex("#ffd2a8"));
        if (FX != null)
        {
            FX.flame = FL.perfect == 2 && pshot ? "red" : null; FX.ClearTrail();   // (Oct 28, Cam: flames only on a power shot struck dead centre)
            float bx0 = b.x, by0 = b.y, aim0 = aim, pw = (float)Power, pk = fromLie == "tee" && strokes == 1 ? PegFor() : 0; string lie0 = fromLie, sty = stype;
            bool fat = FL.miss || (FL.misKind == "chunk" && FL.misT >= .5), thin = FL.misKind == "blade" && FL.misT >= .5, div = Effects.DivotFor(C, sty, lie0, thin);
            float sw = (float)(FL.carry / System.Math.Max(1, MaxDist)); bool birds = C.kind == "wood" && FL.carry > 170; var land = FL.Pos(1); float ft = (float)FL.T;
            bool drv = C.kind == "wood";
            fxQ = () =>
            {
                if (div) FX.Divot(bx0, by0, aim0, sw, sty, lie0, fat);
                if (pk > 0) FX.Tee(bx0, by0, aim0, pk, pw, drv);
                if (birds && Random.value < .4f) FX.BirdsNear(SH, (float)land.x, (float)land.y, ft * .75f);
            };
        }
        shotInfo = new Vector4(b.x, b.y, (float)FL.carry, (float)FL.apex); if (rangeOn) RangeStrike(FL);   // (showShotStats: carry and peak from the flight, total from where it stops)
        if (FL.fat > 0) Invoke(nameof(HeavyToast), .3f);
        if (SFX != null)
        {
            float q = FL.miss ? .05f : StrikeQ(e), pw = (float)Power; string kind = C.kind, lie = fromLie; bool red = FX != null && FX.flame == "red", perf = FL.perfect > 0;
            // the feel of it (Haptics.cs), by the same lines as the toasts above: only PERFECT!, a bad swing and a MISHIT! have one
            int feel = FL.miss ? -2 : FL.perfect == 2 ? 2 : FL.perfect == 1 ? 0 : (FL.misKind != null ? FL.misT >= .5 : Mathf.Abs(ev) > .035f) ? -1 : 0;
            SFX.After(Mathf.Max(0, launchAt - .15f), () => SFX.Swoosh(.5f + .5f * pw));
            SFX.After(launchAt, () => { SFX.Strike(pw, q, kind, lie); if (red) SFX.After(.06f, () => SFX.Flame(true)); if (perf) SFX.After(.12f, SFX.Nice);
                if (feel == 2) Haptics.Perfect(); else if (feel == -1) Haptics.Bad(); else if (feel == -2) Haptics.Mishit(); });
        }
        fs = b; var td = new Vector2((float)FL.dx, (float)FL.dy); fd = td; fCarry = (float)FL.carry; fT = (float)FL.T; fu = 0; fRollMul = (float)FL.rollMul; fPutt = false;
        SB.windA = windA; SB.windMph = windMph; SB.flagOut = flagOut; SB.Launch(FL, rs.Next(1, int.MaxValue)); simAcc = 0; evSeen = 0; st = S.Flight;
    }
    static float FlightS(float u) => u <= 1 ? (1 - Mathf.Exp(-DRAG * u)) / DRAG_N : 1 + (u - 1) * DRAG * Mathf.Exp(-DRAG) / DRAG_N;
    static float ArcH(float s) => 2.802f * s * (1 - s) * (1 + .8f * s);
    Vector3 FlightPos(float u, out Vector2 g)
    {
        var q = FL.Pos(u); g = new Vector2((float)q.x, (float)q.y);
        return HoleData.U(g.x, g.y, (float)q.Y);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        Fps(Time.unscaledDeltaTime);
        SwingTouches();   // (before the needle moves: a tap counts where the needle was on the screen)
        if (homeUp)
        {   // the home screen covers the course: only the download bar and the HUD's own timers run (the round's steps below
            // reached for things that belong to a hole, a course not yet on the phone, and threw every frame: Dec 3 2026)
            if (CourseStore.Busy != null && hud.LoadOpen) { long sz0 = CourseStore.Size(CourseStore.Busy); hud.SetLoad(CourseStore.Progress, CourseStore.MB((long)(sz0 * CourseStore.Progress)) + " of " + CourseStore.MB(sz0)); }
            hud.Tick(dt);
            return;
        }
        if (CourseStore.Busy != null && hud.LoadOpen) { long sz = CourseStore.Size(CourseStore.Busy); hud.SetLoad(CourseStore.Progress, CourseStore.MB((long)(sz * CourseStore.Progress)) + " of " + CourseStore.MB(sz)); }
        if (hud.ImpOpen && (st != S.Aim || C.putter)) hud.ShowImp(false);   // (open while scouting too, as on the web: draw, fade and height can be set from the look camera)
        // placing a drop (Drop.cs) comes after a penalty, while st is still Holed: the finger has to reach DropInput then too
        // (it was only read while aiming, so the ball stayed on its first spot: Cam, Dec 22 2026)
        if (drop != null) { if (!hud.ChoiceOpen) DropInput(); hud.AimHide(); }
        else if (st == S.Aim && !hud.ChoiceOpen) { HandleTouches(); ShortFlag(); DrawAim(); } else hud.AimHide();
        LookStep(dt);
        bool aimingHud = st == S.Aim && !hud.ChoiceOpen, lkH = fc != null && aimingHud;
        hud.SetLook(aimingHud && !mapView, lkH);
        hud.SetCam(aimingHud && !mapView && !lkH && !C.putter && Lie0 != "green", CAMV);
        hud.SetLookBar(lkH, lkH && NearGreen, lkH && fc.read, lkH && fc.follow);
        LookRet(lkH);
        MiniStep();
        PinAndFlag();
        if (st == S.Aim && !mapView) { string h = fc != null ? (fc.follow ? "Scouting your shot \u00b7 change club or aim \u00b7 drag to turn \u00b7 pinch to zoom" : "Free look \u00b7 tap Landing to follow your shot again") : C.putter ? "Grid lines: red is steep, green is gentle \u00b7 the glow runs downhill" : stype == "full" || stype == "spin" ? "Drag to aim \u00b7 Tap Swing to start" : ShotHint.TryGetValue(stype, out var sh) ? sh : "Drag to aim \u00b7 Tap Swing to start"; if (h != lastHint) { lastHint = h; hud.SetHint(h); } }
        else if (st == S.Aim && mapView && lastHint != "map") { lastHint = "map"; hud.SetHint("Tap the map button to return to your ball"); }
        else if (st != S.Aim) lastHint = null;
        if (wxToastAt > 0 && Time.time >= wxToastAt) { wxToastAt = -1; hud.Toast(wxToast, "Today's conditions", Hud.Hex("#bfe3ff")); }
        float fdt = FfActive && ff > 1 ? dt * ff : dt;   // fast-forward: the web runs several updates a frame; here, the time steps n times as far
        hud.SetFlagChip(st == S.Aim && C.putter && Lie0 == "green" && !hud.ChoiceOpen, flagOut);
        if (st == S.Aim && (fc != null) != swingBack0) { swingBack0 = fc != null; hud.SetSwing(swingBack0 ? "\u21a9 BACK" : "SWING", 0, true); }
        if (st == S.Power)
        {
            mpos += mdir * dt * SpeedP; if (mpos >= 1) { mpos = 1; mdir = -1; }
            else if (mdir < 0 && mpos <= IMPACT) { PrepareShot(false); SFX?.Miss(); hud.Toast("NO POWER SET", "Tap once more during the backswing", Hud.Cream); }
        }
        else if (st == S.Acc) { mpos -= dt * SpeedA; if (mpos <= 0) { mpos = 0; StrikeNow(null); } }   // (StrikeNow keeps mpos: the cursor shows the tap)
        bool live = st == S.Power || st == S.Acc;
        float lockAt = IMPACT + mPower * (1 - IMPACT);
        ShortFlag();
        if (st == S.Replay && RpMeter(out float rpS, out float raS, out float rtT))
        {   // the replayed meter: the needle up to the power set, back down to where it was tapped, the tap shown from then on
            var m = last.meter; float lk = IMPACT + m[0] * (1 - IMPACT), tp = m[1] > -8 ? IMPACT + m[1] : 0, pos, fill; float lock2 = -1, tm = -1;
            if (rpT < rpS) { pos = IMPACT; fill = IMPACT; }
            else if (rpT < raS) { pos = Mathf.Min(lk, IMPACT + (rpT - rpS) * m[2]); fill = pos; }
            else if (rpT < rtT) { pos = Mathf.Max(tp, lk - (rpT - raS) * m[3]); fill = lk; lock2 = lk; }
            else { pos = tp; fill = lk; lock2 = lk; tm = m[1] > -8 ? tp : -1; }
            hud.SetMeter(IMPACT, pos, fill, lock2, m[4], tm, m[1] > -8 && Mathf.Abs(m[1]) <= m[4]);
        }
        else hud.SetMeter(IMPACT, mpos, st == S.Power ? mpos : st == S.Acc ? lockAt : IMPACT, st == S.Acc ? lockAt : -1, winC, live ? -1 : tapMark, tapGood);   // (the cursor stays where it was tapped until the next shot, as the web's m.pos does)
        if (st == S.Aim && hud.aimHold != 0)
        {   // loop.js: holding an aim arrow turns faster the longer it's held
            aimHeld += dt; float Dd = Mathf.Max(MaxDist, 3); aim += hud.aimHold * Mathf.Max(.6f, Dd * .04f) / Dd * (1 + aimHeld * 2.5f) * dt; PlaceGolfer();
        }
        else aimHeld = 0;
        hud.SetWind((int)windMph, (float)(windA - aim) * Mathf.Rad2Deg);
        hud.Tick(dt);
        if (swingT >= 0) { swingT += dt; float a = swingT < .35f ? -110 * (swingT / .35f) : Mathf.Lerp(-110, 120, Mathf.Clamp01((swingT - .35f) / .25f)); club.localRotation = Quaternion.Euler(0, 0, a); if (swingT > 1.4f) swingT = -1; }
        if (GF != null)
        {
            RoutineTick();
            if (LifePose(dt)) { }   // (a pre-shot routine or a reaction: Life.cs)
            else if (st == S.Aim || st == S.Power || st == S.Acc)
            {   // the backswing chases the meter (the web game's spring); the aim can change while he stands there
                float tgt = SwAfter ? 0 : st == S.Power ? (mpos - IMPACT) / (1 - IMPACT) : st == S.Acc ? mPower : 0;
                GF.Place(b.x, b.y, D.H(b.x, b.y), aim); GF.Backswing(Mathf.Max(0, tgt), dt, st == S.Aim);
                GF.Breathe(st == S.Aim ? 1 : st == S.Acc ? .5f : 0, Time.time);   // (r3bBreathe: hold 1 at address, .5 at the top)
            }
            else if (st == S.Replay)
            {
                GF.Place(rp0.x, rp0.y, D.H(rp0.x, rp0.y), rpAim);
                if (RpMeter(out float pS, out float aS, out float tapT) && rpT < -rpLaunch)
                {   // the meter's part: address, then the backswing following the needle (After taps: still through the taps, then the backswing)
                    var m = last.meter;
                    float tgt = m[5] > 0 ? (rpT < tapT ? 0 : rpBack) : rpT < pS ? 0 : rpT < aS ? Mathf.Clamp01((rpT - pS) * m[2] / (1 - IMPACT)) : m[0];
                    GF.Backswing(tgt, fdt);
                }
                else GF.SwingAt(Mathf.Max(.001f, rpLaunch + rpT), rpBack);
            }
            else if (swingClock >= 0) { swingClock += fdt; if (swingClock < swingPre) GF.Backswing(swingBack, fdt); else GF.SwingAt(swingClock - swingPre, swingBack); }   // (After taps: the backswing first, then the swing)
        }
        if (st == S.Flight || st == S.Roll) StepSim(fdt);
        if (st == S.Replay) StepReplay(fdt);
        BallAndTracer(fdt);
        DropDraw(); RangeTick();
        CloudShade(dt);
        hud.SetReplayBtn(st == S.Aim && canReplay && !mapView && fc == null && !hud.ChoiceOpen);
        hud.SetFF(FfActive, ff); FlyCamHud(); hud.SetHlSave(st == S.Replay && !spec && lastPack != null, lastSaved);
        CameraUpdate(fdt);
        if (SFX != null) { SFX.ambWanted = !hud.ChoiceOpen && !mapView; SFX.reg = HoleAmb ?? "north"; SFX.windMph = (float)windMph; SFX.water = WR != null && WR.on; SFX.wx = gLook != null ? gLook.wx : 0; }   // (ambTick: off on menus)
        if (FX != null)
        {   // the bits that wait for the club to reach the ball (the divot, the tee peg, birds off a big drive), then everything moving
            bool launched = !(GF != null && swingClock >= 0 && swingClock < launchAt);
            if (fxQ != null && launched) { var q = fxQ; fxQ = null; Try("effects", q); }
            Try("effects", () => { FX.Step(fdt, (float)windA, (float)windMph); FX.Draw(cam, VfPx / hud.K, mapView); });
        }
        Try("rings", () => FxRingsDraw(fdt));
        Try("trees lod", () => speciesTrees?.Lod(cam.transform.position)); Try("far draw", () => far?.Draw());
        // the grass: densest round the ball (or the look camera's spot); none in the overview or while the look camera is far out
        Try("grass draw", () => grass?.Draw(cam, fc != null && st == S.Aim ? new Vector2(fc.tx, fc.tz) : b, b, (float)windA, (float)windMph, mapView || (fc != null && st == S.Aim && fc.dist > 140)));
        SlopeGrid(dt);
        if (WR != null) WR.Render(cam);   // the water's mirror, from where the camera now is
    }
    // ---------- touches (input.js): one finger drags the aim; a second finger (a pinch) opens the look camera; in the look camera one finger
    // turns round the marker (sideways) and looks nearer or further (up and down), two pan, pinch-zoom and twist ----------
    readonly Dictionary<int, Vector2> pts = new Dictionary<int, Vector2>(); readonly List<int> ptOrder = new List<int>(); int dragId = -1;
    float VfPx => cam.projectionMatrix[1, 1] * Screen.height / 2;   // the focal length in screen pixels (the web's V.f, in its px)
    // while the meter runs, a tap anywhere that isn't on a button counts (the panel's gaps, the hint, the plate): only real controls keep theirs
    static readonly List<UnityEngine.EventSystems.RaycastResult> uiHits = new List<UnityEngine.EventSystems.RaycastResult>();
    bool OverControl(Vector2 p)
    {
        var es = UnityEngine.EventSystems.EventSystem.current; if (es == null) return false;
        uiHits.Clear(); es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = p }, uiHits);
        foreach (var h in uiHits) { if (h.gameObject == null) continue; if (h.gameObject.GetComponentInParent<PressHandler>() != null || h.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true; }
        return false;
    }
    bool OverHud(Vector2 p, int id) => p.y < hud.BottomFrac * Screen.height || (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(id));
    void HandleTouches()
    {
        if (drop != null) { pts.Clear(); ptOrder.Clear(); dragId = -1; DropInput(); return; }
        if (Input.touchCount == 0) { pts.Clear(); ptOrder.Clear(); dragId = -1; HandleMouse(); return; }
        // the first two fingers down, as they were last frame
        var prev2 = ptOrder.Take(2).Select(i => (i, pts[i])).ToList(); Vector2 dragOld = dragId >= 0 && pts.TryGetValue(dragId, out var dq) ? dq : default;
        for (int n = 0; n < Input.touchCount; n++)
        {
            var t = Input.GetTouch(n);
            if (t.phase == TouchPhase.Began)
            {
                if ((st == S.Power || st == S.Acc) && !hud.ChoiceOpen) { if (!OverControl(t.position)) Swing(); continue; }   // (the meter is running: a tap anywhere but a button counts)
                // after the shot (his reaction, the wait before the next shot or the card) and in a replay: a tap anywhere but a button skips
                if (st == S.Replay && !hud.ChoiceOpen) { if (!OverControl(t.position)) rpT = Mathf.Max(rpT, rpDur + 1); continue; }   // (endReplay)
                if (st == S.Holed && !cardUp && !hud.ChoiceOpen && (Reacting || reactWait || IsInvoking(nameof(Next))))
                {   // (r3SkipReact; with no reaction, the short pause before the next shot)
                    if (!OverControl(t.position)) { if (IsInvoking(nameof(Next)) && !Reacting && !reactWait) { CancelInvoke(nameof(Next)); Next(); } else LifeTap(); }
                    continue;
                }
                if (OverHud(t.position, t.fingerId)) continue;
                if (Routining && st == S.Aim) LifeTap();   // (a tap on the picture skips his walk-up or green read; the finger still aims)
                pts[t.fingerId] = t.position; ptOrder.Add(t.fingerId);
                if (pts.Count >= 2 && fc == null) LookStart();
                dragId = fc != null ? -1 : t.fingerId; continue;
            }
            if (!pts.ContainsKey(t.fingerId)) continue;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { pts.Remove(t.fingerId); ptOrder.Remove(t.fingerId); if (dragId == t.fingerId) dragId = -1; continue; }
            pts[t.fingerId] = t.position;
        }
        if (fc != null)
        {
            prev2 = prev2.Where(q => pts.ContainsKey(q.Item1)).ToList(); if (prev2.Count == 0) return;
            var ids = prev2.Select(q => q.Item1).ToList(); var old = prev2.Select(q => q.Item2).ToList(); var nw = ids.Select(i => pts[i]).ToList();
            if (ids.Count == 1) { var d = nw[0] - old[0]; LookTurn(-d.x / hud.K * .0075f); LookPan(0, -d.y); }
            else
            {   // (screen y is up here, down on the web: the pan's y and the twist change sign)
                var mo = (old[0] + old[1]) / 2; var mn = (nw[0] + nw[1]) / 2;
                float so = Vector2.Distance(old[0], old[1]), sn = Vector2.Distance(nw[0], nw[1]);
                float ao = Mathf.Atan2(old[1].y - old[0].y, old[1].x - old[0].x), an = Mathf.Atan2(nw[1].y - nw[0].y, nw[1].x - nw[0].x), da = an - ao;
                if (da > Mathf.PI) da -= 2 * Mathf.PI; if (da < -Mathf.PI) da += 2 * Mathf.PI;
                LookPan(mn.x - mo.x, -(mn.y - mo.y)); if (so > 20 * hud.K && sn > 20 * hud.K) LookZoom(so / sn); LookTurn(da);
            }
            return;
        }
        if (dragId >= 0 && pts.TryGetValue(dragId, out var dp) && dragOld != default) { float dx = dp.x - dragOld.x; if (dx != 0) { aim += dx / VfPx * (C.putter ? .5f : .8f); PlaceGolfer(); } }
    }
    Vector2 mouseOld; bool mouseDown;
    void HandleMouse()
    {   // (the editor: drag to aim, or to turn and look in the look camera; the wheel zooms)
        Vector2 mp = Input.mousePosition;
        if (Input.GetMouseButtonDown(0)) { mouseDown = !OverHud(mp, -1); mouseOld = mp; if (mouseDown && Routining && st == S.Aim) LifeTap(); if (mouseDown && (st == S.Power || st == S.Acc)) { mouseDown = false; Swing(); } if (mouseDown && st == S.Replay) { mouseDown = false; rpT = Mathf.Max(rpT, rpDur + 1); } }
        if (!Input.GetMouseButton(0)) mouseDown = false;
        if (mouseDown) { var d = mp - mouseOld; mouseOld = mp; if (fc != null) { LookTurn(-d.x / hud.K * .0075f); LookPan(0, -d.y); } else if (d.x != 0) { aim += d.x / VfPx * (C.putter ? .5f : .8f); PlaceGolfer(); } }
        float w = Input.mouseScrollDelta.y; if (w != 0 && !mapView && (fc != null || LookStart())) LookZoom(Mathf.Exp(Mathf.Clamp(-w * 100, -120, 120) * .0025f));
    }

    // ---------- the look camera (camera.js "scout cam"): flies out along the shot to a low view of the landing spot; three zoom steps,
    // pinch zooms smoothly; with the putter it looks at the cup. Swing (or the eye) flies it back to the golfer ----------
    class Fly { public float t, dir, dur, bx, bz; public Vector3 fE, fL; }
    class Look { public float tx, tz, yaw, yawOff, dist, distT, pan, readD; public int lvl; public bool follow, read; public Fly fly; }
    const float READ_PITCH = 1.15f, READ_NEAR = 45;
    bool NearGreen => Lie0 == "green" || PinDist <= READ_NEAR;
    float AngTo(Vector2 a, Vector2 p) => Mathf.Atan2(p.x - a.x, -(p.y - a.y));
    void ScoutSetLvl(int l) { if (fc == null) return; fc.lvl = Mathf.Clamp(l, 0, 2); fc.distT = fc.read ? fc.readD * new[] { 1, 1.6f, 2.4f }[fc.lvl] : ScoutLevels()[fc.lvl]; }
    // v96 green read: a steep, nearly top-down view of the stretch from the ball to the hole, the ball at the bottom
    void ReadFrame()
    {
        var p = new Vector2(D.pin[0], D.pin[1]); float d = Vector2.Distance(p, b);
        fc.tx = b.x + (p.x - b.x) * .55f; fc.tz = b.y + (p.y - b.y) * .55f; if (d > 1) fc.yaw = AngTo(b, p); fc.yawOff = 0;
        fc.readD = Mathf.Clamp(d * 1.25f + 9, 13, 62); fc.distT = fc.readD; fc.lvl = 0; fc.read = true; fc.follow = false; fc.pan = 0;
    }
    void LookGreen()
    {
        if (!LookStart()) return; var p = new Vector2(D.pin[0], D.pin[1]); float d = Vector2.Distance(p, b);
        fc.read = false; fc.tx = p.x; fc.tz = p.y; if (d > 2) fc.yaw = AngTo(b, p); fc.distT = Lie0 == "green" || d < 30 ? 22 : 42; fc.lvl = 0; fc.follow = false; LookClamp();
    }
    void LookRead() { if (!LookStart()) return; if (fc.read) { LookGreen(); return; } ReadFrame(); LookClamp(); }
    void LookLanding()
    {
        if (!LookStart()) return; fc.read = false; var q = landPt ?? b; fc.tx = q.x; fc.tz = q.y; fc.yaw = aim; fc.yawOff = 0; ScoutSetLvl(0); fc.follow = true; fc.pan = 0; LookClamp();
    }
    Look fc; Vector2? landPt; bool swingBack0;
    static float LookPitch(float d) => Mathf.Clamp(.3f + d / 350, .3f, 1.2f);
    float ScoutCarry => landPt.HasValue ? Vector2.Distance(landPt.Value, b) : 40;
    float[] ScoutLevels()
    {
        if (C.putter) return new float[] { 24, 48, 96 };
        float cy = ScoutCarry, d0 = Mathf.Clamp(7 + cy * .055f + Mathf.Max(0, cy - 180) * .04f, 11, 25);   // long shots sit a little further back
        return new[] { d0, d0 * 2.4f, d0 * 5.5f };
    }
    void LookClamp()
    {   // within 150 yd of the line from the ball to the pin
        fc.dist = Mathf.Clamp(fc.dist, 2, 460);
        var a = b; var v = new Vector2(D.pin[0], D.pin[1]) - a; float l2 = v.sqrMagnitude; if (l2 == 0) l2 = 1;
        float t = Mathf.Clamp01(Vector2.Dot(new Vector2(fc.tx, fc.tz) - a, v) / l2); var c = a + v * t; var o = new Vector2(fc.tx, fc.tz) - c; float d = o.magnitude;
        if (d > 150) { fc.tx = c.x + o.x * 150 / d; fc.tz = c.y + o.y * 150 / d; }
    }
    bool LookStart()
    {
        if (st != S.Aim || (hud.ChoiceOpen && !hud.SetupOpen)) return false; mapView = false;
        if (fc == null) hud.ShowImp(false);   // (lookStart closes the strike point once; it can be opened again while looking)
        if (fc == null)
        {
            var q = landPt ?? b; var L = ScoutLevels();
            fc = new Look { tx = q.x, tz = q.y, yaw = aim, dist = L[0], distT = L[0], lvl = 0, follow = true,
                fly = new Fly { t = 0, dir = 1, dur = .55f + Mathf.Min(.5f, ScoutCarry / 500), fE = camPos, fL = camLook, bx = b.x, bz = b.y } };
            if (C.putter)
            {   // putting, it looks at the cup from behind the ball's line (Oct 24, Pappa)
                var p = new Vector2(D.pin[0], D.pin[1]); float d = Vector2.Distance(p, b); fc.tx = p.x; fc.tz = p.y; fc.follow = false; fc.lvl = -1;
                if (d > 1) fc.yaw = Mathf.Atan2(p.x - b.x, -(p.y - b.y)); fc.dist = fc.distT = Mathf.Clamp(d * .55f + 3, 5, 30);
            }
            LookClamp();
        }
        else if (fc.fly != null && fc.fly.dir < 0) fc.fly.dir = 1;   // tapped again while flying back: turn round
        return true;
    }
    void LookEnd()
    {   // fly back along the same path to where the address camera wants to be now (the aim may have changed)
        if (fc == null) return; NormalTarget(out var E, out var L);
        if (fc.fly == null) fc.fly = new Fly { t = 1, dir = -1, dur = .5f + Mathf.Min(.45f, ScoutCarry / 550), fE = E, fL = L, bx = b.x, bz = b.y };
        else { fc.fly.dir = -1; fc.fly.fE = E; fc.fly.fL = L; }
    }
    void LookPan(float px, float py)
    {   // screen pixels; py > 0 = the finger moving down the screen (looks further on)
        if (fc == null) return;
        if (fc.follow) { fc.pan += Mathf.Sqrt(px * px + py * py); if (fc.pan < 26 * hud.K) return; fc.follow = false; }
        float s = fc.dist / VfPx, sp = Mathf.Max(Mathf.Sin(fc.read ? READ_PITCH : LookPitch(fc.dist)), .3f); var f = Dir(fc.yaw);
        fc.tx += f.y * px * s + f.x * py * s / sp; fc.tz += -f.x * px * s + f.y * py * s / sp; LookClamp();
    }
    void LookZoom(float k) { if (fc == null || !(k > 0) || float.IsInfinity(k)) return; fc.lvl = -1; fc.distT = Mathf.Clamp((fc.distT > 0 ? fc.distT : fc.dist) * k, 2, 460); }
    void LookTurn(float a) { if (fc == null) return; if (fc.follow) fc.yawOff += a; else fc.yaw += a; }
    void LookStep(float dt)
    {
        if (fc != null && (st != S.Aim || mapView || hud.ChoiceOpen)) fc = null;
        if (fc?.fly != null) { var F = fc.fly; F.t += F.dir * dt / F.dur; if (F.dir > 0 && F.t >= 1) fc.fly = null; else if (F.dir < 0 && F.t <= 0) fc = null; }
        if (fc == null) return;
        if (fc.follow && fc.lvl >= 0) fc.distT = ScoutLevels()[fc.lvl];   // club changes re-frame the view
        fc.dist += (fc.distT - fc.dist) * (1 - Mathf.Exp(-dt * 6));
        if (fc.follow && landPt.HasValue)
        {
            float k = fc.fly != null ? 1 : 1 - Mathf.Exp(-dt * 7), dy = aim + fc.yawOff - fc.yaw;
            dy = Mathf.Repeat(dy + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;   // (wrapped to ±π without a loop)
            fc.tx += (landPt.Value.x - fc.tx) * k; fc.tz += (landPt.Value.y - fc.tz) * k; fc.yaw += dy * k;
        }
    }
    // the reticle and its pill (hud.js): the lie there, how far, uphill or down, and how far from the pin when it's close
    Vector2 landPx; float landRy; bool landOk;
    string lastHint;
    // SHOTS[t].hint (clubs-and-surfaces.js)
    static readonly Dictionary<string, string> ShotHint = new Dictionary<string, string> {
        { "punch", "Punch \u2014 low, bores through wind, runs out, stays under branches" }, { "pitch", "Pitch \u2014 soft, medium height, checks up" },
        { "chip", "Chip \u2014 low hop, then rolls like a putt" }, { "flop", "Flop \u2014 sky-high and stops dead; tight timing" },
        { "splash", "Splash \u2014 the standard bunker shot: up, out and a little release" }, { "pick", "Pick \u2014 clean off the top of the sand: lands soft and stops; tight timing" },
        { "blast", "Blast \u2014 forgiving: comes out low and runs out" } };
    // the flagstick grows when far off so it's always at least 30 px tall (ps), and the pin's yardage sits above it (drawPinLabel)
    void PinAndFlag()
    {
        if (!flag || D == null) return;
        var pw = HoleData.U(D.pin[0], D.pin[1], D.H(D.pin[0], D.pin[1])); var pc = cam.WorldToScreenPoint(pw);
        float ps = pc.z >= .3f ? Mathf.Max(1, 30 / (2.6f * (VfPx / pc.z / hud.K))) : 1;
        if (flag.childCount >= 2)
        {
            flag.GetChild(0).localPosition = new Vector3(0, 1.25f * ps, 0); flag.GetChild(0).localScale = new Vector3(.056f * ps, 1.25f * ps, .056f * ps);
            FlagPose(2.48f * ps, ps);
        }
        var top = cam.WorldToScreenPoint(pw + Vector3.up * 2.6f * ps);
        hud.SetPinLabel(pc.z >= .3f && top.z >= .3f && !inCup && !(AimingSt && C.putter) && !mapView, top, Mathf.RoundToInt(PinDist) + "y");
    }
    // r3FlagPose: the flag hangs from the top of the stick, turned downwind (swaying when it's calm), rippling faster in more wind,
    // drooping when there's none; 0.64 x 0.4 yd, scaled up with distance like the stick
    const int FLAG_N = 65; Mesh flagMesh; static Material flagMat; readonly Vector3[] flagV = new Vector3[FLAG_N * 2];
    void FlagPose(float top, float ps)
    {
        float T = Time.time, mph = (float)windMph * (1 + .22f * Mathf.Sin(T * .41f) * Mathf.Sin(T * 1.7f + .6f)), calm = Mathf.Clamp01(1 - mph / 4);
        float sway = Mathf.Sin(T * 1.3f) * .35f * calm + Mathf.Sin(T * .7f) * .12f;
        var d = Dir((float)windA); float baseA = Mathf.Atan2(d.y, d.x), a = mph > 0 ? baseA + sway : Mathf.Sin(T * .9f) * .6f;
        var fx = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)); var fz = Vector3.Cross(Vector3.up, fx);   // (the game's (cos, sin) in its plane; Unity's z is the game's -y)
        float amp = .035f + .0075f * Mathf.Min(mph, 16), fq = 6 + mph * .35f, droop = .18f * calm, sx = .64f * ps, sy = .4f * ps, y0 = top - .2f * ps;
        for (int j = 0; j <= 4; j++) for (int i = 0; i <= 12; i++)
        {
            float u = i / 12f, v = j / 4f - .5f; int k = j * 13 + i;
            var p = fx * (u * (1 - .08f * calm) * sx) + Vector3.up * (y0 + (v - droop * u * u) * sy) + fz * (amp * Mathf.Sin(u * 7.5f - T * fq + v * 1.4f) * Mathf.Pow(u, .8f) * sx);
            flagV[k] = flagV[k + FLAG_N] = p;
        }
        if (!flagMesh) return; flagMesh.vertices = flagV; flagMesh.RecalculateNormals(); flagMesh.RecalculateBounds();
        if (flag.childCount >= 2) { flag.GetChild(1).localPosition = Vector3.zero; flag.GetChild(1).localScale = Vector3.one; flag.GetChild(1).localRotation = Quaternion.identity; }
    }
    void LookRet(bool on)
    {
        if (!on) { hud.SetLookRet(false, default, false, 0, ""); return; }
        float ty = D.H(fc.tx, fc.tz); var q = cam.WorldToScreenPoint(HoleData.U(fc.tx, fc.tz, ty));
        float d = Vector2.Distance(new Vector2(fc.tx, fc.tz), b), rise = (ty - D.H(b.x, b.y)) * 3, pd = Vector2.Distance(new Vector2(fc.tx, fc.tz), new Vector2(D.pin[0], D.pin[1]));
        bool fol = fc.follow && !C.putter; string lk = SH.Lie(fc.tx, fc.tz), lie = LieNm(lk);
        string txt = (lie != "" && !C.putter ? lie + " \u00b7 " : "") + (d < 20 ? Mathf.RoundToInt(d * 3) + " ft" : Mathf.RoundToInt(d) + " yds") + (fol ? " carry" : "")
            + (Mathf.Abs(rise) >= 2 ? (rise > 0 ? " \u25b2" : " \u25bc") + Mathf.RoundToInt(Mathf.Abs(rise)) + " ft" : "") + (pd < 25 && pd >= 1 && d > 25 ? " \u00b7 " + Mathf.RoundToInt(pd * 3) + " ft to pin" : "");
        if (fol && landOk) { hud.SetLookRet(true, landPx, true, landRy, txt); return; }
        hud.SetLookRet(q.z >= .3f, q, false, 0, txt);
    }
    void LookTarget(out Vector3 pos, out Vector3 look)
    {
        float pt = fc.read ? READ_PITCH : LookPitch(fc.dist); var f = Dir(fc.yaw); float ty = D.H(fc.tx, fc.tz), hz = fc.dist * Mathf.Cos(pt);
        // look a little past the marker so it sits low in the frame with the ground beyond it in view
        float ah = C.putter || fc.read ? 0 : fc.dist * .2f, ax2 = fc.tx + f.x * ah, az2 = fc.tz + f.y * ah;
        var E1 = HoleData.U(fc.tx - f.x * hz, fc.tz - f.y * hz, ty + fc.dist * Mathf.Sin(pt)); var L1 = HoleData.U(ax2, az2, ty * .6f + D.H(ax2, az2) * .4f);
        var F = fc.fly; if (F == null) { pos = E1; look = L1; return; }
        // along the shot: the camera rides up over the ball's path and comes down behind the landing spot
        float t = Mathf.Clamp01(F.t), s = t * t * (3 - 2 * t), sl = 1 - Mathf.Pow(1 - t, 2.2f), c = Vector2.Distance(new Vector2(fc.tx, fc.tz), new Vector2(F.bx, F.bz));
        pos = Vector3.LerpUnclamped(F.fE, E1, s) + Vector3.up * (Mathf.Sin(Mathf.PI * s) * Mathf.Min(26, 4 + c * .1f)); look = Vector3.LerpUnclamped(F.fL, L1, sl);
    }

    // ---------- the aim (post-chain.js): white dots along the predicted flight (on the ground for a putt), the pulsing gold ring where it
    // lands, the carry beside it (none while the look camera follows it) ----------
    static readonly Color DotC = new Color(1, 1, 1, .9f);
    void Dot(Vector2 g, float h)
    {
        // a bunker with a face (Tiburón): the line turns red from where this shot runs into it (post-chain.js G.lipBlk)
        if (aimBlk == null && CO.bk != null && Lie0 == "sand") { aimBlk = CO.bk.FaceHit(aimLx, aimLz, g.x, g.y, h - .03f); aimLx = g.x; aimLz = g.y; }
        var p = cam.WorldToScreenPoint(HoleData.U(g.x, g.y, h)); if (p.z < .3f) return;
        float k = VfPx / p.z / hud.K; hud.AimDot(p, Mathf.Clamp(.06f * k, 1.4f, 3), aimBlk != null ? new Color(1, 90 / 255f, 70 / 255f, .9f) : DotC);
    }
    GolfGo.Sim.BkFaces.Hit aimBlk; float aimLx, aimLz;
    void DrawAim()
    {
        hud.AimBegin(); aimBlk = null; aimLx = b.x; aimLz = b.y;
        var d = Dir(aim); var pv = new Vector2(-d.y, d.x); Vector2 m; float landD; float y0 = D.H(b.x, b.y) + .03f;
        if (C.putter)
        {
            float Dd = SH.PF != null ? Mathf.Min(MaxDist, PinDist) : MaxDist; m = b + d * Dd; landD = Dd;   // (test putting: the line as far as the cup; the meter's full stroke runs far past it)
            for (int i = 1; i <= 30; i++) { var q = b + d * Dd * (i / 30f); Dot(q, D.H(q.x, q.y) + .05f); }
        }
        else if (Short && swMax > 0 && planC != null)
        {
            var si = Si(); var Mv = SK.ShotMods(C, si); float c2 = (float)planC.carry, ap = (float)(SK.ShotApex(C, c2, si) * Mv.apex);
            for (int i = 1; i <= 60; i++) { float u = i / 36f; var q = b + d * c2 * u; float Y = y0 + ap * ArcH(u); if (u > .5f && Y <= D.H(q.x, q.y)) break; Dot(q, Y); }
            m = new Vector2((float)planC.F.lx, (float)planC.F.ly); landD = Vector2.Distance(m, b);
        }
        else
        {
            var si = Si(); var Mv = SK.ShotMods(C, si); float Dd = MaxDist * (float)Mv.carry, cv = (float)Mv.curve * Dd, ap = (float)(SK.ShotApex(C, Dd, si) * Mv.apex); m = b;
            for (int i = 1; i <= 90; i++)
            {
                float u = i / 36f; var q = b + d * Dd * u + pv * cv * u * u; float Y = y0 + ap * ArcH(u); m = q;
                if (u > .5f && Y <= D.H(q.x, q.y)) break; Dot(q, Y);
            }
            landD = Vector2.Distance(m, b);
        }
        landPt = m;
        // groundEllipse: a ring of 3 yd (a putt's .35) on the ground, at least 13 px across
        float r = C.putter ? .35f : 3, gy = D.H(m.x, m.y) + .02f; var cw = HoleData.U(m.x, m.y, gy); var c = cam.WorldToScreenPoint(cw); bool ring = c.z >= .3f;
        if (ring)
        {
            var fh = cam.transform.forward; fh.y = 0; fh = fh.sqrMagnitude > 1e-6f ? fh.normalized : Vector3.forward;
            var a = cam.WorldToScreenPoint(cw + fh * r); var bb = cam.WorldToScreenPoint(cw - fh * r);
            float k = VfPx / c.z / hud.K, rx = r * k, ry = a.z >= .3f && bb.z >= .3f ? Mathf.Abs(a.y - bb.y) / 2 / hud.K : rx * .3f;
            if (rx < 13) { ry *= 13 / rx; rx = 13; }
            float pulse = 1 + Mathf.Sin(Time.time * 4) * .08f;
            string txt = fc != null && fc.follow && !C.putter ? "" : C.putter ? Mathf.RoundToInt(landD * 3) + " ft" : Mathf.RoundToInt(landD) + " y";
            hud.AimRing(c, rx * pulse, Mathf.Max(ry, 1) * pulse, txt); landPx = c; landRy = Mathf.Max(ry, 1);
        }
        landOk = ring;
        hud.AimEnd(ring);
        if (aimBlk != null)
        {   // WON'T CLEAR THE LIP (or catches the top of it) over the face
            var lp = cam.WorldToScreenPoint(HoleData.U((float)aimBlk.x, (float)aimBlk.y, (float)aimBlk.top + .25f));
            hud.SetLipLabel(lp.z > .3f ? (Vector2?)new Vector2(lp.x, lp.y) : null, aimBlk.below < Mathf.Min(.12f, .2f * (float)aimBlk.fh) ? "CATCHES THE TOP OF THE LIP" : "WON’T CLEAR THE LIP");
        }
        else hud.SetLipLabel(null, null);
    }
    /* the ball after the strike: the web game's own flight, trees, landing, hops, roll and cup (GolfGo.Sim.Ball), stepped at its
       60 a second whatever the screen runs at, so a shot plays out exactly as it would in the web game */
    const float SIM_DT = 1f / 60; Vector2 rollFrom; bool rollWas;
    void StepSim(float dt)
    {
        if (GF != null && swingClock >= 0 && swingClock < launchAt) return;   // the ball waits for the club (impact: IMPACT_T into the swing)
        simAcc += dt;
        /* a rolling ball is drawn between its last two steps (Dec 27 2026): drawn on the steps alone, some frames repeated a spot and others
           jumped two, a stutter on a slow putt. The roll itself is unchanged; when it stops it's drawn exactly where it lies */
        while (simAcc >= SIM_DT && SB.Moving) { rollWas = SB.state == GolfGo.Sim.BallState.Roll; rollFrom = new Vector2((float)SB.x, (float)SB.y); SB.Step(SIM_DT); simAcc -= SIM_DT; }
        b = new Vector2((float)SB.x, (float)SB.y);
        if (rollWas && SB.state == GolfGo.Sim.BallState.Roll && (b - rollFrom).sqrMagnitude < 1) b = Vector2.Lerp(rollFrom, b, Mathf.Clamp01(simAcc / SIM_DT));
        // in the air (flight, hops) the sim's height; rolling, the ground under it (the sim leaves bY where the ball touched down, and
        // the web draws a rolling ball at hAt: an uphill roll was drawn under the turf, the ball "disappearing into the ground")
        bool airNow = SB.state == GolfGo.Sim.BallState.Flight || SB.state == GolfGo.Sim.BallState.Bounce; bY = airNow ? (float)SB.bY : D.H(b.x, b.y);
        if (recOn) { recT += dt; rec.Add(new Vector4(recT, b.x, b.y, airNow ? bY : D.H(b.x, b.y))); }
        {   // each hop coming down after the first landing: a ring too (the web's bounce, t .3)
            float gap = (float)SB.bY - D.H(b.x, b.y);
            if (SB.state == GolfGo.Sim.BallState.Flight || !SB.Moving) hopAir = false;
            else if (SB.state == GolfGo.Sim.BallState.Bounce && gap > .08f) hopAir = true;
            else if (hopAir && (SB.state != GolfGo.Sim.BallState.Bounce || gap < .03f)) { hopAir = false; FxRingAdd(b.x, b.y, .3f, SH.Lie(b.x, b.y) == "sand" ? 1 : 0); }
        }   // (the web: in the air through the hops too)
        if (SB.state == GolfGo.Sim.BallState.Flight && FX != null && !fPutt) FX.Trail(b.x, b.y, bY);
        if (st == S.Flight && SB.state != GolfGo.Sim.BallState.Flight) st = S.Roll;
        var o = SB.outcome;
        if (o != null) for (; evSeen < o.events.Count; evSeen++) { FxEvent(o.events[evSeen], evSeen < o.at.Count ? o.at[evSeen] : null); ShotEvent(o.events[evSeen], o); }
        if (!SB.Moving) Finish(o);
    }
    // ---------- the landing rings (post-chain.js G.fx): where the ball comes down, and each hop after, a ring spreads on the ground
    // (.6 yd growing 3 yd over .6 s, white; sand-coloured in a bunker); into the water four, 2 yd growing 8 over 1.9 s ----------
    readonly List<Vector4> fxR = new List<Vector4>(); bool hopAir;   // (x, y, t, kind: 0 land, 1 sand, 2 splash)
    void FxRingAdd(float x, float y, float t, int kind) { fxR.Add(new Vector4(x, y, t, kind)); }
    void FxRingsDraw(float dt)
    {
        hud.FxBegin();
        for (int i = fxR.Count - 1; i >= 0; i--) { var f = fxR[i]; f.z += dt / (f.w > 1.5f ? 1.9f : .6f); if (f.z >= 1) fxR.RemoveAt(i); else fxR[i] = f; }
        if (!mapView && st != S.Replay)
            foreach (var f in fxR)
            {
                bool spl = f.w > 1.5f; float r = spl ? 2 + f.z * 8 : .6f + f.z * 3;
                if (!GroundEllipse(f.x, f.y, r, 4, out var c, out var rx, out var ry)) continue;
                float a = 1 - f.z; var col = f.w > .5f && !spl ? new Color(240 / 255f, 224 / 255f, 171 / 255f, a) : new Color(1, 1, 1, a * .8f);
                for (int i = 0; i < (spl ? 4 : 1); i++) hud.FxRing(c, rx * (1 + i * .4f), ry * (1 + i * .4f), col);
            }
        hud.FxEnd();
    }
    // camera.js groundEllipse: a ring of r yd on the ground at (x, y) on screen; radii in CSS px, at least minPx across
    bool GroundEllipse(float x, float y, float r, float minPx, out Vector2 c, out float rx, out float ry)
    {
        float gy = D.H(x, y) + .02f; var cw = HoleData.U(x, y, gy); var s3 = cam.WorldToScreenPoint(cw); c = s3; rx = ry = 0;
        if (s3.z < .3f) return false;
        var fh = cam.transform.forward; fh.y = 0; fh = fh.sqrMagnitude > 1e-6f ? fh.normalized : Vector3.forward;
        var a = cam.WorldToScreenPoint(cw + fh * r); var bb = cam.WorldToScreenPoint(cw - fh * r);
        float k = VfPx / s3.z / hud.K; rx = r * k; ry = a.z >= .3f && bb.z >= .3f ? Mathf.Abs(a.y - bb.y) / 2 / hud.K : rx * .3f;
        if (rx < minPx) { ry *= minPx / rx; rx = minPx; }
        ry = Mathf.Max(ry, 1); return true;
    }
    // the effects for what happened on the way: leaves (and now and then birds) through a tree, a pitch mark on the green
    Effects FX; System.Action fxQ;
    void FxEvent(string e, double[] at)
    {
        if (SFX != null)
        {   // the ball's sounds on the way (save-file.js)
            if (e == "trunk" || e == "branch" || e == "cactus") SFX.Tree();
            else if (e == "rustle") SFX.Rustle(Mathf.Clamp(fCarry / 200, .45f, 1));
            else if (e == "pin") SFX.Pin(SB.state == GolfGo.Sim.BallState.Flight ? 1 : SB.state == GolfGo.Sim.BallState.Bounce ? .8f : .35f);
            else if (e == "lip") SFX.Lip();
            else if (e == "rim") SFX.Rim();
            else if (e == "land" || e == "bkover" || e == "bkwall") SFX.Land();
        }
        if ((e == "bkover" || e == "bkwall") && shotInfo.HasValue && SB.faceHit != null) { var I = shotInfo.Value; I.z = Vector2.Distance(new Vector2(I.x, I.y), new Vector2((float)SB.faceHit.x, (float)SB.faceHit.y)); shotInfo = I; }   // (bkFaceStrike: the carry is to the face)
        if (e == "bkwall") FxRingAdd((float)SB.faceHit.x, (float)SB.faceHit.y, 0, 1);
        if (e == "land") { FxRingAdd(b.x, b.y, 0, SH.Lie(b.x, b.y) == "sand" ? 1 : 0); hopAir = false; }
        if (FX == null || at == null) return;
        if (e == "rustle") { FX.Leaves((float)at[0], (float)at[1], (float)at[2], (float)at[3], (float)at[4], 8 + Random.Range(0, 6)); if (at.Length >= 8 && Random.value < .4f) { FX.Birds((float)at[5], (float)at[6], (float)at[7], (float)at[0], (float)at[1], 2 + Random.Range(0, 3), 0); SFX?.Flutter(.6f); } }
        else if (e == "pmark") FX.PitchMark((float)at[0], (float)at[1], (float)at[3], (float)at[4]);
    }
    // the web game's toasts for what happened on the way (save-file.js)
    void ShotEvent(string e, GolfGo.Sim.Outcome o)
    {
        if (e == "trunk") hud.Toast("THWACK!", "Off the trunk", Hud.Hex("#ff9b6a"));
        else if (e == "branch") hud.Toast("TIMBER!", "Knocked down by a branch", Hud.Hex("#ff9b6a"));
        else if (e == "cactus") hud.Toast("OUCH!", "Off a saguaro", Hud.Hex("#ff9b6a"));
        else if (e == "pin" && !fPutt) hud.Toast("OFF THE PIN!", "", Hud.Cream);
        else if (e == "path" && st != S.Holed) hud.Toast("CART PATH!", "", Hud.Hex("#d8d2c4"));
        else if (e == "lip") hud.Toast("LIP OUT!", "", Hud.Hex("#ff9b6a"));
        else if (e == "bkover") hud.Toast("JUST OVER!", "Clipped the top of the lip", Hud.Hex("#f0e0ab"));
        else if (e == "bkwall") hud.Toast(SB.faceHit != null && SB.faceHit.fs == "sod" ? "INTO THE SOD WALL" : "CAUGHT THE LIP", "Not enough height to clear the face", Hud.Hex("#ffb46a"));
        else if (e == "plug") hud.Toast("FRIED EGG!", "Plugged in the sand · only a blast will do", Hud.Hex("#ffb46a"));
        if (o.spinBack && e == "spinback") hud.Toast("SPIN BACK!", "", Hud.Mint);
    }
    // ---------- fast-forward and replay (loop.js, saved-shots.js) ----------
    int ff = 1; float shotAim;
    bool FfActive => st == S.Replay || ((st == S.Flight || st == S.Roll) && (GF == null || swingClock >= launchAt));
    List<Vector4> rec = new List<Vector4>(); float recT; bool recOn, canReplay;
    // the last shot: its flight (t, x, y, height), where he stood, the club and swing
    class LastShot { public List<Vector4> rec; public Vector2 at; public float aim, launchAt, back; public bool holed, putt; public string club, stype; public float[] meter; }
    /* the meter as the player had it (Dec 2026): power set, where the impact tap landed (-9: no tap), the two speeds and the window;
       a replay runs the meter again before the swing, the golfer's backswing following it as it did */
    float[] meterRec;
    LastShot last; S rpPrev; System.Action rpDone; float rpT, rpDur, rpLaunch, rpBack, rpAim; Vector2 rp0;
    void EndRec(bool holedIt)
    {
        if (!recOn) return; recOn = false; rec.Add(new Vector4(recT + .02f, b.x, b.y, D.H(b.x, b.y)));
        last = new LastShot { rec = rec, at = prev, aim = shotAim, launchAt = launchAt - swingPre, back = swingBack, holed = holedIt, putt = fPutt, club = C.id, stype = stype, meter = meterRec };
        canReplay = rec.Count > 6;
        Try("shots", ShotKeep);   // (dailyRecShot / roundRecShot: kept to post with the score)
        Try("saved", HlNote);     // (for ☆ Save in its replay: SavedShots.cs)
    }
    Vector4 ReplayPoint(float t)
    {
        var r = last.rec; if (t <= 0) return r[0];
        for (int i = 1; i < r.Count; i++) if (r[i].x >= t) { var a = r[i - 1]; var q = r[i]; float k = (t - a.x) / ((q.x - a.x) == 0 ? 1 : q.x - a.x); return a + (q - a) * k; }
        return r[r.Count - 1];
    }
    Vector3 ReplayBall() { var p = ReplayPoint(Mathf.Max(0, rpT)); return HoleData.U(p.y, p.z, p.w); }
    void StartReplay(System.Action done = null)
    {
        if (last == null || last.rec.Count < 6) { done?.Invoke(); return; }
        rpPrev = st; rpDone = done; ff = 1; fc = null; mapView = false;
        rpT = -.55f; rpDur = last.rec[last.rec.Count - 1].x; rp0 = last.at; rpAim = last.aim; rpLaunch = last.launchAt; rpBack = last.back;
        if (RpMeter(out float pS, out _, out _)) rpT = pS - .35f;   // (the meter runs first, from the swing's start)
        if (GF != null) { var lc = Clubs.Find(q => q.id == last.club) ?? AllClubs().Find(q => q.id == last.club); GearOn(lc?.kind ?? ""); GF.Setup(last.club, last.putt, last.stype, lc?.tid); if (last.meter != null) GF.Backswing(0, 0, true); }
        st = S.Replay; hud.SetSwing("SWING", 0, false); hud.SetHint(""); hud.AimHide();
        NormalTarget(out camPos, out camLook);   // (the camera cuts to the replay's first view)
    }
    // the replay's meter timeline (rpT seconds, 0 = the ball leaves): power from pS, impact from aS, the tap at tapT (= the swing's start)
    bool RpMeter(out float pS, out float aS, out float tapT)
    {
        pS = aS = tapT = 0; var m = last?.meter; if (m == null || m.Length < 6 || m[2] <= 0 || m[3] <= 0) return false;
        float lk = IMPACT + m[0] * (1 - IMPACT), tp = m[1] > -8 ? IMPACT + m[1] : 0;
        tapT = -rpLaunch - (m[5] > 0 ? .25f + .35f * rpBack : 0); aS = tapT - Mathf.Max(0, lk - tp) / m[3]; pS = aS - Mathf.Max(0, lk - IMPACT) / m[2]; return true;
    }
    void StepReplay(float dt)
    {
        float slow = last.holed && rpT > rpDur - 1.1f ? .5f : 1; rpT += dt * slow;
        if (rpT > rpDur + .9f)
        {
            st = rpPrev; if (st == S.Aim) { hud.SetSwing("SWING", 0, true); swingBack0 = false; PlaceGolfer(); }
            var d = rpDone; rpDone = null; d?.Invoke();
        }
    }
    // replayCamTrail: behind him at the start, then trailing the ball like a live shot (a putt: low behind the ball)
    void ReplayCam(out Vector3 E, out Vector3 L)
    {
        var rp = ReplayPoint(Mathf.Max(0, rpT)); var d = Dir(rpAim); var ga = rp0; float g0 = D.H(ga.x, ga.y), gb = D.H(rp.y, rp.z); var p = new Vector2(rp.y, rp.z);
        if (last.putt)
        {
            if (rpT < .3f) { var e0 = ga - d * 2.6f; var l0 = ga + d * 4; E = HoleData.U(e0.x, e0.y, g0 + 1.4f); L = HoleData.U(l0.x, l0.y, g0); return; }
            var e1 = p - d * 6; E = HoleData.U(e1.x, e1.y, gb + 2.8f); L = HoleData.U(p.x, p.y, gb); return;
        }
        if (rpT < .4f) { if (CamAddress(ga, rpAim, out E, out L)) return; var e0 = ga - d * 13; var l0 = ga + d * 40; E = HoleData.U(e0.x, e0.y, g0 + 5.4f); L = HoleData.U(l0.x, l0.y, g0); return; }
        if (rp.w > gb + .25f) { var e2 = p - d * 31; var l2 = p + d * 8; E = HoleData.U(e2.x, e2.y, rp.w * .55f + gb * .45f + 9); L = HoleData.U(l2.x, l2.y, rp.w * .85f + gb * .15f); return; }
        var e3 = p - d * 20; E = HoleData.U(e3.x, e3.y, gb + 7); L = HoleData.U(p.x, p.y, gb);
    }
    void Finish(GolfGo.Sim.Outcome o)
    {
        if (rangeOn) { RangeFinish(o); return; }   // (the range: Range.cs)
        EndRec(o != null && o.kind == "holed");
        Try("stats", () => StatShotNote(o));   // (StatsFlow.cs: the player's own stats)
        if (o == null) { Stop(); return; }
        if (o.kind == "water" || o.kind == "ob") { Penalty(o.kind); return; }
        if (o.kind == "holed")
        {
            if (o.gimme) { holedHow = "Gimme"; strokes++; hud.Toast("GIMME", "Inside 4 ft · conceded", Hud.Mint); Invoke(nameof(Holed), .7f); st = S.Holed; return; }
            holedHow = o.how; SFX?.Cup(o.how == "Slam dunk" || o.how == "Off the pin" || o.how == "Dunked it"); Holed(); return;
        }
        if (o.spinBack) hud.Toast("SPIN BACK!", "", Hud.Mint);
        buried = o.buried && o.lie == "sand";   // a plugged ball stays plugged: only a blast
        if (o.relief != null)
        {   // on the cart path (Rule 16.1): free relief beside it, or play it off the concrete; the player chooses (pathAsk)
            hud.Toast("ON THE CART PATH", "", Hud.Hex("#d8d2c4")); st = S.Holed; var rel = o.relief; Invoke(nameof(AskPath), 1.1f); pathRel = rel; return;
        }
        else
        {
            string L = o.lie, from = fromLie;
            if (L == "green" && from != "green") hud.Toast(strokes <= D.par - 2 ? "NICE ON!" : "ON THE GREEN", Mathf.RoundToInt(PinDist * 3) + " ft to the cup", Hud.Mint);
            else if (L == "sand" && from != "sand") hud.Toast("BUNKER", "", Hud.Hex("#f0e0ab"));
            else if (L == "fescue" && from != "fescue") hud.Toast(HoleDesert ? "IN THE DESERT" : "IN THE FESCUE", "Tough lie", Hud.Hex("#e3cf7e"));
            else if (L == "dirt" && from != "dirt") hud.Toast("UNDER THE TREES", "Leaves and dirt · tough lie", Hud.Hex("#c9a27a"));
        }
        Stop();
    }
    string holedHow = "", fromLie = "tee"; double[] pathRel;
    void AskPath()
    {
        var p = new Vector2(D.pin[0], D.pin[1]); float dr = Vector2.Distance(new Vector2((float)pathRel[0], (float)pathRel[1]), p); string Lr = SH.Lie(pathRel[0], pathRel[1]);
        var opts = new List<(string, string, bool)> { ("Take free relief", Mathf.RoundToInt(dr) + " yds to the pin · " + LieNm(Lr) + " · dropped beside the path", true),
            ("Play it as it lies", Mathf.RoundToInt(PinDist) + " yds to the pin · Cart path · clean but firm, no spin shots", false) };
        hud.ShowChoice("Cart path · no penalty", "Free relief?", null, opts, k =>
        {
            if (k == 0) { b = new Vector2((float)pathRel[0], (float)pathRel[1]); bY = D.H(b.x, b.y); hud.Toast("FREE RELIEF", "Dropped beside the cart path · " + Mathf.RoundToInt(PinDist) + " yds", Hud.Mint); }
            else hud.Toast("PLAY IT", "Off the cart path", Hud.Hex("#d8d2c4"));
            PrepareShot(true);
        });
    }
    void Penalty(string L)
    {
        strokes++; buried = false; st = S.Holed; hud.SetHint("");
        if (L != "water") { SFX?.Miss(); hud.Toast("OUT OF BOUNDS", "White stakes · +1 stroke · replay from last spot", Hud.Coral); b = prev; bY = D.H(b.x, b.y); Invoke(nameof(Next), 1.6f); return; }   // stroke and distance (Rule 18.2)
        var cx0 = RD.WaterCross(new double[] { prev.x, prev.y }, new List<double[]>(SB.rec) { new[] { (double)b.x, (double)b.y } }, new[] { (double)b.x, (double)b.y });
        reliefStake = CO.StakeAt(cx0[0], cx0[1]);   // red or yellow (Sim/Core.cs StakeAt): yellow has no lateral drop
        hud.Toast("SPLASH!", (reliefStake == "yellow" ? "Yellow" : "Red") + " penalty area · +1 stroke", Hud.SkyC); FX?.Splash(b.x, b.y, fPutt); FxRingAdd(b.x, b.y, 0, 2);
        if (SFX != null) { if (fPutt) SFX.Plop(true); else { SFX.Splash(); SFX.Plop(false); } }
        // Rule 17: where it last crossed into the water, then lateral, back on the line, or stroke and distance; the best is marked
        var at = new[] { (double)b.x, (double)b.y }; var rec = new List<double[]>(SB.rec) { at };
        var opts = RD.ReliefOpts(RD.WaterCross(new double[] { prev.x, prev.y }, rec, at), new double[] { prev.x, prev.y }); var best = GolfGo.Sim.Round.Best(opts);
        reliefOpts = opts; reliefBest = best; Invoke(nameof(AskRelief), 1.5f);
    }
    List<GolfGo.Sim.Round.Relief> reliefOpts; GolfGo.Sim.Round.Relief reliefBest; string reliefStake = "red";
    void AskRelief()
    {
        var L = new List<(string, string, bool)>();
        foreach (var q in reliefOpts) L.Add((q.name, Mathf.RoundToInt((float)q.d) + " yds to the pin · " + LieNm(q.L) + (q.k == "lat" ? " · within two club-lengths" : q.k == "line" ? " · back on the line" : " · stroke and distance"), q == reliefBest));
        hud.ShowChoice((reliefStake == "yellow" ? "Yellow stakes" : "Red stakes") + " · +1 stroke", "Take relief", reliefStake == "yellow" ? "No lateral drop from yellow stakes" : null, L, k =>
        {
            var q = reliefOpts[k]; if ((q.k == "lat" || q.k == "line") && q.C != null) { DropStart(q); return; }   // (the golfer places it: Drop.cs)
            b = new Vector2((float)q.x, (float)q.y); bY = D.H(b.x, b.y);
            hud.Toast(q.k == "replay" ? "REPLAY" : "DROP", q.name + " · " + Mathf.RoundToInt((float)q.d) + " yds", Hud.Mint); PrepareShot(true);
        });
    }
    void Stop()
    {
        st = S.Holed;
        // r3PostCutTime: once the ball is settled the camera cuts back to him for a reaction; the next shot waits for it
        string rk = spec ? null : ReactPick(); float rw = rk != null ? React(rk, rk == "tee" ? 0 : .35f) : 0;
        if (rw > 0) StartCoroutine(AfterReact(Mathf.Max(.9f, rw), () => { if (st == S.Holed && !cardUp) Next(); })); else Invoke(nameof(Next), .9f);
        if (fbNow != null && !rangeOn) { int co = shotInfo.HasValue ? Mathf.RoundToInt(shotInfo.Value.z) : -1; if (FbShow(co)) shotInfo = null; else fbNow = null; }
        if (shotInfo.HasValue) { var I = shotInfo.Value; shotInfo = null; hud.ShotStats(Mathf.RoundToInt(I.z), Mathf.RoundToInt(Vector2.Distance(b, new Vector2(I.x, I.y))), Mathf.RoundToInt(I.w * 3)); }
    }
    Vector4? shotInfo;
    void HeavyToast() => hud.Toast("HEAVY!", "Caught the sand first", Hud.Hex("#ffb46a"));
    void Next() { PrepareShot(true); }
    void Holed()
    {
        st = S.Holed; inCup = true; b = new Vector2(D.pin[0], D.pin[1]); bY = D.H(b.x, b.y) - .08f; int tp = strokes - D.par;
        string nm = strokes == 1 ? "HOLE IN ONE" : tp <= -3 ? "ALBATROSS" : tp == -2 ? "EAGLE" : tp == -1 ? "BIRDIE" : tp == 0 ? "PAR" : tp == 1 ? "BOGEY" : "+" + tp;
        string how = holedHow; holedHow = "";   // holed(): how it dropped, or "Chip-in", or a putt over 20 ft by its length
        if (how == "" && fromLie != "green" && strokes > 1) how = "Chip-in";
        if (how == "" && fromLie == "green") { float d = Vector2.Distance(prev, b) * 3; if (d > 20) how = Mathf.RoundToInt(d) + " ft putt"; }
        if (tp < 0 && SFX != null) SFX.After(.25f, () => SFX.Play("fanfare", 1));   // (a score under par)
        hud.Toast(nm, how, tp < 0 ? Hud.Sun : tp == 0 ? Hud.Mint : Hud.Cream); hud.SetHint(""); hud.SetSwing("SWING", 0, false);
        Record(strokes); shotInfo = null;
        // holed(): an ace, a chip-in or a putt over 25 ft replays on its own (a tap ends it), then the card
        bool highlight = how != "Gimme" && (strokes == 1 || fromLie != "green" || Vector2.Distance(prev, b) * 3 > 25);
        float rx = React(ReactHoled(tp, how), .9f);
        if (highlight && canReplay && !spec) StartCoroutine(AfterReact(Mathf.Max(1.6f, rx), () => { if (st == S.Holed && !cardUp) StartReplay(() => Invoke(nameof(HoleDone), .5f)); }));
        else StartCoroutine(AfterReact(Mathf.Max(2.3f, rx), () => { if (st == S.Holed && !cardUp) HoleDone(); }));
    }
    // ---------- the round's framing (save-file.js): the hole intro, the scorecard, the 10-stroke pick-up, the saved round ----------
    [System.Serializable] class TeeSet { public string n, c; public int y; public float[] h; }   // (export_tees.js: name, marker colour, course yards, per hole dx, dy, yards from the back tee)
    [System.Serializable] class TipsData { public string line, name, fine, town, tees, amb; public string[] tips; public int[] par, yards; public int cover; public bool desert; public TeeSet[] teeSets; public bool mix; public string rtown; public string[] towns, ambs; public int[] deserts, covers; }   // (yards, amb, cover, desert: export_extras.js; mix and the per hole lists: a Dream course, pipeline/dream)
    static TipsData tipsD; static TipsData Tips { get { if (tipsD == null) { var ta = CourseStore.Load<TextAsset>(CourseId + "/tips"); if (ta != null) tipsD = JsonUtility.FromJson<TipsData>(ta.text); } return tipsD; } }   // (null for a course not downloaded yet: the home screen can have one picked)
    /* a Dream course (pipeline/dream, tips.json "mix"): its holes come from other courses, so each hole brings its own town, sound
       region, desert and cover, ground textures and flag (hNN_turf_g etc.); every other course keeps the course's own */
    static bool Mix => Tips != null && Tips.mix;
    static T1 PerHole<T1>(T1[] a, int i, T1 d) => Mix && a != null && i >= 0 && i < a.Length ? a[i] : d;
    string HoleTown => rangeOn ? (Mix ? Tips.rtown ?? Tips.town : Tips?.town) : PerHole(Tips?.towns, hi, Tips?.town);
    string HoleAmb => PerHole(Tips?.ambs, rangeOn ? -1 : hi, Tips?.amb);
    bool HoleDesert => Tips != null && (rangeOn || !Mix ? Tips.desert : PerHole(Tips.deserts, hi, 0) == 1);
    int HoleCover => Tips == null ? 0 : rangeOn || !Mix ? Tips.cover : PerHole(Tips.covers, hi, Tips.cover);
    string CourseTexPath(string n) => Mix ? HolePath("_" + n) : CourseId + "/" + n;
    static readonly string[] HOWTO = {
        "<color=#c0542f><b>Aim:</b></color> drag the screen left or right (or use the arrows) to turn. The ring and dotted arc show where a full-power shot lands.",
        "<color=#c0542f><b>Look:</b></color> tap the eye (or pinch the screen) to scout the hole. Drag to move, pinch to zoom, twist to turn, and tap Green to read the putting surface.",
        "<color=#c0542f><b>Pick a shot</b></color> above the meter: Full, Punch (low, runs, stays under branches), Pitch, Chip (low runner) or Flop (sky-high, stops dead).",
        "<color=#c0542f><b>Tap Swing</b></color> to start, then <color=#c0542f><b>tap again</b></color> to set power as the marker runs right.",
        "<color=#c0542f><b>Tap a third time</b></color> right on the white impact line as it comes back. Early hooks left, late slices right." };
    bool intro, resuming, cardUp;
    // #introM: the hole, its par, length and wind, the tip; on the 1st also how to play and the fine print; the whole hole behind it
    void ShowIntro()
    {
        intro = true; mapView = true; fc = null; bool canRange = hi == 0 && !practice && !spec && !rangeOn && RangeHere;   // (#iRange: the 1st tee of a round or the daily)
        var T = Tips; string tip = T != null && T.tips != null && hi < T.tips.Length ? T.tips[hi] : "";
        var c = new Hud.Paper
        {
            // (HudLook: the hole's number in the medallion; par, yards, wind and the round so far as stat tiles)
            eyebrow = (practice ? "Practice · " : daily ? "Daily round · " : "") + (T?.line ?? CourseName), medal = hi + 1,
            stats = holesDone > 0 && !practice
                ? new[] { (D.par.ToString(), "Par", false), (D.len.ToString(), "Yards", false), (windMph >= .5 ? Mathf.RoundToInt((float)windMph) + "" : "0", "Wind mph", false), (DiffStr(roundDiff), "Thru " + holesDone, true) }
                : new[] { (D.par.ToString(), "Par", false), (D.len.ToString(), "Yards", false), (windMph >= .5 ? Mathf.RoundToInt((float)windMph) + "" : "0", "Wind mph", false) },
            tip = tip, fine = hi == 0 ? T?.fine : null, howto = hi == 0 ? HOWTO : null, buttons = canRange ? new[] { "!Tee off", "~Hit the range", "_Menu" } : new[] { "!Tee off", "_Menu" }
        };
        hud.ShowPaper(c, k => { intro = false; mapView = false; if (canRange && k == 1) { RangeGo(); return; } if (k == (canRange ? 2 : 1)) Menu(); });
    }
    void Record(int s)
    {
        if (practice) return;
        if (scores[hi] == 0) { scores[hi] = s; pars[hi] = D.par; roundDiff += s - D.par; holesDone++; }
        Try("stats", StatHoleNote);   // (before the save: a hole recorded twice counts once, one never recorded is lost)
        if (hi < NH - 1) SaveRound(true);
    }
    // pickUp: the 10-stroke limit
    void PickUp()
    {
        st = S.Holed; strokes = 10; Record(10); hud.Toast("PICKED UP", "10-stroke limit", Hud.Cream); hud.SetSwing("SWING", 0, false); hud.SetHint("");
        CancelInvoke(nameof(HoleDone)); Invoke(nameof(HoleDone), 1.6f);
    }
    // the saved round (saveGame / loadSave): after every shot and at each hole's end; Continue round on the next launch
    // pin rules for this round (v3 since Dec 2026; a save without pv is v2) and the app's v3 spots (Resources/pins_v3.json, export_pins3.js)
    int pinV = 4;
    // a pond's stake colour set by hand (Resources/stakes.json = the web's STAKE_FIX): {"<course>": {"<hole 1-18>": [[x, y, "red"|"yellow"], ...]}}
    static Dictionary<string, object> stakes;
    static List<(double x, double y, string col)> StakeFix(string cid, int hole)
    {
        try
        {
            if (stakes == null) { var ta = Resources.Load<TextAsset>("stakes"); stakes = ta != null ? (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text) : new Dictionary<string, object>(); }
            if (cid == null || !stakes.TryGetValue(cid, out var co) || !(co is Dictionary<string, object> H) || !H.TryGetValue((hole + 1).ToString(), out var lo) || !(lo is List<object> L)) return null;
            var o = new List<(double, double, string)>(); var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var e in L) { var q = (List<object>)e; o.Add((System.Convert.ToDouble(q[0], ci), System.Convert.ToDouble(q[1], ci), (string)q[2])); }
            return o;
        }
        catch { return null; }
    }
    static readonly int PIN_V3_DAY = DailyNum("2026-12-19");
    static Dictionary<string, object> pins3;
    static double[][] Pins3(string cid, int hole)
    {
        try
        {
            if (pins3 == null) { var ta = Resources.Load<TextAsset>("pins_v3"); pins3 = ta != null ? (Dictionary<string, object>)GolfGo.Sim.MiniJson.Parse(ta.text) : new Dictionary<string, object>(); }
            if (cid == null || !pins3.TryGetValue(cid, out var co) || !(co is List<object> holes) || hole < 0 || hole >= holes.Count || !(holes[hole] is List<object> L) || L.Count == 0) return null;
            var P = new double[L.Count][]; var ci = System.Globalization.CultureInfo.InvariantCulture;
            for (int k = 0; k < L.Count; k++) { var q = (List<object>)L[k]; P[k] = new[] { System.Convert.ToDouble(q[0], ci), System.Convert.ToDouble(q[1], ci) }; }
            return P;
        }
        catch { return null; }
    }
    [System.Serializable] class Save { public long t; public int v = 1, pv, seed, hi, strokes, wx, tee; public int[] scores, pars; public float bx, by, px, py, windA, windMph; public bool mid, bur; public string course; public Pend pend; }
    void SaveRound(bool holeDone, Pend pend = null)
    {
        var sv = new Save { pv = pinV, seed = roundSeed, hi = holeDone ? hi + 1 : hi, strokes = holeDone ? 0 : strokes, wx = gLook != null ? gLook.wx : 0, scores = (int[])scores.Clone(), pars = (int[])pars.Clone(),
            bx = b.x, by = b.y, px = prev.x, py = prev.y, windA = (float)windA, windMph = (float)windMph, mid = !holeDone && (strokes > 0 || pend != null), bur = !holeDone && buried, course = CourseId, pend = pend, tee = TEE, t = System.DateTime.UtcNow.Ticks };
        if (spec || rangeOn) return;   // (watching someone's round, or the range: nothing of it is saved)
        if (daily) { SaveDaily(holeDone, pend); return; }   // (the daily round is saved on its own)
        if (practice) return;   // (a practice hole is never the saved round)
        try { PlayerPrefs.SetString("round:" + CourseId, JsonUtility.ToJson(sv)); SaveIndex(CourseId, true); PlayerPrefs.Save(); } catch { }
    }
    /* one saved round per course (save-file.js CUR.saveKey, Dec 2026): "round:<course>", with the list of courses that have one in
       "rounds". The old single save ("round", before Dec) moves to its course's key the first time it's read. */
    static List<string> SaveIds() { var s = PlayerPrefs.GetString("rounds", ""); return s == "" ? new List<string>() : new List<string>(s.Split(',')); }
    static void SaveIndex(string cid, bool on) { var L = SaveIds(); L.Remove(cid); if (on) L.Insert(0, cid); PlayerPrefs.SetString("rounds", string.Join(",", L)); }
    static void SaveMigrate()
    {
        var j = PlayerPrefs.GetString("round", ""); if (j == "") return;
        try { var sv = JsonUtility.FromJson<Save>(j); string c = sv != null && !string.IsNullOrEmpty(sv.course) ? sv.course : "troy"; if (sv != null && !PlayerPrefs.HasKey("round:" + c)) { PlayerPrefs.SetString("round:" + c, j); SaveIndex(c, true); } } catch { }
        PlayerPrefs.DeleteKey("round"); PlayerPrefs.Save();
    }
    // every course's saved round, the most recent first
    static List<Save> AllSaves() { SaveMigrate(); var R = new List<Save>(); foreach (var c in SaveIds()) { var sv = LoadSave(c); if (sv != null) R.Add(sv); } R.Sort((a, b) => b.t.CompareTo(a.t)); return R; }
    static Save LoadSave(string cid)
    {
        try { SaveMigrate(); var j = PlayerPrefs.GetString("round:" + cid, ""); if (j == "") return null; var sv = JsonUtility.FromJson<Save>(j); if (sv != null && string.IsNullOrEmpty(sv.course)) sv.course = "troy"; return sv != null && sv.v == 1 && sv.hi >= 0 && sv.hi < 18 && sv.scores != null && sv.scores.Length == 18 && sv.pars != null && sv.pars.Length == 18 ? sv : null; }
        catch { return null; }
    }
    static void ClearSave(string cid) { PlayerPrefs.DeleteKey("round:" + cid); SaveIndex(cid, false); PlayerPrefs.Save(); }
    // the launch with a round saved: the hole behind, and Continue round / New round
    void Welcome(Save sv)
    {
        ResumeRound(sv);
        var c = new Hud.Paper
        {
            eyebrow = Tips?.line ?? CourseName, title = "Welcome back",
            note = "Your round is saved: hole " + (sv.hi + 1) + ", stroke " + (sv.mid ? sv.strokes + 1 : 1) + (holesDone > 0 ? " · " + DiffStr(roundDiff) + " through " + holesDone : "") + ".",
            buttons = new[] { "!Continue round", "~New round" }
        };
        hud.ShowPaper(c, k => { if (k == 1) { ClearSave(CourseId); NewRound(); } else hud.Toast("WELCOME BACK", "Hole " + (hi + 1) + " · stroke " + (strokes + 1), Hud.Mint); });
    }
    void ResumeRound(Save sv, bool live = true)   // live: on screen (not the hole loaded quietly behind the home screen), so a swing left mid-air is finished
    {
        SetCourse(sv.course); practice = false; daily = false; TEE = Mathf.Clamp(sv.tee, 0, 2); CancelInvoke(); hud.HideChoice(); hud.HidePaper(); roundSeed = sv.seed; pinV = sv.pv > 0 ? sv.pv : 2; roundDiff = 0; holesDone = 0;
        for (int k = 0; k < 18; k++) { scores[k] = sv.scores[k]; pars[k] = sv.pars[k]; if (scores[k] > 0) { roundDiff += scores[k] - pars[k]; holesDone++; } }
        if (gLook != null && gLook.Ok) Try("weather", () => gLook.Weather(Mathf.Clamp(sv.wx, 0, GolfGoLook.WX.Length - 1)));
        resuming = true; LoadHole(sv.hi); resuming = false;
        if (sv.mid && sv.strokes > 0)
        {
            strokes = sv.strokes; b = new Vector2(sv.bx, sv.by); prev = new Vector2(sv.px, sv.py); bY = D.H(b.x, b.y); fromLie = Lie0; buried = sv.bur;
            windA = sv.windA; windMph = sv.windMph; var o = RD.Prepare(b.x, b.y, buried, windA, windMph); aim = (float)o.aim; ci = o.club; stype = o.stype;
            PrepareShot(false); camPos = Vector3.zero; SaveRound(false, sv.pend != null && sv.pend.on ? sv.pend : null);   // (loading the hole saved its start: put the stroke back)
        }
        else if (sv.pend != null && sv.pend.on) SaveRound(false, sv.pend);   // (a tee shot in the air: loading the hole saved it without the swing)
        if (live) PendResume(sv.pend);
    }
    // #cardM: after each hole (and from the menu): the hole's result, both nines with the marks, the round so far
    Hud.Paper CardBase() => new Hud.Paper { pars = ParsFull(), scores = (int[])scores.Clone(), totalPar = TotalPar(), legend = "Circle birdie · double circle eagle or better · square bogey · double square double or worse" };
    // the course's holes: 18, or fewer on a short course (The Sandbox: 17 par 3s; recCanPost counts a short course's full round)
    static int NH => Mathf.Clamp(Tips?.par != null && Tips.par.Length > 0 ? Tips.par.Length : 18, 1, 18);
    int[] ParsFull() { var p = new int[18]; var T = Tips; for (int k = 0; k < 18; k++) p[k] = pars[k] > 0 ? pars[k] : T != null && T.par != null && k < T.par.Length ? T.par[k] : 0; return p; }
    int TotalPar() { int t = 0; foreach (var p in ParsFull()) t += p; return t; }
    static string Cap1(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

    // ---------- the round (stage 5): Troy Burne's 18 in order, the web game's Quick play pins and wind ----------
    void DailyEndCard()
    {
        cardUp = true; var c = CardBase(); c.eyebrow = "Daily round · " + DayNice(dailyDayCur); c.title = Total() + " (" + DiffStr(roundDiff) + ")";
        c.note = "Your official round for today. It’s on the leaderboard: see where you stand."; c.buttons = new[] { "!Leaderboard", "~Share my score", "_Home" };
        hud.ShowPaper(c, k => { if (k == 1) { DailyShare(); DailyEndCard(); return; } cardUp = false; daily = false; if (k == 0) OpenBoard(dailyDayCur); else ShowHome(); });
    }
    string endKey, endNote;
    /* tees (input.js pickCourse / teeGo, hole-construction-from-the.js teeSpotsOf): each course's back set and the two others from its
       scorecard. Unity's holes are built round the back tee; the other sets move the ball's start (and the tee box the driver plays
       from) to where their tee is, and the hole's yards with it. Chosen when a round starts; kept with the saved round. The daily,
       course records and personal bests are from the back tees only, as on the web. */
    static int TEE;
    int[] YardsNow() { var s = Tips?.teeSets; int t = daily ? 0 : TEE; if (t <= 0 || s == null || t >= s.Length || s[t].h == null) return Tips?.yards; var y = new int[18]; for (int k = 0; k < 18 && k * 3 + 2 < s[t].h.Length; k++) y[k] = Mathf.RoundToInt(s[t].h[k * 3 + 2]); return y; }
    static string TeeName(int t) { var s = Tips?.teeSets; return s != null && t < s.Length ? s[t].n : t == 0 ? (Tips?.tees ?? "Back tees") : t == 1 ? "Middle tees" : "Forward tees"; }
    void TeeApply(int i)
    {
        int t = daily || spec ? 0 : TEE; var s = Tips?.teeSets; if (t <= 0 || s == null || t >= s.Length || s[t].h == null || s[t].h.Length < i * 3 + 3) return;
        float dx = s[t].h[i * 3], dy = s[t].h[i * 3 + 1]; int yd = Mathf.RoundToInt(s[t].h[i * 3 + 2]);
        D.tee = new[] { D.tee[0] + dx, D.tee[1] + dy }; D.len = yd;
        CO.tee = new double[] { D.tee[0], D.tee[1] }; CO.line0 = new double[] { D.tee[0], D.tee[1] };
    }
    // the tee choice before a new round (#teeM): each set with its marker colour and the course's yards from it
    void PickTees(System.Action go)
    {
        var s = Tips?.teeSets; if (s == null || s.Length < 2) { TEE = 0; go(); return; }
        var opts = new List<(string, string, bool)>(); for (int t = 0; t < s.Length; t++) opts.Add((s[t].n, s[t].y.ToString("N0") + " yds" + (t == 0 ? " · course records count from here" : ""), t == TEE));
        hud.ShowChoice(CourseName, "Choose your tees", null, opts, k => { SFX?.Tick(); TEE = k; hud.HideChoice(); go(); });
    }
    void NewRound()
    {
        CancelInvoke(); hud.HideChoice(); hud.HidePaper(); cardUp = false; practice = false; daily = false; pinV = 4; roundSeed = FreshSeed(); roundDiff = 0; holesDone = 0; NewWeather();
        for (int k = 0; k < 18; k++) { scores[k] = 0; pars[k] = 0; }
        LoadHole(0);
    }
    void LoadHole(int i)
    {
        CancelInvoke(); pendRes = false; lifeC = null; routineKey = null; if (drop != null) DropEnd(); hud.HideChoice(); hud.HidePaper(); hud.HideStats(); hud.HideShotCard(); fbNow = null; fxR.Clear(); hopAir = false; cardUp = false; inCup = false; shotInfo = null; hi = i; canReplay = false; recOn = false; if (st == S.Replay) st = S.Aim;
        PfHoleStart();   // (the performance report's line for this hole: PerfReport.cs)
        D = HoleData.Load(HolePath(""));
        CO = new GolfGo.Sim.Course(CourseStore.Load<TextAsset>(HolePath("")).text);
        { var bt = CourseStore.Load<TextAsset>(HolePath("_bk")); CO.bk = bt != null ? GolfGo.Sim.BkFaces.Parse(bt.text) : null; D.bk = CO.bk; }   // (built bunker faces: Bunkers.cs)
        CO.StakeFix = StakeFix(CourseId, i);   // (a pond's stake colour set by hand: Resources/stakes.json, the web's STAKE_FIX)
        // pinIndex: one of the hole's pin spots, from the round's seed. v4: four, well apart (Pins.cs). v3 (Dec 2026): up to six spots from pins_v3.json; v2: the course
        // file's three. Daily rounds before PIN_V3_DAY, older saved rounds, posted rounds and saved shots keep v2 (pinVer in terrain-height.js)
        { int pv = daily && dailyDayCur != null ? (DailyNum(dailyDayCur) >= PIN_V4_DAY ? 4 : DailyNum(dailyDayCur) >= PIN_V3_DAY ? 3 : 2) : pinV; var P4 = pv >= 4 ? Pins4(CourseId, i) : null; double[][] P = pv >= 3 ? Pins3(CourseId, i) : null;
          if (P4 != null) { P = P4; }
          else if (P == null && CO.pins != null && CO.pins.Length == 3) P = CO.pins;
          if (P != null && P.Length > 0) { int n = P.Length, k = (int)System.Math.Floor(new GolfGo.Sim.Rng(daily ? DailyPinSeed(i) : roundSeed + i * 7919).Next() * n) % n; CO.pin = new[] { P[k][0], P[k][1] }; } }
        D.pin = new[] { (float)CO.pin[0], (float)CO.pin[1] };
        TeeApply(i);
        SK = new GolfGo.Sim.Strike(TU, CO) { Cm = GolferMods(golferId) };   // the golfer's own game (charMods)
        SH = new GolfGo.Sim.SimHole(CourseStore.Load<TextAsset>(HolePath("_sim")).text); SB = new GolfGo.Sim.Ball(SH, CO, SK); SG = new GolfGo.Sim.Short(SK, SH, CO); PT = new GolfGo.Sim.Putt(SK, SH, CO);
        RD = new GolfGo.Sim.Round(SK, SH, CO, SG, PT); RD.SetClubs(Clubs);
        var w = GolfGo.Sim.Round.HoleWind(roundSeed, i); windA = w.a; windMph = w.mph;
        BuildHole(); Try("range", RangeBuild); Resources.UnloadUnusedAssets();   // (the last hole's 4K textures go)
        FX = new Effects(D); fxQ = null;   // (a new hole: no divots, marks or bits from the last)
        strokes = 0; buried = false; b = new Vector2(D.tee[0], D.tee[1]); prev = b; bY = D.H(b.x, b.y); fromLie = "tee";
        PrepareShot(true);
        Try("warm-up", WarmHole);   // (PerfLab.cs: the hole's shaders get ready behind the hole card, not on the first shot)
        if (!resuming) ShowIntro();
    }
    void HoleDone()
    {
        if (practice) { PracticeDone(); return; }
        cardUp = true; bool last = hi >= NH - 1; int s0 = scores[hi]; var c = CardBase(); var btn = new List<string>();
        if (last && daily)
        {   // the daily round's end: posted to the day's leaderboard
            DailyFinish(); DailyEndCard(); return;
        }
        if (last)
        {   // the round's end: the total, a personal best on this device (back tees only on the web; Unity plays one set)
            ClearSave(CourseId); int tot = Total(); string ek = CourseId + "|" + roundSeed;
            if (endKey != ek)
            {   // (once per round: the card comes back after a replay or the records)
                string bk = CourseId == "troy" ? "troyburne-best-18" : "best-18-" + CourseId; int best = PlayerPrefs.GetInt(bk, 0); bool isBest = TEE == 0 && !RoundPuttTest && (best == 0 || tot < best); if (isBest) PlayerPrefs.SetInt(bk, tot);
                endNote = RoundPuttTest ? "Played with the test putting, so it doesn’t count for course records, personal bests or your stats." : TEE > 0 ? "Played from the " + TeeName(TEE) + ". Course records and personal bests count from the " + TeeName(0) + " only." : isBest ? (best > 0 ? "New personal best — beat your old " + best + "." : "First round in the books. Go again and beat it.") : "Personal best on this device: " + best + "."; endKey = ek;
            }
            c.eyebrow = "Round complete"; c.title = tot + " (" + DiffStr(roundDiff) + ")"; c.note = endNote;
            RecOffer(tot); if (recPend != null) btn.Add(recPend.done || recPend.auto ? "~See " + CourseName + " records" : "%Post to " + CourseName + " records");   // (% : the button shows the post's progress, HudCraft 6)   // recCanPost: a full Quick play round
        }
        else
        {
            c.eyebrow = "Hole " + (hi + 1) + " · " + s0 + (s0 == 1 ? " stroke" : " strokes"); c.title = Cap1(ScoreName(s0, pars[hi]));
            c.note = "Round so far: " + DiffStr(roundDiff) + " through " + (hi + 1) + "." + (hi == 8 ? " That’s the front nine — on to the back." : "");
        }
        if (canReplay) btn.Add("~▶ Watch replay");
        btn.Add(last ? "!Play again" : "!Next hole"); btn.Add("_Menu"); c.buttons = btn.ToArray();
        hud.ShowPaper(c, k =>
        {
            var a = btn[k].Substring(1);
            if (a.EndsWith("Watch replay")) { StartReplay(HoleDone); return; }
            if (a.EndsWith(" records")) { RecPost(); return; }
            cardUp = false;
            if (a == "Menu") { cardUp = true; Menu(); return; }
            if (last) NewRound(); else LoadHole(hi + 1);
        });
    }
    string NextPar() { try { return HoleData.Load(CourseId + "/h" + (hi + 2).ToString("00")).par.ToString(); } catch { return "?"; } }
    int Total() { int t = 0; for (int k = 0; k < 18; k++) t += scores[k]; return t; }
    static string DiffStr(int d) => d == 0 ? "E" : d > 0 ? "+" + d : d.ToString();
    static string ScoreName(int s, int par) { int tp = s - par; return s == 1 ? "Hole in one" : tp <= -3 ? "Albatross" : tp == -2 ? "Eagle" : tp == -1 ? "Birdie" : tp == 0 ? "Par" : tp == 1 ? "Bogey" : tp == 2 ? "Double bogey" : "+" + tp; }
    // the scorecard (pause menu / after a hole): hole, par, score, in two nines
    void ShowCard(bool afterHole)
    {
        if (afterHole) { HoleDone(); return; }
        var c = CardBase(); c.yards = YardsNow(); c.cur = st == S.Holed && scores[hi] > 0 ? -1 : hi; c.eyebrow = (Tips?.name ?? CourseName) + " · " + (holesDone >= NH ? "Final" : "Thru " + holesDone); c.title = "Round " + DiffStr(roundDiff);
        c.note = holesDone > 0 ? Total() + " strokes through " + holesDone + (holesDone == 1 ? " hole." : " holes.") : "No holes finished yet.";
        c.buttons = daily ? new[] { "!Back to the hole" } : new[] { "!Back to the hole", "~New round" };
        hud.ShowPaper(c, k => { if (k == 1) { ClearSave(CourseId); NewRound(); } else if (cardUp && st == S.Holed) HoleDone(); });
    }
    // openChars: the golfer screen (golfers.js CHARS: the three in the app)
    static readonly Dictionary<string, (string nick, string blurb, int[] st, string trait, string traitD)> GolferBio = new Dictionary<string, (string, string, int[], string, string)> {
        { "ch06", ("College athlete, headphones on", "Long, smooth and locked in with his playlist. A pure iron player whose chipping and putting have not caught up yet.", new[] { 8, 8, 5, 3, 3, 6 }, "Pure striker", "His irons and hybrids stray 15% less.") },
        { "ch28", ("Club pro on his day off", "Teaches all week and finally gets to play for himself. A tour-quality swing with the long clubs.", new[] { 8, 8, 5, 3, 5, 4 }, "Pro swing", "His driver and woods stray 15% less.") },
        { "ch42", ("Summer job at the range", "Picks the range every morning and hits the leftovers every night. All speed and swagger; the short game can wait.", new[] { 8, 3, 8, 5, 3, 6 }, "Range rat", "Perfect strikes: +5% carry with woods (not 3%), and iron shots bite harder.") } };
    void PickGolfer(System.Action back = null)
    {
        var L = new List<Hud.GolferInfo>();
        foreach (var g in Golfers) { var bio = GolferBio[g[0]]; L.Add(new Hud.GolferInfo { id = g[0], name = g[1], nick = bio.nick, blurb = bio.blurb, st = bio.st, trait = bio.trait, traitD = bio.traitD, pic = Resources.Load<Texture2D>("golfers/" + g[0] + "_pic") }); }
        hud.ShowGolfers(L, golferId, golferId, id => { if (id != golferId) LoadGolfer(id); PlaceGolfer(); if (homeUp) RefreshHome(true); else back?.Invoke(); }, () => { if (homeUp) RefreshHome(true); else back?.Invoke(); });
    }
    void Menu()
    {
        if (spec) { SpecEnd(true); return; }   // (watching: the menu button leaves)
        if (pendRes || hud.ChoiceOpen || !(st == S.Aim || st == S.Holed)) return;
        string gName = System.Array.Find(Golfers, g => g[0] == golferId)?[1] ?? golferId;
        int par = D != null ? D.par : 0, yd = D != null ? D.len : 0; var T = Tips;
        string tees = !daily && T?.teeSets != null && TEE < T.teeSets.Length && T.teeSets.Length > 1 ? " · " + T.teeSets[TEE].n : "";
        var d = new Hud.PauseCard
        {
            eyebrow = rangeOn ? "PAUSED · DRIVING RANGE" : practice ? "PAUSED · PRACTICE" : daily ? "PAUSED · DAILY ROUND" : "PAUSED",
            title = CourseName,
            sub = rangeOn ? "Every ball comes back to the mat" : "Hole " + (hi + 1) + " · Par " + par + " · " + yd + " yds" + tees,
            stats = practice || rangeOn ? null : new[] { ((hi + 1) + "/" + NH, "Hole"), (holesDone > 0 ? DiffStr(roundDiff) : "E", "Score"), (holesDone.ToString(), "Thru") },
            tiles = new[] {
                ("card", "Scorecard", practice ? "No round in practice" : "Every hole so far"),
                ("settings", "Settings", "Sound, swing, cameras"),
                ("golfer", "Golfer", gName),
                ("yards", "Yardages", "Your bag's carries"),
                ("help", "Help & FAQ", "How things work"),
                ("feedback", "Feedback", "A bug or an idea") },
            wide = daily && !practice && !rangeOn ? ("board", "Today’s leaderboard", "Who’s played, and the score to beat") : ((string, string, string)?)null,
            links = practice && !rangeOn ? new[] { ("restart", "Restart hole") } : null,
            quitNote = rangeOn ? "Back to the course from Leave range." : practice ? "Practice isn’t saved." : daily ? "Today’s round is saved. Pick it up from the Daily round button." : "Your round is saved. Continue it any time from the home screen."
        };
        hud.ShowPause(d, e =>
        {
            SFX?.Tick();
            switch (e)
            {
                case "resume": hud.HidePaper(); if (cardUp && st == S.Holed) HoleDone(); break;
                case "board": hud.HidePaper(); OpenBoard(dailyDayCur, () => Menu()); break;
                case "card": if (practice) return; hud.HidePaper(); ShowCard(false); break;
                case "golfer": hud.HidePaper(); PickGolfer(); break;
                case "yards": hud.HidePaper(); Yardages(() => Menu()); break;
                case "settings": Settings(); break;
                case "feedback": hud.HidePaper(); FeedbackForm(menuShot, () => Menu()); break;
                case "help": hud.HidePaper(); OpenFaq(-1, () => Menu()); break;
                case "restart": hud.HidePaper(); if (practice) LoadHole(hi); break;
                case "home": hud.HidePaper(); if (rangeOn) { RangeLeave(); } if (!practice && st != S.Holed) SaveRound(false); ShowHome(); break;
            }
        });
    }
    // the settings card (from the pause card and the home screen): each setting's choices side by side; a tap takes effect at once
    void Settings(bool fromHome = false)
    {
        bool snd = AudioListener.volume > 0, dk = PlayerPrefs.GetInt("grid", 0) == 1, fps = PlayerPrefs.GetInt("fps2", 0) == 1; float z = TRZ;
        var rows = new List<Hud.SetRow> {
            new Hud.SetRow { label = "Sound", opts = new[] { "On", "Off" }, on = snd ? 0 : 1 },
            new Hud.SetRow { label = "Swing", opts = new[] { "With meter", "After taps" }, on = SwAfterSet ? 1 : 0 },
            new Hud.SetRow { label = "Ball flight", opts = new[] { "Trail", "TV view" }, on = FlyTv ? 1 : 0 },
            new Hud.SetRow { label = "Flight zoom", opts = new[] { "Standard", "Closer", "Closest" }, on = z >= 1.5f ? 2 : z >= 1.3f ? 1 : 0 },
            new Hud.SetRow { label = "Graphics", opts = new[] { "Enhanced", "Standard", "Low" }, on = GfxLow ? 2 : GolfGoLook.Enhanced || HeatDown ? 0 : 1, note = HeatDown ? "The phone is warm, so Enhanced is playing with the Standard look until it cools" : GfxLow ? "Low: less grass, simpler shadows and trees, no water reflections. Easiest on older phones and battery" : null },
            new Hud.SetRow { label = "Grid lines", opts = new[] { "Standard", "Darker" }, on = dk ? 1 : 0 },
            new Hud.SetRow { label = "Frame rate", opts = new[] { "60", "120" }, on = Fps120 ? 1 : 0, note = "120 is smoother on ProMotion phones but warms the phone sooner" },
            new Hud.SetRow { label = "Show FPS", opts = new[] { "On", "Off" }, on = fps ? 0 : 1 },
            new Hud.SetRow { label = "Shot feedback", opts = new[] { "On", "Off" }, on = ShotFbOn ? 0 : 1, note = "After each shot: power, timing, and what the lie, wind, slope and strike did" },
            new Hud.SetRow { label = "Vibration", opts = new[] { "On", "Off" }, on = Haptics.On ? 0 : 1 },
            new Hud.SetRow { label = "Mini-map", opts = new[] { "On", "Off" }, on = MiniOn ? 0 : 1 } };
        if (fps) rows.Add(new Hud.SetRow { label = "Test switches", opts = new[] { "Open" }, on = -1, note = "The putting test, and parts of the picture on or off" });   // (PerfLab.cs: only with Show FPS on)
        hud.ShowSettings(fromHome ? "HOME" : "PAUSED", rows, (r, k) =>
        {
            SFX?.Tick();
            switch (r)
            {
                case 0: AudioListener.volume = k == 0 ? 1 : 0; PlayerPrefs.SetInt("sound", k == 0 ? 1 : 0); hud.SoundChanged(); break;
                case 1: PlayerPrefs.SetInt("swt", k); break;
                case 2: FlyTv = k == 1; tvF = null; tvCut = false; break;
                case 3: PlayerPrefs.SetFloat("trz", k == 2 ? 1.5f : k == 1 ? 1.3f : 1); break;
                case 4: { int g = k == 0 ? 1 : k == 1 ? 0 : 2; PlayerPrefs.SetInt("gfx", g); HeatDown = false; ApplyGfx(g); break; }
                case 5: PlayerPrefs.SetInt("grid", k); break;
                case 6: PlayerPrefs.SetInt("fps120", k); HeatFps = false; Application.targetFrameRate = k == 1 ? 120 : 60; break;
                case 7: PlayerPrefs.SetInt("fps2", k == 0 ? 1 : 0); hud.SetFps(""); break;
                case 8: PlayerPrefs.SetInt("shotfb", k == 0 ? 1 : 0); break;
                case 9: Haptics.On = k == 0; Haptics.Perfect(); break;   // (turned on: a taste of it)
                case 10: PlayerPrefs.SetInt("minimap", k == 0 ? 1 : 0); break;
                case 11: LabCard(fromHome); return;
            }
            PlayerPrefs.Save(); Settings(fromHome);
        }, () => { SFX?.Tick(); hud.HidePaper(); if (!fromHome) Menu(); else if (homeUp) RefreshHome(true); });
    }

    /* the camera (camera.js camTarget + stepCam + camera-straight-from-v.js), copied from the web game: its own projection
       (V.f = min((H/2)/tan 31°, (W/2)/tan 24°), the centre at V.cy, the middle of the open part of the screen between the top plate
       and the bottom panel), its targets for each moment of a shot, and its easing (the eye and the look point ease separately). */
    static int CAMV = -1;   // the camera views (camAddress): 0 the web default (13 back, 5.4 up), 1 lower (8.6, 3.4), 2 lowest (6.2, 2.5)
    static readonly float[][] CAMV_SET = { null, new[] { 8.6f, 3.4f, .6f }, new[] { 6.2f, 2.5f, .4f } };
    float camZm = 1; Vector2 shotRot; bool inCup;
    bool AimingSt => st == S.Aim || st == S.Power || st == S.Acc;
    void Projection(float zoom)
    {
        float W = hud.W, H = hud.Hh, f = Mathf.Min(H / 2 / Mathf.Tan(31 * Mathf.Deg2Rad), W / 2 / Mathf.Tan(24 * Mathf.Deg2Rad)) * zoom, cy = (hud.TopH + (H - hud.BotH)) / 2;
        const float n = .3f, fa = 5000; float Kx = 2 * f / W, Ky = 2 * f / H, Kz = 1 - 2 * cy / H;
        var m = new Matrix4x4(); m[0, 0] = Kx; m[1, 1] = Ky; m[1, 2] = -Kz; m[2, 2] = -(fa + n) / (fa - n); m[2, 3] = -2 * fa * n / (fa - n); m[3, 2] = -1;
        // Unity fits the shadow cascades to the camera's fieldOfView, not to this matrix: give it a field of view that holds the whole
        // (tall, off-centre) picture, or the edges of the screen fall outside the shadow maps (dark bands across the ground)
        cam.fieldOfView = 2 * Mathf.Atan((1 + Mathf.Abs(Kz)) / Ky) * Mathf.Rad2Deg;
        cam.nearClipPlane = n; cam.farClipPlane = fa; cam.projectionMatrix = m;
    }
    bool CamAddress(Vector2 at, float a, out Vector3 E, out Vector3 L)
    {
        E = L = default; if (CAMV <= 0) return false; var V2 = CAMV_SET[CAMV]; var d = Dir(a); float g0 = D.H(at.x, at.y), Dd = Mathf.Max(MaxDist, 2);
        float look = Mathf.Max(8, Mathf.Min(70, Dd * .6f) * V2[2]); var l = at + d * look; var e = at - d * V2[0];
        E = HoleData.U(e.x, e.y, Mathf.Max(D.H(e.x, e.y) + .7f, g0 + V2[1])); L = HoleData.U(l.x, l.y, D.H(l.x, l.y) * .6f + g0 * .4f); return true;
    }
    // camTarget (not looking): E the eye, L the point it looks at, zoom
    void NormalTarget(out Vector3 E, out Vector3 L) => NormalTarget(out E, out L, out _);
    void NormalTarget(out Vector3 E, out Vector3 L, out float zoom)
    {
        zoom = 1; float gb = D.H(b.x, b.y);
        if (drop != null) { DropCam(out E, out L); return; }
        if (st == S.Replay) { if (FlyTv) ReplayCamTv(out E, out L); else ReplayCam(out E, out L); return; }
        if (LifeCam(out E, out L, out zoom)) return;   // (his routine or reaction: the broadcast cameras, Life.cs)
        if ((mapView && st == S.Aim) || (cardUp && st == S.Holed))   // (camTarget: the overview, the intro and the card)
        {   // the overview: the whole hole from up the tee end, swaying slowly
            var pin = new Vector2(D.pin[0], D.pin[1]); float ax0 = Mathf.Atan2(pin.x, -pin.y); var A = Dir(ax0); float Ln = Mathf.Max(160, D.len);
            float sway = Mathf.Sin(Time.time * .25f) * Ln * .04f; var pp = new Vector2(-A.y, A.x);
            E = HoleData.U(-A.x * Ln * .35f + pp.x * sway, -A.y * Ln * .35f + pp.y * sway, Ln * .8f); L = HoleData.U(A.x * Ln * .5f, A.y * Ln * .5f, 0); return;
        }
        if (AimingSt)
        {
            var d = Dir(aim); float Dd = Mathf.Max(MaxDist, 2);
            if (C.putter) { float back = 2.4f + Dd * .2f, ht = 1.25f + Dd * .11f, look = 1 + Dd * .55f; var l = b + d * look; var e = b - d * back; E = HoleData.U(e.x, e.y, gb + ht); L = HoleData.U(l.x, l.y, D.H(l.x, l.y)); return; }
            if (CamAddress(b, aim, out E, out L)) return;
            { float look = Mathf.Min(70, Dd * .6f); var l = b + d * look; var e = b - d * 13; E = HoleData.U(e.x, e.y, gb + 5.4f); L = HoleData.U(l.x, l.y, D.H(l.x, l.y) * .6f + gb * .4f); return; }
        }
        if (RangeCam(out E, out L)) return;   // (the range, the view held at the golfer)
        if (TvCam(out E, out L, out zoom)) return;   // (the TV view, when it's on: TvCam.cs)
        if ((st == S.Flight || st == S.Roll) && swingClock > 0 && swingClock < launchAt + .4f)
        {   // the first moments of the shot: still behind the golfer
            var ga = prev; float g0 = D.H(ga.x, ga.y); var a3 = Dir(Mathf.Atan2(shotRot.x, -shotRot.y));
            if (fromLie != "green" && CamAddress(ga, Mathf.Atan2(shotRot.x, -shotRot.y), out E, out L)) return;
            var e = ga - a3 * 13; var l = ga + a3 * 40; E = HoleData.U(e.x, e.y, g0 + 5.4f); L = HoleData.U(l.x, l.y, g0); return;
        }
        var dd = shotRot;
        if (inCup) { var p = new Vector2(D.pin[0], D.pin[1]); float gp = D.H(p.x, p.y); var e = p - dd * 4.5f; E = HoleData.U(e.x, e.y, gp + 2.2f); L = HoleData.U(p.x, p.y, gp); return; }
        if (st == S.Flight) { var e = b - dd * 31; var l = b + dd * 8; E = HoleData.U(e.x, e.y, bY * .55f + gb * .45f + 9); L = HoleData.U(l.x, l.y, bY * .85f + gb * .15f); zoom = TRZ; return; }   // trailing the ball
        { bool putt = fromLie == "green"; float back = putt ? 6 : 20, ht = putt ? 2.8f : 7; var e = b - dd * back; E = HoleData.U(e.x, e.y, gb + ht); L = HoleData.U(b.x, b.y, gb); zoom = putt ? 1 : TRZ; }
    }
    void CameraUpdate(float dt)
    {
        bool lk = fc != null && st == S.Aim, flyK = lk && fc.fly != null; float zoom = 1;
        Vector3 E, L; if (lk) LookTarget(out E, out L); else NormalTarget(out E, out L, out zoom);
        float kE = 1 - Mathf.Exp(-dt * (flyK ? 40 : lk ? 9 : st == S.Flight ? 2.6f : AimingSt ? 5 : 3)), kL = 1 - Mathf.Exp(-dt * (flyK ? 40 : lk ? 9 : st == S.Flight ? 9 : 5));
        if (camPos == Vector3.zero) { camPos = E; camLook = L; }
        camPos = Vector3.Lerp(camPos, E, kE); camLook = Vector3.Lerp(camLook, L, kL);
        camPos.y = Mathf.Max(D.H(camPos.x, -camPos.z) + .7f, camPos.y);
        camZm += (zoom - camZm) * (1 - Mathf.Exp(-dt * 3));
        Projection(camZm);
        var fw = camLook - camPos; cam.transform.position = camPos; cam.transform.rotation = Quaternion.LookRotation(fw.sqrMagnitude > 1e-8f ? fw : Vector3.forward, Vector3.up);
    }

    // what's running (the look's pieces), under the FPS: colour space, the finish, bake, far trees, grass tiles, shadows
    string Diag()
    {
        string P(string what, int n, string why) => what + " " + (why ?? n.ToString());
        return (QualitySettings.activeColorSpace == ColorSpace.Linear ? "linear" : "GAMMA") + " · finish " + (gLook == null ? "none" : !gLook.Ok ? "off" : gLook.Posts > 0 ? "on " + gLook.SrcFmt : "not run")
            + " · bake " + (baked ? "on" : "off") + " · " + P("far", far?.N ?? 0, far == null ? "none" : far.Why) + " · " + P("grass", grass?.Drawn ?? 0, grass == null ? "none" : grass.Why)
            + " · " + SystemInfo.graphicsDeviceType + " · sh " + QualitySettings.shadows + "/" + QualitySettings.shadowDistance.ToString("0");
    }
    static bool Fps120 => PlayerPrefs.GetInt("fps120", 0) == 1;
    void Fps(float raw)
    {
        PerfGuard(raw); PfFrame(raw);
        fN++; fAcc += raw; fMax = Mathf.Max(fMax, raw);
        if (PfTiming(out var lg, out var lc)) { labG += lg; labC += lc; labN++; }
        if (fAcc >= .5f)
        {
            int f = Mathf.RoundToInt(fN / fAcc);
            if (PlayerPrefs.GetInt("fps2", 0) == 1) hud.SetFps(f + " FPS" + (DynScale < .99f ? " · " + Mathf.RoundToInt(DynScale * 100) + "%" : "") + (pgCapped ? " · held" : "") + (HeatFps ? " · 40 hot" : "") + LabMs());   // (a small chip, off by default; the long diagnostics line went with the testing builds)
            fN = 0; fAcc = 0; fMax = 0;
        }
    }
}
