# Large Sonar

Makes the sonar dial larger, so it is easier to read. Buttons in the corner of the sonar panel choose its size: **x1**, **x1.5** or **x2** at first, and you can [pick others](#choose-your-buttons), up to **x2.5**. Each saved game keeps its own size; a new game starts at x2.

| x1, the game's own size | x1.5 | x2 |
|:---:|:---:|:---:|
| <img src="images/x1.png" width="219" alt="The sonar at x1"> | <img src="images/x1.5.png" width="247" alt="The sonar at x1.5"> | <img src="images/x2.png" width="280" alt="The sonar at x2"> |

*The greyed-out buttons (300 and 400) come from another mod, not from Large Sonar. Your range buttons may be different.*

It only changes the display: the sonar's range and what it detects stay the same.

- **Version:** 1.5.0, tested with Torpedia 0.1.6091.
- **Requires:** TorpediaML 0.6.0 or later, and [Mod Persistent Data](../ModPersistentData/README.md). Without them, the game turns the mod off and shows a message.

## Choose your buttons

Open **Settings**, then **Mod settings**, and pick **Large Sonar** in the list. You can do it from the main menu or during a game. There is a box for each size: x1, x1.25, x1.5, x1.75, x2, x2.25 and x2.5. Tick the ones that you want, then press **Apply**: the buttons change at once.

| Settings > Mod settings > Large Sonar | The sonar at x2, with the seven buttons |
|:---:|:---:|
| <img src="images/settings.png" width="480" alt="The Mod settings tab, with a box for each of the seven sizes. x1, x1.5 and x1.75 are ticked."> | <img src="images/seven-buttons.png" width="280" alt="The sonar at x2, with the buttons x1 to x2.5 in the corner"> |

- This choice is for all your saved games.
- If you untick the size in use, the dial takes the nearest one that is left. Tick it again, and the dial goes back to it.
- If you untick them all, x1 stays.
- With many buttons, the panel gets a little wider at the small sizes, to make room for them.

## Install

1. Put the mod in `Documents\My Games\Torpedia\Mods\large-sonar`, with `mod.toml` directly in that folder.
2. Start the game with `TorpediaML.exe`.
3. In the game's mod list, enable **Mod Persistent Data** and **Large Sonar**, with Mod Persistent Data above Large Sonar.

See the [changelog](CHANGELOG.md) for what is new.

To update, replace the files of the mod's folder with the new ones. Your sizes and your buttons are kept.

You can remove the mod at any time: your saves still load. The size is kept in them, as long as Mod Persistent Data stays enabled.

## Build it yourself

You only need this if you do not want to use the ready-made mod, or if you want to change its code. It takes a few minutes, and works on Windows.

### 1. What you need

- **Torpedia and [TorpediaML](https://github.com/TorpediaML/TorpediaML),** installed. Start the game once with `TorpediaML.exe` to check that both work.
- **The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).** Take the SDK, not the Runtime. A newer one works too. To check it, open PowerShell and type `dotnet --version`: the answer must start with `10.`, or a higher number.

### 2. Get the source code

On the [main page of this repository](https://github.com/PanzerKadaver/Torpedia-Modding), choose **Code**, then **Download ZIP**, and unzip it where you like, such as in your Documents.

Open the unzipped folder, the one that holds the `LargeSonar` and `ModPersistentData` folders. Hold Shift, right-click in an empty place, and choose **Open PowerShell window here** or **Open in Terminal**. Type all the commands below in this window.

### 3. Collect the game's files

The mods are compiled against files of the game and of TorpediaML. They are on your PC, and are not in this repository. Put them in a folder named `refs`.

Change the first line if your TorpediaML is elsewhere: it is the folder that holds `TorpediaML.exe`.

```powershell
$ml = "C:\Program Files\Ahwoo\Games\TorpediaML"
Start-Process "$ml\TorpediaML.exe" -ArgumentList '--extract-refs','refs' -Wait
Copy-Item "$ml\TorpediaML\*.dll" refs
```

This does not start the game. The `refs` folder must now hold many DLLs, `Torpedia.dll` and `0Harmony.dll` among them.

These files belong to their makers: keep them for yourself, and do not publish them.

### 4. Compile the mods

```powershell
dotnet build -c Release LargeSonar
```

It must end with **Build succeeded** and 0 errors, in the language of your PC. This compiles Mod Persistent Data too, as Large Sonar needs it. The two mods are now ready in `LargeSonar\mod` and `ModPersistentData\mod`.

### 5. Install them

Close the game first. Then copy the two mods to your Mods folder:

```powershell
$mods = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Torpedia\Mods'
New-Item -ItemType Directory -Force "$mods\large-sonar", "$mods\mod-persistent-data"
Copy-Item LargeSonar\mod\* "$mods\large-sonar" -Recurse -Force
Copy-Item ModPersistentData\mod\* "$mods\mod-persistent-data" -Recurse -Force
```

Start the game with `TorpediaML.exe`, and enable the mods as explained in [Install](#install).

### If something goes wrong

| What you see | What to do |
|---|---|
| `dotnet` is not recognized | Install the .NET 10 **SDK**, then open a new PowerShell window. |
| The SDK does not support .NET 10.0 | Your SDK is too old. Install version 10 or a newer one. |
| Many errors, such as `Torpedia` could not be found | The `refs` folder is empty or in the wrong place. It must be beside the `LargeSonar` folder. Do step 3 again. |
| A window of TorpediaML says that `Torpedia.exe` was not found | The `TorpediaML` folder must be next to the game's `Torpedia` folder. |
| The copy of step 5 is refused | The game is still running. Close it. |
| The mod worked, and no longer does after an update of the game | Do steps 3 to 5 again. If it still fails, the mod needs a new version. |
