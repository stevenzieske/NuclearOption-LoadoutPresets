using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LoadoutPresets;

/// <summary>The shortcuts of the folder browser.</summary>
public static class Places
{
    /// <param name="env">Reads an environment variable.</param>
    /// <returns>Only folders that are there; "Computer" has an empty path, which stands for the drives.</returns>
    public static List<(string Name, string Path)> List(Func<string, string> env, string presets)
    {
        var found = new List<(string, string)>();
        // Under Proton the user profile is inside the game's own prefix; Wine tells where the Linux home is.
        var home = env("WINEHOMEDIR") is { Length: > 0 } wine ? wine.Replace("\\??\\", "") : env("USERPROFILE");
        if (!string.IsNullOrEmpty(home) && Directory.Exists(home))
        {
            found.Add(("Home", home));
            void Add(string name, params string[] folders)
            {
                var there = folders.Select(f => System.IO.Path.Combine(home, f)).FirstOrDefault(Directory.Exists);
                if (there != null) found.Add((name, there));
            }
            // Linux names these in the system's language; English and German are covered.
            Add("Documents", "Documents", "Dokumente");
            Add("Downloads", "Downloads");
            Add("Desktop", "Desktop", "Schreibtisch");
        }
        found.Add(("Mod folder", presets));
        found.Add(("Computer", ""));
        return found;
    }
}
