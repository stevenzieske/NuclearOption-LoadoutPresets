using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace LoadoutPresets;

/// <summary>Unofficial community modification, not affiliated with Shockfront Studios.</summary>
[BepInPlugin("de.stevenzieske.nuclearoption.loadoutpresets", "Loadout Presets", "0.1.0")]
[HarmonyPatch]
public class Plugin : BaseUnityPlugin
{
    internal static Store Store { get; private set; }
    private static ManualLogSource log;
    private static string path;

    private static Aircraft flown;
    private static bool radarPending;
    private static float spawned;
    private float next;
    private string lastError;
    private bool running;

    private static bool OpenWindow(UnityEngine.Transform host)
    {
        Window.Open(host);
        return Window.IsOpen;
    }

    private void Awake()
    {
        log = Logger;
        var on = Config.Bind("General", "Enabled", true, "Off: the mod does nothing but keep its row under MODS. Applies after a restart.");
        running = on.Value;
        path = Path.Combine(Paths.ConfigPath, "NuclearOptionLoadoutPresets.json");
        Store = Store.Load(path, out var warning);
        if (warning != null) Logger.LogWarning(warning);
        Folder = Config.Bind("Files", "Folder", "", "Where presets are exported to and imported from. Empty: beside this file.");
        // The window belongs to the main menu, as does the folder chooser; the mods window also opens over a mission's settings.
        bool InMenu() => Ui.Ready && GameManager.gameState == GameState.Menu;
        ModsHub.Register("Loadout presets", () => GameManager.gameState == GameState.Menu ? "OPEN PRESETS" : "MAIN MENU ONLY",
            () => running && InMenu(), OpenWindow, on, running,
            ModsHub.Press("", "EXPORT FOLDER", () => "Where presets are exported to and imported from: " + Files.Folder + (InMenu() ? "" : "\nCan be changed in the main menu only."),
                () => InMenu() ? Files.Folder : "MAIN MENU ONLY", Files.Choose, InMenu));
        if (!Store.Seeded)
        {
            Exchange.Restore(Store, Defaults(), overwrite: false);
            Store.Seeded = true;
            Save();
        }
        if (!running) return;
        var harmony = new Harmony(Info.Metadata.GUID);
        harmony.PatchAll(typeof(Hangar));
        harmony.PatchAll(typeof(Plugin));
    }

    /// <summary>The chosen export folder, empty for the default one.</summary>
    internal static BepInEx.Configuration.ConfigEntry<string> Folder;

    /// <summary>The presets that come with the mod, read anew each time.</summary>
    internal static Store Defaults()
    {
        using var reader = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream("defaults.json"));
        return Exchange.Read(reader.ReadToEnd());
    }

    internal static void Save()
    {
        try { Store.Save(path); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            log.LogError("cannot save the presets: " + e.Message);
        }
    }

    private void Update()
    {
        try
        {
            ModsHub.Update(Hangar.Typing);
            // Also when switched off: the folder chooser behind the gear is made of these widgets.
            Menu();
            if (!running) return;
            Hangar.Update();
            Window.Update();
            Radar();
        }
        catch (Exception e)
        {
            // A game update can break a read; say it once instead of every frame.
            if (e.ToString() != lastError) Logger.LogError(lastError = e.ToString());
        }
    }

    private void Menu()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        if (MainMenu.State != MainMenu.LoadingState.Loaded) return;
        var menu = FindAnyObjectByType<MainMenu>();
        if (menu == null) return;
        if (!Ui.Ready) Ui.Capture(menu);
    }

    /// <summary>A radar pod switches itself on when it attaches, also later than the spawn: check again.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(global::Radar), nameof(global::Radar.AttachToUnit))]
    private static void PodAttached(Unit unit)
    {
        if (unit != flown) return;
        radarPending = true;
        spawned = Time.unscaledTime;
    }

    /// <summary>Switches the radar of a new aircraft off where wanted, with the command your radar key sends.</summary>
    private void Radar()
    {
        if (!GameManager.GetLocalAircraft(out var aircraft)) return;
        if (aircraft != flown)
        {
            flown = aircraft;
            radarPending = true;
            spawned = Time.unscaledTime;
        }
        // A moment after, so that the game is done switching it on.
        if (!radarPending || !aircraft.LocalSim || Time.unscaledTime - spawned < 1f) return;
        radarPending = false;
        var key = aircraft.definition.jsonKey;
        var plane = Store.For(key);
        if (!plane.RadarFor(PresetBar.SelectedFor(key)) && aircraft.radar != null && aircraft.radar.activated)
            aircraft.CmdToggleRadar();
    }
}
