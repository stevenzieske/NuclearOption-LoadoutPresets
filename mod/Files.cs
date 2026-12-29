using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using TMPro;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>The export and import boxes. The game has no file picker, so they come with a folder chooser.</summary>
internal static class Files
{
    private const float Width = 900f, Height = 300f;
    // No preset file comes near this; anything larger is not one.
    private const long Largest = 1024 * 1024;

    private static string Default => Path.Combine(Paths.ConfigPath, "NuclearOptionLoadoutPresets");
    private static string Folder => string.IsNullOrEmpty(Plugin.Folder.Value) ? Default : Plugin.Folder.Value;

    /// <param name="suggested">The file name offered, which can be changed.</param>
    /// <param name="done">Gets what to tell the user.</param>
    public static void Export(Transform host, Store store, string suggested, Action<string> done)
    {
        var (shade, box) = Box(host, "Export", Height);
        var name = Ui.Place(Ui.Input(box, "File name"), 24f, 140f, Width - 48f, 40f);
        // Longer than a preset name: the aircraft's is part of it.
        name.characterLimit = 100;
        name.text = Exchange.FileName(suggested);
        FolderLine(box, () =>
        {
            var typed = name.text;
            UnityEngine.Object.Destroy(shade);
            PickFolder(host, Folder, () => Export(host, store, typed, done));
        });
        Ui.Place(Ui.Button(box, "Export", () =>
        {
            var wanted = Exchange.FileName(name.text);
            UnityEngine.Object.Destroy(shade);
            done(Write(store, wanted.Length == 0 ? "Presets" : wanted));
        }), Width - 288f, Height - 64f, 126f, 40f);
        Cancel(box, shade, Height);
    }

    private static string Write(Store store, string name)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = name + ".json";
            for (var n = 2; File.Exists(Path.Combine(Folder, file)); n++) file = name + " " + n + ".json";
            store.Save(Path.Combine(Folder, file));
            return "Exported " + file + " to " + Folder;
        }
        catch (Exception e) when (Unreadable(e))
        {
            return "Not exported: " + e.Message;
        }
    }

    /// <summary>Which file to import, newest first.</summary>
    public static void Import(Transform host, Action<string> done)
    {
        var files = new List<FileInfo>();
        try
        {
            if (Directory.Exists(Folder)) files = new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        }
        catch (Exception e) when (Unreadable(e))
        {
            done("Cannot read the folder: " + e.Message);
        }
        var (shade, box) = Box(host, "Import", Height);
        FolderLine(box, () =>
        {
            UnityEngine.Object.Destroy(shade);
            PickFolder(host, Folder, () => Import(host, done));
        });
        var pick = Ui.Place(Ui.Dropdown(box, _ => { }), 24f, 140f, Width - 48f, 40f);
        pick.AddOptions(files.Count > 0 ? files.Select(f => Path.GetFileNameWithoutExtension(f.Name)).ToList()
            : new List<string> { "(no preset files in this folder)" });
        var import = Ui.Place(Ui.Button(box, "Import", () =>
        {
            var file = files[pick.value];
            UnityEngine.Object.Destroy(shade);
            Confirm(host, file, done);
        }), Width - 288f, Height - 64f, 126f, 40f);
        pick.interactable = import.interactable = files.Count > 0;
        Cancel(box, shade, Height);
    }

    /// <summary>A folder browser: shortcuts on the left, the folder's content to click through on the right.</summary>
    private static void PickFolder(Transform host, string at, Action then)
    {
        const float Tall = 760f, Row = 40f, Side = 200f, Top = 140f, ListHeight = 530f;
        var (shade, box) = Box(host, "Choose a folder", Tall);
        void Go(string to)
        {
            UnityEngine.Object.Destroy(shade);
            PickFolder(host, to, then);
        }
        var parent = string.IsNullOrEmpty(at) ? null : Path.GetDirectoryName(at);
        var up = Ui.Place(Ui.Button(box, "Up", () => Go(parent ?? "")), 24f, 80f, 100f, Row);
        up.interactable = !string.IsNullOrEmpty(at);
        var path = Ui.Place(Ui.Input(box, "Folder path, then Enter"), 136f, 80f, Width - 160f, Row);
        path.characterLimit = 0;
        path.text = at;
        path.onSubmit.AddListener(typed =>
        {
            var to = typed.Trim();
            // A trailing slash would make "Up" stay here once; a drive keeps its own.
            if (to.Length > 3) to = to.TrimEnd('/', '\\');
            if (Directory.Exists(to)) Go(to);
        });
        var y = Top;
        foreach (var place in Places.List(Environment.GetEnvironmentVariable, Default))
        {
            var to = place.Path;
            Ui.Place(Ui.Button(box, place.Name, () => Go(to)), 24f, y, Side, Row);
            y += Row + 6f;
        }

        var folders = new List<string>();
        var files = new List<string>();
        var problem = "";
        try
        {
            // Above the top of a drive are the drives.
            if (string.IsNullOrEmpty(at)) folders = Directory.GetLogicalDrives().ToList();
            else if (Directory.Exists(at))
            {
                folders = Directory.GetDirectories(at).Where(d => !Path.GetFileName(d).StartsWith("."))
                    .OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();
                files = Directory.GetFiles(at, "*.json").Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            }
        }
        catch (Exception e) when (Unreadable(e))
        {
            problem = "Cannot open: " + e.Message;
        }
        var rows = Ui.ScrollList(box, 36f + Side, Top, Width - 60f - Side, ListHeight);
        var wide = rows.sizeDelta.x;
        var line = 0f;
        // A widget each: thousands of them would stall the game. Deeper ones can be typed.
        const int Most = 300;
        var more = Math.Max(0, folders.Count - Most) + Math.Max(0, files.Count - Math.Max(0, Most - folders.Count));
        foreach (var folder in folders.Take(Most))
        {
            var to = folder;
            var row = Ui.Place(Ui.Button(rows, Path.GetFileName(folder) is { Length: > 0 } leaf ? leaf : folder, () => Go(to)),
                0f, line, wide, Row - 4f);
            var text = row.GetComponentInChildren<TMP_Text>(true);
            text.richText = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Ui.Fill(text, 12f);
            line += Row;
        }
        // The preset files are shown, so the right folder is recognised, but not picked here.
        foreach (var file in files.Take(Math.Max(0, Most - folders.Count)))
        {
            var label = Ui.Place(Ui.Label(rows, file), 12f, line, wide - 24f, Row - 4f);
            label.color *= new Color(1f, 1f, 1f, 0.5f);
            line += Row;
        }
        if (more > 0)
        {
            Ui.Place(Ui.Label(rows, "... and " + more + " more. Type the path above."), 12f, line, wide - 24f, Row - 4f);
            line += Row;
        }
        if (line == 0f)
        {
            Ui.Place(Ui.Label(rows, problem.Length > 0 ? problem : "No folders here."), 12f, 0f, wide - 24f, Row);
            line = Row;
        }
        rows.sizeDelta = new Vector2(wide, line);

        var use = Ui.Place(Ui.Button(box, "Use this folder", () =>
        {
            Plugin.Folder.Value = at == Default ? "" : at;
            UnityEngine.Object.Destroy(shade);
            then();
        }), Width - 370f, Tall - 64f, 208f, Row);
        // The mod's folder may not exist before the first export.
        use.interactable = at == Default || Directory.Exists(at);
        Ui.Place(Ui.Button(box, "Cancel", () =>
        {
            UnityEngine.Object.Destroy(shade);
            then();
        }), Width - 150f, Tall - 64f, 126f, Row);
    }

    private static bool Unreadable(Exception e) =>
        e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException
        || e is System.Security.SecurityException;

    private static (GameObject shade, Transform box) Box(Transform host, string title, float height)
    {
        var (shade, box) = Ui.Modal(host, title, Width, height);
        // Below the game's dropdown list (30000), which would otherwise open behind this box.
        shade.GetComponent<Canvas>().sortingOrder = 29000;
        Ui.Place(Ui.Label(box, title), 24f, 16f, Width - 48f, 40f);
        return (shade, box);
    }

    private static void FolderLine(Transform box, Action change)
    {
        var label = Ui.Place(Ui.Label(box, Folder), 24f, 80f, Width - 300f, 40f);
        label.richText = false;
        Ui.Shrink(label);
        Ui.Place(Ui.Button(box, "Change folder", change), Width - 264f, 80f, 240f, 40f);
    }

    private static void Cancel(Transform box, GameObject shade, float height) =>
        Ui.Place(Ui.Button(box, "Cancel", () => UnityEngine.Object.Destroy(shade)), Width - 150f, height - 64f, 126f, 40f);

    private static void Confirm(Transform host, FileInfo file, Action<string> done)
    {
        Store theirs = null;
        try
        {
            file.Refresh();
            if (file.Length <= Largest) theirs = Exchange.Read(File.ReadAllText(file.FullName));
        }
        catch (Exception e) when (Unreadable(e))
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
