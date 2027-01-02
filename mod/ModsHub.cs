using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Rewired;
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
/// but for the namespace. A row's gear opens that mod's settings.
/// </summary>
internal static class ModsHub
{
    private const string Registry = "stevenzieske.nuclearoption.mods.v1";
    private const string Name = "SharedModsButton";
    private const float Width = 812, Row = 44;
    // The settings view: two columns, the name on the left of each and its control on the right.
    private const float Wide = 1100, Column = 514, Named = 250, Line = 42, Small = 18, Drawn = 380;

    private static Button opener, tab;
    private static SettingsMenu settings;
    private static GameObject window, template;
    private static RectTransform box;
    // Where a row's own window goes, and the size of the words.
    private static Transform host;
    private static float size;
    // Leaves the settings view for the list; null in the list.
    private static Action back;
    private static readonly List<Action> refresh = new List<Action>();
    private static readonly List<(RectTransform row, string name, Func<string> help)> helps = new List<(RectTransform, string, Func<string>)>();
    private static TMP_Text help;
    // The picture of a tab, which gets the name of the setting under the mouse.
    private static Action<string> picture;
    private static float next;
    private static bool focused, typing;
    private static Sprite gear;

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
    /// <param name="settings">What its gear shows, made by Toggle, Choice, Step, Text, Press and Picture. An older copy of this file ignores it.</param>
    public static void Register(string name, Func<string> label, Func<bool> usable, Func<Transform, bool> open, ConfigEntry<bool> on, bool running, params object[][] settings) =>
        Rows[name] = new object[] { label, usable, open, (Func<bool>)(() => on.Value), (Action<bool>)(value => on.Value = value), running, settings };

    // A setting: tab, kind, name, help, what its control says, what it does, whether it can be used.
    private static object[] Setting(string tab, string kind, string name, Func<string> help, Func<string> value, Delegate act, Func<bool> usable) =>
        new object[] { tab, kind, name, help, value, act, usable ?? (() => true) };

    public static object[] Toggle(string tab, string name, string help, ConfigEntry<bool> entry, string on = "ON", string off = "OFF") =>
        Choice(tab, name, help, () => entry.Value ? on : off, () => entry.Value = !entry.Value);

    /// <param name="next">Goes on to the next choice.</param>
    public static object[] Choice(string tab, string name, string help, Func<string> value, Action next) =>
        Setting(tab, "choice", name, () => help, value, next, null);

    /// <param name="step">Gets 1 or -1, again and again while the button is held.</param>
    public static object[] Step(string tab, string name, string help, Func<string> value, Action<int> step, Func<bool> usable = null) =>
        Setting(tab, "step", name, () => help, value, step, usable);

    /// <param name="typed">Gets what was typed; what it makes of it is shown afterwards.</param>
    public static object[] Text(string tab, string name, string help, Func<string> value, Action<string> typed) =>
        Setting(tab, "text", name, () => help, value, typed, null);

    /// <param name="press">Gets the layer for a box of its own, which Escape closes.</param>
    public static object[] Press(string tab, string name, Func<string> help, Func<string> label, Action<Transform> press, Func<bool> usable = null) =>
        Setting(tab, "button", name, help, label, press, usable);

    /// <summary>A picture below all rows of its tab, which an older copy of this file leaves empty. One per tab.</summary>
    /// <param name="draw">
    /// Draws into the area it gets, 1052 by 380. What it returns is called every frame, with the name of the setting under
    /// the mouse or null.
    /// </param>
    public static object[] Picture(string tab, Func<RectTransform, Action<string>> draw) =>
        Setting(tab, "picture", "", () => "", () => "", draw, null);

    /// <summary>Call every frame.</summary>
    /// <param name="elsewhere">A text field of the mod's own has the cursor.</param>
    public static void Update(bool elsewhere = false)
    {
        var before = focused;
        focused = Focused();
        // Also after a field is gone with its window: that gives the keyboard back.
        Keyboard(!(elsewhere || focused));
        // Every frame, or the press is missed. No menu of the game acts on Escape where this window can be.
        // The field takes the first one itself, before or after this.
        if (window != null && !before && !focused && Input.GetKeyDown(KeyCode.Escape)) Back();
        if (help != null)
        {
            var (_, name, says) = Pointed();
            help.text = says == null ? "" : says();
            Draw(() => picture?.Invoke(name));
        }
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;
        if (window != null) Refresh();
        MainButton();
        SettingsButton();
    }

    /// <summary>A text field in the window has the cursor.</summary>
    private static bool Focused()
    {
        var selected = window == null || EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        return selected != null && selected.transform.IsChildOf(window.transform) && selected.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
    }

    /// <summary>As the game's chat does it: while something is typed, no key flies the aircraft or opens the chat.</summary>
    private static void Keyboard(bool on)
    {
        if (on != typing || GameManager.playerInput == null) return;
        // Not while the key that ended the typing is still down, or the game takes it as its own.
        if (on && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Escape))) return;
        typing = !on;
        foreach (var map in GameManager.playerInput.controllers.maps.GetAllMaps(ControllerType.Keyboard)) map.enabled = on;
    }

    private static void Refresh()
    {
        foreach (var update in refresh) update();
    }

    /// <summary>The setting under the mouse, empty for none.</summary>
    private static (RectTransform row, string name, Func<string> help) Pointed()
    {
        var canvas = box.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return helps.FirstOrDefault(h => RectTransformUtility.RectangleContainsScreenPoint(h.row, Input.mousePosition, camera));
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
    /// <param name="beside">Where a row's own window goes.</param>
    private static Button Add(Button source, Transform column, Transform over, Transform beside, float fontSize)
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
        var button = Button(column, "MODS", fontSize, () =>
        {
            template = copy;
            host = beside;
            size = fontSize;
            Open(over);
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

    private static TMP_Text Words(Transform parent, string content, float max, float x, float y, float width, float height)
    {
        var text = Object.Instantiate(template.GetComponentInChildren<TMP_Text>(true).gameObject, parent).GetComponent<TMP_Text>();
        text.gameObject.SetActive(true);
        text.enableAutoSizing = true;
        text.fontSizeMin = 9f;
        text.fontSizeMax = max;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        text.text = content;
        return Place(text, x, y, width, height);
    }

    /// <summary>A gear in the middle of a button; the game's fonts have no such letter, so it is painted here.</summary>
    public static Image Gear(Button on, Color color)
    {
        if (gear == null)
        {
            const int Size = 64;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var dx = x + 0.5f - Size / 2f;
                    var dy = y + 0.5f - Size / 2f;
                    var from = Mathf.Sqrt(dx * dx + dy * dy);
                    // Eight teeth around a wheel with a hole.
                    var rim = Mathf.Cos(Mathf.Atan2(dy, dx) * 8) > 0 ? 31f : 23f;
                    texture.SetPixel(x, y, from <= rim && from >= 10 ? Color.white : Color.clear);
                }
            texture.Apply();
            gear = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
            gear.hideFlags = HideFlags.HideAndDontSave;
        }
        var icon = Panel(on.transform, color);
        icon.sprite = gear;
        icon.raycastTarget = false;
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        icon.rectTransform.sizeDelta = new Vector2(18, 18);
        return icon;
    }

    private static void Open(Transform over)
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
        List();
    }

    /// <summary>An empty box in the middle of the screen in place of the last one, smaller where the screen has no room for it.</summary>
    /// <param name="full">The height the box is placed and scaled for: its top edge stays where that of a box this high would be.</param>
    private static void Box(float width, float height, float full)
    {
        Clear();
        if (box != null) Object.Destroy(box.gameObject);
        box = Panel(window.transform, new Color(0.09f, 0.11f, 0.12f)).rectTransform;
        box.sizeDelta = new Vector2(width, height);
        box.pivot = new Vector2(0.5f, 1f);
        var screen = (RectTransform)box.GetComponentInParent<Canvas>().rootCanvas.transform;
        var room = screen.rect.size * (0.96f * screen.lossyScale.x / window.transform.lossyScale.x);
        box.localScale = Vector3.one * Mathf.Min(1f, room.x / width, room.y / full);
        box.position = screen.TransformPoint(screen.rect.center) + box.TransformVector(0f, full / 2f, 0f);
        Place(Button(box, "CLOSE", size, Close), width - 164, 16, 140, Row);
    }

    private static void List()
    {
        var height = 150 + Rows.Count * (Row + 8);
        Box(Width, height, height);
        Words(box, "MODS", size, 24, 16, 300, Row);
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
            Words(box, row.Key, size, 24, at, 280, Row);
            var action = Place(Button(box, label(), size, () => { if (open(host)) Close(); }), 310, at, 280, Row);
            var toggle = Place(Button(box, "", size, () => set(!on())), 600, at, 136, Row);
            // A mod with an older copy of this file has no settings here.
            if (row.Value.Length > 6 && row.Value[6] is object[][] settings && settings.Length > 0)
            {
                var title = row.Key.ToUpperInvariant() + " SETTINGS";
                Gear(Place(Button(box, "", size, () => Show(title, settings, (string)settings[0][0])), 744, at, Row, Row), Color.white);
            }
            refresh.Add(() =>
            {
                action.interactable = usable();
                action.GetComponentInChildren<TMP_Text>(true).text = label();
                toggle.GetComponentInChildren<TMP_Text>(true).text = on() ? "ON" : "OFF";
            });
            pending.Add(() => on() != running);
            at += Row + 8;
        }
        var note = Words(box, "", size, 24, at, Width - 48, Row);
        refresh.Add(() => note.text = pending.Any(p => p()) ? "Restart the game to apply ON/OFF." : "");
        Refresh();
    }

    /// <summary>
    /// One tab of a mod's settings. The box is as high as this tab needs, and its top is where the highest tab's is, so only
    /// its bottom edge moves between them.
    /// </summary>
    private static void Show(string title, object[][] settings, string tab)
    {
        var tabs = settings.GroupBy(s => (string)s[0]).ToArray();
        var top = tabs.Length > 1 ? 132f : 76f;
        // Where a tab's picture and help line start, and where it ends. Every setting in a row has a help text.
        (float below, float foot, float height) Lay(IEnumerable<object[]> of)
        {
            var rows = of.Count(s => !Drawing(s));
            var below = top + (rows + 1) / 2 * Line + 8;
            var foot = of.Any(Drawing) ? below + Drawn + 8 : below;
            return (below, foot, foot + (rows > 0 ? 68 : 8));
        }
        var (below, foot, height) = Lay(tabs.First(t => t.Key == tab));
        Box(Wide, height, tabs.Max(t => Lay(t).height));
        back = List;
        Words(box, title, size, 24, 16, 600, Row);
        Place(Button(box, "BACK", size, List), Wide - 314, 16, 140, Row);
        for (var i = 0; i < tabs.Length && tabs.Length > 1; i++)
        {
            var name = tabs[i].Key;
            var button = Place(Button(box, name, Small, () => Show(title, settings, name)), 24 + i * 208, 72, 200, 40);
            if (name == tab) button.GetComponentInChildren<TMP_Text>(true).fontStyle |= FontStyles.Underline;
        }
        var shown = tabs.First(t => t.Key == tab).Where(s => !Drawing(s)).ToArray();
        var left = (shown.Length + 1) / 2;
        for (var i = 0; i < shown.Length; i++)
        {
            var row = Panel(box, Color.clear);
            row.raycastTarget = false;
            Place(row, i < left ? 24 : Wide - 24 - Column, top + (i < left ? i : i - left) * Line, Column, Line);
            Control(row.rectTransform, shown[i]);
        }
        if (tabs.First(t => t.Key == tab).FirstOrDefault(Drawing) is object[] drawing)
        {
            var area = Panel(box, Color.clear);
            area.raycastTarget = false;
            Place(area, 24, below, Wide - 48, Drawn);
            Draw(() => picture = ((Func<RectTransform, Action<string>>)drawing[5])(area.rectTransform));
        }
        help = Words(box, "", Small, 24, foot, Wide - 48, 60);
        help.richText = false;
        help.textWrappingMode = TextWrappingModes.Normal;
        Refresh();
    }

    /// <summary>A picture that fails, perhaps another mod's, must not take the settings with it.</summary>
    private static void Draw(Action step)
    {
        try { step(); }
        catch (Exception e)
        {
            picture = null;
            Debug.LogException(e);
        }
    }

    private static bool Drawing(object[] setting) => (string)setting[1] == "picture";

    private static void Control(RectTransform row, object[] setting)
    {
        const float High = Line - 6, Width = Column - Named, Step = 44;
        var value = (Func<string>)setting[4];
        var act = setting[5];
        var usable = (Func<bool>)setting[6];
        Words(row, (string)setting[2], Small, 0, 0, Named - 10, High).textWrappingMode = TextWrappingModes.NoWrap;
        helps.Add((row, (string)setting[2], (Func<string>)setting[3]));
        switch ((string)setting[1])
        {
            case "choice":
            case "button":
                var button = Place(Button(row, "", Small, () =>
                {
                    if (act is Action<Transform> press) press(window.transform);
                    else ((Action)act)();
                    Refresh();
                }), Named, 0, Width, High);
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                refresh.Add(() =>
                {
                    button.interactable = usable();
                    label.text = value();
                });
                break;
            case "step":
                void By(int by)
                {
                    ((Action<int>)act)(by);
                    Refresh();
                }
                var less = Place(Button(row, "-", Small, () => { }), Named, 0, Step, High);
                var more = Place(Button(row, "+", Small, () => { }), Column - Step, 0, Step, High);
                less.gameObject.AddComponent<Hold>().Step = () => By(-1);
                more.gameObject.AddComponent<Hold>().Step = () => By(1);
                var number = Words(row, "", Small, Named + Step, 0, Width - 2 * Step, High);
                number.alignment = TextAlignmentOptions.Center;
                refresh.Add(() =>
                {
                    less.interactable = more.interactable = usable();
                    number.text = value();
                });
                break;
            case "text":
                var field = Place(Field(row, (Action<string>)act), Named, 0, Width, High);
                refresh.Add(() => { if (!field.isFocused) field.SetTextWithoutNotify(value()); });
                break;
        }
    }

    private static TMP_InputField Field(Transform parent, Action<string> done)
    {
        static void Fill(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, 0f);
            rect.offsetMax = new Vector2(-margin, 0f);
        }
        var back = Panel(parent, new Color(1f, 1f, 1f, 0.12f));
        // The field wakes up once it has its parts.
        back.gameObject.SetActive(false);
        var area = (RectTransform)new GameObject("Area", typeof(RectTransform), typeof(RectMask2D)).transform;
        area.SetParent(back.transform, false);
        Fill(area, 8f);
        var text = Words(area, "", Small, 0, 0, 0, 0);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        // Not Midline: TMP then centres the caret on the text's pivot instead of standing it on the line.
        text.alignment = TextAlignmentOptions.Left;
        Fill(text.rectTransform, 0f);
        var input = back.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.richText = false;
        input.characterLimit = 30;
        input.onEndEdit.AddListener(value => done(value));
        back.gameObject.SetActive(true);
        return input;
    }

    /// <summary>Steps when pressed and goes on while held. It takes the place of the click, so a release adds nothing.</summary>
    private class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, ISubmitHandler
    {
        public Action Step;
        private float due = float.PositiveInfinity;

        private bool Usable => GetComponent<Button>().IsInteractable();

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !Usable) return;
            due = Time.unscaledTime + 0.5f;
            Step();
        }

        public void OnPointerUp(PointerEventData data) => due = float.PositiveInfinity;

        public void OnPointerExit(PointerEventData data) => due = float.PositiveInfinity;

        /// <summary>The keyboard's or a controller's press of a selected button.</summary>
        public void OnSubmit(BaseEventData data)
        {
            if (Usable) Step();
        }

        private void Update()
        {
            if (Time.unscaledTime < due) return;
            // The release can get lost, as when the window loses the focus.
            if (!Input.GetMouseButton(0) || !Usable) { due = float.PositiveInfinity; return; }
            due = Time.unscaledTime + 0.1f;
            Step();
        }
    }

    /// <summary>One step out: a box a setting opened, the settings, the window.</summary>
    private static void Back()
    {
        var above = window.transform.Cast<Transform>().LastOrDefault(t => t != box);
        if (above != null) Object.Destroy(above.gameObject);
        else if (back != null) back();
        else Close();
    }

    private static void Clear()
    {
        back = null;
        help = null;
        picture = null;
        refresh.Clear();
        helps.Clear();
    }

    private static void Close()
    {
        if (window != null) Object.Destroy(window);
        window = null;
        Clear();
    }
}
