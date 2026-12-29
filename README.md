# Nuclear Option: Loadout Presets

A [BepInEx 5](https://github.com/BepInEx/BepInEx) mod for [Nuclear Option](https://store.steampowered.com/app/2168680): named weapon loadout presets per aircraft and a default radar setting.

Unofficial community modification, not affiliated with Shockfront Studios. **In development**, see [PLAN.md](PLAN.md).

## Use
- **Main menu and aircraft selection:** "Loadout Presets" opens a window that edits presets per aircraft: weapons, custom cargo, fuel, livery, radar. "-" beside a loaded unit takes one off. Vehicles only one faction has are marked [BDF] or [PALA]. A preset that holds one gets that prefix, is offered on that side only and has its own "Load by default" star. Adding the other side's vehicle asks before it removes them, and the mod offers to create, update, rename or delete the other faction's copy. "?" beside a name, in the lists and on loaded cargo, shows that weapon or unit as a turning 3D model with the game's description, whether it can be airdropped and, for parts of an air defense battery, what to deploy with them, with a button that replaces the cargo with that setup.
- **Default presets:** every aircraft comes with a few for its roles, added on the first start. "Restore defaults" leaves only these, with their default content, and removes your own presets after asking.
- **Export and import:** the window writes the picked preset (with its other-faction copy), or all presets, to a file you can name. "Import" lists the files of the folder and asks before adding; it never overwrites, so a different preset of the same name gets a number. "Change folder" opens a folder browser with shortcuts to your home, Documents and Downloads, to pick another folder than `BepInEx/config/NuclearOptionLoadoutPresets/`; under Proton your Linux folders are on drive `Z:`.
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
