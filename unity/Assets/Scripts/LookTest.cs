using UnityEngine;

/* The look test (Dec 28 2026, Cam: "Yes I want to see a few examples of what we could do and how it would run"): Settings (Show FPS on)
   > Test switches > Look. Today is the game as it is; Trees is the new trees alone (NewCrown.cs: made lighter than today's on Jan 1 2027,
   Cam: "The concern is with the phone performance"); All adds the new turf and sand and a warmer, stronger sun. Pictures only: shots, lies
   and tree strikes don't change, nor does the HUD. The default for everyone since Jan 1 2027 (Cam: "I think we can just make this the default look now"); the old look is kept to compare.
   Kept on the phone until changed; each hole's speed report says which was on ("look"). */
public static class LookTest
{
    public static int Mode = 7;   // bits: 1 light, 2 trees, 4 turf
    public static readonly int[] Opts = { 0, 2, 7 };
    public static int Opt => System.Math.Max(0, System.Array.IndexOf(Opts, Mode));
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Kept() { Mode = PlayerPrefs.GetInt("look2", 7) & 7; Globals(); }
    public static bool Light => (Mode & 1) != 0;
    public static bool Trees => (Mode & 2) != 0;
    public static void Globals() { Shader.SetGlobalFloat("_GGNewL", Light ? 1 : 0); Shader.SetGlobalFloat("_GGNewG", (Mode & 4) != 0 ? 1 : 0); }
}
public partial class HoleTest
{
    void LookSet(int k, bool keep = true)
    {
        if (keep) { PlayerPrefs.SetInt("look2", k & 7); PlayerPrefs.Save(); }
        if (k == LookTest.Mode) return; bool wasT = LookTest.Trees; LookTest.Mode = k & 7; LookTest.Globals(); if (pfCur != null) pfCur.look = -1;   // (-1: changed part way through the hole)
        if (gLook != null && gLook.Ok) Try("look light", () => gLook.Weather(gLook.wx));
        if (LookTest.Trees != wasT && speciesTrees != null && holeRoot != null) Try("look trees", () =>
        {
            if (speciesTrees.root) { speciesTrees.root.gameObject.SetActive(false); Destroy(speciesTrees.root.gameObject); }   // (off at once: Destroy waits for the end of the frame, and the look check's pictures had both sets)
            speciesTrees = new Trees(HolePath(""), holeRoot); if (cam) speciesTrees.Lod(cam.transform.position, true); LabTreesApply();
        });
        pgW.Clear();
    }
    // the look check: Troy Burne 1 in each look, from the same four places (Unity's world: x, up, z north)
    void LookShots(string dir)
    {
        var V = new (string n, Vector3 e, Vector3 l)[] {
            ("front", new Vector3(269.6f, .8f, 24.9f), new Vector3(277.6f, 9.2f, 75.4f)), ("into", new Vector3(285.6f, 1.3f, 125.9f), new Vector3(277.6f, 9.2f, 75.4f)),
            ("rough", new Vector3(107.9f, -.4f, 42.9f), new Vector3(131.7f, -1.5f, 41.4f)), ("green", new Vector3(509.4f, 7, 172.6f), new Vector3(552, 1.7f, 187)) };
        var p0 = cam.transform.position; var r0 = cam.transform.rotation; int keep = LookTest.Mode;
        foreach (int m in LookTest.Opts)
        {
            LookSet(m, false); float t = Time.realtimeSinceStartup;
            Shot3D(dir, "look" + m + "_tee.png", true);
            if (gLook != null && gLook.Ok) { int wx = gLook.wx; gLook.Weather(3); Shot3D(dir, "look" + m + "_overcast.png", true); gLook.Weather(wx); }
            foreach (var v in V)
            {
                cam.transform.SetPositionAndRotation(v.e, Quaternion.LookRotation(v.l - v.e, Vector3.up)); speciesTrees?.Lod(v.e, true);
                Shot3D(dir, "look" + m + "_" + v.n + ".png", true);
            }
            cam.transform.SetPositionAndRotation(p0, r0); speciesTrees?.Lod(p0, true);
            Debug.Log("GGSHOT look " + m + " · " + (Time.realtimeSinceStartup - t).ToString("0.0") + " s" + (errs.Count > 0 ? " · errors: " + string.Join(" | ", errs) : ""));
        }
        LookSet(keep, false);
    }
}
