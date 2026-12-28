using UnityEngine;

/* The look test (Dec 28 2026, Cam: "Yes I want to see a few examples of what we could do and how it would run"): Settings (Show FPS on)
   > Test switches > Look. Today is the game as it is; Light is a warmer, stronger sun with deeper, cooler shade; Trees is the new crowns
   (NewCrown.cs), light through the leaves and the new turf and sand; All is both. Pictures only: shots, lies and tree strikes don't
   change, nor does the HUD. For this session only (nothing saved). */
public static class LookTest
{
    public static int Mode;   // 0 today, 1 light, 2 trees and turf, 3 everything
    public static bool Light => (Mode & 1) != 0;
    public static bool Trees => (Mode & 2) != 0;
    public static void Globals() { Shader.SetGlobalFloat("_GGNewL", Light ? 1 : 0); Shader.SetGlobalFloat("_GGNewG", Trees ? 1 : 0); }
}
public partial class HoleTest
{
    void LookSet(int k)
    {
        if (k == LookTest.Mode) return; bool wasT = LookTest.Trees; LookTest.Mode = Mathf.Clamp(k, 0, 3); LookTest.Globals();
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
        for (int m = 0; m < 4; m++)
        {
            LookSet(m); float t = Time.realtimeSinceStartup;
            Shot3D(dir, "look" + m + "_tee.png", true);
            foreach (var v in V)
            {
                cam.transform.SetPositionAndRotation(v.e, Quaternion.LookRotation(v.l - v.e, Vector3.up)); speciesTrees?.Lod(v.e, true);
                Shot3D(dir, "look" + m + "_" + v.n + ".png", true);
            }
            cam.transform.SetPositionAndRotation(p0, r0); speciesTrees?.Lod(p0, true);
            Debug.Log("GGSHOT look " + m + " · " + (Time.realtimeSinceStartup - t).ToString("0.0") + " s" + (errs.Count > 0 ? " · errors: " + string.Join(" | ", errs) : ""));
        }
        LookSet(keep);
    }
}
