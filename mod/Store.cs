using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace LoadoutPresets;

// The preset file and its rules. No game types here, so test/ can run it.

public class PresetMount
{
    /// <summary>jsonKey of the weapon mount, null for an empty hardpoint.</summary>
    [JsonProperty("mount")] public string Mount;
    [JsonProperty("cargo")] public List<string> Cargo = new List<string>();
}

public class Preset
{
    [JsonProperty("name")] public string Name;
    /// <summary>null follows the aircraft's setting.</summary>
    [JsonProperty("radarOn")] public bool? RadarOn;
    [JsonProperty("fuel")] public float Fuel = 1f;
    [JsonProperty("livery")] public string Livery;
    [JsonProperty("mounts")] public List<PresetMount> Mounts = new List<PresetMount>();

    /// <summary>Missing hardpoints are empty ones.</summary>
    public bool SameMounts(List<PresetMount> other)
    {
        var empty = new PresetMount();
        for (var i = 0; i < Math.Max(Mounts.Count, other.Count); i++)
        {
            var a = i < Mounts.Count ? Mounts[i] : empty;
            var b = i < other.Count ? other[i] : empty;
            if (a.Mount != b.Mount || !a.Cargo.SequenceEqual(b.Cargo)) return false;
        }
        return true;
    }

    /// <summary>Whether this loadout is no longer what the preset holds.</summary>
    public bool ChangedBy(Preset now) =>
        Math.Abs(Fuel - now.Fuel) > 0.005f || Livery != null && Livery != now.Livery || !SameMounts(now.Mounts);
}

public class AircraftPresets
{
    public const int MaxName = 32;

    [JsonProperty("radarOn")] public bool RadarOn = true;
    /// <summary>Name of the starred preset, or null.</summary>
    [JsonProperty("default")] public string Default;
    [JsonProperty("presets")] public List<Preset> Presets = new List<Preset>();

    public Preset Find(string name) => Presets.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public bool RadarFor(Preset preset) => preset?.RadarOn ?? RadarOn;

    /// <summary>Names end up in the game's rich text, so no tags.</summary>
    private static string Clean(string name) => (name ?? "").Replace("<", "").Replace(">", "").Trim();

    private string Problem(string name, Preset self)
    {
        if (name.Length == 0) return "The name is empty.";
        if (name.Length > MaxName) return "The name is longer than " + MaxName + " characters.";
        var taken = Find(name);
        return taken != null && taken != self ? "There is already a preset with that name." : null;
    }

    /// <returns>null, or why it was not added.</returns>
    public string Add(Preset preset)
    {
        var name = Clean(preset.Name);
        var problem = Problem(name, null);
        if (problem != null) return problem;
        preset.Name = name;
        Presets.Add(preset);
        return null;
    }

    public string Rename(string from, string to)
    {
        var preset = Find(from);
        if (preset == null) return "No such preset.";
        var name = Clean(to);
        var problem = Problem(name, preset);
        if (problem != null) return problem;
        if (Find(Default) == preset) Default = name;
        preset.Name = name;
        return null;
    }

    public void Delete(string name)
    {
        var preset = Find(name);
        if (preset == null) return;
        if (Find(Default) == preset) Default = null;
        Presets.Remove(preset);
    }

    public string UniqueName(string wanted)
    {
        var name = wanted;
        for (var n = 2; Find(name) != null; n++)
        {
            var suffix = " " + n;
            name = wanted.Substring(0, Math.Min(wanted.Length, MaxName - suffix.Length)) + suffix;
        }
        return name;
    }
}

public class Store
{
    /// <summary>By the aircraft's jsonKey.</summary>
    [JsonProperty("aircraft")] public Dictionary<string, AircraftPresets> Aircraft = new Dictionary<string, AircraftPresets>();

    public AircraftPresets For(string aircraft)
    {
        if (!Aircraft.TryGetValue(aircraft, out var found)) Aircraft[aircraft] = found = new AircraftPresets();
        return found;
    }

    /// <summary>A file that cannot be read is moved aside, never overwritten.</summary>
    public static Store Load(string path, out string warning)
    {
        warning = null;
        if (!File.Exists(path)) return new Store();
        var text = File.ReadAllText(path);
        try
        {
            var store = JsonConvert.DeserializeObject<Store>(text) ?? throw new JsonException("the file is empty");
            store.Repair();
            return store;
        }
        catch (JsonException e)
        {
            var aside = path + ".broken";
            for (var n = 2; File.Exists(aside); n++) aside = path + ".broken" + n;
            File.Move(path, aside);
            warning = "Cannot read the presets, kept as " + aside + ": " + e.Message;
            return new Store();
        }
    }

    private void Repair()
    {
        Aircraft ??= new Dictionary<string, AircraftPresets>();
        foreach (var key in Aircraft.Keys.ToList())
        {
            var plane = Aircraft[key] ??= new AircraftPresets();
            plane.Presets ??= new List<Preset>();
            plane.Presets.RemoveAll(p => p == null || string.IsNullOrEmpty(p.Name));
            foreach (var preset in plane.Presets)
            {
                preset.Mounts ??= new List<PresetMount>();
                for (var i = 0; i < preset.Mounts.Count; i++)
                {
                    var mount = preset.Mounts[i] ??= new PresetMount();
                    mount.Cargo ??= new List<string>();
                }
            }
        }
    }

    public void Save(string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }
}
