# Buildable Roads

A mod for [MeitouClient](https://github.com/VlcekM/MeitouClient) (Kenshi): build your own dirt roads, like the ones between the towns, and divide
your outpost into sections.

It needs MeitouClient 0.53 or newer (tested up to 0.56.0). It is not an RE_Kenshi plugin and does nothing in the original game.

## Use

1. Press **N** in or near your outpost. The key can be changed under Controls.
2. Pick **Path** (5 m), **Street** (7 m) or **Main** (10 m), and **Straight**, **Curved** or **Locked**.
3. Right-click the ground to place points. A dotted outline shows the road; it is red where you cannot build.
4. Press **Build**. **Undo point** takes back the last point. Esc drops all points, and closes the panel when there are none.

**Locked** keeps a road dead straight: each piece goes straight on or turns exactly 90 degrees, however rough the clicks are. The first piece
may go any way, unless the road starts on another one: then it begins on that road's middle and runs along or square to it.

To take a road away, press **Remove** and right-click it. The road a click removes is outlined in red.

- Roads follow the ground, join where they cross, and are kept in the save.
- **Grass, bushes, trees and stones are cleared** off the road and a strip of about 4 m beside it. They come back when the road goes.
- **Ore rocks stay**, with a small gap in the road around them, so you can still mine them.
- Roads are free and instant, also while the game is paused. They can go up to 100 m past the edge of your outpost.
- Roads are for looks: nobody walks faster on them.

The panel belongs to the Meitou interface style. In the Faithful style use the developer console: `road on`, right-click the ground, `road build`.
`road` alone shows what is chosen; `path`, `street`, `main`, `straight`, `curved`, `locked`, `undo`, `draw`, `remove` and `off` do what the buttons do.

## Install

1. Unpack `BuildableRoads-<version>.zip` into the game's `mods` folder, so that `mods/BuildableRoads/meitou.json` exists.
2. Enable **BuildableRoads** in the MeitouClient launcher and start the game.

## Limits

- The ground map is coarse, 3.6 m to a pixel, so edges are soft and sharp corners a little round.
- A tree or a large rock beside the road can still reach over it.
- The dotted outline runs straight from point to point, so on a slope it can dip into the ground or float. The road itself does not.
- In multiplayer only the host can build roads. This has not been tested.
- Before you remove the mod, remove your roads. Otherwise they stay on the ground, and grass can grow through them.

## Check it in the game

The rules are tested against MeitouClient's own simulation and foliage, without the game's data or graphics. In a save you can spare:

1. Press N: the panel opens. Right-click two points in your outpost: the outline follows the pointer. Press Build: the road appears.
2. Build one across grass and bushes: nothing sticks through it.
3. Build each width, one curved road with four points, and two roads that cross.
   With **Locked**, click roughly: the outline stays straight or square, also on a slope, and the road comes out as outlined.
4. Build while the game is paused.
5. Build a road past an ore rock: the rock is still there and can be mined.
6. With people selected, right-click while the panel is open: they do not walk. Close the panel: they do again.
7. Right-click far outside the outpost: a message says that you cannot build there.
8. Remove a road: the ground and the plants are back.
9. Save and load: the roads are still there and clear.

## Build

Needs `zip` and the .NET 11 SDK (`tools/get-dotnet.sh` fetches it on x64 Linux where Microsoft's download site is blocked).

```bash
tools/package.sh
```

The tests run the mod in the real engine, built from its source at the matching version:

```bash
git clone --depth 1 --branch v0.53.0 https://github.com/VlcekM/MeitouClient ../MeitouClient
```

```bash
dotnet test tests/BuildableRoads.Tests -p:MeitouSource="$PWD/../MeitouClient"
```

To see whether the built mod still fits another MeitouClient release, check that release out and add
`-p:ModDll="$PWD/dist/BuildableRoads/BuildableRoads.dll"`: the tests then run the DLL instead of the source.

Set `MEITOU_MOD_FOLDER` to `dist/BuildableRoads` (full path) to also load the packaged mod through the engine's loader. Do that without `ModDll`,
and delete the tests' `bin` and `obj` folders after a run with it: what is left of that run makes this test fail.

## Publish

A new version on `main` goes to the Steam Workshop by itself once that is set up: [workshop/README.md](workshop/README.md).

## Licence

GPL-3.0-or-later, as MeitouClient's. The packaged mod carries its source as `source.zip`.
