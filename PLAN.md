# Loadout Presets: design

A BepInEx 5 mod (C#, netstandard2.1) for Nuclear Option: named loadout presets per aircraft and a default radar setting.

## What the player gets
1. Aircraft selection screen: preset dropdown, Apply on select, Save as preset, Rename, Delete, star (load by default), radar default (on/off).
2. Main menu: "Loadout Presets" button opens a window: aircraft list, preset list, New/Rename/Delete, one dropdown per hardpoint set, cargo list editor, fuel slider, livery, radar override, star.
3. On spawn the radar is switched off when the preset or aircraft says so.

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
| `mod/Window.cs` | main menu button and window | yes |
| `mod/Ui.cs` | clones of the game's own widgets | yes |
| `mod/Plugin.cs` | entry, Harmony patches, radar watcher | yes |

## Game hooks
- Apply in the hangar: build the `Loadout`, drop mounts the airbase/faction does not allow (`WeaponChecker.MountAllowedHQ/Airbase/Nuclear/Conflict`, cargo by HQ supply) and say which; set `previewAircraft.Networkloadout`, `weaponManager.SpawnWeapons()` (so spawned cargo matches), then put it in `GameManager.aircraftCustomization[definition]` and call `LoadoutSelector.LoadDefaults()`. The game's own code then updates dropdowns, fuel, livery and stats, and the server vets the spawn as usual.
- Default preset: Harmony prefix on `LoadoutSelector.LoadDefaults`; if the session has no customization for the aircraft yet, insert the starred preset.
- Save current: `LoadoutSelector.GenerateLoadoutFromDropdowns()` plus fuel slider and livery label.
- Radar: the plugin's `Update` sees a new local aircraft, waits for its radar, and calls `CmdToggleRadar()` once if it should be off. The same command as the player's radar key. Preset override counts only if the spawned mounts and cargo equal the preset last applied.
- Main menu: aircraft from `Encyclopedia.i.aircraft`, hardpoints from `definition.unitPrefab`'s `WeaponManager`, options from `WeaponChecker.GetAvailableWeaponsNonAlloc(null, set, null, null, ...)`.

## UI
Clone widgets the game already has and keep them as inactive templates: main menu buttons and name `TMP_InputField`; dropdown, slider, toggle and panel art from `GameAssets.i.settingsMenu`. No own art. Nothing of the game's layout moves.

## Left out
3D preview in the main menu window, import/export, mission editor integration, AI aircraft.

## Tests
`Store` logic by a console test. Everything that touches the game is tried by hand in the game (not possible headless).
