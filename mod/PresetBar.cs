using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoadoutPresets;

/// <summary>The preset controls, the same in the hangar and in the main menu window.</summary>
internal class PresetBar
{
    /// <summary>The preset picked per aircraft. It decides the radar of the next spawn.</summary>
    public static readonly Dictionary<string, string> Selected = new Dictionary<string, string>();

    private const float H = 40f;
    private readonly TMP_Dropdown list;
    private readonly TMP_InputField name;
    private readonly Button load, overwrite, rename, delete, star, radar, presetRadar;
    private readonly TMP_Text status;
    private string aircraft;
    private bool confirmDelete;

    /// <summary>The current loadout as a preset without a name.</summary>
    public Func<Preset> Capture;
    public Action<Preset> Picked;
    /// <summary>After every change to the presets or to which one is picked.</summary>
    public Action Refreshed;

    /// <summary>The side whose presets the list offers, null for all of them.</summary>
    public string Faction;

    /// <summary>Where questions open.</summary>
    public Transform Host;
    public bool Typing => name != null && name.isFocused;

    /// <summary>Keeps a picked preset picked under its new name.</summary>
    public static void Renamed(string key, string from, string to)
    {
        if (Selected.TryGetValue(key, out var picked) && picked == from) Selected[key] = to;
    }

    private void Again()
    {
        if (list != null) Refresh();
    }

    private List<Preset> listed;

    public AircraftPresets Plane => Plugin.Store.For(aircraft);

    public Preset Current => aircraft != null ? SelectedFor(aircraft) : null;

    public static Preset SelectedFor(string key) =>
        Selected.TryGetValue(key, out var chosen) ? Plugin.Store.For(key).Find(chosen) : null;

    /// <param name="rows">1 for one line, 2 for the controls after Delete on a second line.</param>
    public PresetBar(Transform parent, int rows, bool withOverwrite, TMP_Dropdown live = null)
    {
        var x = 0f;
        float y = 0f;
        T Next<T>(T widget, float width) where T : Component
        {
            Ui.Place(widget, x, y, width, H);
            x += width + 6f;
            return widget;
        }
        list = Next(Ui.Dropdown(parent, Pick, live), 240f);
        // The list does not report picking what it already shows, so the hangar needs a way to load it again.
        if (withOverwrite) load = Next(Ui.Button(parent, "Load", () => Pick(list.value)), 80f);
        name = Next(Ui.Input(parent, "Preset name"), 180f);
        name.onSubmit.AddListener(_ => Submit());
        Next(Ui.Button(parent, "Save new", SaveNew), 120f);
        if (withOverwrite) overwrite = Next(Ui.Button(parent, "Overwrite", Overwrite), 120f);
        rename = Next(Ui.Button(parent, "Rename", Rename), 110f);
        delete = Next(Ui.Button(parent, "Delete", Delete), 110f);
        if (rows == 2)
        {
            x = 0f;
            y = H + 6f;
        }
        star = Next(Ui.Button(parent, "", ToggleStar), 230f);
        radar = Next(Ui.Button(parent, "", ToggleRadar), 190f);
        presetRadar = Next(Ui.Button(parent, "", CyclePresetRadar), 190f);
        // Its own reserved line under the controls, so a message moves nothing.
        status = Ui.Label(parent, "");
        Ui.Place(status, 0f, y + H + 2f, 900f, 22f);
    }

    public void Show(string key)
    {
        aircraft = key;
        name.SetTextWithoutNotify("");
        Say("");
        Refresh();
    }

    public void Say(string message) => status.text = message;

    /// <summary>A star behind the picked name while the loadout differs from what is saved.</summary>
    public void MarkChanges()
    {
        var current = Current;
        if (current == null || list.value >= list.options.Count) return;
        var label = current.ChangedBy(Capture()) ? current.Name + "*" : current.Name;
        // Only the text: rebuilding the options would close an open list.
        if (list.options[list.value].text == label) return;
        list.options[list.value].text = label;
        list.RefreshShownValue();
    }

    public void Refresh()
    {
        confirmDelete = false;
        Ui.SetLabel(delete, "Delete");
        var plane = Plane;
        var current = Current;
        list.ClearOptions();
        list.options.Add(new TMP_Dropdown.OptionData("(no preset)"));
        listed = plane.Presets.Where(p => Game.Suits(Factions.Side(p), Faction)).ToList();
        if (current != null && !listed.Contains(current))
        {
            Selected.Remove(aircraft);
            current = null;
        }
        list.options.AddRange(listed.Select(p => new TMP_Dropdown.OptionData(p.Name)));
        list.SetValueWithoutNotify(current == null ? 0 : listed.IndexOf(current) + 1);
        list.RefreshShownValue();
        var has = current != null;
        rename.interactable = delete.interactable = star.interactable = presetRadar.interactable = has;
        if (overwrite != null) overwrite.interactable = load.interactable = has;
        Ui.SetLabel(star, "Load by default: " + (has && current.Star ? "Yes" : "No"));
        Ui.SetLabel(radar, "Aircraft radar: " + (plane.RadarOn ? "On" : "Off"));
        Refreshed?.Invoke();
        Ui.SetLabel(presetRadar, "Preset radar: " + (current?.RadarOn == null ? "Auto" : current.RadarOn.Value ? "On" : "Off"));
    }

    private void Pick(int index)
    {
        if (index == 0) Selected.Remove(aircraft);
        else Selected[aircraft] = listed[index - 1].Name;
        var current = Current;
        name.SetTextWithoutNotify(current == null ? "" : Factions.Bare(current.Name));
        Say("");
        Refresh();
        if (current != null) Picked?.Invoke(current);
    }

    private void SaveNew()
    {
        var preset = Capture();
        if (Refused(preset)) return;
        var wanted = Factions.Bare(name.text.Trim());
        // A name copied over from the picked preset still makes a new one.
        preset.Name = Plane.UniqueName(Factions.Named(wanted.Length == 0 ? "Preset 1" : wanted, Factions.Side(preset)));
        var problem = Plane.Add(preset);
        if (problem == null)
        {
            Selected[aircraft] = preset.Name;
            name.SetTextWithoutNotify(Factions.Bare(preset.Name));
        }
        Changed(problem ?? Saved(preset));
        if (problem == null) Twins.Offer(Host, aircraft, preset, Again);
    }

    private void Overwrite()
    {
        var current = Current;
        if (current == null) return;
        var now = Capture();
        if (Refused(now)) return;
        current.Fuel = now.Fuel;
        current.Livery = now.Livery;
        current.Mounts = now.Mounts;
        Plane.Refile(current);
        Selected[aircraft] = current.Name;
        Changed(Saved(current));
        Twins.Offer(Host, aircraft, current, Again);
    }

    // The spawn window of a mission with unlimited supply offers both factions' vehicles.
    private bool Refused(Preset preset)
    {
        if (!Factions.Mixed(preset)) return false;
        Say("Not saved: the cargo mixes BDF and PALA vehicles.");
        return true;
    }

    private string Saved(Preset preset) => "Saved \"" + preset.Name + "\"."
        + (Game.Suits(Factions.Side(preset), Faction) ? "" : " It is listed for " + Factions.Side(preset) + " only.");

    private void Rename()
    {
        var current = Current;
        if (current == null) return;
        var wanted = Factions.Bare(name.text.Trim());
        if (wanted.Length == 0 || wanted == Factions.Bare(current.Name))
        {
            name.ActivateInputField();
            Say("Type the new name, then press Enter or Rename.");
            return;
        }
        var twin = Plane.Twin(current);
        var problem = Plane.Rename(current.Name, wanted);
        if (problem == null) Selected[aircraft] = current.Name;
        Changed(problem ?? "Renamed.");
        if (problem == null) Twins.OfferRename(Host, aircraft, twin, current.Name, Again);
    }

    private void Submit()
    {
        var current = Current;
        if (current != null && Factions.Bare(name.text.Trim()) != Factions.Bare(current.Name)) Rename();
    }

    private void Delete()
    {
        var current = Current;
        if (current == null) return;
        if (!confirmDelete)
        {
            confirmDelete = true;
            Ui.SetLabel(delete, "Really delete?");
            return;
        }
        var twin = Plane.Twin(current);
        Plane.Delete(current.Name);
        Selected.Remove(aircraft);
        name.SetTextWithoutNotify("");
        Changed("Deleted.");
        Twins.OfferDelete(Host, aircraft, twin, Again);
    }

    private void ToggleStar()
    {
        var current = Current;
        if (current == null) return;
        Plane.ToggleStar(current, Factions.Side);
        Changed("");
    }

    private void ToggleRadar()
    {
        Plane.RadarOn = !Plane.RadarOn;
        Changed("");
    }

    private void CyclePresetRadar()
    {
        var current = Current;
        if (current == null) return;
        current.RadarOn = current.RadarOn == null ? false : current.RadarOn == false ? true : (bool?)null;
        Changed("");
        // The hangar asks at once; the window asks on leaving the preset.
        if (Faction != null) Twins.Offer(Host, aircraft, current, Again);
    }

    private void Changed(string message)
    {
        Plugin.Save();
        Refresh();
        Say(message);
    }
}
