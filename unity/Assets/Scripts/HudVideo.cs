using System;
using UnityEngine;
using UnityEngine.UI;

// The card shown while a shot video is made (ShotVideo.cs): the picture as it's drawn, a progress line and Cancel, over everything.
public partial class Hud
{
    RectTransform vidRT; Text vidT;

    public void ShowVideoMaking(Texture pic, Rect uv, float aspect, Action cancel)
    {
        HideVideoMaking();
        vidRT = RT("VideoMaking", root); vidRT.anchorMin = Vector2.zero; vidRT.anchorMax = Vector2.one; vidRT.pivot = new Vector2(.5f, .5f); vidRT.offsetMin = vidRT.offsetMax = Vector2.zero;
        var cv = vidRT.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 90; vidRT.gameObject.AddComponent<GraphicRaycaster>();
        var bg = vidRT.gameObject.AddComponent<Image>(); bg.color = Ink; bg.raycastTarget = true;   // (blocks taps on the game under it)
        float pw = Mathf.Min(W - 48, (Hh - STop - 230) * aspect), ph = pw / Mathf.Max(.1f, aspect), x0 = (W - pw) / 2, y0 = STop + 70;
        var hd = Txt(vidRT, "Head", fDisp, 26, Sun, TextAnchor.MiddleCenter); At(hd.rectTransform, 0, STop + 22, W, 34); hd.text = "SHARE VIDEO";
        var fr = Box(vidRT, "Frame", 16, Hex("#1d3a52")); At(fr.rectTransform, x0 - 6, y0 - 6, pw + 12, ph + 12);
        var im = RT("Pic", vidRT).gameObject.AddComponent<RawImage>(); im.texture = pic; im.uvRect = uv; im.raycastTarget = false; At(im.rectTransform, x0, y0, pw, ph);
        vidT = Txt(vidRT, "Line", fBold, 18, Cream, TextAnchor.MiddleCenter); At(vidT.rectTransform, 0, y0 + ph + 18, W, 26); vidT.text = "Making video";
        var b = Box(vidRT, "Cancel", 14, Color.clear, 2, Cream); At(b.rectTransform, (W - 160) / 2, y0 + ph + 60, 160, 44);
        var bt = Txt(b.transform, "T", fDisp, 18, Cream, TextAnchor.MiddleCenter); At(bt.rectTransform, 0, 0, 160, 44); bt.text = "Cancel";
        Press(b, () => cancel?.Invoke());
    }
    public void VideoProgress(string s) { if (vidT) vidT.text = s; }
    public void HideVideoMaking() { if (vidRT) UnityEngine.Object.Destroy(vidRT.gameObject); vidRT = null; vidT = null; }
}
