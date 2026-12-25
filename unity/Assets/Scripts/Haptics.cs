using System.Runtime.InteropServices;
using UnityEngine;

/* What the phone feels like in the hand (Dec 25 2026, Cam: "some sort of satisfying haptic for perfect shots and a negative haptic
   for a bad swing"). A strike's buzz comes as the club meets the ball, with its sound. Only three (Cam: "We can cut out most of
   these"): perfect, a bad swing, a missed line. Putts and everything else have none. Never in replays or when watching a round. Settings > Vibration.
   Each event: start (s), length (s; 0 = one tap), strength, sharpness, the strength it fades to. */
public static class Haptics
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void GGHapWarm();
    [DllImport("__Internal")] static extern void GGHapPlay(float[] v, int n);
#else
    static void GGHapWarm() { } static void GGHapPlay(float[] v, int n) { }
#endif
    public static bool On { get => PlayerPrefs.GetInt("hap", 1) == 1; set => PlayerPrefs.SetInt("hap", value ? 1 : 0); }

    // one crisp, full crack, then a short ring that dies away
    static readonly float[] perfect = { 0, 0, 1, .9f, 0, .07f, 0, .45f, 1, 0, .09f, .2f, .35f, .55f, 0 };
    static readonly float[] bad = { 0, 0, .8f, .1f, 0, .11f, 0, .5f, 0, 0 };
    // missed the line altogether: a heavy thud and a rough shudder
    static readonly float[] mishit = { 0, 0, 1, 0, 0, .09f, 0, .8f, 0, 0, .18f, 0, .6f, 0, 0, .2f, .22f, .5f, 0, .1f };

    static void Play(float[] v) { if (On) GGHapPlay(v, v.Length / 5); }
    // as the meter starts, so the engine is awake by impact
    public static void Warm() { if (On) GGHapWarm(); }
    public static void Perfect() => Play(perfect);
    public static void Bad() => Play(bad);
    public static void Mishit() => Play(mishit);
}
