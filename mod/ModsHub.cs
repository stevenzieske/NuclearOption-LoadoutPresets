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
/// The MODS button of the main menu and of the settings screen, and its window, shared by Flight Plan Manager, Loadout
/// Presets and AWACS. Each mod carries a copy of this file, so each works alone: whichever comes first makes a button, and
/// the rows of all of them are in a list the process holds, made of framework types only. Keep the three copies the same
/// but for the namespace.
/// </summary>
internal static class ModsHub
{
    private const string Registry = "stevenzieske.nuclearoption.mods.v1";
    private const string Name = "SharedModsButton";
    private const float Width = 760, Row = 44;

    private static Button opener, tab;
    private static SettingsMenu settings;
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
    /// <param name="open">Does it, given the layer for menu windows. True closes the mods window.</param>
    /// <param name="running">Whether the mod was on when the game started.</param>
    public static void Register(string name, Func<string> label, Func<bool> usable, Func<Transform, bool> open, ConfigEntry<bool> on, bool running) =>
        Rows[name] = new object[] { label, usable, open, (Func<bool>)(() => on.Value), (Action<bool>)(value => on.Value = value), running };

    /// <summary>Call every frame.</summary>
    public static void Update()
    {
        // Every frame, or the press is missed. No menu of the game acts on Escape where this window can be.
        if (window != null && Input.GetKeyDown(KeyCode.Escape)) Close();
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;
        if (window != null) foreach (var update in refresh) update();
        MainButton();
        SettingsButton();
    }

    private static void MainButton()
    {
        if (opener != null || MainMenu.State != MainMenu.LoadingState.Loaded) return;
        var menu = Object.FindAnyObjectByType<MainMenu>();
        if (menu == null) return;
        var workshop = menu.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "WorkshopButton");
        var source = (Button)AccessTools.Field(typeof(MainMenu), "missionsButton").GetValue(menu);
        if (workshop == null || source == null) return;
        // Beside the button column's layout, not inside it, so no button of the game moves.
        var column = workshop.transform.parent.parent;
        if (column.Find(Name) != null) return;

        var layer = (Transform)AccessTools.Field(typeof(MainMenu), "overlayMenuLayer").GetValue(menu);
        opener = Add(source, column, layer, layer, workshop.GetComponentInChildren<TMP_Text>(true).fontSize);
        // Back from a mission the column is not laid out yet.
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)opener.transform;
        var like = (RectTransform)workshop.transform;
        rect.sizeDelta = like.rect.size;
        rect.position = like.TransformPoint(like.rect.center) - new Vector3(0f, (like.rect.height + 15f) * like.lossyScale.y, 0f);
    }

    /// <summary>The settings screen opens from the main menu and from the pause menu of a mission.</summary>
    private static void SettingsButton()
    {
        if (tab == null)
        {
            settings = Object.FindAnyObjectByType<SettingsMenu>();
            if (settings == null) return;
            var found = settings.GetComponentsInChildren<SettingsMenuButton>();
            if (found.Length < 2 || found.Any(b => b.transform.parent.Find(Name) != null)) return;
            Canvas.ForceUpdateCanvases();
            var last = Lowest(settings)[0];
            // The window goes inside the screen, so that it leaves with it; what a row opens goes beside the screen.
            tab = Add(last.GetComponent<Button>(), last.parent, settings.transform, settings.transform.parent,
                last.GetComponentInChildren<TMP_Text>(true).fontSize);
        }
        // Each time: a change of resolution in these very settings lays the column out again.
        var tabs = Lowest(settings);
        // None while the screen is switched off.
        if (tabs.Length < 2) return;
        var rect = (RectTransform)tab.transform;
        rect.sizeDelta = tabs[0].rect.size;
        // One step below the lowest of the game's buttons, as far as that is below the one above it.
        rect.position = settings.transform.TransformPoint(2f * Centre(settings, tabs[0]) - Centre(settings, tabs[1]));
    }

    private static RectTransform[] Lowest(SettingsMenu screen) => screen.GetComponentsInChildren<SettingsMenuButton>()
        .Select(b => (RectTransform)b.transform).OrderBy(t => Centre(screen, t).y).ToArray();

    private static Vector3 Centre(SettingsMenu screen, RectTransform rect) =>
        screen.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));

    /// <summary>A MODS button in a column of the game, outside its layout. The caller sizes and places it.</summary>
    /// <param name="over">What the mods window covers.</param>
    /// <param name="host">Where a row's own window goes.</param>
    private static Button Add(Button source, Transform column, Transform over, Transform host, float size)
    {
        // Copied under an inactive parent, so that none of the game's scripts wakes up before they are gone.
        var holder = new GameObject(Name + "Template");
        holder.SetActive(false);
        holder.transform.SetParent(column, false);
        holder.AddComponent<LayoutElement>().ignoreLayout = true;
        var copy = Object.Instantiate(source.gameObject, holder.transform);
        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            var space = script.GetType().Namespace ?? "";
            if (script is EventTrigger || !(space.StartsWith("UnityEngine") || space.StartsWith("TMPro") || script.GetType().Name.Contains("Style")))
                Object.DestroyImmediate(script);
        }

        template = copy;
        var button = Button(column, "MODS", size, () =>
        {
            template = copy;
            Open(over, host, size);
        });
        button.name = Name;
        if (!button.TryGetComponent<LayoutElement>(out var layout)) layout = button.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return button;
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

    private static void Open(Transform over, Transform host, float fontSize)
    {
        if (window != null) return;
        var shade = Panel(over, new Color(0f, 0f, 0f, 0.6f));
        window = shade.gameObject;
        window.AddComponent<LayoutElement>().ignoreLayout = true;
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        // Far past the edges, so that it blocks the whole screen even if what it sits in is smaller.
        shade.rectTransform.offsetMax = new Vector2(5000f, 5000f);
        shade.rectTransform.offsetMin = -shade.rectTransform.offsetMax;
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
            var action = Place(Button(box, label(), fontSize, () => { if (open(host)) Close(); }), 310, at, 280, Row);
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
