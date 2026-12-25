# Advanced Construction : under the hood

This mod adds pieces to build a submarine with : Reinforced Walls and their portholes, and Rung Ladders on hull corners.

## The files

| File | What is in it |
|---|---|
| **Where the mod meets the game** | **Start here.** |
| `Building.cs` | Where things may be built, and what happens when the crew has finished. Each kind of object has its rule in `_rules`. |
| `VesselChanges.cs` | A piece of a vessel was built, loaded or taken down : each theme is told in turn. |
| `Pictures.cs` | A picture is about to be drawn. |
| `Redirects.cs` | A helper : a method of the game calls one of ours instead of its own. |
| **The Reinforced Walls** | |
| `WallKind.cs` | The kinds of Reinforced Walls. A new material is added here. |
| `ReinforcedWalls.cs` | What happens to them when a door, a corner, a porthole or another wall comes or goes. |
| `WallSurfaces.cs` | Which walls make one surface, and one compartment. |
| `WallPlan.cs` | The plan of a surface : which picture goes where. |
| `PlainFrame.cs`, `WeldedFrame.cs` | The beams of the plan : those of a plain wall, and those of a welded one, as Titanium, which are one frame with nodes. |
| `MakingWay.cs` | How the beams of a wall make way for its portholes, in all materials. |
| `WallDrawing.cs` | Puts the plan on the pieces, coat after coat, and shows them in the Pressure and Hull Damage views. |
| `Portholes.cs` | The Reinforced Porthole and its three shapes. |
| `BeamPlacement.cs`, `CornerWalls.cs` | Where walls and beams may go, and what they take the place of. |
| `ReplaceWarning.cs` | The orange square, when one of the game's walls would take the place of a Reinforced Wall. |
| **The pressure** | |
| `PressureSharing.cs` | How a compartment and the hull around it share the pressure, and the depth that a vessel is rated to. |
| `PressureText.cs` | The numbers of the Pressure view. |
| `Leaks.cs`, `RepairMenu.cs` | The leaks of a damaged wall, and its Repair order. |
| **The rest** | |
| `CornerLadders.cs`, `SideLadders.cs` | Rung Ladders on hull corners, and the steps off their side. |
| `Mod.cs`, `NeedsTorpediaML.cs` | The entry point, and what turns the mod off without TorpediaML. |

A Harmony patch only checks whether it is concerned, then calls a method of ours with a name. The rule itself is never in the patch.

## Adding a material of Reinforced Wall

Say, Stone.

1. **The data.** In `Data/ReinforcedWalls.xml`, copy the three pieces of Metal, and name them `ReinforcedStoneWall`, `ReinforcedStoneWallBacking` and `ReinforcedStoneWallCorner`. Give the first and the last one the same cost and mass. Leave the last two out of the Codex, as those of Metal.
2. **The pictures.** Four, laid out as those of Metal : `ReinforcedStoneWallRib.png`, `ReinforcedStoneWallBar.png`, `ReinforcedStoneWallPortholes.png` and `ReinforcedStoneWallShade.png`, with their `<Texture>` lines. `Shade` is the light on a deck, from its floor to its ceiling : black at both ends, and in the middle the colour of the wall itself, lighter. White there would glare on a dark wall. `Rib` can hold several upright beams side by side, 192 pixels each : a wall then takes them in turn.
3. **The code.** Add `new("ReinforcedStoneWall")` to `WallKind.All`, with `{ Uprights = 2 }` when its `Rib` holds two beams. `{ Welded = true }`, as Titanium, makes the beams one frame : they stop short of each other, and a node joins them where they cross. The nodes come after the crosswise beam in `Bar`, from 772 pixels, four to a row from the bottom, 200 pixels apart, by their branches : 1 up, 2 right, 4 down, 8 left. The first one is the crossing without its stud : where beams meet an upright at two heights, each side takes its half of it. A porthole takes the material of the wall under its lower left cell by itself.

Walls of two kinds that touch make two surfaces and two compartments. One can be built over the other.

Once a piece is in a player's save, **never rename its id** : the save finds it by that name.

## Traps of the game, met on the way

- **A patch can be skipped.** The runtime copies a small method into the ones that call it (inlining). A patch on the small one is then never run from there. Patch the callers instead, as `CornerLadders` does with `Redirects`.
- **A blueprint has the def of what it will become.** To know what a piece is now, look at its type first, as `WallKind.Of` does.
- **The water runs on a thread of its own.** A cell at sea without a wall fills at once : put the new wall there before the old piece goes.
- **The frames of pictures are never given back.** The game has room for 65 535 in all : cut a picture once, and keep it.
- **`SideLadders` reads the inside of the game's path search.** An update of the game can break it. It is patched apart from the rest, and goes alone. It never changes what a step costs.
