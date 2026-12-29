# Mod Persistent Data

Handles mod persistent data by adding a `<mod-id>-data.xml` to the save file. If said mod is removed, disabled or crashed, the XML data file will be safely ignored, and kept until the mod comes back.

It does nothing by itself : install it when another mod asks for it.

- **Version :** 1.1.0 ([changelog](CHANGELOG.md)), tested with Torpedia 0.1.6091.
- **Requires :** TorpediaML 0.6.0 or later. Without it, the game turns the mod off and shows a message.

## Install

1. Put the mod in `Documents\My Games\Torpedia\Mods\mod-persistent-data`, with `mod.toml` directly in that folder.
2. Start the game with `TorpediaML.exe`.
3. Enable **Mod Persistent Data** in the game's mod list, above the mods that need it.

Each mod gets a small file of its own in your saves, `<mod-id>-data.xml`. The game ignores these files when the mods are not there, so your saves still load without them.

### If a mod is missing

When a mod is removed, disabled, or turned off by the game after an error, its file is kept as it is, and copied to each new save. When the mod comes back, it finds its data again, however many times you have saved in between.

The data is also kept when you go back to an older version of a mod, and when a new version fails to read it. You find it again with a version that can.

**This only works while Mod Persistent Data itself is enabled.** If you save without it, or without TorpediaML, the data of all your mods is gone from that save. Your older saves still have it.

## For modders

To keep the data of your own mod in the saves, see the [guide for modders](MODDING.md).

To look at what the mods have in a save, turn on **Debug: show the data of the mods in the Load Game screen**, in **Settings** > **Mod settings** > **Mod Persistent Data**, and press **Apply**. See [Look at your data in the game](MODDING.md#look-at-your-data-in-the-game).

## Build it yourself

You only need this if you do not want to use the ready-made mod, or if you want to change its code. It takes a few minutes, and works on Windows.

### 1. What you need

- **Torpedia and [TorpediaML](https://github.com/TorpediaML/TorpediaML),** installed. Start the game once with `TorpediaML.exe` to check that both work.
- **The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).** Take the SDK, not the Runtime. A newer one works too. To check it, open PowerShell and type `dotnet --version` : the answer must start with `10.`, or a higher number.

### 2. Get the source code

On the [main page of this repository](https://github.com/PanzerKadaver/Torpedia-Modding), choose **Code**, then **Download ZIP**, and unzip it where you like, such as in your Documents.

Open the unzipped folder, the one that holds the `ModPersistentData` folder. Hold Shift, right-click in an empty place, and choose **Open PowerShell window here** or **Open in Terminal**. Type all the commands below in this window.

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
dotnet build -c Release ModPersistentData
```

It must end with **Build succeeded** and 0 errors, in the language of your PC. The mod is now ready in `ModPersistentData\mod`, with its code in `Code\ModPersistentData.dll`.

### 5. Install it

Close the game first. Then copy the mod to your Mods folder :

```powershell
$to = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Torpedia\Mods\mod-persistent-data'
New-Item -ItemType Directory -Force $to
Copy-Item ModPersistentData\mod\* $to -Recurse -Force
```

Start the game with `TorpediaML.exe`, and enable the mod as explained in [Install](#install).

### If something goes wrong

| What you see | What to do |
|---|---|
| `dotnet` is not recognized | Install the .NET 10 **SDK**, then open a new PowerShell window. |
| The SDK does not support .NET 10.0 | Your SDK is too old. Install version 10 or a newer one. |
| Many errors, such as `Torpedia` could not be found | The `refs` folder is empty or in the wrong place. It must be beside the `ModPersistentData` folder. Do step 3 again. |
| A window of TorpediaML says that `Torpedia.exe` was not found | The `TorpediaML` folder must be next to the game's `Torpedia` folder. |
| The copy of step 5 is refused | The game is still running. Close it. |
| The mod worked, and no longer does after an update of the game | Do steps 3 to 5 again. If it still fails, the mod needs a new version. |
