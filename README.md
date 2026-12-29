# Olden Era Mods

Mods for **Heroes of Might and Magic: Olden Era**, built on the [BepInEx](https://github.com/BepInEx/BepInEx) mod loader.
They work on their own or together.

## Spicy Weeks

Heroes 3-style monster invasions: on some weeks, creatures appear all over the map and grow stronger as the game goes on.
It also bans week effects you don't enjoy, like the one that reveals the whole map.

[Details and settings](docs/spicy-weeks.md) · [Changelog](src/SpicyWeeks/CHANGELOG.md)

## H3raldry

Makes the map and battles look closer to a modern Heroes 3, and easier to read. Press F1 in the game for its hotkeys.

![The same map in the original game and with H3raldry](docs/images/h3raldry-before-after.png)

[Details, hotkeys and settings](docs/h3raldry.md) · [Changelog](src/H3raldry/CHANGELOG.md)

## Installing a mod

1. Download the mod's zip from the [releases page](../../releases).
2. In Steam, right-click **Olden Era** → **Manage** → **Browse local files**.
3. Extract the zip **into that folder**. `winhttp.dll` and the `BepInEx` folder must end up
   right next to `HeroesOldenEra.exe`, not inside a subfolder.
4. Start the game as usual. The **first** start takes a few extra minutes on the splash screen;
   after that it's normal.

**Playing with friends:** Spicy Weeks needs the same version and the same settings file for everyone, or the games drift
apart. H3raldry only changes your own picture, so the others don't need it.

[Troubleshooting, game updates, uninstalling and Mac](docs/installing.md)

## For developers

[Building and releasing](docs/development.md)
