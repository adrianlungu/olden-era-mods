# Agent guide

Where the project stands: `.docs/progress-1.md`. Read it first, update it with each result.

Olden Era Mods: BepInEx 6 (IL2CPP) plugins for Heroes of Might and Magic: Olden Era (Unity 6000.0.66, IL2CPP,
GUPS-obfuscated), one per folder under `src/`. Current mods: Spicy Weeks (`src/SpicyWeeks`: monster invasion weeks
on maps without their own script, i.e. random maps and unscripted hand-made maps; banned astrologer effects). Shared tooling (`lib/`, `scripts/`, `packaging/`, CI) serves all mods.
When adding a mod, give it a few lines in `README.md` (what it is, a link) and its own page in `docs/` (features, settings).
Player docs: `README.md` (short: what each mod is, installing) and `docs/<mod>.md` (everything else). Install help: `docs/installing.md`. Building: `docs/development.md`. Detailed reverse-engineering notes: `.docs/plan-1.md`, environment and release
notes: `.docs/status-1.md` (git-crypt encrypted; readable once the repo is unlocked).

## Layout

- `src/SpicyWeeks/`: the Spicy Weeks plugin.
  - `QuestInjector.cs`: MonoBehaviour that gives script-less sessions a quest manager running our script.
  - `SpawnQuest.cs`: rolls the invasion schedule and builds the quest script (themes, values, tiles).
  - `WeekOverride.cs`: postfix on the astrologer week picker: invasion weeks and `BannedEffects` → Calm, text swap.
  - `GameModel.cs`: finds every obfuscated target by shape at startup. Pure reflection, no BepInEx or game references,
    because `tools/CompatCheck` compiles the same file.
  - `Game.cs`: the only place that reads or writes obfuscated members, through `GameModel`.
- `src/H3raldry/`: Heroes 3 look for the map and battles (plan and history: `.docs/plan-2.md`). Visual only.
  - `Catalog.cs`: object prefab → kind, from the game's own tags in Core.zip. `MapScene.cs`: changes by kind, and the survey.
    `Contours.cs`: one line per object, explored tiles only. `PictureHook.cs`: pixels and contours, before post-processing.
    `InnerLines.cs`: lines inside objects. `Palette.cs`: limited colours. `Ground.cs`: terrain textures. `Choppy.cs`: stepped animations.
    `Muted.cs`/`Painter.cs`: simplified textures. `Look.cs`: light and colours. Hotkeys: one list in `LookController.cs`, shown in game with F1; keep `docs/h3raldry.md` in step (hotkeys and settings).
    All reversible (`Restore`), each part isolated
    (`LookController.Try`). F8 saves before/after screenshots to `BepInEx/h3raldry`: read those.
- `tools/CompatCheck`: checks a game build without starting the game: targets found, members referenced by the DLL still
  exist, creature and week data unchanged. Run through `scripts/check-update.sh`.
- `lib/`: reference-only assemblies to compile against. Regenerate with `scripts/update-refs.sh` only when the code needs a
  game type or member that is not in it, or after a BepInEx upgrade. A game update alone does not need it.
- `packaging/<mod>/`: shipped settings file (optional) and `INSTALL.txt` (also used as release notes). `docs/images/`: pictures for the docs.
- `scripts/mod.sh`: the list of mods for the scripts. `scripts/package.sh <mod> <version>`: builds the install zip.
  `.github/workflows/release.yml`: same, on `<mod>-v*` tags.

## Build and test loop

- `dotnet build src/SpicyWeeks -c Release` builds and copies the DLL into the local game's
  `BepInEx/plugins/SpicyWeeks/` (path in the csproj `GameDir`; override with `-p:GameDir=...`).
- The game must be **fully restarted** to load a new build; returning to the main menu is not enough.
- Results come from logs, not the screen: `BepInEx/LogOutput.log` (plugin) and the game's `Player.log`
  (`AppData/LocalLow/Unfrozen/HeroesOldenEra/`). Quest `Print` actions show up in `Player.log` as `[Quests] [Action] ...`.
- Use a `[Debug]` config option (e.g. `RevealSpawns`) or temporary `Print` triggers to make behaviour observable.
  Revert test values in the user's config afterwards.

## After a game update

1. Start the game once (BepInEx regenerates `BepInEx/interop`; if that fails with "Collection was modified", relaunch).
2. `scripts/check-update.sh <released DLLs>`: is the version players have still fine? `COMPATIBLE` plus a quick
   look in game (the log line `Injected invasion quest manager`) means no release is needed.
3. `NOT COMPATIBLE`: each `PROBLEM` line names the target. Fix its description in `GameModel.cs`, then verify it still
   finds the right thing on older builds too: `git show <commit>:lib/Hex.dll` into a folder, and pass that folder plus
   the current interop (for dependencies) to CompatCheck.
   It also reports Unity methods that only throw ("stripped from the game") or break inside ("fails when called"); run it on every new Unity call.

The check cannot see behaviour changes behind an unchanged shape; only a game shows those.

## Rules for touching the game

- **Never write an obfuscated name or raw offset in code.** Names like `dly`, `dir`, `ect`, `ecr` change with every
  update, and a DLL compiled against them breaks. Describe the target in `GameModel.cs` by signatures and readable types
  (`Hex.QuestScript.Quests`, `Hex.Session.Data.Data`, `SerializableRandom`), require exactly one match, and use it via `Game.cs`.
- **Never use game enum constants** (`EAction.SpawnSquad`): they compile to numbers, which shift when the game adds a
  member. Look them up by name (`SpawnQuest.EnumNamed`, `MakeAction`, `MakeCondition`).
- **Never Harmony-patch small methods.** IL2CPP folds identical method bodies; patching a trivial method
  (e.g. any `OnStartWeek`) hooks every unrelated method sharing its code and crashes the game at startup.
  Prefer large, unique methods, or a MonoBehaviour that polls state.
- **Multiplayer runs in lockstep.** Anything that changes game state must be identical on every client:
  derive randomness from the lobby seed (`GameSeed`) and act only inside game logic (quest triggers, the week picker),
  never on frame timing. Settings that affect gameplay must match between players.
- **Fail soft.** A broken hook after a game patch must log a warning and leave the game playable.

## Verified quest-script behaviour (injected scripts)

- `Counter` conditions never match on our injected script. Don't use counters; schedule with
  `AnyStartTurn [month, week-of-month, day]` (verified: `1,2,3` fires on day 10). Non-repeating triggers work.
- `SpawnSquad [squadSid, tile, value, "true", name]`: tile = `x + z * mapWidth`; the game moves the stack to a free
  neighbour. Neutral squads `squad_neutral_one_unit_t1..t8` scale to `value` within their min/max range.
- The quest manager factory needs real side lists: human sides, plus the first bot side (`Sides.cs`).
- `StartWeek` fires on day 8, 15, ... (not day 1). The astrologer's roll happens before quest triggers on the same day.
- `ChangeSquadReactionType [name, reaction]` works on stacks we spawned (SpawnSquad's default is `Common`).
  Joining (`fcq.bkdw`): Docile always joins, Aggressive never; otherwise the hero needs diplomacy and enough points
  versus `squadUnitsPoints[tier] * amount * reactionTypeModifiers[reaction]` (DB/diplomacy_info.json), plus a free slot.
- Lobby settings (seed, `NeutralsDifficulty`, ...) are on `StartInfo.settings` (`Game.StartInfo()`); saves are gzip JSON
  (`.saveskirmish`) and show the same values, handy for checking what the game actually did.

## Reverse-engineering tools

- `ilspycmd -p -o <out> -r BepInEx/interop -r BepInEx/core -r dotnet BepInEx/interop/Hex.dll`: wrapper signatures.
- Cpp2IL (2022.1 pre-release, macOS needs `codesign --force -s - Cpp2IL`) with `--output-as isil`: method bodies with
  resolved call names. Use it to read what a method actually does before hooking it. `--output-as diffable-cs`
  gives field offsets, needed to read ISIL `[reg+0x..]` accesses.

## Releases

1. Bump the version in **both** the mod's csproj and `Plugin.Version`; for Spicy Weeks also in the header of
   `packaging/spicy-weeks/olden-era-mods.spicy-weeks.cfg` if settings changed (add new settings there too; it ships to players).
   Mark new features and settings in `docs/<mod>.md` with the version that introduces them, e.g. `*(v0.9.0+)*`,
   since the docs on `main` can be ahead of the latest release.
2. Release notes start with the game build the mod was checked with, read from `packaging/checked-build.txt` (written by
   `scripts/check-update.sh` when it passes). Run it before releasing; the workflow fails if the line is missing. Check
   the mod in game on that exact build before tagging.
3. Add a `## X.Y.Z` section to the mod's `CHANGELOG.md`, written for players (what changed in game, new
   settings). The release notes are that section plus `packaging/<mod>/INSTALL.txt` (`scripts/release-notes.sh`); the
   workflow fails if the section is missing.
4. Commit, then `git tag <mod>-vX.Y.Z && git push origin <mod>-vX.Y.Z` (`spicy-weeks-v0.12.1`, `h3raldry-v0.13.0`). The
   workflow takes mod and version from the tag, builds and publishes that mod's zip.
   Versions with a suffix (`-beta`, for the game's public test branch) publish as a GitHub pre-release.
   Tags without a mod name (`v0.12.0` and older) are Spicy Weeks from before there were two mods; they no longer trigger anything.
5. A new mod: add it to `scripts/mod.sh`, the choice list in the workflow, and a `packaging/<mod>/INSTALL.txt`.

## Docs and repo hygiene

- The repo is public. Internal notes, plans and status go in `.docs/` (git-crypt encrypted) with non-descriptive
  file names (`plan-N.md`, `status-N.md`); keep `.docs/plan-1.md` current with new findings.
- `lib/` contains game-derived reference assemblies and is public by the owner's decision; if the publisher objects,
  encrypt it with git-crypt and have CI unlock it from a secret.
