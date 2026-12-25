# Advanced Construction

The shipwrights of the Last War learned it the hard way : a hull is only as strong as what stands behind it. Close your rooms with walls that carry their share, open a window on the Depths, and dive with a little more trust in your own work.

- **[Reinforced Walls](#reinforced-walls) :** walls with their beams built in, in Wood, Metal, Alloy and Titanium. They share the pressure of the whole room.
- **[Reinforced Portholes](#reinforced-portholes) :** three shapes, on any Reinforced Wall.
- **[Ladders and corners](#ladders-and-corners) :** Rung Ladders on hull corners, steps off their side, and corners that you can upgrade without losing the wall behind.

![The inside of a submarine: Metal Reinforced Walls with their beams, three shapes of Reinforced Portholes, and Rung Ladders that go on over the hull corners](images/hull.png)

- **Version :** 1.18.2, tested with Torpedia 0.1.6091.
- **Requires :** TorpediaML 0.6.0 or later. Without it, the game turns the mod off and shows a message.

> **Before you remove it from a game in progress :** the Reinforced Walls go with the mod, and the rooms that they closed are open to the sea. Build the game's own walls in their place first. See [Install](#install).

## Reinforced Walls

A Reinforced Wall is a wall and its beams in one piece. It closes a room as a wall does, and holds the hull as beams do.

![Reinforced Walls in Wood, Metal, Alloy and Titanium](images/walls.png)

- **They work together.** All the Reinforced Walls of a room share one load evenly, whatever its shape. All the hull that touches them shares half of its own load, so that no block bears the worst of it alone.
- **They are drawn as one.** The beams spread out over the whole surface, from deck to deck, and find their place again each time you add or remove a piece.
- **They go behind** doors, hatches, airlocks, docking ports and hull corners. A door parts two rooms, open or closed : each side shares its own load.
- **Build one material over another** to upgrade. The room stays closed all along, and the materials of the old wall come back.

| | Strength | Mass | Cost |
|---|---|---|---|
| **Wood** | 100 | 0.575 t | 3 Planks, 2 Iron Sheets |
| **Metal** | 250 | 0.95 t | 3 Steel, 3 Steel Screws |
| **Alloy** | 500 | 1.125 t | 5 Alloys |
| **Titanium** | 1000 | 1.3 t | 5 Advanced Alloys |

A piece holds half of what a block of hull of the same material does. It does not change the depth that your submarine is rated for.

In the **Pressure** view, a room has one number for all its Reinforced Walls of one material, written outside the hull, with a line that leads to it.

![The Pressure view: two rooms with Metal Reinforced Walls, each with one number out in the water and a line that leads to it](images/pressure.png)

*Two rooms, two numbers : 0 / 250 and 2 / 250. The hull keeps a number on each block. The radar antenna, the dome and some of the consoles come from [Advanced Hull Equipment](../AdvancedHullEquipment/README.md).*

**When it is damaged,** a Reinforced Wall leaks, as the hull does. Right-click it and choose **Repair**, or let the crew see to it.

## Reinforced Portholes

A Reinforced Porthole goes on Reinforced Walls that are already built. It costs 4 Glass, whatever its shape.

![Reinforced Portholes in the four materials: side by side, one above the other, and over four cells](images/porthole-shapes.png)

- The rotate key (**Tab**) changes its shape : over 4 cells, over 2 cells one above the other, or over 2 cells side by side.
- It takes the look of the wall behind it, and follows when you change the material.
- The beams make way for it. The wall is as strong with a porthole as without.
- It wears and is repaired on its own. Taking it down gives the glass back and leaves the wall as it was.

## Yes, but in Orange

The game's own walls and portholes can be built over a Reinforced Wall. They take the place of the whole piece, beams included, and its materials come back. It is easy to do by mistake, above all with a porthole.

So the build square is no longer green there, but **orange**, and says why. You can still build : it is a warning, not a refusal.

| One of the game's walls | One of the game's portholes |
|:---:|:---:|
| <img src="images/orange-wall.png" width="413" alt="An orange build square over a Reinforced Wall, with the words: Replaces the Reinforced Wall"> | <img src="images/orange-porthole.png" width="397" alt="A porthole in an orange build square, with the words: Replaces the Reinforced Wall. To keep it, use a Reinforced Porthole"> |

## Ladders and corners

- **Rung Ladders** can be fixed to **hull corners**, so that a ladder no longer stops where the hull bends.
- At the top and at the bottom of a Rung Ladder, the crew can **step off to the side**, onto a deck beside it. The path view shows these steps in green, as the others.
- **Building a hull corner over another one** keeps the wall behind it. In the game alone, that wall was lost, and the room opened.

| A rung cut to the shape of the corner | The path view |
|:---:|:---:|
| <img src="images/corner-ladder.png" width="277" alt="A Rung Ladder that goes on over a hull corner, with a shorter rung on the slanted plate"> | <img src="images/ladders.png" width="385" alt="The same ladder in the path view, with green lines from its top and its bottom to the decks beside it"> |

*At the top and at the bottom of the ladder, a green line leads to the side.*

## Install

1. Put the mod in `Documents\My Games\Torpedia\Mods\advanced-construction`, with `mod.toml` directly in that folder.
2. Start the game with `TorpediaML.exe`.
3. In the game's mod list, enable **Advanced Construction**.

See the [changelog](CHANGELOG.md) for what is new.

To update, replace the files of the mod's folder with the new ones.

**To remove the mod,** make a copy of your save first. In the game, build plain walls over your Reinforced Walls, and take the ladders off your hull corners. Without that, the save still loads, but everything that this mod added is gone from it, and the rooms that had Reinforced Walls are open to the sea.

## Build it yourself

You only need this if you do not want to use the ready-made mod, or if you want to change its code. It takes a few minutes, and works on Windows.

### 1. What you need

- **Torpedia and [TorpediaML](https://github.com/TorpediaML/TorpediaML),** installed. Start the game once with `TorpediaML.exe` to check that both work.
- **The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).** Take the SDK, not the Runtime. A newer one works too. To check it, open PowerShell and type `dotnet --version` : the answer must start with `10.`, or a higher number.

### 2. Get the source code

On the [main page of this repository](https://github.com/PanzerKadaver/Torpedia-Modding), choose **Code**, then **Download ZIP**, and unzip it where you like, such as in your Documents.

Open the unzipped folder, the one that holds the `AdvancedConstruction` folder. Hold Shift, right-click in an empty place, and choose **Open PowerShell window here** or **Open in Terminal**. Type all the commands below in this window.

### 3. Collect the game's files

The mod is compiled against files of the game and of TorpediaML. They are on your PC, and are not in this repository. Put them in a folder named `refs`.

Change the first line if your TorpediaML is elsewhere : it is the folder that holds `TorpediaML.exe`.

```powershell
$ml = "C:\Program Files\Ahwoo\Games\TorpediaML"
Start-Process "$ml\TorpediaML.exe" -ArgumentList '--extract-refs','refs' -Wait
Copy-Item "$ml\TorpediaML\*.dll" refs
```

This does not start the game. The `refs` folder must now hold many DLLs, `Torpedia.dll` and `0Harmony.dll` among them.

These files belong to their makers : keep them for yourself, and do not publish them.

### 4. Compile the mod

```powershell
dotnet build -c Release AdvancedConstruction
```

It must end with **Build succeeded** and 0 errors, in the language of your PC. The mod is now ready in `AdvancedConstruction\mod`.

### 5. Install it

Close the game first. Then copy the mod to your Mods folder :

```powershell
$mods = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Torpedia\Mods'
New-Item -ItemType Directory -Force "$mods\advanced-construction"
Copy-Item AdvancedConstruction\mod\* "$mods\advanced-construction" -Recurse -Force
```

Start the game with `TorpediaML.exe`, and enable the mod as explained in [Install](#install).

### If something goes wrong

| What you see | What to do |
|---|---|
| `dotnet` is not recognized | Install the .NET 10 **SDK**, then open a new PowerShell window. |
| The SDK does not support .NET 10.0 | Your SDK is too old. Install version 10 or a newer one. |
| Many errors, such as `Torpedia` could not be found | The `refs` folder is empty or in the wrong place. It must be beside the `AdvancedConstruction` folder. Do step 3 again. |
| A window of TorpediaML says that `Torpedia.exe` was not found | The `TorpediaML` folder must be next to the game's `Torpedia` folder. |
| The copy of step 5 is refused | The game is still running. Close it. |
| The mod worked, and no longer does after an update of the game | Do steps 3 to 5 again. If it still fails, the mod needs a new version. |

### Go further

To add a material of your own, or to see how the mod works, read the [guide for modders](MODDING.md).

## Images and licenses

The code is under the [GNU General Public License v3.0](../LICENSE), with the additional permission of the [main page](../README.md#license). **The images are not.**

**Images made from Torpedia's own.** They remain the property of Ahwoo, and cannot be reused elsewhere without their consent :

| Image | Made from |
|---|---|
| `ReinforcedWoodWallRib.png`, `ReinforcedWoodWallBar.png` | The wooden beams |
| `ReinforcedMetalWallRib.png`, `ReinforcedMetalWallBar.png` | The metal beams |
| `ReinforcedWoodWallPortholes.png`, `ReinforcedMetalWallPortholes.png`, `ReinforcedAlloyWallPortholes.png`, `ReinforcedTitaniumWallPortholes.png` | The walls and the windows of each material. The plank frame in Wood, and the plating and its frame in Titanium, are new |
| `HullLadderCornerTL.png`, `HullLadderCornerTR.png`, `HullLadderCornerBL.png`, `HullLadderCornerBR.png` | The Rung Ladder |

**All the other images** are new, and are my property. They may only be shared as part of this mod.

The same list comes with the mod, in [IMAGES.txt](LICENSES/IMAGES.txt).

This mod is made with the help of generative AI : see the [disclosure](../README.md#ai-usage-disclosure).
