# Olden Era Mods

Mods for **Heroes of Might and Magic: Olden Era**, built on the [BepInEx](https://github.com/BepInEx/BepInEx) mod loader.

| Mod | What it does |
|---|---|
| [Spicy Weeks](#spicy-weeks) | Heroes 3-style monster invasion weeks, and bans week effects you don't enjoy. |
| [H3raldry](#h3raldry) | Makes the map and battles look closer to Heroes 3, and easier to read. |

## Installing a mod

1. Download the mod's zip from the [releases page](../../releases).
2. In Steam, right-click **Olden Era** → **Manage** → **Browse local files**.
3. Extract the zip **into that folder**. `winhttp.dll` and the `BepInEx` folder must end up
   right next to `HeroesOldenEra.exe`, not inside a subfolder.
4. Start the game as usual. The **first** start takes a few extra minutes on the splash screen;
   after that it's normal.

Everything needed is in the zip, BepInEx included.

**Is it working?** After starting the game, `BepInEx/LogOutput.log` should exist in the game folder
and list the mod, e.g. `Loading [Spicy Weeks ...]`.

**Playing with friends:** for Spicy Weeks, everyone needs **the same version** and **the same settings file**.
If one player changes a setting, the games will drift apart and desync.
Simplest: everyone installs the same zip and nobody edits the settings. H3raldry only changes your own picture, so the
others don't need it.

**Uninstall:** delete `winhttp.dll` from the game folder to turn all mods off. To remove everything,
also delete the `BepInEx` and `dotnet` folders.

**After a game update:** the first start takes a few extra minutes again. Mods are made to keep working after most
updates *(Spicy Weeks v0.12.0+, H3raldry)*. If one does break, the game still runs normally, just without the affected features,
and `BepInEx/LogOutput.log` says what is off.

**Mac (Wine, CrossOver, Whisky):** the mods work under Wine with two extra settings in the Wine bottle.
See *MAC* in [`packaging/spicy-weeks/INSTALL.txt`](packaging/spicy-weeks/INSTALL.txt).

---

## Spicy Weeks

Brings back the Heroes 3 feeling of *"Month of the Peasant"*, and lets you get rid of week effects you don't enjoy.

- **Monster invasions.** Now and then the astrologer announces an invasion, and stacks of creatures appear
  all over the map, growing stronger as the game goes on and matching the neutral difficulty you picked *(v0.9.0+)*. Most invasions are a *Week of the Horde*: every stack is
  a different creature from any faction, so you can't recruit a whole army of one kind by diplomacy. Now and then
  it's a Heroes 3-style week of a single creature instead, like *Week of Pestilence: lich dragons!*
  *(v0.9.0+; v0.8.0 spawns one neutral creature per week)*
- **Stacks spawn where you can reach them** *(v0.9.0+)*, never in pockets walled in by mountains or cliffs.
- **Invaders have moods** *(v0.9.0+)*. Each invasion is in a different mood, which changes how willing its stacks are
  to join you: *Week of the Raging Monsters* rarely joins, *Week of the Travelling Monsters* often does.
- **Special weeks** *(v0.10.0+)*. Some invasions are something else entirely: *Week of the Swarm* (countless small
  stacks blocking the roads), *Week of Champions* (a few stacks of fearsome strength), *Week of Mercenaries* (a few
  stacks that join the first hero to reach them, for free) or *Week of the Rift* (hostile top-tier creatures).
  *(v0.11.0+)* *Week of the Beasts*: scattered stacks that start weak and grow stronger every day, for the rest of
  the game. Hunt them early or regret it.
- **Spicy Week** *(v0.10.0+)*. Now and then, from the second month on, an invasion week turns spicy: something new
  happens **every day**. A swarm of small stacks one day, a few huge champions the next, free mercenaries that join
  whoever reaches them first, a rift of top-tier creatures, or a sudden mood swing that turns the week's earlier
  stacks hostile (or docile). Each day hits harder than the one before. The astrologer only warns you it's coming.
- **Banned week effects.** Month of Clarity, the one that reveals the whole map, never happens, and neither does
  Month of Plague, which kills the creatures waiting in your towns *(v0.10.0+)*. You can ban others too.
- **Works in multiplayer.** Every player sees the same invasions.

Invasions happen on random maps (any template) and on hand-made maps without their own script
(of the maps that come with the game, that's Broken Alliance). Maps with a story or scripted events
are left alone. Banned effects apply on every map.

### Settings

Open `BepInEx/config/olden-era-mods.spicy-weeks.cfg` in any text editor.

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | `true` | Turns invasions on or off. |
| `ChancePercent` | `25` | Chance that a week is an invasion week. |
| `FirstWeek` | `3` | Earliest week an invasion can happen (week 3 starts on day 15). |
| `MinWeeksBetween` | `2` | Quiet weeks between two invasions. |
| `TilesPerStack` | `400` | Invasion size: one stack per this many map tiles. Lower means more monsters. |
| `StackValue` | `4000` | How strong each stack is at the start of the game, at *hard* neutral difficulty. |
| `WeeklyGrowthPercent` | `12` | How much stronger stacks get each week. |
| `MatchNeutralDifficulty` *(v0.9.0+)* | `true` | Invaders follow the game's neutral difficulty like the map's own monsters: half as strong on *easy*, twice as strong on *hell*. |
| `OverrideWeekEffect` | `true` | Invasion weeks replace the normal week effect and announcement. |
| `Moods` *(v0.9.0+)* | `Aggressive,Negative,Common,Friendly,Peaceful` | Moods an invasion can roll, from least to most willing to join. List a mood twice to make it more likely. |
| `Factions` *(v0.9.0+)* | `all` | Which creatures invade: `neutral`, `human`, `demon`, `dungeon`, `nature`, `undead`, `unfrozen`, or `all`, comma-separated. Faction creatures include their upgrades. |
| `SpecialChancePercent` *(v0.10.0+)* | `30` | Chance that an invasion is a special week (Swarm, Champions, Mercenaries, Rift or Beasts). `0` turns them off. |
| `BeastGrowthPercent` *(v0.11.0+)* | `10` | How much stronger each Week of the Beasts stack gets every day, forever. |
| `SpicyChancePercent` *(v0.10.0+)* | `25` | Chance that an invasion from the second month on is a Spicy Week (at most one a month). `0` turns it off. |
| `MixedChancePercent` *(v0.9.0+)* | `75` | Chance that an invasion is a *Week of the Horde*: every stack is a different creature. Set to `0` for the classic one-creature weeks. |
| `BannedEffects` | `astrologist_month_5,astrologist_month_1` | Week/month effects that never happen, comma-separated. |

Some effects you might want to ban:

| Effect | Name |
|---|---|
| `astrologist_month_5` | Month of Clarity: reveals the whole map |
| `astrologist_month_1` | Month of Plague: kills unowned creatures in towns and dwellings |
| `astrologist_week_5` | Week of Dusk: covers the map in fog |
| `astrologist_week_6` | Wednesday Week: the week lasts 3 days |
| `astrologist_month_8` | Month of Destruction: no building |

What changed in each version: [changelog](src/SpicyWeeks/CHANGELOG.md).

To remove only Spicy Weeks, delete the `BepInEx/plugins/SpicyWeeks` folder.

---

## H3raldry

Makes Olden Era look closer to a modern Heroes 3, and makes it easier to see what's on the map.

![The same map in the original game and with H3raldry](images/h3raldry-before-after.png)

- **Pixelated contours** around everything you can use, coloured by kind: gold buildings, pale pickups, white towns, blue
  own heroes, red other heroes, orange creatures. They only show on tiles you have explored.
- **Calmer picture:** quieter ground, faded scenery, fewer colours, steady daylight, no sparkles on pickups.
- **Animations in steps**, like sprites.
- **Four styles:** Heroes 3, Songs of Conquest, Hoyo and Regular.

Press **F1** on the map for all hotkeys, **F9** to switch the whole look on and off, **F7** for the next style.
[All hotkeys and settings](src/H3raldry/README.md) · [changelog](src/H3raldry/CHANGELOG.md)

To remove only H3raldry, delete the `BepInEx/plugins/H3raldry` folder.

---

## For developers

Each mod is a BepInEx 6 (IL2CPP) plugin under `src/` (`src/SpicyWeeks`, `src/H3raldry`).

- **Build:** `dotnet build src/SpicyWeeks -c Release`. It compiles against the reference assemblies
  in `lib/`, and copies the plugin into your local game if one is found.
- **After a game update:** start the game once, then run `scripts/check-update.sh`. It tells you, without playing,
  whether the mods still work on the new build. `lib/` only needs regenerating (`scripts/update-refs.sh`) when the
  code starts using game types that aren't in it yet.
- **Release:** add the version's section to the mod's `CHANGELOG.md`, then push a tag like `spicy-weeks-v0.12.1` or `h3raldry-v0.13.0`. GitHub Actions builds that mod's install zip and publishes the release.
- **Local zip:** `scripts/package.sh h3raldry 0.13.0` writes `dist/H3raldry-0.13.0.zip`.
