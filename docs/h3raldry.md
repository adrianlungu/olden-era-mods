# H3raldry

[Install](../README.md#installing-a-mod) · [Changelog](../src/H3raldry/CHANGELOG.md)

Makes Olden Era's map and battles look closer to a modern Heroes 3, and makes it easier to see what's on the map.
It only changes the picture, never the game.

![The same map in the original game and with H3raldry](images/h3raldry-before-after.png)

- **Pixelated contours** around everything you can use, instead of the game's glow: gold buildings, pale pickups, white
  towns, blue own heroes, red other heroes, orange creatures. They only show on tiles you have explored.
- **Dark lines** inside buildings, items, heroes and creatures, so shapes stand out.
- **Calmer picture:** quieter ground, faded scenery, fewer colours, steady daylight, no sparkles on pickups.
- **Animations in steps**, like sprites.
- **Less work for your computer:** while nothing moves on the map, it draws fewer pictures.
- **Works in multiplayer.** Only you see it; the other players don't need it. Contours stay off when several people play
  on one computer, because they could show one player what another has explored.

## Styles

| Style | What it looks like |
|---|---|
| Heroes 3 (default) | Pixelated lines on a sharp picture, few colours |
| Songs of Conquest | Chunky pixels on objects, smooth ground |
| Hoyo | No pixels, flat painted surfaces, light shadows |
| Regular | The game's own picture, with contours |

## Hotkeys

They work on the map and in battle. **F1** shows this list in the game, with what is on right now.

| Key | What it does |
|---|---|
| F1 | Show or hide the list |
| F9 | Whole look on/off (off = the original game) |
| F7 | Next style: Regular, Heroes 3, Songs of Conquest, Hoyo |
| F6 | Pixels: off, lines only, 1.5 x 1.5, 2 x 2 (Heroes 3 style) |
| F2 | Dark lines inside objects: off, 25, 50, 75, 100% (Heroes 3 style) |
| Shift+F6 | Limited colours on/off (Heroes 3 style) |
| F10 | Contours on/off |
| Shift+F10 | Calm ground on/off |
| Shift+F9 | Steady daylight on/off |
| Shift+F7 | Choppy animations on/off |
| F8 | Save a screenshot of every style (takes about 30 seconds) |
| Shift+F8 | Speed test: what each part costs, written to the log (1 minute) |

The game remembers every choice except F9: whether the look starts switched on is the `StartOn` setting.
Screenshots go to `BepInEx/h3raldry`.

## Settings

Open `BepInEx/config/olden-era-mods.h3raldry.cfg` in any text editor; it appears after the first start. Restart the game
after editing it.

| Section | Setting | Default | What it does |
|---|---|---|---|
| General | `StartOn` | `true` | Start with the look switched on. |
| General | `Style` | `Heroes3` | `Heroes3`, `SongsOfConquest`, `Hoyo` or `Regular`. |
| General | `Heroes3Pixels` | `Lines` | `Off`, `Lines` (only contours and inner lines), `Fine` (blocks of 1.5 screen pixels) or `Full` (blocks of 2). |
| General | `Heroes3InnerLines` | `0.25` | Strength of the dark lines inside objects, 0 to 1. |
| General | `Heroes3InkLines` | `2` | Strength of the game's own fine lines underneath, 0 to 6. `1` = the game's own. |
| General | `PixelRows` | `600` | Songs of Conquest style: rows of pixels. Fewer = chunkier. |
| General | `HoyoShadowStrength` | `0.55` | Hoyo style: how dark shadows are, 0 to 1. |
| Contours | `Show` | `true` | Contours around things you can use. |
| Contours | `Opacity` | `0.5` | `1` = solid lines, `0` = invisible. |
| Limited colours | `On` | `true` | Heroes 3 style: a few shades instead of smooth ones. |
| Limited colours | `Shades` | `12` | Shades from black to white, 5 to 24. Fewer = flatter. |
| Ground | `Calm` | `true` | One clear colour per terrain, with less detail. |
| Ground | `Simplicity` | `0.55` | How much ground detail is taken out. `1` = a flat colour. |
| Daylight | `Steady` | `true` | The same neutral daylight all the time, with short shadows. |
| Daylight | `SunHeight` | `50` | Height of the sun in degrees, 20 to 85. Higher = shorter shadows. |
| Animations | `Choppy` | `true` | Models, flags and effects move in steps. |
| Animations | `FramesPerSecond` | `15` | Poses per second, 2 to 30. |
| Animations | `Speed` | `0.9` | How fast animations play on the map. `1` = the game's own speed. |
| Battles | `On` | `true` | Use the style in battles too. |
| Clarity | `HidePickupEffects` | `true` | No sparkles and glows on resources and artifacts. Fires and smoke on buildings stay. |
| Clarity | `HideAmbience` | `true` | No animals, fireflies, mist and similar decoration. |
| Clarity | `OutlineOnlyUseful` | `true` | The game's own dark outlines only around things you can use, not around trees and rocks. |
| Clarity | `SceneryFade` | `0.45` | How much colour scenery loses. `1` = grey. |
| Clarity | `SceneryBrightness` | `0.8` | Brightness of scenery. `1` = unchanged. |
| Clarity | `PickupScale` | `1.1` | Size of pickups on the map, 1 to 2. |
| Look | `LightRendering` | `true` | Skip costly rendering steps this look does not need. |
| Performance | `IdleSaver` | `true` | Draw fewer pictures while the map stands still. |

## Removing

To remove only H3raldry, delete the `BepInEx/plugins/H3raldry` folder.
