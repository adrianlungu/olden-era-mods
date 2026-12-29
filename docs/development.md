# Building and releasing

Each mod is a BepInEx 6 (IL2CPP) plugin under `src/` (`src/SpicyWeeks`, `src/H3raldry`).

- **Build:** `dotnet build src/SpicyWeeks -c Release`. It compiles against the reference assemblies
  in `lib/`, and copies the plugin into your local game if one is found.
- **After a game update:** start the game once, then run `scripts/check-update.sh`. It tells you, without playing,
  whether the mods still work on the new build. `lib/` only needs regenerating (`scripts/update-refs.sh`) when the
  code starts using game types that aren't in it yet.
- **Release:** add the version's section to the mod's `CHANGELOG.md`, then push a tag like `spicy-weeks-v0.12.1` or `h3raldry-v0.13.0`. GitHub Actions builds that mod's install zip and publishes the release.
- **Local zip:** `scripts/package.sh h3raldry 0.13.0` writes `dist/H3raldry-0.13.0.zip`.
