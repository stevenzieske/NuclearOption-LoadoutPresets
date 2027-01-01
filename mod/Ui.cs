using System;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoadoutPresets;

/// <summary>Copies of the game's own widgets, so the mod draws no art of its own.</summary>
internal static class Ui
{
    private static Transform holder;
    private static Button button;
    private static TMP_InputField input;
    private static TMP_Dropdown dropdown;
    private static Slider slider;

    public static bool Ready => button != null && input != null && dropdown != null && slider != null;

    /// <summary>Call on the main menu until Ready.</summary>
    public static void Capture(MainMenu menu)
    {
        if (holder == null)
        {
            var go = new GameObject("LoadoutPresetsTemplates");
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            holder = go.transform;
        }
        var missions = (Button)AccessTools.Field(typeof(MainMenu), "missionsButton").GetValue(menu);
        var name = (TMP_InputField)AccessTools.Field(typeof(MainMenu), "inputPlayerName").GetValue(menu);
        if (button == null) button = Keep(missions);
        if (input == null) input = Keep(name);
        foreach (var tab in GameAssets.i.settingsMenu.GetComponentsInChildren<SettingsMenuButton>(true))
        {
            var prefab = AccessTools.Field(typeof(SettingsMenuButton), "MenuPrefab").GetValue(tab) as GameObject;
            if (prefab == null) continue;
            if (dropdown == null && prefab.GetComponentInChildren<GraphicsMenu>(true) != null)
                dropdown = Keep(prefab.GetComponentsInChildren<TMP_Dropdown>(true).FirstOrDefault());
            if (slider == null)
                slider = Keep(prefab.GetComponentsInChildren<Slider>(true).FirstOrDefault());
        }
    }

    private static T Keep<T>(T source) where T : Component
    {
        if (source == null) return null;
        var copy = UnityEngine.Object.Instantiate(source.gameObject, holder).GetComponent<T>();
        Strip(copy.gameObject);
        return copy;
    }

    /// <summary>Removes the game's behaviour from a copy and keeps its looks.</summary>
    private static void Strip(GameObject copy)
    {
        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            var space = script.GetType().Namespace ?? "";
            if (script is EventTrigger || !(space.StartsWith("UnityEngine") || space.StartsWith("TMPro") || script.GetType().Name.Contains("Style")))
                UnityEngine.Object.DestroyImmediate(script);
        }
        // Wiring set in the game's editor survives RemoveAllListeners, so the events are replaced.
        foreach (var b in copy.GetComponentsInChildren<Button>(true)) b.onClick = new Button.ButtonClickedEvent();
        foreach (var d in copy.GetComponentsInChildren<TMP_Dropdown>(true)) d.onValueChanged = new TMP_Dropdown.DropdownEvent();
        foreach (var s in copy.GetComponentsInChildren<Slider>(true)) s.onValueChanged = new Slider.SliderEvent();
        foreach (var i in copy.GetComponentsInChildren<TMP_InputField>(true))
        {
            i.onValueChanged = new TMP_InputField.OnChangeEvent();
            i.onEndEdit = new TMP_InputField.SubmitEvent();
            i.onSubmit = new TMP_InputField.SubmitEvent();
            i.onSelect = new TMP_InputField.SelectionEvent();
            i.onDeselect = new TMP_InputField.SelectionEvent();
        }
    }

    /// <summary>Top left corner of the widget at x, y from the parent's top left.</summary>
    public static T Place<T>(T widget, float x, float y, float width, float height) where T : Component
    {
        var rect = (RectTransform)widget.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        rect.localScale = Vector3.one;
        return widget;
    }

    private static T Clone<T>(T template, Transform parent) where T : Component
    {
        var copy = UnityEngine.Object.Instantiate(template.gameObject, parent).GetComponent<T>();
        copy.gameObject.SetActive(true);
        return copy;
    }

    private static void Fit(TMP_Text text, TextAlignmentOptions alignment)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = 9f;
        text.fontSizeMax = 18f;
        text.alignment = alignment;
    }

    public static void Fill(Component child, float margin)
    {
        var rect = (RectTransform)child.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(margin, 0f);
        rect.offsetMax = new Vector2(-margin, 0f);
    }

    public static Button Button(Transform parent, string label, Action click)
    {
        var copy = Clone(button, parent);
        var text = copy.GetComponentInChildren<TMP_Text>(true);
        Fit(text, TextAlignmentOptions.Center);
        Fill(text, 4f);
        text.text = label;
        copy.onClick.AddListener(() => click());
        return copy;
    }

    public static void SetLabel(Button target, string label) => target.GetComponentInChildren<TMP_Text>(true).text = label;

    public static TMP_Text Label(Transform parent, string content, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var text = Clone(button.GetComponentInChildren<TMP_Text>(true), parent);
        Fit(text, alignment);
        text.raycastTarget = false;
        text.richText = false;
        text.text = content;
        return text;
    }

    /// <param name="live">A dropdown of the current screen to copy, else the one from the settings menu.</param>
    public static TMP_Dropdown Dropdown(Transform parent, Action<int> changed, TMP_Dropdown live = null)
    {
        var copy = Clone(live != null ? live : dropdown, parent);
        // The template was stripped when it was kept.
        if (live != null) Strip(copy.gameObject);
        copy.ClearOptions();
        // The settings menu's lists use another font than the rest of the game.
        var font = button.GetComponentInChildren<TMP_Text>(true).font;
        if (copy.captionText != null) copy.captionText.font = font;
        if (copy.itemText != null) copy.itemText.font = font;
        // Long weapon names shrink to stay on one line.
        if (copy.captionText != null) Shrink(copy.captionText);
        copy.interactable = true;
        copy.onValueChanged.AddListener(index => changed(index));
        return copy;
    }

    /// <summary>A box in the middle of a dimmed screen, above an open dropdown list, which so stays open.</summary>
    public static (GameObject shade, Transform box) Modal(Transform host, string name, float width, float height)
    {
        var shade = Panel(host, name, new Color(0f, 0f, 0f, 0.6f));
        Fill(shade, 0f);
        var canvas = shade.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30100;
        canvas.additionalShaderChannels = host.GetComponentInParent<Canvas>().additionalShaderChannels;
        shade.gameObject.AddComponent<GraphicRaycaster>();
        var box = Panel(shade.transform, "Box", Solid).transform;
        var rect = (RectTransform)box;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = Vector2.zero;
        return (shade.gameObject, box);
    }

    /// <summary>Text that gets smaller instead of taking a second line.</summary>
    public static void Shrink(TMP_Text text)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = 9f;
        text.enableAutoSizing = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>A list that scrolls, with a bar. Its rows go into what is returned, whose height is theirs.</summary>
    public static RectTransform ScrollList(Transform parent, float x, float y, float width, float height)
    {
        const float Bar = 12f;
        var view = Panel(parent, "List", new Color(0f, 0f, 0f, 0.35f));
        Place(view, x, y, width - Bar - 4f, height);
        view.gameObject.AddComponent<RectMask2D>();
        var content = (RectTransform)new GameObject("Rows", typeof(RectTransform)).transform;
        content.SetParent(view.transform, false);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = new Vector2(width - Bar - 4f, 0f);
        var track = Panel(parent, "Scrollbar", new Color(0f, 0f, 0f, 0.35f));
        Place(track, x + width - Bar, y, Bar, height);
        var handle = Panel(track.transform, "Handle", new Color(0.32f, 0.35f, 0.37f));
        Fill(handle, 0f);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.verticalScrollbar = bar;
        return content;
    }

    /// <summary>A clickable line of a scroll list. Plain, as the game's button art ignores the list's edges.</summary>
    public static Button Row(Transform parent, string label, Action click)
    {
        var image = Panel(parent, "Row", new Color(0.32f, 0.35f, 0.37f));
        var row = image.gameObject.AddComponent<Button>();
        row.targetGraphic = image;
        row.onClick.AddListener(() => click());
        Fill(Label(image.transform, label), 12f);
        return row;
    }

    private static bool typing;

    /// <summary>As the game's chat does it: while a name is typed, no key flies the aircraft or opens the chat.</summary>
    public static void Keyboard(bool on)
    {
        if (on != typing || GameManager.playerInput == null) return;
        // Not while the key that ended the typing is still down, or the game takes it as its own.
        if (on && (UnityEngine.Input.GetKey(KeyCode.Return) || UnityEngine.Input.GetKey(KeyCode.KeypadEnter) || UnityEngine.Input.GetKey(KeyCode.Escape))) return;
        typing = !on;
        foreach (var map in GameManager.playerInput.controllers.maps.GetAllMaps(Rewired.ControllerType.Keyboard)) map.enabled = on;
    }

    public static TMP_InputField Input(Transform parent, string placeholder)
    {
        var copy = Clone(input, parent);
        copy.SetTextWithoutNotify("");
        copy.characterLimit = AircraftPresets.MaxName;
        copy.interactable = true;
        copy.readOnly = false;
        // The menu's field has no box of its own; this one shows where to type, like the lists beside it.
        var box = copy.GetComponent<Image>();
        var like = dropdown.GetComponent<Image>();
        box.sprite = like.sprite;
        box.type = like.type;
        box.color = like.color;
        box.enabled = box.raycastTarget = true;
        copy.transition = Selectable.Transition.None;
        if (copy.placeholder is TMP_Text hint)
        {
            hint.text = placeholder;
            Fit(hint, TextAlignmentOptions.MidlineLeft);
        }
        if (copy.textComponent != null) Fit(copy.textComponent, TextAlignmentOptions.MidlineLeft);
        // The menu's name field is tall; its text area has to follow the smaller box.
        if (copy.textViewport != null)
        {
            Fill(copy.textViewport, 8f);
            foreach (RectTransform child in copy.textViewport) Fill(child, 0f);
        }
        return copy;
    }

    public static Slider Slider(Transform parent, Action<float> changed)
    {
        var copy = Clone(slider, parent);
        // The copied slider brings the caption of its setting along: keep only the slider's own parts.
        foreach (Transform child in copy.transform)
            if (child.name != "Background" && !(copy.fillRect != null && copy.fillRect.IsChildOf(child))
                && !(copy.handleRect != null && copy.handleRect.IsChildOf(child)))
                UnityEngine.Object.Destroy(child.gameObject);
        copy.minValue = 0f;
        copy.maxValue = 1f;
        copy.wholeNumbers = false;
        copy.onValueChanged.AddListener(value => changed(value));
        return copy;
    }

    /// <summary>Flat and nearly opaque: the game's panel art lets the menu shine through.</summary>
    /// <summary>For a box over other controls: at a panel's 98 % they show through.</summary>
    public static readonly Color Solid = new Color(0.09f, 0.11f, 0.12f);

    public static Image Panel(Transform parent, string name, Color? tint = null)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = tint ?? new Color(0.09f, 0.11f, 0.12f, 0.98f);
        return image;
    }
}
