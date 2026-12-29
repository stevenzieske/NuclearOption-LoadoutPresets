<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/wordmark-dark.svg" />
    <img src="docs/brand/wordmark-light.svg" alt="Loadout Presets" height="88" />
  </picture>
</p>

<p align="center"><strong>Named weapon loadout presets for Nuclear Option.</strong><br/>
Edited in the main menu or before you spawn, with the game's own buttons and lists.</p>

---

A [BepInEx 5](https://github.com/BepInEx/BepInEx) mod for [Nuclear Option](https://store.steampowered.com/app/2168680/). It saves your loadouts per aircraft, custom cargo included, and sets whether an aircraft starts with its radar on. In development, tried on Linux under Proton only.

> [!WARNING]
> **Use this mod in single player only.** It is untested in multiplayer. The game's [license agreement](https://store.steampowered.com/eula/2168680_eula_0) forbids mods that change the game's memory or give an unfair advantage in multiplayer, and nobody has ruled on where this one stands. Using it online may cost you access to multiplayer.

This project is an unofficial community modification and is not affiliated with, sponsored by, or endorsed by Shockfront Studios Pty Ltd. Original Nuclear Option assets, vehicle designs, audio, and code are Copyright Shockfront Studios Pty Ltd 2026. All rights reserved. Nuclear Option, the Nuclear Option logo, Shockfront Studios, the Shockfront Studios logo, and all associated logos, illustrations, images, names, vehicles, aircraft, locations, weapons, characters, and the distinctive likeness thereof, are either ® or ™, and/or © Shockfront Studios Pty Ltd, variably registered around the world. Developed and published by Shockfront Studios Pty Ltd. All other trademarks, logos, and copyrights are property of their respective owners.

![The preset window: a C-75 preset with vehicles in its cargo bay, shown by weight and layout](docs/presets.webp)

## Screenshots

![A vehicle's preview: its 3D model, the game's description and what to deploy with it](docs/preview.webp)

![The preset bar above the weapons in the aircraft selection screen](docs/selection.webp)

## Features

- **Presets per aircraft:** weapons, custom cargo, fuel, livery and radar. Save the current loadout, rename, delete, and pick one to load by default.
- **Where you edit them:** a "Loadout Presets" window in the main menu and the aircraft selection screen, and a bar above the weapons.
- **Radar:** a default per aircraft, which a preset can override.
- **Cargo:** each bay's weight and layout, and "-" to take one unit off.
- **Previews:** "?" shows a weapon or vehicle as a turning 3D model with its description, whether it can be airdropped, and what an air defense battery needs.
- **Factions:** presets with one side's vehicles are marked [BDF] or [PALA] and offered to that side only.
- **Default presets:** every aircraft comes with a few for its roles.
- **Export and import:** share presets as files, in a folder you choose.

## Requirements

- Nuclear Option on Steam
- [BepInEx 5](https://github.com/BepInEx/BepInEx/releases)
- A .NET SDK to build the mod (there is no download yet); the tests need .NET 10

## Setup

1. Unpack BepInEx 5 into the game folder, so that `winhttp.dll` lies next to `NuclearOption.exe`.
2. On Linux, set the game's Steam launch option:

   ```bash
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

3. Build the mod. It reads the game's libraries, so the game must be installed:

   ```bash
   dotnet build -c Release mod
   ```

   If the game is not in Steam's default folder, add `-p:GameDir="<game>"`.
4. Copy `mod/bin/Release/netstandard2.1/LoadoutPresets.dll` into `<game>/BepInEx/plugins/`.

To uninstall, delete that file.

## Usage

Start the game and press **Loadout Presets** in the main menu. Pick an aircraft, set up the loadout, type a name and press **Save new**. In a mission, pick the preset in the bar above the weapons.

- A `*` behind a preset's name means the loadout differs from what is saved.
- **Load by default** loads the preset the first time you pick the aircraft in a mission.
- **Aircraft radar** is the default for that aircraft; **Preset radar** overrides it.

### Factions

Adding the other side's vehicle to a preset asks before it removes yours. The mod offers to create, update, rename or delete the other faction's copy of a preset. Each side has its own "Load by default" star.

### Default presets

They are added on the first start. **Restore defaults** brings them back as they were and **removes your own presets**, after naming them and asking. Press **Export all** first to keep yours.

### Export and import

**Export** writes the picked preset (with its other-faction copy) and **Export all** every preset, to a file you can name. **Import** asks before it adds anything and never overwrites: a different preset of the same name gets a number.

Files go to `BepInEx/config/NuclearOptionLoadoutPresets/`. **Change folder** picks another one; under Proton your Linux folders are on drive `Z:`.

Your presets themselves are kept in `BepInEx/config/NuclearOptionLoadoutPresets.json`.

## Development

```bash
dotnet run --project test
```

```bash
dotnet build -c Release mod
```

## Documentation

- [PLAN.md](PLAN.md): design and open points
- [CHANGELOG.md](CHANGELOG.md)

## License

GPL-3.0, see [LICENSE](LICENSE). The repo contains no game files.
