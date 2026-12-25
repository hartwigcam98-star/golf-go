using System.Runtime.InteropServices;
using UnityEngine;

/* What the phone feels like in the hand (Dec 25 2026, Cam: "some sort of satisfying haptic for perfect shots and a negative haptic
   for a bad swing"). A strike's buzz comes as the club meets the ball, with its sound. Kept rare so that Perfect stands out: a shot
   that is only a touch off, menus and the meter's taps have none. Never in replays or when watching a round. Settings > Vibration.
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
    // the power shot's fireball: the crack, then a longer, deeper roar
    static readonly float[] fireball = { 0, 0, 1, .9f, 0, .06f, 0, .8f, .5f, 0, .08f, .5f, .75f, .25f, 0 };
    static readonly float[] nice = { 0, 0, .6f, .6f, 0 };
    // a hook or slice, fat or thin: two dull knocks, the second weaker
    static readonly float[] bad = { 0, 0, .8f, .1f, 0, .11f, 0, .5f, 0, 0 };
    // missed the line altogether: a heavy thud and a rough shudder
    static readonly float[] mishit = { 0, 0, 1, 0, 0, .09f, 0, .8f, 0, 0, .18f, 0, .6f, 0, 0, .2f, .22f, .5f, 0, .1f };
    static readonly float[] purePutt = { 0, 0, .5f, .9f, 0, .06f, 0, .25f, 1, 0 };
    static readonly float[] badPutt = { 0, 0, .6f, .05f, 0, .1f, 0, .4f, 0, 0 };
    // the ball dropping into the cup: the lip, then the bottom
    static readonly float[] cup = { 0, 0, .45f, .8f, 0, .08f, 0, .8f, .4f, 0 };
    // under par, with the fanfare: three rising taps
    static readonly float[] birdie = { 0, 0, .5f, .5f, 0, .1f, 0, .7f, .7f, 0, .2f, 0, 1, .9f, 0 };
    static readonly float[] penalty = { 0, .28f, .7f, .05f, 0 };
    static readonly float[] knock = { 0, 0, .75f, .35f, 0 };   // a trunk, the flagstick

    static void Play(float[] v) { if (On) GGHapPlay(v, v.Length / 5); }
    // as the meter starts, so the engine is awake by impact
    public static void Warm() { if (On) GGHapWarm(); }
    public static void Perfect(bool fire) => Play(fire ? fireball : perfect);
    public static void Nice() => Play(nice);
    public static void Bad() => Play(bad);
    public static void Mishit() => Play(mishit);
    public static void PurePutt() => Play(purePutt);
    public static void BadPutt() => Play(badPutt);
    public static void Cup() => Play(cup);
    public static void Birdie() => Play(birdie);
    public static void Penalty() => Play(penalty);
    public static void Knock() => Play(knock);
}
