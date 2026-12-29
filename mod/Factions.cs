using System;
using System.Collections.Generic;
using System.Linq;

namespace LoadoutPresets;

// Which side has what. No game types here, so test/ can run it.

/// <summary>A preset is a faction's own when its cargo holds something only that faction has.</summary>
public static class Factions
{
    public const string Bdf = "BDF", Pala = "PALA";

    // Vehicles that only one side stocks in the game's built-in missions, beside what the other side uses instead.
    private static readonly (string bdf, string pala)[] Pairs =
    {
        ("AFV8_APC", "Linebreaker_APC"), ("AFV8_IFV", "Linebreaker_IFV"), ("AFV8_SAM", "Linebreaker_SAM"),
        ("HLT-FC", "Truck2-FC"), ("HLT-FT", "Truck2-FT"), ("HLT-M", "Truck2-M"), ("HLT-MART", "Truck2-MLRS"),
    };
    // PALA's own, where BDF uses a unit both sides have.
    private static readonly (string pala, string shared)[] PalaOnly = { ("Truck2-R", "HLT-R"), ("Truck2-MRAP", "LCV45") };

    /// <summary>The faction tag of a unit only one side has, else null.</summary>
    public static string Side(string unit) =>
        Pairs.Any(p => p.bdf == unit) ? Bdf : Pairs.Any(p => p.pala == unit) || PalaOnly.Any(p => p.pala == unit) ? Pala : null;

    public static string Side(Preset preset) => Of(preset.Mounts.SelectMany(m => m.Cargo), Side);

    /// <param name="only">The one faction that has this unit, or null.</param>
    public static string Of(IEnumerable<string> cargo, Func<string, string> only)
    {
        var sides = cargo.Select(only).Where(side => side != null).Distinct().Take(2).ToList();
        return sides.Count == 1 ? sides[0] : null;
    }

    public static bool Mixed(Preset preset) =>
        preset.Mounts.SelectMany(m => m.Cargo).Select(Side).Where(side => side != null).Distinct().Count() > 1;

    public static string Other(string side) => side == Bdf ? Pala : Bdf;

    /// <summary>What this side takes instead of the unit; the unit itself where it can have it.</summary>
    public static string Swap(string unit, string side)
    {
        if (Side(unit) is not { } own || own == side) return unit;
        if (own == Bdf) return Pairs.First(p => p.bdf == unit).pala;
        var pair = Pairs.FirstOrDefault(p => p.pala == unit);
        return pair.bdf ?? PalaOnly.First(p => p.pala == unit).shared;
    }

    /// <summary>The name without the faction prefix.</summary>
    public static string Bare(string name)
    {
        while (true)
        {
            var prefix = new[] { Bdf, Pala }.Select(s => "[" + s + "]").FirstOrDefault(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            if (prefix == null) return name;
            name = name.Substring(prefix.Length).TrimStart();
        }
    }

    public static string Named(string bare, string side) => side == null ? bare : "[" + side + "] " + bare;
}
