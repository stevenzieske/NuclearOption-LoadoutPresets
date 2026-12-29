using System;
using TMPro;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>A yes or no question over everything else.</summary>
internal static class Dialog
{
    private const float Width = 760f, Height = 360f;

    private static (GameObject shade, Transform box) Box(Transform host, string message)
    {
        var (shade, box) = Ui.Modal(host, "Question", Width, Height);
        var text = Ui.Place(Ui.Label(box, message, TextAlignmentOptions.TopLeft), 24f, 24f, Width - 48f, Height - 108f);
        text.textWrappingMode = TextWrappingModes.Normal;
        // Names can come from someone else's file.
        text.richText = false;
        // Long lists get smaller rather than run into the buttons.
        text.enableAutoSizing = true;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.6f;
        return (shade, box);
    }

    public static void Tell(Transform host, string message)
    {
        var (shade, box) = Box(host, message);
        Ui.Place(Ui.Button(box, "Close", () => UnityEngine.Object.Destroy(shade)), Width - 150f, Height - 64f, 126f, 40f);
    }

    public static void Ask(Transform host, string message, Action yes)
    {
        var (shade, box) = Box(host, message);
        Ui.Place(Ui.Button(box, "Yes", () =>
        {
            UnityEngine.Object.Destroy(shade);
            yes();
        }), Width - 288f, Height - 64f, 126f, 40f);
        Ui.Place(Ui.Button(box, "No", () => UnityEngine.Object.Destroy(shade)), Width - 150f, Height - 64f, 126f, 40f);
    }
}
