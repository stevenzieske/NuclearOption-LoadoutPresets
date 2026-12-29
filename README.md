# Nuclear Option: Loadout Presets

A [BepInEx 5](https://github.com/BepInEx/BepInEx) mod for [Nuclear Option](https://store.steampowered.com/app/2168680): named weapon loadout presets per aircraft and a default radar setting.

Unofficial community modification, not affiliated with Shockfront Studios. **In development**, see [PLAN.md](PLAN.md).

## Use
- **Main menu:** "Loadout Presets" edits presets per aircraft: weapons, custom cargo, fuel, livery, radar. "-" beside a loaded unit takes one off.
- **Aircraft selection:** the bar above the weapons loads a preset, saves the current loadout as one, renames and deletes. A `*` behind the name means the loadout differs from what is saved.
- **Radar:** "Aircraft radar" is the default for that aircraft; "Preset radar" can override it. "Load by default" loads the preset the first time you pick the aircraft in a mission.

Presets are kept in `BepInEx/config/NuclearOptionLoadoutPresets.json`.

## Install
Needs [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in the game folder (on Linux also the launch option `WINEDLLOVERRIDES="winhttp=n,b" %command%`). Then:

```bash
dotnet build -c Release mod
```

and copy `mod/bin/Release/netstandard2.1/LoadoutPresets.dll` into `<game>/BepInEx/plugins/`.

## License
GPL-3.0, see [LICENSE](LICENSE). The repo contains no game files.
