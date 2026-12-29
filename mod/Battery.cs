using System;
using System.Collections.Generic;
using System.Linq;

namespace LoadoutPresets;

// Air defense units that work together. No game types here, so test/ can run it.

/// <summary>Who needs whom, as the game's own descriptions tell it. Each role is a choice of one unit.</summary>
public class Battery
{
    public string[] Radars, Launchers, Command = new string[0];

    private static readonly Battery[] All =
    {
        new Battery { Radars = new[] { "HLT-R", "Truck2-R" }, Launchers = new[] { "SAMTrailer1", "Truck2-RSAM" }, Command = new[] { "HLT-FC", "Truck2-FC" } },
        new Battery { Radars = new[] { "RadarContainer1" }, Launchers = new[] { "SAMTurret1" } },
    };

    public static Battery Of(string unit) => All.FirstOrDefault(b => b.Roles.Any(role => role.Contains(unit)));

    /// <summary>Radar, launcher and, where the battery has one, fire control.</summary>
    public IEnumerable<string[]> Roles => new[] { Radars, Launchers, Command }.Where(role => role.Length > 0);

    /// <summary>
    /// A working setup spread over the cargo bays: a radar and a launcher, then fire control, then launchers
    /// while there is room. null when not even radar and launcher fit.
    /// </summary>
    /// <param name="opened">Used for its role.</param>
    /// <param name="side">The faction the units must suit, null while open.</param>
    /// <param name="fits">Whether the bay, holding these units, takes one more.</param>
    public List<string>[] Fill(string opened, string side, Func<string, string> sideOf, int bays, Func<int, List<string>, string, bool> fits)
    {
        var held = Enumerable.Range(0, bays).Select(_ => new List<string>()).ToArray();
        bool Add(string[] role)
        {
            foreach (var unit in role.OrderByDescending(u => u == opened))
            {
                if (side != null && sideOf(unit) != null && sideOf(unit) != side) continue;
                for (var i = 0; i < bays; i++)
                {
                    if (!fits(i, held[i], unit)) continue;
                    held[i].Add(unit);
                    side ??= sideOf(unit);
                    return true;
                }
            }
            return false;
        }
        if (!Add(Radars) || !Add(Launchers)) return null;
        Add(Command);
        while (Add(Launchers)) { }
        return held;
    }
}
