using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace LoadoutPresets;

// Presets to and from files. No game types here, so test/ can run it.

/// <summary>An export is a preset file; importing one only ever adds.</summary>
public static class Exchange
{
    /// <summary>The preset and, where there is one, its copy for the other faction.</summary>
    public static Store One(Store mine, string aircraft, Preset preset)
    {
        var store = new Store();
        store.For(aircraft).Presets.AddRange(new[] { preset, mine.For(aircraft).Twin(preset) }.Where(p => p != null));
        return store;
    }

    /// <returns>null when the text is not a preset file.</returns>
    public static Store Read(string text)
    {
        try { return Store.Parse(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>What an import would add, under the names it would get. Nothing is changed yet.</summary>
    /// <param name="leftOut">Gets a line for everything that does not come along.</param>
    public static List<(string Aircraft, Preset Preset)> Plan(Store mine, Store theirs, Func<string, bool> aircraft,
        Func<string, bool> mount, Func<string, bool> unit, Func<string, int, List<string>, string, bool> fits, List<string> leftOut)
    {
        var planned = new List<(string, Preset)>();
        foreach (var entry in theirs.Aircraft)
        {
            if (!aircraft(entry.Key))
            {
                if (entry.Value.Presets.Count > 0) leftOut.Add("unknown aircraft " + entry.Key);
                continue;
            }
            var have = mine.Aircraft.TryGetValue(entry.Key, out var found) ? found.Presets : new List<Preset>();
            // Grouped by name without prefix, so that a preset and its copy get the same number.
            var taken = new AircraftPresets { Presets = new List<Preset>(have) };
            foreach (var group in entry.Value.Presets.GroupBy(p => Factions.Bare(p.Name), StringComparer.OrdinalIgnoreCase))
            {
                var fresh = new List<Preset>();
                foreach (var preset in group)
                {
                    preset.Star = false;
                    Strip(preset, mount, unit, (bay, held, key) => fits(entry.Key, bay, held, key), leftOut);
                    if (Factions.Mixed(preset)) leftOut.Add(preset.Name + ": mixes BDF and PALA");
                    else if (!have.Any(p => Same(p, preset))) fresh.Add(preset);
                }
                var bare = AircraftPresets.Numbered(group.Key,
                    name => fresh.Any(p => taken.Find(Factions.Named(name, Factions.Side(p))) != null));
                foreach (var preset in fresh)
                {
                    preset.Name = Factions.Named(bare, Factions.Side(preset));
                    var problem = taken.Add(preset);
                    if (problem == null) planned.Add((entry.Key, preset));
                    else leftOut.Add(preset.Name + ": " + problem);
                }
            }
        }
        return planned;
    }

    public static void Apply(Store mine, List<(string Aircraft, Preset Preset)> planned)
    {
        foreach (var (aircraft, preset) in planned) mine.For(aircraft).Add(preset);
    }

    /// <summary>The default presets a restore would reset.</summary>
    public static List<string> Differing(Store mine, Store defaults) =>
        defaults.Aircraft.SelectMany(a => a.Value.Presets.Where(p => mine.For(a.Key).Find(p.Name) is { } have && !have.SameContent(p)))
            .Select(p => p.Name).ToList();

    /// <summary>The presets that are not default ones, which a restore would remove.</summary>
    public static List<string> Extra(Store mine, Store defaults) =>
        mine.Aircraft.SelectMany(a => a.Value.Presets.Where(p => !IsDefault(defaults, a.Key, p))).Select(p => p.Name).ToList();

    private static bool IsDefault(Store defaults, string aircraft, Preset preset) =>
        defaults.Aircraft.TryGetValue(aircraft, out var plane) && plane.Find(preset.Name) != null;

    /// <summary>A name that works as a file name on Linux and Windows; empty when nothing is left of it.</summary>
    public static string FileName(string name) =>
        string.Join("_", name.Split("/\\:*?\"<>|\0\r\n\t".ToCharArray())).Trim().TrimEnd('.', ' ');

    /// <summary>Adds the default presets that are missing.</summary>
    /// <param name="defaults">Read anew for every call, as its presets move into the store.</param>
    /// <param name="overwrite">Whether only the defaults stay, each with its default content. Stars on them are kept.</param>
    public static void Restore(Store mine, Store defaults, bool overwrite)
    {
        if (overwrite)
            foreach (var entry in mine.Aircraft) entry.Value.Presets.RemoveAll(p => !IsDefault(defaults, entry.Key, p));
        foreach (var entry in defaults.Aircraft)
            foreach (var preset in entry.Value.Presets)
            {
                var have = mine.For(entry.Key).Find(preset.Name);
                if (have == null) mine.For(entry.Key).Add(preset);
                else if (overwrite && !have.SameContent(preset))
                    (have.Mounts, have.Fuel, have.RadarOn, have.Livery) = (preset.Mounts, preset.Fuel, preset.RadarOn, preset.Livery);
            }
    }

    // A file may be edited by hand, so nothing in it is taken on trust.
    private static void Strip(Preset preset, Func<string, bool> mount, Func<string, bool> unit,
        Func<int, List<string>, string, bool> fits, List<string> leftOut)
    {
        preset.Fuel = preset.Fuel >= 0f ? Math.Min(preset.Fuel, 1f) : 1f;
        for (var bay = 0; bay < preset.Mounts.Count; bay++)
        {
            var held = preset.Mounts[bay];
            if (held.Mount != null && !mount(held.Mount))
            {
                leftOut.Add(preset.Name + ": unknown weapon " + held.Mount);
                held.Mount = null;
            }
            foreach (var key in held.Cargo.Where(k => !unit(k)).Distinct()) leftOut.Add(preset.Name + ": unknown cargo " + key);
            var cargo = new List<string>();
            var over = 0;
            foreach (var key in held.Cargo.Where(unit))
            {
                // Once something does not fit, the rest is only counted: a huge list must not stall the game.
                if (over == 0 && fits(bay, cargo, key)) cargo.Add(key);
                else over++;
            }
            if (over > 0) leftOut.Add(preset.Name + ": " + over + " cargo unit(s) do not fit");
            held.Cargo = cargo;
        }
    }

    // The same content under the same name, or under the number an earlier import gave it.
    private static bool Same(Preset have, Preset other)
    {
        var (name, wanted) = (Factions.Bare(have.Name), Factions.Bare(other.Name));
        var sameName = name.Equals(wanted, StringComparison.OrdinalIgnoreCase)
            || int.TryParse(name.Substring(name.LastIndexOf(' ') + 1), out var n)
            && name.Equals(AircraftPresets.Number(wanted, n), StringComparison.OrdinalIgnoreCase);
        return sameName && Factions.Side(have) == Factions.Side(other) && have.SameContent(other);
    }
}
