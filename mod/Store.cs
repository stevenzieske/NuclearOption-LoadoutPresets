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
    /// <summary>Loaded first, on the side this preset belongs to.</summary>
    [JsonProperty("star")] public bool Star;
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

    /// <summary>Everything but the name and the star.</summary>
    public bool SameContent(Preset other) => RadarOn == other.RadarOn && Math.Abs(Fuel - other.Fuel) < 0.005f
        && Livery == other.Livery && SameMounts(other.Mounts);

    /// <summary>Whether this loadout is no longer what the preset holds.</summary>
    public bool ChangedBy(Preset now) =>
        Math.Abs(Fuel - now.Fuel) > 0.005f || Livery != null && Livery != now.Livery || !SameMounts(now.Mounts);
}

public class AircraftPresets
{
    public const int MaxName = 32;

    [JsonProperty("radarOn")] public bool RadarOn = true;
    /// <summary>How older files named the starred preset. Read, then moved to Preset.Star.</summary>
    [JsonProperty("default", NullValueHandling = NullValueHandling.Ignore)] public string OldDefault;
    [JsonProperty("presets")] public List<Preset> Presets = new List<Preset>();

    public Preset Find(string name) => Presets.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The preset to load first on this side, or null. A side's own wins over one for both.</summary>
    public Preset Starred(string faction, Func<Preset, string> factionOf) =>
        Presets.FirstOrDefault(p => p.Star && faction != null && factionOf(p) == faction)
        ?? Presets.FirstOrDefault(p => p.Star && factionOf(p) == null);

    /// <summary>After the preset's cargo changed: it may now share its side with another starred one.</summary>
    public void KeepOneStar(Preset preset, Func<Preset, string> factionOf)
    {
        if (!preset.Star) return;
        var side = factionOf(preset);
        foreach (var other in Presets.Where(p => p != preset && factionOf(p) == side)) other.Star = false;
    }

    /// <summary>One star per side; a preset for both sides replaces them all.</summary>
    public void ToggleStar(Preset preset, Func<Preset, string> factionOf)
    {
        var on = !preset.Star;
        var side = factionOf(preset);
        if (on) foreach (var other in Presets.Where(p => side == null || factionOf(p) == side)) other.Star = false;
        preset.Star = on;
    }

    public bool RadarFor(Preset preset) => preset?.RadarOn ?? RadarOn;

    /// <summary>Names end up in the game's rich text, so no tags.</summary>
    private static string Clean(string name) => (name ?? "").Replace("<", "").Replace(">", "").Trim();

    private string Problem(string name, Preset self)
    {
        var bare = Factions.Bare(name);
        if (bare.Length == 0) return "The name is empty.";
        if (bare.Length > MaxName) return "The name is longer than " + MaxName + " characters.";
        var taken = Find(name);
        return taken != null && taken != self ? "There is already a preset with that name." : null;
    }

    /// <summary>The typed name with the prefix the preset's cargo asks for.</summary>
    private static string Tagged(string name, Preset preset)
    {
        var bare = Factions.Bare(Clean(name));
        return bare.Length == 0 ? "" : Factions.Named(bare, Factions.Side(preset));
    }

    /// <summary>Brings the prefix in line with the cargo. A number is added where the name is taken.</summary>
    public void Retag(Preset preset)
    {
        var wanted = Tagged(preset.Name, preset);
        if (wanted.Length == 0 || wanted == preset.Name) return;
        preset.Name = "";
        preset.Name = UniqueName(wanted);
    }

    /// <summary>After the cargo changed: the prefix and the stars follow it.</summary>
    public void Refile(Preset preset)
    {
        Retag(preset);
        KeepOneStar(preset, Factions.Side);
    }

    /// <summary>The same preset for the other faction: same name, not the same prefix.</summary>
    public Preset Twin(Preset preset)
    {
        var side = Factions.Side(preset);
        if (side == null) return null;
        var same = Presets.Where(p => p != preset && string.Equals(Factions.Bare(p.Name), Factions.Bare(preset.Name), StringComparison.OrdinalIgnoreCase)).ToList();
        return same.FirstOrDefault(p => Factions.Side(p) == Factions.Other(side)) ?? same.FirstOrDefault(p => Factions.Side(p) == null);
    }

    /// <returns>null, or why it was not added.</returns>
    public string Add(Preset preset)
    {
        var name = Tagged(preset.Name, preset);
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
        var name = Tagged(to, preset);
        var problem = Problem(name, preset);
        if (problem != null) return problem;
        preset.Name = name;
        return null;
    }

    public void Delete(string name)
    {
        Presets.Remove(Find(name));
    }

    public string UniqueName(string wanted) => Numbered(wanted, name => Find(name) != null);

    /// <summary>The name, or the name and the first number that is free.</summary>
    public static string Numbered(string wanted, Func<string, bool> taken)
    {
        var name = wanted;
        for (var n = 2; taken(name); n++) name = Number(wanted, n);
        return name;
    }

    /// <summary>The name with a number; a prefix does not count against the length.</summary>
    public static string Number(string name, int n)
    {
        var suffix = " " + n;
        var room = MaxName + name.Length - Factions.Bare(name).Length - suffix.Length;
        return name.Substring(0, Math.Min(name.Length, room)) + suffix;
    }
}

public class Store
{
    /// <summary>By the aircraft's jsonKey.</summary>
    [JsonProperty("aircraft")] public Dictionary<string, AircraftPresets> Aircraft = new Dictionary<string, AircraftPresets>();

    /// <summary>The default presets were added once; a deleted one stays deleted until restored.</summary>
    [JsonProperty("defaults")] public bool Seeded;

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
            return Parse(text);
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

    /// <exception cref="JsonException">The text is not a preset file.</exception>
    public static Store Parse(string text)
    {
        var store = JsonConvert.DeserializeObject<Store>(text) ?? throw new JsonException("the file is empty");
        store.Repair();
        return store;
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
                    mount.Cargo.RemoveAll(unit => unit == null);
                }
            }
            if (plane.Find(plane.OldDefault) is { } starred) starred.Star = true;
            plane.OldDefault = null;
            foreach (var preset in plane.Presets) plane.Retag(preset);
        }
    }

    public string Text() => JsonConvert.SerializeObject(this, Formatting.Indented);

    public void Save(string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, Text());
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }
}
