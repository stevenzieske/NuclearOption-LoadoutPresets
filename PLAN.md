# Loadout Presets: design

A BepInEx 5 mod (C#, netstandard2.1) for Nuclear Option: named loadout presets per aircraft and a default radar setting.

## What the player gets
1. Aircraft selection screen: preset dropdown, Apply on select, Save as preset, Rename, Delete, star (load by default), radar default (on/off).
2. Main menu: **Mods** button (shared with the other mods, `mod/ModsHub.cs`; also below **Tacview** in the settings, where in a mission this row is greyed out), row "Loadout presets", opens a window: aircraft list, preset list, New/Rename/Delete, one dropdown per hardpoint set, cargo list editor, fuel slider, livery, radar override, star.
3. On spawn the radar is switched off when the preset or aircraft says so.

4. The gear in that row opens the mod's settings, also with the mod switched off: the export folder, changed in the main menu only (the folder chooser is made of its widgets).

## The shared Mods window
Rows are in `AppDomain` data under `stevenzieske.nuclearoption.mods.v1`, as arrays of framework types, since the mods cannot see each other's types. Element 6, which an older copy of `ModsHub.cs` ignores and a newer one checks the length for, holds the settings behind the gear: an array each of tab, kind (`choice`, `step`, `text`, `button`), name, help, value, action and usable, as strings and delegates. A kind a copy does not know shows its name only. While a text field has the cursor the hub switches the game's keyboard maps off, for the mod's own fields too.

## Data
`BepInEx/config/NuclearOptionLoadoutPresets.json`, per aircraft `jsonKey`:
`{ radarOn: bool, default: name|null, presets: [ { name, radarOn: bool|null, fuel: 0..1, livery: label|null, mounts: [ { mount: jsonKey|null, cargo: [unit jsonKey] } ] } ] }`
Written atomically (temp file + replace). A broken file is kept aside as `.broken`, never overwritten.

## Parts
| File | Content | Game refs |
|---|---|---|
| `mod/Store.cs` | model, load/save, names (non-empty, unique per aircraft, max length), radar resolution | none; tested by `test/` console project |
| `mod/Game.cs` | preset <-> `Loadout`, vetting with `WeaponChecker`, cargo packing with `RectPacker`/`CargoManagerUI.AllowedAndFits` | yes |
| `mod/Hangar.cs` | controls on the selection screen | yes |
| `mod/Window.cs` | the preset window | yes |
| `mod/ModsHub.cs` | the shared **Mods** button and window; the same file in Flight Plan Manager and AWACS | yes |
| `mod/Ui.cs` | clones of the game's own widgets | yes |
| `mod/Plugin.cs` | entry, Harmony patches, radar watcher | yes |

## Game hooks
- Apply in the hangar: build the `Loadout` with exactly `hardpointSets.Length` mounts and vet it (`WeaponChecker.MountAllowedHardpoint/HQ/Airbase/Nuclear/Conflict`; cargo vehicles need `HasVehicleDepot()` and supply); say what was dropped; fall back to a valid livery index. Then `weaponManager.RemoveWeapons()`, set `GameManager.aircraftCustomization[definition]`, `LoadoutSelector.LoadDefaults()`. One spawn of the weapons, and the server vets the spawn as usual.
- Starred preset: Harmony prefix on `LoadoutSelector.LoadDefaults`; if the session has no customization for the aircraft yet, insert the vetted preset. So it applies on the first selection per session.
- Save current: `LoadoutSelector.GenerateLoadoutFromDropdowns()` plus fuel slider and livery label.
- Radar: the preset picked in the list, else the aircraft, says whether it should be on. When a new local aircraft appears, or a radar pod attaches to it, wait for `LocalSim` and a second, skip if `radar` is null, and call `CmdToggleRadar()` once if it is on and should be off.
- A preset's faction is derived from its cargo: vehicles only one side stocks in the built-in missions (list and equivalents in `Factions.cs`). The prefix is part of the saved name. Stars are per faction.
- `AircraftSelectionMenu.ReturnToMap` is skipped for Escape or Pause while the name field has focus.
- Main menu: aircraft from `Encyclopedia.i.aircraft` without the disabled ones, hardpoints from `definition.unitPrefab`'s `WeaponManager`, options from `WeaponChecker.GetAvailableWeaponsNonAlloc(null, set, null, null, ...)`.

## UI
Clone widgets the game already has and keep them as inactive templates: main menu button and name `TMP_InputField`; dropdown, slider and toggle from the `GraphicsMenu` prefab behind `SettingsMenuButton.MenuPrefab` (never instantiate a whole menu); in the hangar the live widgets. On every clone replace the event objects (`onClick`, `onValueChanged`, `onEndEdit`), because wiring set in the editor survives `RemoveAllListeners`, and remove the game's logic scripts but keep the style ones. The window goes under `overlayMenuLayer`, the templates never (a child there hides the menu hints). The **Mods** button goes into free space, so nothing of the game's layout moves.

## Left out
3D preview in the main menu window, import/export, mission editor integration, AI aircraft.

## Tests
`Store` logic by a console test. Everything that touches the game is tried by hand in the game (not possible headless).
