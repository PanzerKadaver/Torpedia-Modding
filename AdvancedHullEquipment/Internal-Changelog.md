# Internal changelog

Every version of Advanced Hull Equipment, the test ones included. Most of them were never published : for the public versions, see the [changelog](CHANGELOG.md). This file is not part of the download.

The mod was named Ore Scanner (`ore-scanner`) until 3.3.4.

## 2026-12-25

- **3.26.0** (public version) : the Ore Scanners Mk II and Mk III find oil deposits too, asked for by a player.
- **3.25.2** (public version) : the rivets and screws of the Inline Ballast Tanks are redrawn, and no longer come from the game's hulls.
- **3.25.1** : the Inline Ballast Tanks take the tint of the water with the depth, as the hull around them does.
- **3.25.0** : the Inline Alloy and Titanium Ballast Tanks come from Advanced Construction, where they were only in test versions. Same pieces : a save that has some keeps them.

## 2026-12-24

- **3.24.3** (first public version) : no "FoW range" line for the Radar Station and the Osmotic Regulator, in the Codex and the build menu.
- **3.24.2** : descriptions reread. "War" with a capital for the Last War; the Ore Scanners Mk II and III mention the divers; the Osmotic Snorkel mentions its regulator.
- **3.24.1** : a narrow Terminal shows the whole name of the hull equipment, on several lines if need be.
- **3.24.0** : code tidied up after a full review : shared rules for the consoles too, lighter patches, files by theme. With two sonars aboard, a dome that is too advanced now blinks with the console's lamp.
- **3.23.0** : a console takes domes up to one mark above its own. New error DOMES NOT COMPATIBLE.
- **3.22.0** : a dome at fault blinks. Devices at fault are in orange in a Terminal.
- **3.21.0** : DOMES NOT ALIGNED as soon as one Magnetron Dome has no Sonar Dome in its quarter. The names of the domes say their quarter : TR, BR, BL, TL.
- **3.20.0** : the errors are written with our own alphabet of 203 signs, accents and Cyrillic included, ready for a translation.
- **3.19.0** : no more copy of the game's sonar shader. The mod adds its own lines to it in memory, and falls back to the game's screen if they no longer fit.
- **3.18.1** : the snorkel's mast moves smoothly again.
- **3.18.0** : the mast stops at whole cells only. Tried in the game, and dropped.
- **3.17.0** : the Radar Antenna Mk I works down to 20 m and the Mk II down to 50 m, after a player's advice. Before, both had to be out of the water.
- **3.16.0** (never installed alone) : the Osmotic Regulator goes right below the pipe of an Osmotic Snorkel, checked when it is placed, and has its own two pipes.
- **3.15.0** : the snorkel's mast rises to four cells instead of three.
- **3.14.0** : Osmotic Regulator.

## 2026-12-23

- **3.13.0** : without power, the snorkel folds. New ore colours, farther apart and without red. The Ore Scanners Mk II and III show the divers.

## 2026-12-21

- **3.12.1** : fixed : SONAR OFF was not written on the screen of a sonar that is off.
- **3.12.0** : the chosen ore is kept in each saved game, through Mod Persistent Data. No more settings file.
- **3.11.3** : started without TorpediaML, the game turns the whole mod off and says why.
- **3.11.2** : the errors are drawn by the sonar's shader, so that they shake with the rest of the screen.
- **3.11.1** : the error of a scanner is written large on the sonar's screen, instead of small in its own part.
- **3.11.0** : one Sonar, one Ore Scanner and one Radar Station per submarine. Another mark is built over the old one.
- **3.10.1** : a scanner at fault can be switched off. The Mk I no longer finds rare ores. A scanner needs a sonar of its own mark or better.
- **3.10.0** : Sonar Mk III, with two beams. The game's sonars sweep more slowly, and the Mk II has sharper echoes. Final costs, and new descriptions.

## 2026-12-20

- **3.9.1** (became 3.10.0) : costs and descriptions of the scanners, antennas, snorkels and domes. The Radar Station costs 2 Electronics instead of 5 Carbon Paste.
- **3.9.0** : hull equipment remade with rules shared by every family, and a guide for modders.
- **3.8.3** : a Magnetron Dome without a Sonar Dome in its quarter goes out, and draws nothing.
- **3.8.2** : fixed : a Magnetron Dome found ores in a quarter without a Sonar Dome.
- **3.8.1** : fixed : the scanner worked with every Sonar Dome switched off. A console at fault draws 2 kW at most.
- **3.8.0** : three Ore Scanners instead of two. An orange lamp blinks on a console that cannot work.
- **3.7.1** : final cost of the Osmotic Snorkel.
- **3.7.0** : Osmotic Snorkel Mk III.
- **3.6.6** : fixed : the Radar Antenna Mk I went on working for a while in a steady dive. It stops as soon as its head is under the calm sea.
- **3.6.0 to 3.6.5** : Radar Station with a screen, and three Radar Antennas with turning heads. The operator is required. One antenna per submarine.
- **3.5.8** : fixed : a wave could stop the generators while the snorkel's head was dry. The mast sees the swell coming.
- **3.5.7** : the base of the snorkel is twice as high.
- **3.5.6** : fixed : the snorkel was still a little blue in the view of the pipes.
- **3.5.5** : fixed : in a paused game, the mast was drawn folded and its pipe open.
- **3.5.4** : fixed : the snorkel's own pipe could not be seen, and the view of the pipes did not show the snorkel.
- **3.5.3** : the snorkel also joins a pipe that ends beside it.
- **3.5.2** : the snorkel has its own piece of pipe. Fixed : a mirrored snorkel was built the other way round.
- **3.5.1** : the snorkel takes two cells above the hull and two hull blocks, never a hatch. Settings kept out of what the game checks.
- **3.5.0** : Snorkel Mk II.
- **3.4.1** : a dome draws power for the range in use.
- **3.4.0** : renamed Advanced Hull Equipment.
- **3.3.4** : the lamps of the domes are 25 % dimmer.
- **3.3.3** : the Magnetron Domes go out with the sonar. The lamps show in the dark.
- **3.3.2** : the tip of a working Magnetron Dome glows.
- **3.3.1** : a working Magnetron Dome is easier to tell from one that is off.
- **3.3.0** : the domes light up when they work.
- **3.2.1** (never installed) : new drawings of the domes, in 3.3.0.
- **3.2.0** : the scanner no longer shows oil and tar.
- **3.1.0** : a dome can be built over another mark of the same kind.
- **3.0.1** : a dome draws nothing while its console is off.
- **3.0.0** : Sonar Domes and Magnetron Domes, four marks each. A quarter of the screen without a dome is closed.
- **2.1.2** : softer edge for the ores on the screen.
- **2.1.1** : softer colours, no outline, one dot per vein.
- **2.1.0** : the ores are sharp dots.
- **2.0.0** : the scanner has no window of its own any more : it adds its ores to the sonar's.
- **1.3.1** : larger icon in the bar at the bottom.
- **1.3.0** : the window is as high as the sonar's.
- **1.2.1** : softer discs on the selector.
- **1.2.0** : rotary selector.
- **1.1.0** : size buttons, as Large Sonar.

## 2026-12-19

- **1.0.0** : two Ore Scanners with a window of their own, which show ores through rock.
