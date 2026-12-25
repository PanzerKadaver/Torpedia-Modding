# Torpedia Modding

Mods for the game Torpedia.

| Mod | What it does | Needs |
|---|---|---|
| [Advanced Construction](AdvancedConstruction/README.md) | Walls with their beams built in, in four materials, that share the pressure of a room, their portholes, and ladders on hull corners. | |
| [Advanced Hull Equipment](AdvancedHullEquipment/README.md) | New equipment for the hull : sonar and magnetron domes, radar antennas, snorkels, the consoles that work with them, such as ore scanners, and ballast tanks built into the hull. | Mod Persistent Data |
| [Large Sonar](LargeSonar/README.md) | Makes the sonar dial larger, with buttons to choose its size, from x1 to x2.5. | Mod Persistent Data |
| [Mod Persistent Data](ModPersistentData/README.md) | Lets other mods keep their data in each saved game. For modders, there is a [guide](ModPersistentData/MODDING.md). | |

All of them need [TorpediaML](https://github.com/TorpediaML/TorpediaML).

## Install

1. Download the mods from the [releases](https://github.com/PanzerKadaver/Torpedia-Modding/releases), with the ones that they need.
2. Unzip them in `Documents\My Games\Torpedia\Mods`. Each mod has its own folder there.
3. Start the game with `TorpediaML.exe`, and enable the mods in the game's mod list. A mod goes below the ones that it needs.

This is an unofficial fan project. It is not affiliated with the makers of Torpedia.

## AI Usage Disclosure

These mods are made with the help of generative AI : Claude, by Anthropic, used through Claude Code.

- **Made with AI :**
  - most of the code;
  - the textures, made by scripts that Claude wrote, from my design choices; some of them are modified versions of Torpedia's own images;
  - the headless tests;
  - the code documentation;
  - the project management.
- **Done by a human :**
  - the ideas and the game design;
  - the balance of costs and features;
  - the object descriptions, in keeping with Torpedia's lore;
  - the in-game tests, once Claude's headless tests have passed.

The mods themselves contain no AI : they run no AI model and send nothing to an AI service.

## License

Copyright (C) 2026 PanzerKadaver

The code of the mods is under the [GNU General Public License v3.0](LICENSE).

As an additional permission under section 7 of the GNU GPL version 3, you may link or combine these mods with Torpedia, BRUTAL and TorpediaML, and distribute the result.

**The images are not under this license,** unless a mod says otherwise :

- Those made from Torpedia's own images remain the property of Ahwoo, and cannot be reused elsewhere without their consent.
- All the others are my property. They may only be shared as part of the mod that they come with.

Each mod with images of its own lists them in its README. The licenses of the fonts used by a mod are in its folder.

Torpedia is built with [BRUTAL](https://ahwoo.com/brutal), a game development framework by Ahwoo Limited. BRUTAL is under its own license, the [BRUTAL License v1.0](LICENSES/BRUTAL.txt). See also its [notice](NOTICE.txt).
