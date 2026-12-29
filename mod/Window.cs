using Action = System.Action;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.AddressableScripts;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoadoutPresets;

/// <summary>The main menu button and the window that edits presets without a mission.</summary>
internal static class Window
{
    private const float Width = 1600f, Height = 940f, Top = 236f, Row = 40f;

    private static Button opener;
    private static GameObject root;
    private static Transform panel, rows;
    private static PresetBar bar;
    private static List<AircraftDefinition> aircraft;
    private static AircraftDefinition plane;
    // What the editor shows: the picked preset itself, or a draft that "Save new" copies.
    private static Preset editing;
    private static Transform layer;
    // The picked preset as it was when picked: on leaving it, a change is offered to the other faction's copy.
    private static Preset watched, before;
    private static string watchedKey;

    public static void Attach(MainMenu menu)
    {
        if (opener != null) return;
        var workshop = menu.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "WorkshopButton");
        if (workshop == null) return;
        // Beside the button column's layout, not inside it, so no button of the game moves.
        opener = Ui.Button(workshop.transform.parent.parent, "LOADOUT PRESETS", () => Open((Transform)AccessTools.Field(typeof(MainMenu), "overlayMenuLayer").GetValue(menu)));
        opener.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        // Same letters as the buttons above it.
        var text = opener.GetComponentInChildren<TMP_Text>(true);
        text.fontSizeMax = workshop.GetComponentInChildren<TMP_Text>(true).fontSize;
        var rect = (RectTransform)opener.transform;
        var like = (RectTransform)workshop.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = like.rect.size;
        var step = like.rect.height + 15f;
        rect.position = like.TransformPoint(like.rect.center) - new Vector3(0f, step * like.lossyScale.y, 0f);
    }

    private static Action closed;

    public static bool IsOpen => root != null;

    /// <param name="host">Where the window goes: the screen it opens over.</param>
    /// <param name="start">The aircraft shown first, null for the first in the list.</param>
    public static void Open(Transform host, AircraftDefinition start = null, Action onClose = null)
    {
        if (root != null) return;
        aircraft = Encyclopedia.i.aircraft.Where(a => a != null && a.IsAllowed(false)).ToList();
        if (aircraft.Count == 0) return;
        layer = host;
        closed = onClose;
        // A screen that went away took an open window with it, without Close.
        watched = null;
        var first = Mathf.Max(0, aircraft.IndexOf(start));

        var shade = Ui.Panel(layer, "LoadoutPresetsWindow", new Color(0f, 0f, 0f, 0.6f));
        root = shade.gameObject;
        var rect = (RectTransform)root.transform;
        Ui.Fill(rect, 0f);

        var box = Ui.Panel(root.transform, "Panel", Ui.Solid);
        panel = box.transform;
        var boxRect = (RectTransform)panel;
        boxRect.anchorMin = boxRect.anchorMax = boxRect.pivot = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(Width, Height);
        boxRect.anchoredPosition = Vector2.zero;

        Ui.Place(Ui.Label(panel, "LOADOUT PRESETS"), 20f, 12f, 500f, Row);
        Ui.Place(Ui.Button(panel, "Close", Close), Width - 140f, 12f, 120f, Row);
        var planes = Ui.Place(Ui.Dropdown(panel, i => Show(aircraft[i])), 20f, 62f, 400f, Row);
        planes.AddOptions(aircraft.Select(a => a.unitName).ToList());
        planes.SetValueWithoutNotify(first);
        planes.RefreshShownValue();
        var export = Ui.Place(Ui.Button(panel, "Export", () => Files.Export(root.transform, Exchange.One(Plugin.Store, plane.jsonKey, bar.Current),
            plane.unitName + " " + bar.Current.Name, bar.Say)), 440f, 62f, 140f, Row);
        Ui.Place(Ui.Button(panel, "Export all", () => Files.Export(root.transform, Plugin.Store,
            "All presets " + System.DateTime.Now.ToString("yyyy-MM-dd"), bar.Say)), 586f, 62f, 160f, Row);
        // Over the window itself, so that its questions close with it.
        Ui.Place(Ui.Button(panel, "Import", () => Files.Import(root.transform, message =>
        {
            bar.Refresh();
            bar.Say(message);
        })), 752f, 62f, 140f, Row);
        Ui.Place(Ui.Button(panel, "Restore defaults", RestoreDefaults), 898f, 62f, 220f, Row);

        var barRoot = new GameObject("Bar", typeof(RectTransform));
        barRoot.transform.SetParent(panel, false);
        Ui.Place(barRoot.transform, 20f, 112f, Width - 40f, 90f);
        bar = new PresetBar(barRoot.transform, 2, false);
        bar.Capture = () => Copy(editing);
        bar.Host = layer;
        editing = null;
        bar.Refreshed = () =>
        {
            // The picked preset is edited; a draft stays until one is picked; a deleted one is left.
            if (bar.Current != watched) Watch(bar.Current);
            editing = bar.Current ?? (editing == null || editing.Name != null ? Fresh() : editing);
            export.interactable = bar.Current != null;
            redraw = true;
        };
        Show(aircraft[first]);
    }

    private static void RestoreDefaults()
    {
        var defaults = Plugin.Defaults();
        var removed = Exchange.Extra(Plugin.Store, defaults);
        var changed = Exchange.Differing(Plugin.Store, defaults);
        string List(List<string> names) => string.Join(", ", names.Take(8)) + (names.Count > 8 ? " and more." : ".");
        var message = "Restore the default presets of every aircraft?";
        if (removed.Count > 0) message += "\n\n" + removed.Count + " of your own are removed: " + List(removed) + "\nExport all first to keep them.";
        if (changed.Count > 0) message += "\n\n" + changed.Count + " changed ones are reset: " + List(changed);
        Dialog.Ask(root.transform, message, () =>
        {
            Exchange.Restore(Plugin.Store, Plugin.Defaults(), overwrite: true);
            Plugin.Save();
            // Restored content is no change of the user's, so no copy is offered for it.
            if (watched != null) before = Copy(watched);
            bar.Refresh();
            bar.Say("Default presets restored.");
        });
    }

    /// <summary>Asks about the preset just left, then watches this one.</summary>
    private static void Watch(Preset preset)
    {
        if (watched != null && Plugin.Store.For(watchedKey).Presets.Contains(watched)
            && (!watched.SameMounts(before.Mounts) || watched.Fuel != before.Fuel || watched.RadarOn != before.RadarOn))
            Twins.Offer(layer, watchedKey, watched, () =>
            {
                // The copy may be the preset now watched: what was just written is no change of the user's.
                if (watched != null) before = Copy(watched);
                bar?.Refresh();
            });
        watched = preset;
        before = preset == null ? null : Copy(preset);
        watchedKey = plane.jsonKey;
    }

    public static void Close()
    {
        if (root != null) Watch(null);
        if (root != null) Object.Destroy(root);
        root = null;
        bar = null;
        var done = closed;
        closed = null;
        done?.Invoke();
    }

    private static void Show(AircraftDefinition definition)
    {
        plane = definition;
        bar.Show(plane.jsonKey);
        editing = bar.Current ?? Fresh();
        Draw();
    }

    private static Preset Fresh() => new Preset
    {
        Fuel = plane.aircraftParameters.DefaultFuelLevel,
        Mounts = Game.FromLoadout(plane.aircraftParameters.DefaultPlayerLoadout),
    };

    private static Preset Copy(Preset from) => new Preset
    {
        RadarOn = from.RadarOn,
        Fuel = from.Fuel,
        Livery = from.Livery,
        Mounts = from.Mounts.Select(m => new PresetMount { Mount = m.Mount, Cargo = new List<string>(m.Cargo) }).ToList(),
    };

    /// <summary>A change to a saved preset is kept at once; a draft waits for "Save new".</summary>
    private static void Edited()
    {
        if (bar.Current == editing)
        {
            var from = editing.Name;
            bar.Plane.Refile(editing);
            PresetBar.Renamed(plane.jsonKey, from, editing.Name);
            Plugin.Save();
            bar.Refresh();
        }
        // Not now: this runs inside an event of one of the widgets being replaced.
        redraw = true;
    }

    private static bool redraw;

    public static void Update()
    {
        // The slider reports every step of a drag, so it is written once the button is up, window open or not.
        if (saveSoon && !UnityEngine.Input.GetMouseButton(0))
        {
            saveSoon = false;
            Plugin.Save();
        }
        if (root != null && redraw) Draw();
    }

    private static void Draw()
    {
        redraw = false;
        if (rows != null) Object.Destroy(rows.gameObject);
        rows = new GameObject("Rows", typeof(RectTransform)).transform;
        rows.SetParent(panel, false);
        Ui.Place(rows, 20f, Top, Width - 40f, Height - Top);

        var sets = Game.Sets(plane);
        while (editing.Mounts.Count < sets.Length) editing.Mounts.Add(new PresetMount());
        var loadout = new Loadout(editing.Mounts.Take(sets.Length).Select(m => Loadout.Mount.FromWeaponMountSafe(Game.Mount(m.Mount))).ToList());
        var step = Mathf.Min(46f, 640f / Mathf.Max(1, sets.Length));
        for (var i = 0; i < sets.Length; i++) HardpointRow(sets[i], editing.Mounts[i], loadout, i * step, step - 4f);
        FuelAndLivery(sets.Length * step + 16f);
        Bays(sets);
    }

    /// <summary>One side's vehicles push out the other's, so that is asked first.</summary>
    private static void ConfirmOtherSideGoes(string side, string what, Action go)
    {
        var goes = Game.Counted(editing.Mounts.SelectMany(m => m.Cargo).Where(k => !Game.Suits(Factions.Side(k), side)), Game.MarkedName);
        if (goes.Length == 0) go();
        else Dialog.Ask(layer, what + " removes " + goes + ".\n\nContinue?", go);
    }

    private static void ShowUnit(UnitDefinition unit)
    {
        var about = Game.About(unit);
        string action = null;
        Action act = null;
        if (Battery.Of(unit.jsonKey) is { } battery)
        {
            // Spread over every custom cargo bay: a small one holds only a part.
            var sets = Game.Sets(plane);
            var bays = Enumerable.Range(0, sets.Length).Where(i => Game.HasCargo(Game.Mount(editing.Mounts[i].Mount))).ToList();
            var setup = battery.Fill(unit.jsonKey, Factions.Side(unit.jsonKey) ?? Factions.Side(editing), Factions.Side, bays.Count,
                (bay, held, key) => Game.Fits(sets[bays[bay]], held, key));
            action = setup == null ? "Setup does not fit" : "Replace cargo with setup";
            if (setup != null)
            {
                about += "\n\nSetup: " + Game.Counted(setup.SelectMany(held => held), Game.UnitName);
                var side = Factions.Of(setup.SelectMany(held => held), Factions.Side);
                act = () => ConfirmOtherSideGoes(side, "This setup", () =>
                {
                    for (var i = 0; i < bays.Count; i++) editing.Mounts[bays[i]].Cargo = setup[i];
                    Edited();
                });
            }
        }
        Preview.Show(root.transform, unit.unitName, about, unit.unitPrefab, action, act);
    }

    private static void HardpointRow(HardpointSet set, PresetMount saved, Loadout loadout, float y, float height)
    {
        Ui.Place(Ui.Label(rows, set.name), 0f, y, 240f, height);
        var options = Game.Options(set);
        var mount = Game.Mount(saved.Mount);
        // A preset can hold a mount the game no longer offers; it must not look empty.
        if (mount != null && !options.Contains(mount)) options.Add(mount);
        var pick = Ui.Place(Ui.Dropdown(rows, index =>
        {
            saved.Mount = index == 0 ? null : options[index - 1].jsonKey;
            saved.Cargo.Clear();
            Edited();
        }), 246f, y, 360f, height);
        Preview.OnItems(pick, index =>
        {
            // Not for "Empty", and not for custom cargo, which is a container for the units beside it.
            var entry = index > 0 ? options[index - 1] : null;
            if (entry == null || entry.Cargo) return null;
            return () => Preview.Show(root.transform, entry.mountName,
                entry.info != null && !string.IsNullOrEmpty(entry.info.description) ? entry.info.description : entry.description,
                entry.prefab);
        });
        pick.AddOptions(new[] { "Empty" }.Concat(options.Select(o => o.mountName)).ToList());
        pick.SetValueWithoutNotify(options.IndexOf(mount) + 1);
        pick.RefreshShownValue();
        if (set.BlockedByOtherHardpoint(loadout))
        {
            pick.interactable = false;
            return;
        }
        if (!Game.HasCargo(mount)) return;

        var units = Game.Offered(set, saved.Cargo);
        var choice = Ui.Place(Ui.Dropdown(rows, _ => { }), 612f, y, 300f, height);
        Preview.OnItems(choice, index =>
        {
            if (index >= units.Count) return null;
            var unit = units[index];
            return () => ShowUnit(unit);
        });
        choice.AddOptions(units.Count > 0 ? units.Select(u => Game.MarkedName(u.jsonKey)).ToList() : new List<string> { "(full)" });
        choice.interactable = units.Count > 0;
        if (lastUnit.TryGetValue(set.name, out var last))
            choice.SetValueWithoutNotify(Mathf.Max(0, units.FindIndex(u => u.jsonKey == last)));
        var add = Ui.Place(Ui.Button(rows, "Add", () =>
        {
            var unit = units[choice.value];
            lastUnit[set.name] = unit.jsonKey;
            var side = Factions.Side(unit.jsonKey);
            ConfirmOtherSideGoes(side, "Adding " + unit.unitName, () =>
            {
                foreach (var mount in editing.Mounts) mount.Cargo.RemoveAll(k => !Game.Suits(Factions.Side(k), side));
                saved.Cargo.Add(unit.jsonKey);
                Edited();
            });
        }), 918f, y, 80f, height);
        add.interactable = units.Count > 0;
        var clear = Ui.Place(Ui.Button(rows, "Clear", () =>
        {
            saved.Cargo.Clear();
            Edited();
        }), 1004f, y, 80f, height);
        clear.interactable = saved.Cargo.Count > 0;
    }

    private static string Weight(HardpointSet set, float mass) =>
        UnitConverter.WeightReading(mass) + " / " + UnitConverter.WeightReading(set.massLimit);

    /// <summary>The right column: per cargo bay its weight, the bay from above and what is in it.</summary>
    private static void Bays(HardpointSet[] sets)
    {
        const float Left = 1104f, Wide = 456f, Line = 24f, Item = 30f, Picture = 380f;
        var loaded = Enumerable.Range(0, sets.Length).Where(i => Game.HasCargo(Game.Mount(editing.Mounts[i].Mount))).ToList();
        if (loaded.Count == 0) return;
        Ui.Place(Ui.Panel(rows, "Divider", new Color(1f, 1f, 1f, 0.15f)), Left - 12f, 0f, 2f, Height - Top - 20f);
        var column = Wide / loaded.Count;
        var x = Left;
        foreach (var i in loaded)
        {
            var cargo = editing.Mounts[i].Cargo;
            var placed = Game.Pack(sets[i], cargo, out _, out var mass);
            var wide = column - 12f;
            Ui.Place(Ui.Label(rows, sets[i].name, TextAlignmentOptions.Center), x, 0f, wide, Line);
            Ui.Place(Ui.Label(rows, Weight(sets[i], mass), TextAlignmentOptions.Center), x, Line, wide, Line);

            var size = sets[i].dimensions;
            var scale = Mathf.Min((wide - 16f) / size.x, (Picture - 16f) / size.z);
            var back = Ui.Place(Ui.Panel(rows, "Back", new Color(0f, 0f, 0f, 0.45f)), x, Line * 2f + 8f, wide, Picture).transform;
            var bay = Frame(back, (wide - size.x * scale) * 0.5f, (Picture - size.z * scale) * 0.5f, size.x * scale, size.z * scale);
            // Centred the way the game centres the load.
            var used = placed.Aggregate(Vector2.zero, (most, p) => Vector2.Max(most, p.at.max));
            var shift = (new Vector2(size.x, size.z) - used) * 0.5f;
            foreach (var (unit, at) in placed)
            {
                var (width, height) = (at.width * scale - 2f, at.height * scale - 2f);
                var box = Frame(bay, (at.x + shift.x) * scale + 1f, (size.z - at.yMax - shift.y) * scale + 1f, width, height);
                if (unit.width > 1.5f && unit.length > 2f)
                {
                    var code = Ui.Place(Ui.Label(box, unit.code, TextAlignmentOptions.Center), 0f, 0f, width, height);
                    Ui.Shrink(code);
                }
            }

            var y = Line * 2f + Picture + 18f;
            foreach (var group in cargo.GroupBy(k => k))
            {
                if (y + Item > Height - Top - 8f) break;
                Ui.Place(Ui.Label(rows, group.Count() + "x", TextAlignmentOptions.MidlineRight), x, y, 36f, Line);
                Ui.Place(Ui.Label(rows, Game.MarkedName(group.Key)), x + 44f, y, wide - 114f, Line);
                var key = group.Key;
                // The list is the only way to look at a unit once the bay is full.
                if (Encyclopedia.Lookup.TryGetValue(key, out var held))
                    Ui.Place(Ui.Button(rows, "?", () => ShowUnit(held)),
                        x + wide - 64f, y - 1f, 30f, Line + 2f);
                Ui.Place(Ui.Button(rows, "-", () =>
                {
                    cargo.RemoveAt(cargo.LastIndexOf(key));
                    Edited();
                }), x + wide - 30f, y - 1f, 30f, Line + 2f);
                y += Item;
            }
            x += column;
        }
    }

    /// <summary>A white outline on nothing.</summary>
    private static Transform Frame(Transform parent, float x, float y, float width, float height)
    {
        var frame = Ui.Place(Ui.Panel(parent, "Frame", Color.clear), x, y, width, height).transform;
        void Line(float left, float top, float w, float h) => Ui.Place(Ui.Panel(frame, "Line", Color.white), left, top, w, h);
        Line(0f, 0f, width, 2f);
        Line(0f, height - 2f, width, 2f);
        Line(0f, 0f, 2f, height);
        Line(width - 2f, 0f, 2f, height);
        return frame;
    }

    private static readonly Dictionary<string, string> lastUnit = new Dictionary<string, string>();

    private static void FuelAndLivery(float y)
    {
        Ui.Place(Ui.Label(rows, "Fuel"), 0f, y, 240f, Row);
        var percent = Ui.Place(Ui.Label(rows, $"{editing.Fuel * 100f:F0}%"), 616f, y, 80f, Row);
        var fuel = Ui.Place(Ui.Slider(rows, value =>
        {
            editing.Fuel = value;
            percent.text = $"{value * 100f:F0}%";
            if (bar.Current == editing) saveSoon = true;
        }), 246f, y + 8f, 360f, 24f);
        fuel.SetValueWithoutNotify(editing.Fuel);

        var liveries = new List<(LiveryKey key, string label)>();
        LoadoutSelector.GetLiveryOptions(liveries, plane, null, true);
        Ui.Place(Ui.Label(rows, "Livery"), 0f, y + 46f, 240f, Row);
        var pick = Ui.Place(Ui.Dropdown(rows, index =>
        {
            editing.Livery = index == 0 ? null : liveries[index - 1].label;
            Edited();
        }), 246f, y + 46f, 360f, Row);
        pick.AddOptions(new[] { "(unchanged)" }.Concat(liveries.Select(l => l.label)).ToList());
        pick.SetValueWithoutNotify(liveries.FindIndex(l => l.label == editing.Livery) + 1);
        pick.RefreshShownValue();
    }

    private static bool saveSoon;
}
