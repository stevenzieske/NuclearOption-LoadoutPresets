using System;
using TMPro;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>A yes or no question over everything else.</summary>
internal static class Dialog
{
    private const float Width = 760f, Height = 360f;

    public static void Ask(Transform host, string message, Action yes)
    {
        var (shade, box) = Ui.Modal(host, "Question", Width, Height);
        var text = Ui.Place(Ui.Label(box, message, TextAlignmentOptions.TopLeft), 24f, 24f, Width - 48f, Height - 108f);
        text.textWrappingMode = TextWrappingModes.Normal;
        Ui.Place(Ui.Button(box, "Yes", () =>
        {
            UnityEngine.Object.Destroy(shade);
            yes();
        }), Width - 288f, Height - 64f, 126f, 40f);
        Ui.Place(Ui.Button(box, "No", () => UnityEngine.Object.Destroy(shade)), Width - 150f, Height - 64f, 126f, 40f);
    }
}
