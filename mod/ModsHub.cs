using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LoadoutPresets;

/// <summary>
/// The one MODS button of the main menu, shared by Flight Plan Manager, Loadout Presets and AWACS. Each mod carries a
/// copy of this file, so each works alone: whichever comes first makes the button, and the rows of all of them are in a
/// list the process holds, made of framework types only. Keep the three copies the same but for the namespace.
/// </summary>
internal static class ModsHub
{
    private const string Registry = "stevenzieske.nuclearoption.mods.v1";
    private const string Name = "SharedModsButton";
    private const float Width = 760, Row = 44;

    private static Button opener;
    private static GameObject window, template;
    private static readonly List<Action> refresh = new List<Action>();
    private static float next;

    private static SortedDictionary<string, object[]> Rows
    {
        get
        {
            if (AppDomain.CurrentDomain.GetData(Registry) is SortedDictionary<string, object[]> rows) return rows;
            rows = new SortedDictionary<string, object[]>();
            AppDomain.CurrentDomain.SetData(Registry, rows);
            return rows;
        }
    }

    /// <param name="label">What the row's button says.</param>
    /// <param name="open">Does it, given the menu's overlay layer. True closes the mods window.</param>
    /// <param name="running">Whether the mod was on when the game started.</param>
    public static void Register(string name, Func<string> label, Func<bool> usable, Func<Transform, bool> open, ConfigEntry<bool> on, bool running) =>
        Rows[name] = new object[] { label, usable, open, (Func<bool>)(() => on.Value), (Action<bool>)(value => on.Value = value), running };

    /// <summary>Call every frame.</summary>
    public static void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;
        if (window != null) foreach (var update in refresh) update();
        if (opener != null || MainMenu.State != MainMenu.LoadingState.Loaded) return;
        var menu = Object.FindAnyObjectByType<MainMenu>();
        if (menu == null) return;
        var workshop = menu.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "WorkshopButton");
        var source = (Button)AccessTools.Field(typeof(MainMenu), "missionsButton").GetValue(menu);
        if (workshop == null || source == null) return;
        // Beside the button column's layout, not inside it, so no button of the game moves.
        var column = workshop.transform.parent.parent;
        if (column.Find(Name) != null) return;

        // Copied under an inactive parent, so that none of the game's scripts wakes up before they are gone.
        var holder = new GameObject(Name + "Template");
        holder.SetActive(false);
        holder.transform.SetParent(column, false);
        holder.AddComponent<LayoutElement>().ignoreLayout = true;
        template = Object.Instantiate(source.gameObject, holder.transform);
        foreach (var script in template.GetComponentsInChildren<MonoBehaviour>(true))
        {
            var space = script.GetType().Namespace ?? "";
            if (script is EventTrigger || !(space.StartsWith("UnityEngine") || space.StartsWith("TMPro") || script.GetType().Name.Contains("Style")))
                Object.DestroyImmediate(script);
        }

        var size = workshop.GetComponentInChildren<TMP_Text>(true).fontSize;
        var layer = (Transform)AccessTools.Field(typeof(MainMenu), "overlayMenuLayer").GetValue(menu);
        opener = Button(column, "MODS", size, () => Open(layer, size));
        opener.name = Name;
        if (!opener.TryGetComponent<LayoutElement>(out var layout)) layout = opener.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        // Back from a mission the column is not laid out yet.
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)opener.transform;
        var like = (RectTransform)workshop.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = like.rect.size;
        rect.position = like.TransformPoint(like.rect.center) - new Vector3(0f, (like.rect.height + 15f) * like.lossyScale.y, 0f);
    }

    private static Button Button(Transform parent, string label, float fontSize, Action click)
    {
        var copy = Object.Instantiate(template, parent).GetComponent<Button>();
        copy.gameObject.SetActive(true);
        // Wiring set in the game's editor survives RemoveAllListeners, so the event is replaced.
        copy.onClick = new Button.ButtonClickedEvent();
        copy.onClick.AddListener(() =>
        {
            // A clicked button stays selected and keeps that shade.
            EventSystem.current?.SetSelectedGameObject(null);
            click();
        });
        var text = copy.GetComponentInChildren<TMP_Text>(true);
        text.enableAutoSizing = true;
        text.fontSizeMin = 9f;
        text.fontSizeMax = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.text = label;
        return copy;
    }

    private static T Place<T>(T widget, float x, float y, float width, float height) where T : Component
    {
        var rect = (RectTransform)widget.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return widget;
    }

    private static Image Panel(Transform parent, Color color)
    {
        var image = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        return image;
    }

    private static void Open(Transform layer, float fontSize)
    {
        if (window != null) return;
        var shade = Panel(layer, new Color(0f, 0f, 0f, 0.6f));
        window = shade.gameObject;
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        var box = Panel(window.transform, new Color(0.09f, 0.11f, 0.12f)).rectTransform;
        box.sizeDelta = new Vector2(Width, 150 + Rows.Count * (Row + 8));

        TMP_Text Words(string content, float x, float y, float width)
        {
            var text = Object.Instantiate(template.GetComponentInChildren<TMP_Text>(true).gameObject, box).GetComponent<TMP_Text>();
            text.gameObject.SetActive(true);
            text.enableAutoSizing = true;
            text.fontSizeMin = 9f;
            text.fontSizeMax = fontSize;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            text.text = content;
            return Place(text, x, y, width, Row);
        }

        refresh.Clear();
        Words("MODS", 24, 16, 300);
        Place(Button(box, "CLOSE", fontSize, Close), Width - 164, 16, 140, Row);
        var at = 76f;
        var pending = new List<Func<bool>>();
        foreach (var row in Rows)
        {
            var label = (Func<string>)row.Value[0];
            var usable = (Func<bool>)row.Value[1];
            var open = (Func<Transform, bool>)row.Value[2];
            var on = (Func<bool>)row.Value[3];
            var set = (Action<bool>)row.Value[4];
            var running = (bool)row.Value[5];
            Words(row.Key, 24, at, 280);
            var action = Place(Button(box, label(), fontSize, () => { if (open(layer)) Close(); }), 310, at, 280, Row);
            var toggle = Place(Button(box, "", fontSize, () => set(!on())), 600, at, 136, Row);
            refresh.Add(() =>
            {
                action.interactable = usable();
                action.GetComponentInChildren<TMP_Text>(true).text = label();
                toggle.GetComponentInChildren<TMP_Text>(true).text = on() ? "ON" : "OFF";
            });
            pending.Add(() => on() != running);
            at += Row + 8;
        }
        var note = Words("", 24, at, Width - 48);
        refresh.Add(() => note.text = pending.Any(p => p()) ? "Restart the game to apply ON/OFF." : "");
        foreach (var update in refresh) update();
    }

    private static void Close()
    {
        if (window != null) Object.Destroy(window);
        window = null;
        refresh.Clear();
    }
}
