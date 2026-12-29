using System.Collections.Generic;
using System.Linq;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>Between presets and the game's loadouts.</summary>
internal static class Game
{
    public static HardpointSet[] Sets(AircraftDefinition aircraft) =>
        aircraft.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets;

    public static List<WeaponMount> Options(HardpointSet set)
    {
        var options = new List<WeaponMount>();
        WeaponChecker.GetAvailableWeaponsNonAlloc(null, set, null, null, false, options);
        return options.OrderBy(w => w.mountName).ToList();
    }

    public static bool HasCargo(WeaponMount mount) => mount != null && mount.Cargo;

    public static WeaponMount Mount(string key) =>
        key != null && Encyclopedia.WeaponLookup.TryGetValue(key, out var found) ? found : null;

    public static string UnitName(string key) =>
        Encyclopedia.Lookup.TryGetValue(key, out var unit) ? unit.unitName : key;

    /// <summary>As the game's cargo list writes it: ^ marks what can be airdropped.</summary>
    public static string CargoName(string key) =>
        Encyclopedia.Lookup.TryGetValue(key, out var unit) && unit.IsAirdroppable ? "^" + unit.unitName : UnitName(key);

    /// <summary>Whether this belongs on a side; null for "any side" on either end.</summary>
    public static bool Suits(string own, string side) => own == null || side == null || own == side;

    private static string Tagged(string name, string unit) => Factions.Side(unit) is { } side ? name + " [" + side + "]" : name;

    public static string MarkedName(string unit) => Tagged(CargoName(unit), unit);

    /// <summary>The game's description, then whether it can be dropped and what belongs with it.</summary>
    public static string About(UnitDefinition unit)
    {
        var text = unit.description;
        if (unit.IsAirdroppable) text += "\n\nCan be airdropped (^).";
        if (Battery.Of(unit.jsonKey) is { } battery)
        {
            // Only partners this unit's side can have; a shared unit lists both sides', marked.
            text += "\n\nRecommended with:";
            foreach (var group in battery.Roles.Where(role => !role.Contains(unit.jsonKey)))
                text += "\n- " + string.Join(" or ", group.Where(p => Suits(Factions.Side(p), Factions.Side(unit.jsonKey)))
                    .Select(p => Tagged(UnitName(p), p)));
        }
        return text;
    }

    /// <summary>"2x A, 1x B".</summary>
    public static string Counted(IEnumerable<string> units, System.Func<string, string> name) =>
        string.Join(", ", units.GroupBy(k => k).Select(g => g.Count() + "x " + name(g.Key)));

    public static List<PresetMount> FromLoadout(Loadout loadout) => loadout.mounts.Select(m => new PresetMount
    {
        Mount = m.WeaponMount != null ? m.WeaponMount.jsonKey : null,
        Cargo = m.MountType == MountType.Cargo ? new List<string>(m.CargoLoad.CarriedUnits) : new List<string>(),
    }).ToList();

    /// <summary>Where the game's packer puts this cargo in the bay, x across and y along it.</summary>
    public static List<(UnitDefinition unit, Rect at)> Pack(HardpointSet set, List<string> cargo, out RectPacker packer, out float mass)
    {
        packer = new RectPacker(set.dimensions.x, set.dimensions.z);
        mass = 0f;
        var placed = new List<(UnitDefinition, Rect)>();
        foreach (var key in cargo)
        {
            if (!Encyclopedia.Lookup.TryGetValue(key, out var unit)) continue;
            var at = packer.Insert(unit.width, unit.length);
            if (!at.HasValue) continue;
            placed.Add((unit, at.Value));
            mass += unit.mass;
        }
        return placed;
    }

    /// <summary>Whether the unit still goes on top of what the bay holds.</summary>
    public static bool Fits(HardpointSet set, List<string> cargo, string key)
    {
        if (!Encyclopedia.Lookup.TryGetValue(key, out var unit)) return false;
        Pack(set, cargo, out var packer, out var mass);
        return CargoManagerUI.AllowedAndFits(new CargoLimits(set.dimensions, set.massLimit), mass, unit)
            && packer.Insert(unit.width, unit.length).HasValue;
    }

    /// <summary>What still goes on top of what the bay already holds, lightest first.</summary>
    public static List<UnitDefinition> Loadable(HardpointSet set, List<string> cargo)
    {
        Pack(set, cargo, out _, out var mass);
        var limits = new CargoLimits(set.dimensions, set.massLimit);
        return Encyclopedia.Lookup.Values
            // The cheap test first, so that the bay is only packed again for what may go in.
            .Where(unit => CargoManagerUI.AllowedAndFits(limits, mass, unit) && Fits(set, cargo, unit.jsonKey))
            .OrderBy(unit => unit.mass).ToList();
    }

    /// <summary>
    /// What the cargo list offers: a side's unit needs room only beside what stays when the other side's goes.
    /// </summary>
    public static List<UnitDefinition> Offered(HardpointSet set, List<string> cargo) =>
        cargo.All(k => Factions.Side(k) == null) ? Loadable(set, cargo) : new[] { null, Factions.Bdf, Factions.Pala }
            .SelectMany(side => Loadable(set, cargo.Where(k => Suits(Factions.Side(k), side)).ToList()).Where(u => Factions.Side(u.jsonKey) == side))
            .OrderBy(u => u.mass).ToList();

    /// <summary>The preset for the other faction, as far as its vehicles fit; the livery is left open.</summary>
    public static Preset Counterpart(AircraftDefinition aircraft, Preset source, string side, List<string> leftOut)
    {
        var sets = Sets(aircraft);
        var copy = new Preset { RadarOn = source.RadarOn, Fuel = source.Fuel };
        for (var i = 0; i < source.Mounts.Count; i++)
        {
            var cargo = new List<string>();
            foreach (var key in source.Mounts[i].Cargo)
            {
                var swapped = Factions.Swap(key, side);
                if (i < sets.Length && Fits(sets[i], cargo, swapped)) cargo.Add(swapped);
                else leftOut.Add(UnitName(swapped));
            }
            copy.Mounts.Add(new PresetMount { Mount = source.Mounts[i].Mount, Cargo = cargo });
        }
        return copy;
    }

    /// <summary>
    /// The preset as a loadout for this airbase. The check the server runs on a spawn takes out what is
    /// not allowed there; that is named in dropped. Money is left to the screen's own warning.
    /// </summary>
    public static Loadout ToLoadout(Preset preset, AircraftDefinition aircraft, Airbase airbase, List<string> dropped)
    {
        var loadout = new Loadout();
        for (var i = 0; i < Sets(aircraft).Length; i++)
        {
            var saved = i < preset.Mounts.Count ? preset.Mounts[i] : null;
            var mount = Mount(saved?.Mount);
            if (mount == null) loadout.mounts.Add(Loadout.Mount.Empty);
            else if (!mount.Cargo) loadout.mounts.Add(new Loadout.Mount(mount));
            else loadout.mounts.Add(new Loadout.Mount(mount, new CargoLoad(new List<string>(saved.Cargo))));
        }
        var wanted = FromLoadout(loadout);
        GameManager.GetLocalPlayer<Player>(out var player);
        var resources = new WeaponChecker.LoadoutResources(float.MaxValue, airbase.GetWarheads(),
            new Dictionary<VehicleDefinition, FactionHQ.RuntimeSupply>());
        WeaponChecker.VetLoadout(aircraft, loadout, player, airbase, ref resources, null);
        var got = FromLoadout(loadout);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (wanted[i].Mount != got[i].Mount)
            {
                dropped.Add(Mount(wanted[i].Mount).mountName);
                continue;
            }
            var missing = wanted[i].Cargo;
            foreach (var key in got[i].Cargo) missing.Remove(key);
            dropped.AddRange(missing.Select(UnitName));
        }
        return loadout;
    }
}
