# Advanced Hull Equipment : under the hood

This mod adds equipment that hangs on, or stands on, a submarine's hull (domes, radar antennas, snorkels), and the consoles
that work with it (ore scanners, and the game's sonar and radar). Every piece of hull equipment follows the same rules. A new
piece declares only what is its own; the rest comes for free.

## The files

| File | What is in it |
|---|---|
| **The shared base** | **Start here.** |
| `Families.cs` | What a family is : `EquipmentFamily`, `HullFamily` for the hull and `ConsoleFamily` for the consoles. Every new thing derives from one of them. |
| `HullEquipment.cs` | The rules below, applied to every family : power, replacing, placing, cables, each frame. |
| `Consoles.cs` | The list of the consoles, their orange lamp, and what they draw in fault. |
| **The equipment** | |
| `Domes.cs` | Sonar Domes and Magnetron Domes, the quarters of the screen that they open, and which console takes them. |
| `Radar.cs`, `RadarViews.cs` | Radar Antennas and their turning heads. `RadarViews.cs` holds the place, the angle and the edges of each view on the sheets of the heads. |
| `Mast.cs` | The Snorkels Mk II and Mk III : placing, moving and drawing the mast. |
| `Snorkel.cs` | What a snorkel changes for the exhaust pipes, the generators and the smoke. |
| `Regulator.cs` | The Osmotic Regulator : a console on the exhaust pipe of a Snorkel Mk III. Several are allowed. |
| `InlineBallasts.cs` | The Inline Ballast Tanks : where they go, their turbines, their mirrored console. The game's own ballast tanks, so no family. |
| **The sonar and the ore scanner** | |
| `Sonars.cs` | The sonars, their ranges, and the second beam of the Mk III. |
| `Ores.cs`, `OreScanner.cs` | Which ores; the ore scanners, and what they add to the sonar's sweep. |
| `Link.cs` | A sonar, an ore scanner and their domes together : what works, how far, and which error to show. |
| **The sonar's window** | |
| `ScopeEchoes.cs` | The ores and the divers on the scope. |
| `ScopeQuarters.cs` | The dark quarters, and the limits of the domes. |
| `ScopeShader.cs`, `ScopeShader.glsl` | The lines added in memory to the game's screen shader, for two beams and the errors. After a game update, a warning in the log tells when they no longer fit. |
| `ScreenErrors.cs`, `ScreenError.cs` | The errors : their texts, and how they are drawn. To change a text, change it in `ScreenErrors.cs`, and nowhere else. |
| `ScreenLetters.cs`, `ScreenLetters.txt` | The alphabet of the errors : capitals with the accents of the Latin languages, and Cyrillic. To add a letter, draw it with dots in `ScreenLetters.txt`. |
| `ScannerControls.cs`, `ScannerSection.cs` | The selector and the legend; the scanner's part of the window, and the patches of the window. |
| **The rest** | |
| `TerminalRows.cs` | The names in orange in a Terminal. |
| `Mod.cs`, `NeedsTorpediaML.cs` | The entry point, and what turns the mod off without TorpediaML. |

A Harmony patch only checks whether it is concerned, then calls a method of ours with a name. The rule itself is never in the patch.

## The rules every piece of hull equipment follows

They are written once, in `HullEquipment.cs`, and apply to every family in `HullEquipment.Families`.

1. **Asked.** At every moment a piece is *asked* for a mark of work : at most its own, or 0 when it is of no use.
   This is the one thing each family decides (`HullFamily.Asked`).
2. **Power.** A piece draws the power of the mark asked of it, as written in that mark's XML, and nothing at 0.
   A Sonar Dome Mk IV whose sonar is set to 100 m draws as a Mk I; an antenna nobody uses draws nothing.
3. **Working.** A piece works while it is on, powered, and asked for something (`HullEquipment.IsWorking`).
   Lamps, glows and turning heads go by this.
4. **Replacing.** Another mark of the same family can be built over a piece, as the game's hull pieces are. The old one
   works until the crew has finished, then gives its materials back. A piece that was off stays off.
5. **Placing.** Each family has its own rule for a cell (`HullFamily.Mount`). Two common ones are ready :
   `DiagonalMount.CanMount` (an outside hull corner, as the domes) and `HullEquipment.StandUpright` (upright on solid hull
   blocks with open water above, as the antennas and snorkels). No hatch, door or corner can take the place of a block under an
   upright piece.
6. **Cables.** A piece can stand in several cells (`HullFamily.Extra`). A cable under any of them feeds it.
7. **One per vessel**, for a family that says so (`OnePerVessel`), as the game does for the helm. Another mark can still be
   built over the old one, to replace it.
8. **Each frame**, also in a paused game, a family moves and shows its pieces (`UpdateAll`).

Rules 4, 5, 7 and 8 hold for the consoles too. A vessel has one Radar Station, one Sonar and one Ore Scanner, whatever their marks.
A vessel that already has more keeps them, but gets no other.

## The rules of the consoles

Their families are in `Consoles.Families` : a `ConsoleFamily` is a name, an id prefix and its marks (0 and 0 for a single thing,
named as the prefix). A vessel has one of each, unless the family says otherwise, as the Osmotic Regulator does.

A console that is on but cannot do its work, for want of equipment, is **in fault** (`ConsoleFamily.HasFault`) : a sonar without a
working Sonar Dome; an ore scanner without a sonar that fits it and pulses, or without a quarter where a Magnetron Dome meets a
Sonar Dome; an Osmotic Regulator without an Osmotic Snorkel right above it, or without an exhaust pipe. Its green power lamp blinks
orange, and it draws 2 kW at most.

A console that works, but with a piece of equipment that is of no use to it, only **warns** (`ConsoleFamily.HasWarning`) : its lamp
blinks too, but it draws its full power. Today : a dome more than one mark above its console (DOMES NOT COMPATIBLE), and a
Magnetron Dome in a quarter without a Sonar Dome (DOMES NOT ALIGNED). The dome at fault blinks with it (`Domes.IsAtFault`).

An ore scanner fits a sonar of its own mark or better (`ScannerDevices.Fits`).

## Adding a piece of hull equipment

Say, a hydrophone in three marks, hanging on hull corners, that works while a sonar is on.

**1. The data.** In `Data/`, one `Light` per mark, its id the family's prefix and the mark : `HydrophoneMk1`, `HydrophoneMk2`,
`HydrophoneMk3`. Each with its own `BasePowerUsage`, costs and texture. Copy a dome from `Data/Domes.xml` to start.
Once a mark is in a player's save, **never rename its id** : the save finds it by that name.

**2. The family.** A class, for instance in a new `Hydrophone.cs` :

```csharp
public static class Hydrophones
{
    public sealed class HydrophoneFamily() : HullFamily("Hydrophone", "HydrophoneMk", 1, 3)
    {
        // Its own mark while a sonar is on, nothing otherwise.
        public override int Asked(Light hydrophone) =>
            ScannerDevices.BestSonar(hydrophone.Parent) is { IsOn: true } ? MarkOf(hydrophone.DefId) : 0;

        public override BuildResult Mount(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result) =>
            DiagonalMount.CanMount(vessel, cell, rotation) ? result : BuildResult.Fail("Must be placed on an outside hull corner");
    }

    public static readonly HydrophoneFamily Family = new();
}
```

What else a family can say, all optional : `Upright` and `FootInHull` (standing pieces), `OnePerVessel`, `Extra` (its other cells),
`ReplaceCells` (where a new one replaces an old one), `HidesReplaced`, `KeepsMirror`, `WhyNot` (a rule for the whole piece),
`HoldsPipe` (a cell with its own pipe) and `UpdateAll` (each frame).

**3. Register it**, in `HullEquipment.Families`. Power, replacing, placing, cables and the one-per-vessel rule now hold for it.

**4. What it does.** Whatever is new (what the hydrophone hears) goes in its own file, and asks
`HullEquipment.IsWorking(piece)` before doing it.

**5. If a console needs it,** say so in the `HasFault` of that console's family.

**6. Try it in the game :** place each mark, build one over another, and switch the consoles on and off. Watch the power that it draws.

## Traps of the game, met on the way

- **A patch can be skipped.** The runtime copies a small method into the ones that call it (inlining). A patch on the small
  one is then never run from there. Patch the caller, or replace the call in the caller's IL, as `Consoles` does for the power
  lamp.
- **Sprite sheets count Y from the bottom** (`<Sprite>` in the XML) : `1 - (Y + H) / height`.
- **The outline of a selected object follows the texture's alpha, whatever the tint.** An invisible helper sprite still gets one.
- **A mod's version must be `MAJOR.MINOR.PATCH`** (`3.9.0`). TorpediaML refuses `3.9.0-test`, and takes the mod out of the
  player's mod list.
- **Choices go in the saved game**, through the mod Mod Persistent Data (`Ores.Chosen`). Never write in the mod's folder : the game fingerprints it, and would warn at each change.
