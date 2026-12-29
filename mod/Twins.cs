using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>Asks whether the other faction's copy of a preset should follow.</summary>
internal static class Twins
{
    /// <summary>After a faction's preset was created or changed.</summary>
    public static void Offer(Transform host, string key, Preset preset, Action done)
    {
        var side = Factions.Side(preset);
        if (side == null) return;
        var plane = Plugin.Store.For(key);
        var other = Factions.Other(side);
        var twin = plane.Twin(preset);
        var leftOut = new List<string>();
        var copy = Game.Counterpart(Encyclopedia.i.aircraft.First(a => a.jsonKey == key), preset, other, leftOut);
        // In this order: the copy names no livery, so the twin's own does not count.
        if (twin != null && !copy.ChangedBy(twin) && twin.RadarOn == copy.RadarOn) return;

        var name = twin?.Name ?? Factions.Named(Factions.Bare(preset.Name), Factions.Side(copy));
        var cargo = Game.Counted(copy.Mounts.SelectMany(m => m.Cargo), Game.UnitName);
        var message = (twin == null ? "Also create \"" : "Also update \"") + name + "\" for " + other + "?\n\nCargo: " + cargo + ".";
        if (leftOut.Count > 0) message += "\n\nDoes not fit and is left out: " + string.Join(", ", leftOut) + ".";
        Dialog.Ask(host, message, () =>
        {
            if (twin == null)
            {
                copy.Name = plane.UniqueName(name);
                plane.Add(copy);
            }
            else
            {
                twin.Mounts = copy.Mounts;
                twin.Fuel = copy.Fuel;
                twin.RadarOn = copy.RadarOn;
                var from = twin.Name;
                plane.Refile(twin);
                PresetBar.Renamed(key, from, twin.Name);
            }
            Plugin.Save();
            done();
        });
    }

    /// <param name="twin">Found before the preset was deleted.</param>
    public static void OfferDelete(Transform host, string key, Preset twin, Action done)
    {
        if (twin == null) return;
        Dialog.Ask(host, "Also delete \"" + twin.Name + "\"?", () =>
        {
            Plugin.Store.For(key).Delete(twin.Name);
            Plugin.Save();
            done();
        });
    }

    /// <param name="twin">Found before the preset was renamed.</param>
    public static void OfferRename(Transform host, string key, Preset twin, string to, Action done)
    {
        if (twin == null) return;
        var bare = Factions.Bare(to);
        Dialog.Ask(host, "Also rename \"" + twin.Name + "\" to \"" + Factions.Named(bare, Factions.Side(twin)) + "\"?", () =>
        {
            // A name already taken leaves the copy as it was.
            var from = twin.Name;
            Plugin.Store.For(key).Rename(from, bare);
            PresetBar.Renamed(key, from, twin.Name);
            Plugin.Save();
            done();
        });
    }
}
