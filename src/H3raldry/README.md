# H3raldry

Makes Olden Era's map and battles look closer to Heroes 3, and easier to read. It only changes the picture, never the game.

![The same map in the original game and with H3raldry](../../images/h3raldry-before-after.png)

Installing: see the [main README](../../README.md#installing-a-mod). What changed: [changelog](CHANGELOG.md).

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
All other settings are in `BepInEx/config/olden-era-mods.h3raldry.cfg`; restart the game after editing it.
Screenshots go to `BepInEx/h3raldry`.

Contours stay off when several people play on one computer, because they could show one player what another has explored.
