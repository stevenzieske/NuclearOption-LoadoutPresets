using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoadoutPresets;

/// <summary>A popup over the window: a turning model of a weapon or cargo unit and the game's description.</summary>
internal class Preview : MonoBehaviour
{
    // A layer and a place of its own, so the preview camera sees nothing but the model.
    private const int Layer = 31;
    private const float Width = 760f, Height = 640f, ViewWidth = Width - 40f, ViewHeight = 390f;

    private GameObject stage;
    private Transform turntable;
    private RenderTexture picture;

    /// <summary>A "?" on each entry of the open list. show gives what it opens, or null for entries without one.</summary>
    public static void OnItems(TMP_Dropdown dropdown, Func<int, Action> show)
    {
        dropdown.gameObject.AddComponent<Items>().Show = show;
        var item = dropdown.template.GetComponentInChildren<Toggle>(true).transform;
        var button = Ui.Button(item, "?", () => { });
        button.gameObject.AddComponent<ItemButton>();
        var rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.offsetMin = new Vector2(-34f, 2f);
        rect.offsetMax = new Vector2(-2f, -2f);
        // The menu button's picture ignores the list's clipping and would hang out below it.
        foreach (var graphic in button.GetComponentsInChildren<MaskableGraphic>(true))
        {
            if (graphic is Image image) image.material = null;
            graphic.maskable = true;
        }
        // The name stays between the selection tick and the button, on one line.
        var name = dropdown.itemText;
        name.rectTransform.offsetMin += new Vector2(16f, 0f);
        name.rectTransform.offsetMax -= new Vector2(34f, 0f);
        Ui.Shrink(name);
    }

    private class Items : MonoBehaviour
    {
        public Func<int, Action> Show;
    }

    private class ItemButton : MonoBehaviour
    {
        // The list is a copy of the template, made when it opens, so the click is wired up here.
        private void Start()
        {
            var item = transform.parent;
            // The first child of the list is the hidden template entry.
            var show = GetComponentInParent<Items>()?.Show(item.GetSiblingIndex() - 1);
            if (show == null) gameObject.SetActive(false);
            else GetComponent<Button>().onClick.AddListener(() => show());
        }
    }

    public static void Show(Transform window, string title, string description, GameObject prefab,
        string action = null, Action act = null)
    {
        var shade = Ui.Panel(window, "Preview", new Color(0f, 0f, 0f, 0.6f));
        Ui.Fill(shade, 0f);
        // Above an open dropdown list, so the list is still there after closing.
        var canvas = shade.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30100;
        canvas.additionalShaderChannels = window.GetComponentInParent<Canvas>().additionalShaderChannels;
        shade.gameObject.AddComponent<GraphicRaycaster>();
        var preview = shade.gameObject.AddComponent<Preview>();
        var box = Ui.Panel(shade.transform, "Box").transform;
        var rect = (RectTransform)box;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Width, Height);
        rect.anchoredPosition = Vector2.zero;
        Ui.Place(Ui.Label(box, title), 20f, 12f, Width - 420f, 40f);
        if (action != null)
        {
            var button = Ui.Place(Ui.Button(box, action, () =>
            {
                Destroy(shade.gameObject);
                act();
            }), Width - 390f, 12f, 240f, 40f);
            button.interactable = act != null;
        }
        Ui.Place(Ui.Button(box, "Close", () => Destroy(shade.gameObject)), Width - 140f, 12f, 120f, 40f);
        var about = Ui.Place(Ui.Label(box, description, TextAlignmentOptions.TopLeft), 20f, 468f, Width - 40f, Height - 484f);
        about.textWrappingMode = TextWrappingModes.Normal;

        if (!preview.Build(prefab))
        {
            Ui.Place(Ui.Label(box, "No 3D model for this one.", TextAlignmentOptions.Center), 20f, 64f, ViewWidth, ViewHeight);
            return;
        }
        var image = new GameObject("Model", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(box, false);
        image.texture = preview.picture;
        Ui.Place(image, 20f, 64f, ViewWidth, ViewHeight);
    }

    private bool Build(GameObject prefab)
    {
        if (prefab == null) return false;
        stage = new GameObject("LoadoutPresetsStage");
        stage.transform.position = new Vector3(0f, 5000f, 0f);
        var model = Copy(prefab, stage.transform);
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return false;

        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        turntable = new GameObject("Turntable").transform;
        turntable.SetParent(stage.transform, false);
        turntable.position = bounds.center;
        model.SetParent(turntable, true);
        turntable.localPosition = Vector3.zero;
        turntable.localScale = Vector3.one * (2f / Mathf.Max(0.01f, bounds.size.x, bounds.size.y, bounds.size.z));

        picture = new RenderTexture((int)ViewWidth * 2, (int)ViewHeight * 2, 24) { antiAliasing = 4 };
        var camera = new GameObject("Camera").AddComponent<Camera>();
        camera.transform.SetParent(stage.transform, false);
        camera.transform.localPosition = new Vector3(0f, 1.15f, -4.2f);
        camera.transform.LookAt(stage.transform.position);
        camera.fieldOfView = 32f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 20f;
        camera.cullingMask = 1 << Layer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.08f, 0.1f, 0.1f);
        camera.targetTexture = picture;
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(stage.transform, false);
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(40f, 30f, 0f);
        light.cullingMask = 1 << Layer;
        return true;
    }

    /// <summary>Only meshes and materials are copied, so none of the unit's scripts run.</summary>
    private static Transform Copy(GameObject source, Transform parent)
    {
        var root = new GameObject(source.name).transform;
        root.SetParent(parent, false);
        var coarse = source.GetComponentsInChildren<LODGroup>(true)
            .SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers).Except(g.GetLODs()[0].renderers))
            .ToHashSet();
        foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
        {
            var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (mesh == null || !renderer.enabled || coarse.Contains(renderer) || Hidden(renderer.transform, source.transform)) continue;
            var part = new GameObject(renderer.name) { layer = Layer }.transform;
            part.SetParent(root, false);
            var local = source.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            part.localPosition = local.GetColumn(3);
            part.localRotation = local.rotation;
            part.localScale = local.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
        }
        return root;
    }

    /// <summary>Switched off in the prefab, like damaged or folded variants.</summary>
    private static bool Hidden(Transform part, Transform root)
    {
        for (; part != null && part != root; part = part.parent)
            if (!part.gameObject.activeSelf) return true;
        return false;
    }

    private void Update()
    {
        if (turntable != null) turntable.Rotate(0f, 30f * Time.unscaledDeltaTime, 0f);
    }

    private void OnDestroy()
    {
        if (stage != null) Destroy(stage);
        if (picture == null) return;
        picture.Release();
        Destroy(picture);
    }
}
