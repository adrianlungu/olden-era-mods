# Installing: more help

The install steps are in the [README](../README.md#installing-a-mod). To add a second mod, extract its zip over the first
one; your settings stay.

## Is it working?

After starting the game, `BepInEx/LogOutput.log` should exist in the game folder
and list the mod, e.g. `Loading [Spicy Weeks ...]`.

## After a game update

The first start takes a few extra minutes again. Mods are made to keep working after most
updates *(Spicy Weeks v0.12.0+, H3raldry)*. If one does break, the game still runs normally, just without the affected features,
and `BepInEx/LogOutput.log` says what is off.

## Uninstalling

Delete `winhttp.dll` from the game folder to turn all mods off. To remove everything,
also delete the `BepInEx` and `dotnet` folders.
To remove a single mod, delete its folder in `BepInEx/plugins`.

## Mac

The mods work under Wine with two extra settings in the Wine bottle.
See *MAC* in [`packaging/spicy-weeks/INSTALL.txt`](../packaging/spicy-weeks/INSTALL.txt).
