# Advanced Hull Equipment

Straight from the marvels of the Last War, new equipment arrives at the Shipyard ! Increase your submarine's capabilities like never before, conquer the Depths, mine riches, and come back to Port with new stories to tell.

- **[Sonar](#sonar) :** a Sonar Mk III with two beams, and **Sonar Domes** to mount on the hull.
- **[Ore scanning](#ore-scanning) :** **Ore Scanners** and **Magnetron Domes**, to see ores and oil through rock.
- **[Radar](#radar) :** three **Radar Antennas**, to see farther.
- **[Snorkels](#snorkels) :** a **telescopic snorkel**, an **osmotic snorkel** that works at any depth, and its **regulator**.
- **[Inline Ballast Tanks](#inline-ballast-tanks) :** ballast tanks built into the hull, which leave your decks free.

![A submarine near the surface, with domes on the corners of its hull, a snorkel and a radar antenna on top](images/hull.png)

> **Before you add it to a game in progress :** this mod changes the game's own sonars and radar. A sonar hears nothing until there is a **Sonar Dome** on the hull, and the Radar Station no longer widens the view without a **Radar Antenna**. Keep materials ready for a first Sonar Dome : 3 Iron Sheets and 2 Copper Wire.

- **Version :** 3.26.0, tested with Torpedia 0.1.6091.
- **Requires :** TorpediaML 0.6.0 or later, and [Mod Persistent Data](../ModPersistentData/README.md), which keeps the ore that you chose on the selector in each saved game. Without them, the game turns the mod off and shows a message.

![The six consoles: Sonar Mk III, Ore Scanner Mk I, Mk II and Mk III, Radar Station, Osmotic Regulator](images/console-sheet.png)

## Sonar

The sonar now hears through **Sonar Domes**. Each one goes on an outside corner of the hull, and opens the quarter of the screen that the corner faces. With four domes, you hear all around.

![The Sonar Domes, with green lamps, and the Magnetron Domes, with orange lamps, from Mk I to Mk IV](images/domes.png)

*Sonar Domes above, Magnetron Domes for the [ore scanners](#ore-scanning) below.*

- The mark of the dome sets how far you hear : **100 m** for a Mk I, **200 m** for a Mk II, **300 m** for a Mk III and **400 m** for a Mk IV.
- A console takes domes up to one mark above its own :

  | Console | Domes it takes | Range at best |
  |---|---|---|
  | Mk I | Mk I and II | 200 m |
  | Mk II | Mk I to III | 300 m |
  | Mk III | Mk I to IV | 400 m |

- A dome draws power for the range in use, not for its best : a Mk IV set to 100 m draws as little as a Mk I. When the sonar is off, its domes draw nothing.
- The new **Sonar Mk III** has two opposite beams and sharper echoes.

Changes to the game's own sonars : they sweep more slowly (8 s instead of 6 for the Mk I, 6 s instead of 2.5 for the Mk II), all have the ranges 100, 200, 300 and 400 m, and the Mk II has sharper echoes and costs 1 Electronics more.

## Ore scanning

An **Ore Scanner** adds the ores to the sonar's screen, as coloured dots, even behind rock. It needs a sonar that is on, and **Magnetron Domes** : they go on the corners too, and follow the same marks and ranges as the Sonar Domes. In each quarter, ores are found only where both domes reach.

<img src="images/sonar.png" width="640" alt="Two captures: at the left, the sonar's screen with ores as coloured dots; at the right, the selector of the Ore Scanner Mk III">

*Two captures : the ores on the sonar's screen, and the selector of the Mk III. The size buttons, x1 to x2.5, come from Large Sonar, not from this mod.*

| | Finds | Works with |
|---|---|---|
| **Ore Scanner Mk I** | Coal, iron, copper and silica | Any sonar |
| **Ore Scanner Mk II** | All eight ores : nickel, titanium, gold and uranium too, and oil deposits | Sonar Mk II or III |
| **Ore Scanner Mk III** | All eight ores and oil deposits, with a selector to show only one | Sonar Mk III |

- To use the selector, click an ore or oil, turn the knob, or use the mouse wheel over the knob. Your choice is kept in each saved game.
- The Mk II and the Mk III also show your crew members who are outside, as white rings.

## Radar

The **Radar Station** has a new look, with a screen. It widens your view when three things are there : power, someone who operates it, and a **Radar Antenna** that works on top of the hull.

| | View | Works down to | Needs below it |
|---|---|---|---|
| **Radar Antenna Mk I** | x1.5 | 20 m | 1 solid hull block |
| **Radar Antenna Mk II** | x2 | 50 m | 2 solid hull blocks |
| **Radar Antenna Mk III** | x3 | Any depth | 2 solid hull blocks |

![The Radar Antennas Mk I, Mk II and Mk III, from left to right](images/antennas.png)

*From left to right : Mk I, Mk II and Mk III.*

The Minimap window needs no antenna : a powered Radar Station is enough, as before. The station now costs 2 Electronics instead of 5 Carbon Paste.

## Snorkels

A snorkel is the way out for the exhaust of your generators. It stands on two solid hull blocks, and joins an exhaust pipe below it.

<img src="images/snorkels.png" width="800" alt="The Snorkel Mk II and the Osmotic Snorkel Mk III, each with its mast down, then up">

- **Snorkel Mk II :** its mast rises by itself, up to four cells, to stay above the waves. Deeper than that, the generators have no way out.
- **Osmotic Snorkel Mk III :** the same mast. When it cannot reach the surface, the exhaust goes out through a membrane, at any depth, but the generators make only half their power.
- **Osmotic Regulator :** a console to place right below the pipe of an Osmotic Snorkel. Run the exhaust pipe from the console. While someone operates it, submerged generators win their power back with depth : from 50 % near the surface to 100 % at 240 m.

<img src="images/regulator.png" width="300" alt="An Osmotic Snorkel with its mast out of the water. Below it, inside the submarine, a Radar Station at the left and the Osmotic Regulator at the right">

*The Osmotic Regulator is the console at the right, below the snorkel. The other one is the Radar Station.*

## Inline Ballast Tanks

Ballast tanks that sit inside the hull itself, as a torpedo tube does, and take no room aboard.

![The Inline Ballast Tanks, in Alloy and in Titanium, each in a row of hull blocks](images/inline-ballasts.png)

- **Where they go :** in 4 hull blocks in a row, Alloy or better. Only full blocks count : no corner, door or hatch. While a tank is there, its blocks cannot be replaced by weaker ones.
- **Your crew** reaches them from the room above or the room below.
- **Both ways round :** turn the tank with the game's rotation key to mirror it. Its console stays readable.
- They work with your other ballast tanks, and have their gauges in the same window.

All this room has a price. Compared with the game's tank of the same material, an inline one holds half the water, pumps about three times slower and costs twice as much. It also weighs half as much, and draws a quarter less power while it pumps.

| | Water | Pump | Power while pumping |
|---|---|---|---|
| Alloy Ballast Tank, from the game | 400 L | 10 L/s | 30 kW |
| **Inline Alloy Ballast Tank** | 200 L | 3.5 L/s | 22.5 kW |
| Titanium Ballast Tank, from the game | 600 L | 12 L/s | 45 kW |
| **Inline Titanium Ballast Tank** | 300 L | 4 L/s | 33.75 kW |

## When something is wrong

An orange lamp blinks on the console, the sonar's screen says what is missing, and a Terminal shows the names of the devices at fault in orange.

| The orange lamp, on the Ore Scanner at the right | The message on the sonar's screen | The name in a Terminal |
|:---:|:---:|:---:|
| <img src="images/consoles.png" width="300" alt="A helm, a sonar that is off, and an Ore Scanner whose lamp is orange"> | <img src="images/error.png" width="300" alt="ORE SCANNER, SONAR OFF, on the sonar's screen"> | <img src="images/terminal.png" width="180" alt="Sonar Mk III in orange in the list of a Terminal"> |

| Message | What to do |
|---|---|
| NO SONAR | Build a sonar : the Ore Scanner needs one. |
| SONAR OFF, SONAR HAS NO POWER | Switch the sonar on, or give it power. |
| SONAR MK II REQUIRED, SONAR MK III REQUIRED | Build a better sonar over yours : the Ore Scanner needs one of its own mark or above. |
| NO SONAR DOME | Mount a Sonar Dome on a hull corner, switched on and powered. |
| NO MAGNETRON DOME | The same, with a Magnetron Dome. |
| DOMES NOT ALIGNED | A Magnetron Dome is in a quarter without a Sonar Dome. It blinks : add a Sonar Dome there, or switch it off. |
| DOMES NOT COMPATIBLE | A dome is too advanced for its console. It blinks : use a better console, a lower dome, or switch it off. |

The names of the domes say which quarter they open : TR is top right, BR bottom right, BL bottom left and TL top left.

## Good to know

- There is one sonar, one Ore Scanner, one Radar Station and one Radar Antenna per submarine. To upgrade any of them, or a dome or a snorkel, build the new mark over the old one : the old one works until the crew has finished, then gives its materials back.
- A submarine that already has two sonars keeps them.
- A hull corner holds one dome only. For both kinds in the same quarter, you need two corners that face the same way.

<details>
<summary><b>Costs and power</b></summary>

| | Power | Cost |
|---|---|---|
| Sonar Dome Mk I | 1 kW | 3 Iron Sheets, 2 Copper Wire |
| Sonar Dome Mk II | 2 kW | 2 Steel, 1 Glass, 2 Steel Screws, 2 Wire |
| Sonar Dome Mk III | 4 kW | 3 Alloys, 2 Glass, 2 Steel Screws, 3 Wire |
| Sonar Dome Mk IV | 8 kW | 3 Advanced Alloys, 2 Titanium Bars, 2 Glass, 4 Wire |
| Magnetron Dome Mk I | 2 kW | 3 Iron Sheets, 3 Copper Wire, 1 Glass |
| Magnetron Dome Mk II | 4 kW | 3 Steel, 2 Glass, 2 Steel Screws, 3 Wire |
| Magnetron Dome Mk III | 8 kW | 4 Alloys, 2 Glass, 2 Steel Screws, 4 Wire |
| Magnetron Dome Mk IV | 16 kW | 4 Advanced Alloys, 3 Titanium Bars, 3 Glass, 6 Wire |
| Sonar Mk III | 10 kW | 5 Advanced Alloys, 4 Steel Screws, 6 Wire, 3 Electronics, 2 Computer |
| Ore Scanner Mk I | 12 kW | 2 Glass, 5 Steel, 2 Steel Screws, 3 Wire, 1 Electronics |
| Ore Scanner Mk II | 18 kW | 3 Glass, 5 Alloys, 4 Steel Screws, 6 Wire, 2 Electronics |
| Ore Scanner Mk III | 24 kW | 5 Advanced Alloys, 4 Steel Screws, 6 Wire, 2 Electronics, 1 Computer |
| Radar Antenna Mk I | 4 kW | 2 Steel, 4 Steel Screws, 5 Iron Sheets, 10 Copper Wire, 1 Electronics |
| Radar Antenna Mk II | 8 kW | 6 Steel, 8 Steel Screws, 5 Alloys, 10 Wire, 3 Electronics |
| Radar Antenna Mk III | 12 kW | 6 Steel, 8 Steel Screws, 3 Advanced Alloys, 5 Electronics, 2 Computer |
| Snorkel Mk II | 1 kW | 5 Steel, 4 Steel Screws, 4 Wire |
| Osmotic Snorkel Mk III | 2 kW | 6 Steel, 6 Steel Screws, 3 Advanced Alloys, 3 Electronics, 5 Wire, 1 Computer |
| Osmotic Regulator | 2 kW | 4 Advanced Alloys, 4 Steel Screws, 5 Wire, 2 Electronics, 2 Computer |
| Inline Alloy Ballast Tank | 2 kW, 22.5 kW while pumping | 28 Alloys, 6 Wire |
| Inline Titanium Ballast Tank | 3 kW, 33.75 kW while pumping | 24 Advanced Alloys, 6 Electronics, 8 Wire |

The domes and the antennas draw this power only while they are in use, and the snorkels only while their mast is out or rises.

</details>

## Install

1. Put the mod in `Documents\My Games\Torpedia\Mods\advanced-hull-equipment`, with `mod.toml` directly in that folder.
2. Start the game with `TorpediaML.exe`.
3. In the game's mod list, enable **Mod Persistent Data** and **Advanced Hull Equipment**, with Mod Persistent Data above Advanced Hull Equipment.

See the [changelog](CHANGELOG.md) for what is new.

To update, replace the files of the mod's folder with the new ones.

**To remove the mod,** make a copy of your save first. The save still loads, but everything that this mod added to your submarine is gone from it, and the game's own sonars and radar work as they did.

## Build it yourself

You only need this if you do not want to use the ready-made mod, or if you want to change its code. It takes a few minutes, and works on Windows.

### 1. What you need

- **Torpedia and [TorpediaML](https://github.com/TorpediaML/TorpediaML),** installed. Start the game once with `TorpediaML.exe` to check that both work.
- **The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).** Take the SDK, not the Runtime. A newer one works too. To check it, open PowerShell and type `dotnet --version` : the answer must start with `10.`, or a higher number.

### 2. Get the source code

On the [main page of this repository](https://github.com/PanzerKadaver/Torpedia-Modding), choose **Code**, then **Download ZIP**, and unzip it where you like, such as in your Documents.

Open the unzipped folder, the one that holds the `AdvancedHullEquipment` and `ModPersistentData` folders. Hold Shift, right-click in an empty place, and choose **Open PowerShell window here** or **Open in Terminal**. Type all the commands below in this window.

### 3. Collect the game's files

The mods are compiled against files of the game and of TorpediaML. They are on your PC, and are not in this repository. Put them in a folder named `refs`.

Change the first line if your TorpediaML is elsewhere : it is the folder that holds `TorpediaML.exe`.

```powershell
$ml = "C:\Program Files\Ahwoo\Games\TorpediaML"
Start-Process "$ml\TorpediaML.exe" -ArgumentList '--extract-refs','refs' -Wait
Copy-Item "$ml\TorpediaML\*.dll" refs
```

This does not start the game. The `refs` folder must now hold many DLLs, `Torpedia.dll` and `0Harmony.dll` among them.

These files belong to their makers : keep them for yourself, and do not publish them.

### 4. Compile the mods

```powershell
dotnet build -c Release AdvancedHullEquipment
```

It must end with **Build succeeded** and 0 errors, in the language of your PC. This compiles Mod Persistent Data too, as Advanced Hull Equipment needs it. The two mods are now ready in `AdvancedHullEquipment\mod` and `ModPersistentData\mod`.

### 5. Install them

Close the game first. Then copy the two mods to your Mods folder :

```powershell
$mods = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Torpedia\Mods'
New-Item -ItemType Directory -Force "$mods\advanced-hull-equipment", "$mods\mod-persistent-data"
Copy-Item AdvancedHullEquipment\mod\* "$mods\advanced-hull-equipment" -Recurse -Force
Copy-Item ModPersistentData\mod\* "$mods\mod-persistent-data" -Recurse -Force
```

Start the game with `TorpediaML.exe`, and enable the mods as explained in [Install](#install).

### If something goes wrong

| What you see | What to do |
|---|---|
| `dotnet` is not recognized | Install the .NET 10 **SDK**, then open a new PowerShell window. |
| The SDK does not support .NET 10.0 | Your SDK is too old. Install version 10 or a newer one. |
| Many errors, such as `Torpedia` could not be found | The `refs` folder is empty or in the wrong place. It must be beside the `AdvancedHullEquipment` folder. Do step 3 again. |
| A window of TorpediaML says that `Torpedia.exe` was not found | The `TorpediaML` folder must be next to the game's `Torpedia` folder. |
| The copy of step 5 is refused | The game is still running. Close it. |
| The mod worked, and no longer does after an update of the game | Do steps 3 to 5 again. If it still fails, the mod needs a new version. |

### Go further

To add your own equipment, or to see how the mod works, read the [guide for modders](MODDING.md).

## Images and licenses

The code is under the [GNU General Public License v3.0](../LICENSE), with the additional permission of the [main page](../README.md#license). **The images are not.**

**Images made from Torpedia's own.** They remain the property of Ahwoo, and cannot be reused elsewhere without their consent :

| Image | Made from |
|---|---|
| `OreScannerMk1.png` | The Sonar Mk I |
| `OreScannerMk2.png`, `OreScannerMk3.png`, `SonarMk3.png` | The Sonar Mk II |
| `RadarStation_Base.png` | The Radar Station, and the keyboard of the Sonar Mk II |
| `SnorkelMk2_Pipe.png`, `SnorkelMk2_Linked.png`, `SnorkelMk2_LinkedIn.png`, `SnorkelMk2_LinkedOut.png` | The pipes |

**All the other images** are new, and are my property. They may only be shared as part of this mod.

The same list comes with the mod, in [IMAGES.txt](LICENSES/IMAGES.txt).

**The letters on the sonar's screen** (`ScreenLetters.txt`) are made from the fonts [Barlow Condensed](https://github.com/jpt/barlow) and [DINish](https://github.com/playbeing/dinish), under the SIL Open Font License 1.1 ([Barlow](LICENSES/OFL-Barlow.txt), [DINish](LICENSES/OFL-DINish.txt)).

This mod is made with the help of generative AI : see the [disclosure](../README.md#ai-usage-disclosure).
