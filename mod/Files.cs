using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using TMPro;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>Export files and the question before an import. The game has no file picker, so one folder.</summary>
internal static class Files
{
    private const float Width = 760f, Height = 260f;
    // No preset file comes near this; anything larger is not one.
    private const long Largest = 1024 * 1024;

    private const string Name = "NuclearOptionLoadoutPresets", Shown = "BepInEx/config/" + Name;
    private static string Folder => Path.Combine(Paths.ConfigPath, Name);

    /// <returns>What to tell the user.</returns>
    public static string Export(Store store, string name)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars().Concat("\\:*?\"<>|").ToArray()));
            var file = safe + ".json";
            for (var n = 2; File.Exists(Path.Combine(Folder, file)); n++) file = safe + " " + n + ".json";
            store.Save(Path.Combine(Folder, file));
            return "Exported to " + Shown + "/" + file;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return "Not exported: " + e.Message;
        }
    }

    /// <summary>Which file to import, newest first.</summary>
    public static void Import(Transform host, Action<string> done)
    {
        var files = Directory.Exists(Folder)
            ? new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ToList()
            : new List<FileInfo>();
        if (files.Count == 0)
        {
            done("Nothing to import: put files into " + Shown + ".");
            return;
        }
        var (shade, box) = Ui.Modal(host, "Import", Width, Height);
        // Below the game's dropdown list (30000), which would otherwise open behind this box.
        shade.GetComponent<Canvas>().sortingOrder = 29000;
        Ui.Place(Ui.Label(box, "Import from " + Shown), 24f, 24f, Width - 48f, 40f);
        var pick = Ui.Place(Ui.Dropdown(box, _ => { }), 24f, 80f, Width - 48f, 40f);
        pick.AddOptions(files.Select(f => Path.GetFileNameWithoutExtension(f.Name)).ToList());
        Ui.Place(Ui.Button(box, "Import", () =>
        {
            var file = files[pick.value];
            UnityEngine.Object.Destroy(shade);
            Confirm(host, file, done);
        }), Width - 288f, Height - 64f, 126f, 40f);
        Ui.Place(Ui.Button(box, "Cancel", () => UnityEngine.Object.Destroy(shade)), Width - 150f, Height - 64f, 126f, 40f);
    }

    private static void Confirm(Transform host, FileInfo file, Action<string> done)
    {
        Store theirs = null;
        try
        {
            file.Refresh();
            if (file.Length <= Largest) theirs = Exchange.Read(File.ReadAllText(file.FullName));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            done("Not imported: " + e.Message);
            return;
        }
        if (theirs == null)
        {
            done("Not imported: that is not a preset file.");
            return;
        }
        var leftOut = new List<string>();
        var planned = Exchange.Plan(Plugin.Store, theirs,
            key => Encyclopedia.i.aircraft.Any(a => a != null && a.jsonKey == key),
            key => Game.Mount(key) != null, Encyclopedia.Lookup.ContainsKey, Fits, leftOut);
        var skipped = leftOut.Count == 0 ? "" : "\n\nLeft out: " + Some(leftOut);
        if (planned.Count == 0)
        {
            Dialog.Tell(host, "Nothing to add." + skipped);
            return;
        }
        var names = planned.Select(p => p.Preset.Name + " (" + Game.UnitName(p.Aircraft) + ")");
        Dialog.Ask(host, "Add " + planned.Count + " preset(s)?\n\n" + Some(names.ToList()) + skipped, () =>
        {
            Exchange.Apply(Plugin.Store, planned);
            Plugin.Save();
            done("Imported " + planned.Count + " preset(s).");
        });
    }

    private static bool Fits(string aircraft, int bay, List<string> cargo, string unit)
    {
        var sets = Game.Sets(Encyclopedia.i.aircraft.First(a => a != null && a.jsonKey == aircraft));
        return bay < sets.Length && Game.Fits(sets[bay], cargo, unit);
    }

    // The box has room for only so many.
    private static string Some(List<string> lines) =>
        string.Join(", ", lines.Take(6)) + (lines.Count > 6 ? " and " + (lines.Count - 6) + " more" : "") + ".";
}
