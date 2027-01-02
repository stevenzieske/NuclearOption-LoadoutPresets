using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoadoutPresets;

/// <summary>The preset bar on the aircraft selection screen.</summary>
[HarmonyPatch]
internal static class Hangar
{
    private static readonly AccessTools.FieldRef<LoadoutSelector, Aircraft> AircraftOf = AccessTools.FieldRefAccess<LoadoutSelector, Aircraft>("aircraft");
    private static readonly AccessTools.FieldRef<LoadoutSelector, Airbase> AirbaseOf = AccessTools.FieldRefAccess<LoadoutSelector, Airbase>("airbase");
    private static readonly AccessTools.FieldRef<LoadoutSelector, TMP_Dropdown> LiveryOf = AccessTools.FieldRefAccess<LoadoutSelector, TMP_Dropdown>("liveryDropdown");
    private static readonly AccessTools.FieldRef<LoadoutSelector, Slider> FuelOf = AccessTools.FieldRefAccess<LoadoutSelector, Slider>("fuelLevel");

    private static LoadoutSelector selector;
    private static PresetBar bar;
    private static CanvasGroup group;
    // The field drops focus in the very frame of the Escape, so this is a time and not a flag.
    private static float typedAt = -1f;
    private static string pending;
    private static float nextCheck;

    /// <summary>A preset name is being typed on the spawn screen.</summary>
    public static bool Typing => group != null && bar.Typing;

    /// <summary>The Escape that has just closed the preset window must not also leave the screen.</summary>
    public static void Escaped() => typedAt = Time.unscaledTime;

    /// <summary>After the preset window: the bar shows what is there now.</summary>
    public static void Reload()
    {
        if (group != null && AircraftOf(selector) != null) bar.Show(AircraftOf(selector).definition.jsonKey);
    }

    public static void Update()
    {
        if (group == null) return;
        if (bar.Typing) typedAt = Time.unscaledTime;
        if (selector == null || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.1f;
        // The cargo window opens over the same space.
        var covered = selector.GetComponentInChildren<CargoManagerUI>(false) != null;
        group.alpha = covered ? 0f : 1f;
        group.blocksRaycasts = group.interactable = !covered;
        // Polled, as the game reports weapon and fuel changes but not livery ones.
        if (AircraftOf(selector) != null) bar.MarkChanges();
    }

    /// <summary>
    /// Escape in the name field or over the preset window must not leave the screen; everything else still may.
    /// </summary>
    [HarmonyPrefix, HarmonyPatch(typeof(AircraftSelectionMenu), nameof(AircraftSelectionMenu.ReturnToMap))]
    private static bool KeepOpenWhileTyping()
    {
        var escape = Input.GetKeyDown(KeyCode.Escape) || GameManager.playerInput.GetButton("Pause");
        var keep = escape && (Window.IsOpen || Time.unscaledTime - typedAt < 0.2f);
        Window.Close();
        // The game asks again every frame while the button is held, so the hold lasts as long as it does.
        if (keep) typedAt = Time.unscaledTime;
        return !keep;
    }

    /// <summary>The first time an aircraft comes up in a mission, the starred preset is what it loads.</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.LoadDefaults))]
    private static void StarredFirst(LoadoutSelector __instance)
    {
        var aircraft = AircraftOf(__instance);
        if (aircraft == null || GameManager.aircraftCustomization.ContainsKey(aircraft.definition)) return;
        var key = aircraft.definition.jsonKey;
        var plane = Plugin.Store.For(key);
        var starred = plane.Starred(Side(__instance), Factions.Side);
        if (starred == null)
        {
            PresetBar.Selected.Remove(key);
            return;
        }
        PresetBar.Selected[key] = starred.Name;
        var dropped = new List<string>();
        GameManager.aircraftCustomization[aircraft.definition] = Customize(__instance, aircraft, starred, dropped);
        pending = Dropped(dropped);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft))]
    private static void Attach(LoadoutSelector __instance)
    {
        if (!Ui.Ready) return;
        var menu = __instance.GetComponentInParent<AircraftSelectionMenu>();
        if (menu == null) return;
        if (group == null || selector != __instance) Build(menu, __instance);
        bar.Faction = Side(__instance);
        bar.Show(AircraftOf(__instance).definition.jsonKey);
        bar.Say(pending ?? "");
        pending = null;
    }

    private static string Side(LoadoutSelector owner) => AirbaseOf(owner).CurrentHQ.faction.factionTag;

    private static void Build(AircraftSelectionMenu menu, LoadoutSelector owner)
    {
        selector = owner;
        var root = new GameObject("LoadoutPresetsBar", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(menu.transform, false);
        group = root.GetComponent<CanvasGroup>();
        var rect = (RectTransform)root.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        // Just above the livery and weapon row, left of the value and fuel panel.
        rect.anchoredPosition = new Vector2(4f, 224f);
        rect.sizeDelta = new Vector2(1636f, 66f);
        bar = new PresetBar(root.transform, 1, true, LiveryOf(owner));
        bar.Capture = () => new Preset
        {
            Fuel = FuelOf(selector).value,
            Livery = Label(LiveryOf(selector)),
            Mounts = Game.FromLoadout(selector.GenerateLoadoutFromDropdowns()),
        };
        bar.Picked = Apply;
        bar.Host = menu.transform;
        // Its own line above the bar, so nothing of the game or the bar moves.
        Ui.Place(Ui.Button(root.transform, "LOADOUT PRESETS", () => Window.Open(menu.transform, AircraftOf(selector)?.definition, Reload)),
            0f, -46f, 240f, 40f);
    }

    private static string Label(TMP_Dropdown dropdown) =>
        dropdown.value < dropdown.options.Count ? dropdown.options[dropdown.value].text : null;

    private static string Dropped(List<string> dropped) =>
        dropped.Count == 0 ? "" : "Not available here, left out: " + string.Join(", ", dropped);

    private static AircraftCustomization Customize(LoadoutSelector owner, Aircraft aircraft, Preset preset, List<string> dropped)
    {
        var loadout = Game.ToLoadout(preset, aircraft.definition, AirbaseOf(owner), dropped);
        var liveries = LiveryOf(owner);
        var livery = liveries.options.FindIndex(o => o.text == preset.Livery);
        if (livery < 0) livery = liveries.value;
        return new AircraftCustomization(loadout, Mathf.Clamp01(preset.Fuel), livery);
    }

    private static void Apply(Preset preset)
    {
        var aircraft = AircraftOf(selector);
        if (aircraft == null) return;
        var dropped = new List<string>();
        var chosen = Customize(selector, aircraft, preset, dropped);
        // Without this the game would read the cargo still hanging on the aircraft instead of the preset's.
        aircraft.weaponManager.RemoveWeapons();
        GameManager.aircraftCustomization[aircraft.definition] = chosen;
        selector.LoadDefaults();
        bar.Say(Dropped(dropped));
    }
}
