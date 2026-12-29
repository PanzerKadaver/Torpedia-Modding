# Mod Persistent Data: guide for modders

How to keep the data of your mod in each saved game, and how to change it from one version of your mod to the next. To install the mod, see the [README](README.md).

- [Keep your fields](#keep-your-fields)
- [Change your fields in a new version](#change-your-fields-in-a-new-version)
- [Split or merge fields](#split-or-merge-fields)
- [Raise the version each time](#raise-the-version-each-time)
- [Advanced upgrade case: an object](#advanced-upgrade-case-an-object)
- [Remember one of the game's objects](#remember-one-of-the-games-objects)
- [Change the id of your mod](#change-the-id-of-your-mod)
- [When your mod is not there](#when-your-mod-is-not-there)
- [When an upgrade fails](#when-an-upgrade-fails)
- [When the player goes back to an older version](#when-the-player-goes-back-to-an-older-version)
- [How much you can keep](#how-much-you-can-keep)
- [Good to know](#good-to-know)
- [Use cases](#use-cases)

## Keep your fields

1. In your `mod.toml`, ask for this mod. The game then checks that it is there, enabled, and above yours:

   ```toml
   requires = ["mod-persistent-data >= 1.0.0"]
   ```

2. In your project, reference `ModPersistentData.dll`. `Private="false"` keeps it out of your mod: the player's own copy is used.

   ```xml
   <Reference Include="ModPersistentData" HintPath="refs\ModPersistentData.dll" Private="false" />
   ```

3. In `OnLoad`, declare each field: its name, how to read it from your mod, how to give it back, and its first value.

   ```csharp
   using ModPersistentData;
   using TorpediaML;

   public sealed class MyMod : ITorpediaMod
   {
       private static float _speed;

       public void OnLoad(ModContext context)
       {
           PersistentData.For(context)
               .Field("Speed", () => _speed, value => _speed = value, 1f);
       }
   }
   ```

The save then holds `my-mod-data.xml`, with the version from your `mod.toml`:

```xml
<ModData Version="1.0.1">
  <Speed>2.5</Speed>
</ModData>
```

A field can be a text, a number, a `bool`, an `enum`, a `Guid`, a `DateTime`, a class of your own, or a list of these. See [Advanced upgrade case: an object](#advanced-upgrade-case-an-object) for a class.

## Change your fields in a new version

| You want to | Do this |
|---|---|
| Add a field | Declare it. It has its first value in older saves. |
| Remove a field | Stop declaring it. It is ignored, and gone at the next save. |
| Rename a field | Declare it with its new name, and rename it in an `Upgrade`. |
| Change its type or its unit | Convert it in an `Upgrade`, with `Get` and `Set`. |
| Split a field, or merge two | Read the old ones with `Get`, write the new ones with `Set`. See [Split or merge fields](#split-or-merge-fields). |
| Rename a choice of an `enum` | Change its text in an `Upgrade`. See [Rename a choice of an enum](#rename-a-choice-of-an-enum). |
| Put it inside an object | Move it in an `Upgrade`, with `MoveInto`. See [Put the object inside another one](#put-the-object-inside-another-one). |
| Change the id of your mod | Give the former one with `FormerId`. See [Change the id of your mod](#change-the-id-of-your-mod). |

In the examples below, the lines in comments are those of the version before. They are only there to show what changed: you do not have to keep them.

For example, version 1.0.1 had the fields `Fuel`, `Crew` and `Speed`.

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    private static int _fuel;
    private static int _crew;
    private static float _speed;

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            .Field("Fuel", () => _fuel, value => _fuel = value, 100)
            .Field("Crew", () => _crew, value => _crew = value, 4)
            .Field("Speed", () => _speed, value => _speed = value, 1f);
    }
}
```

Version 1.2.0 drops the first two, renames the third, and adds `Name`:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    // private static int _fuel;
    // private static int _crew;
    // private static float _speed;
    private static float _velocity;
    private static string _name = "";

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            // .Field("Fuel", () => _fuel, value => _fuel = value, 100)
            // .Field("Crew", () => _crew, value => _crew = value, 4)
            // .Field("Speed", () => _speed, value => _speed = value, 1f)
            .Field("Velocity", () => _velocity, value => _velocity = value, 1f)
            .Field("Name", () => _name, value => _name = value, "Nautilus")
            .Upgrade("1.2.0", saved => saved
                .Remove("Fuel")
                .Remove("Crew")
                .Rename("Speed", "Velocity"));
    }
}
```

Then version 2.0.0 keeps the velocity in knots instead of metres per second. The field gets a new name, as its meaning changes, and a new upgrade converts the older saves. The first upgrade stays as it is:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    // private static float _velocity;
    private static float _knots;
    private static string _name = "";

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            // .Field("Velocity", () => _velocity, value => _velocity = value, 1f)
            .Field("Knots", () => _knots, value => _knots = value, 1.944f)
            .Field("Name", () => _name, value => _name = value, "Nautilus")
            .Upgrade("1.2.0", saved => saved
                .Remove("Fuel")
                .Remove("Crew")
                .Rename("Speed", "Velocity"))
            .Upgrade("2.0.0", saved => saved
                .Set("Knots", saved.Get("Velocity", 1f) * 1.944f)
                .Remove("Velocity"));
    }
}
```

A save goes through every upgrade newer than the version that made it, from the oldest to the newest. A save from 1.0.1 goes through both, a save from 1.2.0 through the second only. So keep all your upgrades: a player may come back with a save from any version.

## Split or merge fields

Version 1.1.0 splits `Captain`, such as "Ada Byron", into a first and a last name. It also merges `Hours` and `Minutes` into one number of minutes:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    // private static string _captain = "";
    // private static int _hours;
    // private static int _minutes;
    private static string _firstName = "";
    private static string _lastName = "";
    private static int _totalMinutes;

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            // .Field("Captain", () => _captain, value => _captain = value, "Ada Byron")
            // .Field("Hours", () => _hours, value => _hours = value, 0)
            // .Field("Minutes", () => _minutes, value => _minutes = value, 0)
            .Field("FirstName", () => _firstName, value => _firstName = value, "Ada")
            .Field("LastName", () => _lastName, value => _lastName = value, "Byron")
            .Field("TotalMinutes", () => _totalMinutes, value => _totalMinutes = value, 0)
            .Upgrade("1.1.0", saved =>
            {
                if (saved.Has("Captain"))
                {
                    string[] names = saved.Get("Captain", "").Split(' ', 2);
                    saved.Set("FirstName", names[0])
                        .Set("LastName", names.Length > 1 ? names[1] : "")
                        .Remove("Captain");
                }
                saved.Set("TotalMinutes", saved.Get("Hours", 0) * 60 + saved.Get("Minutes", 0))
                    .Remove("Hours")
                    .Remove("Minutes");
            });
    }
}
```

- **Think of every value that a player may have,** here a captain with a single name.
- **Use `Has` when a missing field must not become an empty one.** Here, a save without a captain gets the first values, and not two empty names.

## Raise the version each time

**An upgrade only runs on a save from an older version.** If you change your fields and leave the same version in `mod.toml`, your own saves already have this version: the upgrade does not run on them. A renamed field then looks lost.

This happens mostly while you work on your mod. So:

1. Raise the version in `mod.toml` before you change your fields, even for a test. You can use as many numbers as you like: 1.2.1, 1.2.2, 1.2.3.
2. Give your upgrade that same version.
3. Never change an upgrade that players already have, except to repair one that fails. Add a new one instead: the saves that went through the old one do not go through it again.
4. Keep a save from each version that you publish, and load them all before you publish the next one.

## Advanced upgrade case: an object

A field can hold an object of a class of your own. The class must be `public`, with a constructor without parameters. Its public fields and properties are kept.

In version 1.0.0, `my-mod` has a probe, with its depth in feet:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class Probe
{
    public string Name = "Probe";
    public float Depth;
    public string Color = "Grey";
}

public sealed class MyMod : ITorpediaMod
{
    private static Probe _probe = new();

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            .Field("Probe", () => _probe, value => _probe = value, new Probe());
    }
}
```

The save then holds:

```xml
<ModData Version="1.0.0">
  <Probe>
    <Name>Echo</Name>
    <Depth>100</Depth>
    <Color>Red</Color>
  </Probe>
</ModData>
```

In version 1.1.0, the depth is in metres and has a clearer name, the color is gone, and the probe has a battery. `Inside` changes what is inside the object, with the same functions as for the fields of the mod:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class Probe
{
    public string Name = "Probe";
    // public float Depth;
    // public string Color = "Grey";
    public float MaxDepth;
    public int Battery = 100;
}

public sealed class MyMod : ITorpediaMod
{
    private static Probe _probe = new();

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            .Field("Probe", () => _probe, value => _probe = value, new Probe())
            .Upgrade("1.1.0", saved => saved
                .Inside("Probe", probe => probe
                    .Set("MaxDepth", probe.Get("Depth", 0f) * 0.3048f)
                    .Remove("Depth")
                    .Remove("Color")));
    }
}
```

The probe of an older save becomes:

```xml
<ModData Version="1.1.0">
  <Probe>
    <Name>Echo</Name>
    <MaxDepth>30.48</MaxDepth>
    <Battery>100</Battery>
  </Probe>
</ModData>
```

`Battery` needs no upgrade: what the save does not have keeps the value that the class gives it.

### Rename the object

In version 1.2.0, `Probe` becomes `MyNewProbe`: both the class and the field. `Rename` moves the field with all that it holds, so the player keeps the probe as it was:

```csharp
using ModPersistentData;
using TorpediaML;

// public sealed class Probe
public sealed class MyNewProbe
{
    public string Name = "Probe";
    public float MaxDepth;
    public int Battery = 100;
}

public sealed class MyMod : ITorpediaMod
{
    // private static Probe _probe = new();
    private static MyNewProbe _probe = new();

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            // .Field("Probe", () => _probe, value => _probe = value, new Probe())
            .Field("MyNewProbe", () => _probe, value => _probe = value, new MyNewProbe())
            .Upgrade("1.1.0", saved => saved
                .Inside("Probe", probe => probe
                    .Set("MaxDepth", probe.Get("Depth", 0f) * 0.3048f)
                    .Remove("Depth")
                    .Remove("Color")))
            .Upgrade("1.2.0", saved => saved
                .Rename("Probe", "MyNewProbe"));
    }
}
```

The upgrade to 1.1.0 still says `Probe`, and must stay so: it runs before the field is renamed.

Only the name of the field is in the save. If you rename the class alone, you need no upgrade, except for a class used in a list.

### Put the object inside another one

In version 1.3.0, the probe belongs to a `ProbeLauncher`, which also has a number of tubes. `MoveInto` makes the launcher in the save, and moves the probe into it with all that it holds:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyNewProbe
{
    public string Name = "Probe";
    public float MaxDepth;
    public int Battery = 100;
}

public sealed class ProbeLauncher
{
    public MyNewProbe MyNewProbe = new();
    public int Tubes = 2;
}

public sealed class MyMod : ITorpediaMod
{
    // private static MyNewProbe _probe = new();
    private static ProbeLauncher _launcher = new();

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            // .Field("MyNewProbe", () => _probe, value => _probe = value, new MyNewProbe())
            .Field("ProbeLauncher", () => _launcher, value => _launcher = value, new ProbeLauncher())
            .Upgrade("1.1.0", saved => saved
                .Inside("Probe", probe => probe
                    .Set("MaxDepth", probe.Get("Depth", 0f) * 0.3048f)
                    .Remove("Depth")
                    .Remove("Color")))
            .Upgrade("1.2.0", saved => saved
                .Rename("Probe", "MyNewProbe"))
            .Upgrade("1.3.0", saved => saved
                .MoveInto("MyNewProbe", "ProbeLauncher"));
    }
}
```

A save from any of the older versions then becomes:

```xml
<ModData Version="1.3.0">
  <ProbeLauncher>
    <MyNewProbe>
      <Name>Echo</Name>
      <MaxDepth>30.48</MaxDepth>
      <Battery>100</Battery>
    </MyNewProbe>
    <Tubes>2</Tubes>
  </ProbeLauncher>
</ModData>
```

The field in `ProbeLauncher` must have the name that the probe had in the save, here `MyNewProbe`. To give it another one, rename it once it is inside:

```csharp
.Upgrade("1.3.0", saved => saved
    .MoveInto("MyNewProbe", "ProbeLauncher")
    .Inside("ProbeLauncher", launcher => launcher
        .Rename("MyNewProbe", "Probe")))
```

`MoveOut("ProbeLauncher", "MyNewProbe")` does the reverse, if the launcher goes away one day.

### Rename a choice of an enum

The save has the name of the choice. If you rename `Turbo` to `Fast` in your `enum`, the older saves still say `Turbo`, and that value alone goes back to its first one. To keep it, read it as a text and change it:

```csharp
.Upgrade("1.4.0", saved => saved
    .Inside("Probe", probe =>
    {
        if (probe.Get("Mode", "") == "Turbo")
        {
            probe.Set("Mode", "Fast");
        }
    }))
```

For a field that is not in an object, do the same with `saved` instead of `probe`. Adding a choice, or changing their order, needs nothing.

### Lists, and what to avoid

For a list of objects, such as a `List<Probe>`, use `Each` instead of `Inside`. It runs once for each object of the list:

```csharp
.Upgrade("1.1.0", saved => saved
    .Each("Probes", probe => probe
        .Rename("Depth", "MaxDepth")))
```

- **Use a class made for the save,** with only the data to keep. Never keep one of the game's objects, such as a `Thing` or a `Submarine`: keep its `ReferenceId`. See [Remember one of the game's objects](#remember-one-of-the-games-objects).
- **You get a new object** each time a save is loaded or a new game starts. Do not hold on to the old one elsewhere in your mod.
- **In a list, each object is named after its class.** If you rename the class, put `[XmlType("OldName")]` on it, or the older saves lose the list.
- **A dictionary cannot be kept.** Keep a list of objects with a key and a value instead.

## Remember one of the game's objects

A field cannot hold an object of the game, such as a device or a submarine, but it can hold its `ReferenceId`. The game keeps this number in the save, and gives it back to the same object.

The fields are given back before the objects of the save exist. `WhenReady` tells you when they do:

```csharp
using ModPersistentData;
using Torpedia;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    private static long _markedId;
    private static Device? _marked;

    public void OnLoad(ModContext context)
    {
        PersistentData.For(context)
            .Field("Marked", () => _marked is { IsDestroying: false } ? _marked.ReferenceId : 0L, id => _markedId = id, 0L)
            .WhenReady(() => _marked = Thing.Find<Device>(_markedId));
    }
}
```

`WhenReady` runs once a save is loaded to the end, and at the start of a new game. It does not run when the player only travels to another place.

- **Never look for an object earlier,** such as when a field is given back. When the player loads a save from a game, the objects of the game being left are still there, with the same numbers: you would find an old one, about to disappear.
- **Always give your variable a new value there,** even when there is nothing to find. Otherwise it still holds an object of the game played before.
- **`Thing.Find` gives `null`** when the object is gone. It may have been destroyed while your mod was not there.
- **Only the current place is loaded.** An object left in another place is not found.

## Change the id of your mod

Your data is in a file named after your mod's id. If the id changes, say which one it was:

```csharp
using ModPersistentData;
using TorpediaML;

public sealed class MyMod : ITorpediaMod
{
    private static int _gold;

    public void OnLoad(ModContext context)
    {
        // The id was "my-mod" up to version 1.3.0. It is "my-better-mod" since version 1.4.0.
        PersistentData.For(context)
            .Field("Gold", () => _gold, value => _gold = value, 0)
            .FormerId("my-mod", lastVersion: "1.3.0");
    }
}
```

A save that has no `my-better-mod-data.xml` gives the data of `my-mod-data.xml`. Your upgrades run as usual. The next save has a file with the new id, and the old one is gone from it. The older saves are not changed.

The old file stays in two cases: when an upgrade fails, until the data has moved, and when the former mod is still installed and enabled, as the file is then its own.

**Your version numbers must go on from the former ones.** They tell which upgrades a save needs, so they can never go back. Here, `my-better-mod` starts at 1.4.0, or any version above 1.3.0.

If your version is not higher than `lastVersion`, your mod is turned off when the game starts. The game says so in its "Mods Failed to Load" window and in its list of mods, and there is a warning in `TorpediaML.log`:

```
my-better-mod is turned off: its version 1.0.0 must be higher than 1.3.0, the last one it had as "my-mod"
```

Give the real last version. If a save turns out to come from a version as high as your mod's, or higher, its data is not read: it stays in the save as it is, with a warning in the log.

If the id has changed more than once, call `FormerId` for each one, the latest first.

## When your mod is not there

The player may save without your mod: it is removed, disabled, or the game turned it off after an error. You have nothing to do. Your file is copied to each new save, and your fields get their values back when the mod returns. If it returns in a newer version, your upgrades run as usual.

- **Declare your data at the end of `OnLoad`,** after your patches. If something fails before, your data has not been declared yet, and is kept as it is.
- **The game went on without you.** An object of the game that you kept by its `ReferenceId` may be gone: check that it still exists.

## When an upgrade fails

If one of your upgrades throws, half of it could mix two versions. So nothing of it is used:

1. All the fields of your mod have their first values for this session, and the error is in `TorpediaML.log`.
2. The save keeps the data of the older version as it was, however many times the player saves.
3. Fix the upgrade in a new version of your mod, such as 1.2.1. The save then goes through it as usual, and the player finds everything again.

Until then, what the player changes in your mod is **not** saved for this game: writing it would destroy the older data. So test your upgrades with a save from each older version.

## When the player goes back to an older version

The older version reads the fields that it knows, and saves its own. The fields that it does not know are kept beside them, under `ModData.Newer`:

```xml
<ModData Version="2.0.0">
  <Gold>60</Gold>
  <ModData.Newer Version="3.0.0">
    <Gold>50</Gold>
    <Name>Argo</Name>
  </ModData.Newer>
</ModData>
```

When the player updates your mod again, both are put together. What the older version has saved comes first, here `Gold` at 60, and the rest comes from the newer one, here `Name`. Each part goes through the upgrades that it needs.

The older version reads a field by its name only. If a newer version gives the same name another meaning, such as metres instead of feet, the older one takes it wrongly. **Give a field a new name when its meaning changes,** as `Velocity` and `Knots` in the example above.

## Look at your data in the game

Mod Persistent Data 1.1.0 and later can show what each mod has in a save. It is off by default.

1. Open **Settings** > **Mod settings**, choose **Mod Persistent Data**, tick **Debug: show the data of the mods in the Load Game screen**, and press **Apply**.

   ![The Mod settings tab of the game, on Mod Persistent Data, with its debug setting ticked](images/debug-setting.png)

2. Open **Load Game**, and choose a save.

Under the picture of the save, **Mod data** has one line per mod with data in it, named by the id of the mod. Open it to see its XML. You can select the text and copy it, but not change it.

![The Mod data part of the Load Game screen: three mods, two of them open on their XML](images/mod-data.png)

It shows the save as it is on the disk : save your game first to see your last values. The data of the mods that are not there is shown too. For a file larger than 64 KB, only the start is shown.

## How much you can keep

| Size of your data | What happens |
|---|---|
| Up to 1 MB | Nothing special. |
| 1 to 64 MB | It is saved, with a warning in `TorpediaML.log`: each save takes longer. |
| Above 64 MB | It is refused, and the log says so. |

When your data is refused, or cannot be written for another reason, the save keeps the last data of your mod that was accepted. The game itself is saved as usual.

## Good to know

- **Fields are given back before the world is loaded.** Only store the value: the world of the save does not exist yet, and the one being left may still be there. Use `WhenReady` for the rest.
- **They also get their first value** in a new game, and when the save has nothing for them. You do not have to reset them yourself.
- **A value that cannot be read** goes back to its first value, alone: the other fields are not affected, nor the rest of the object or of the list it is in. The log names it, such as `Probe/Mode`.
- **A field that fails when the game saves** keeps the last value that the save had. The other fields are saved as usual.
- **Mistakes in your declarations** throw in `OnLoad`: a field declared twice, or an upgrade to a version later than your mod's.
- **Errors go to `TorpediaML.log`.** They never stop the game from saving or loading, and never affect other mods.

## Use cases

Real mods that use Mod Persistent Data, to see how it looks in practice.

### Large Sonar: one field

[Large Sonar](../LargeSonar/README.md) makes the sonar dial larger, and the player chooses its size with three buttons. The size is kept in each saved game, with a single field in the `OnLoad` of [LargeSonar.cs](../LargeSonar/LargeSonar.cs#L14-L22):

```csharp
PersistentData.For(context).Field("Dial", () => SonarSize.Scale, scale => SonarSize.Scale = SonarSize.Nearest(scale), SonarSize.First);
```

- **`"Dial"`** is the name of the field in the save.
- **`() => SonarSize.Scale`** gives the size that the player has chosen, each time the game saves.
- **`scale => SonarSize.Scale = SonarSize.Nearest(scale)`** takes it back when a save is loaded. `Nearest` picks the closest size that has a button: a save from an older version may hold a size that is no longer offered.
- **`SonarSize.First`** is the size in a new game, x2.

The save then holds `large-sonar-data.xml`:

```xml
<ModData Version="1.4.0">
  <Dial>1.5</Dial>
</ModData>
```

The buttons only change `SonarSize.Scale`. They do not have to save anything: the field does it when the game saves. The mod's [mod.toml](../LargeSonar/mod/mod.toml) asks for Mod Persistent Data with `requires`.
