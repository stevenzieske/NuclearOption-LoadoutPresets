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
