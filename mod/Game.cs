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

    // Vehicles that only one side stocks in the game's built-in missions. Anything else counts as shared.
    private static readonly string[] OnlyBdf = { "AFV8_APC", "AFV8_IFV", "AFV8_SAM", "HLT-FC", "HLT-FT", "HLT-M", "HLT-MART" };
    private static readonly string[] OnlyPala =
    {
        "Linebreaker_APC", "Linebreaker_IFV", "Linebreaker_SAM",
        "Truck2-FC", "Truck2-FT", "Truck2-M", "Truck2-MLRS", "Truck2-MRAP", "Truck2-R",
    };

    /// <summary>The faction tag of a unit only one side has, else null.</summary>
    public static string Side(string unit) => OnlyBdf.Contains(unit) ? "BDF" : OnlyPala.Contains(unit) ? "PALA" : null;

    public static string Side(Preset preset) => Factions.Of(preset.Mounts.SelectMany(m => m.Cargo), Side);

    /// <summary>Whether this belongs on a side; null for "any side" on either end.</summary>
    public static bool Suits(string own, string side) => own == null || side == null || own == side;

    private static string Tagged(string name, string unit) => Side(unit) is { } side ? name + " [" + side + "]" : name;

    public static string MarkedName(string unit) => Tagged(CargoName(unit), unit);

    // Who needs whom, as the game's own descriptions tell it. Each group is a choice of one.
    private static readonly string[] Radars = { "HLT-R", "Truck2-R" }, Command = { "HLT-FC", "Truck2-FC" },
        LongRange = { "SAMTrailer1", "Truck2-RSAM" };
    private static readonly Dictionary<string, string[][]> Partners = new Dictionary<string, string[][]>
    {
        ["SAMTurret1"] = new[] { new[] { "RadarContainer1" } },
        ["RadarContainer1"] = new[] { new[] { "SAMTurret1" } },
        ["SAMTrailer1"] = new[] { Radars, Command },
        ["Truck2-RSAM"] = new[] { Radars, Command },
        ["HLT-R"] = new[] { LongRange, Command },
        ["Truck2-R"] = new[] { LongRange, Command },
        ["HLT-FC"] = new[] { Radars, LongRange },
        ["Truck2-FC"] = new[] { Radars, LongRange },
    };

    /// <summary>The game's description, then whether it can be dropped and what belongs with it.</summary>
    public static string About(UnitDefinition unit)
    {
        var text = unit.description;
        if (unit.IsAirdroppable) text += "\n\nCan be airdropped (^).";
        if (Partners.TryGetValue(unit.jsonKey, out var groups))
        {
            // Only partners this unit's side can have; a shared unit lists both sides', marked.
            text += "\n\nRecommended with:";
            foreach (var group in groups)
                text += "\n- " + string.Join(" or ", group.Where(p => Suits(Side(p), Side(unit.jsonKey)))
                    .Select(p => Tagged(UnitName(p), p)));
        }
        return text;
    }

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

    /// <summary>What still goes on top of what the bay already holds, lightest first.</summary>
    public static List<UnitDefinition> Loadable(HardpointSet set, List<string> cargo)
    {
        Pack(set, cargo, out _, out var mass);
        var limits = new CargoLimits(set.dimensions, set.massLimit);
        return Encyclopedia.Lookup.Values.Where(unit =>
        {
            if (!CargoManagerUI.AllowedAndFits(limits, mass, unit)) return false;
            Pack(set, cargo, out var packer, out _);
            return packer.Insert(unit.width, unit.length).HasValue;
        }).OrderBy(unit => unit.mass).ToList();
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
