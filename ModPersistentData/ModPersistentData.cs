using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using HarmonyLib;
using ICSharpCode.SharpZipLib.Zip;
using Tomlet;
using Torpedia;
using Torpedia.App;
using Torpedia.ModSystem;
using TorpediaML;

namespace ModPersistentData;

public sealed class ModPersistentDataMod : ITorpediaMod
{
    public void OnLoad(ModContext context)
    {
        PersistentData.Warn = context.LogWarning;
        context.Harmony.PatchAll(typeof(ModPersistentDataMod).Assembly);
        SavedDataView.Install(context);
        context.Log("mods can keep data in saved games");
        // Last: if a patch above fails, the game turns the mod off as well.
        context.RegisterDefTag(nameof(ModPersistentDataNeedsTorpediaML), typeof(ModPersistentDataNeedsTorpediaML));
    }
}

/// <summary>
/// Keeps the data of other mods in the saved games. A save is a zip archive in which the game finds each of its files by name.
/// Each mod gets a small file of its own there, [mod id]-data.xml, with the version of the mod that wrote it. The game without the
/// mods does not look at these files, so the save still loads there. The file of a mod that is not there, or that the game has turned
/// off, is kept as it is and written again at each save, until the mod comes back.
/// </summary>
public static class PersistentData
{
    // In bytes. Beyond the first, the maker of the mod is told: each save waits for it. Beyond the second, a file is neither written nor
    // read: the same for both, so that a mod can always read what it has written.
    private const int _large = 1 << 20;

    private const int _largest = 1 << 26;

    private const string _suffix = "-data.xml";

    // The mods that must not run, and why. The game turns them off itself: see Patches.OnRelations.
    internal static readonly Dictionary<string, string> TurnedOff = new(StringComparer.OrdinalIgnoreCase);

    private static readonly List<ModData> _mods = [];

    // The files of the save being played whose mods are not at work, as they were found.
    private static readonly List<(string Entry, byte[] Text)> _absent = [];

    // The last file of each mod in the game being played, for when it cannot give a new one.
    private static readonly Dictionary<string, byte[]> _last = [];

    private static readonly HashSet<string> _toldLarge = [];

    // What the mods gave when the game gathered its own data. The archive is written later, on another thread, while the game goes on.
    private static readonly ConditionalWeakTable<WorldData, List<(string Entry, byte[] Text)>> _gathered = [];

    internal static Action<string> Warn = _ => { };

    /// <summary>The data of a mod. Call it once, in OnLoad, then declare the fields.</summary>
    /// <exception cref="InvalidOperationException">The mod already has its data, or its mod.toml has no version.</exception>
    public static ModData For(ModContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_mods.Any(mod => mod.ModId == context.ModId))
        {
            throw new InvalidOperationException($"\"{context.ModId}\" already has its data");
        }
        string text = TomlParser.ParseFile(Path.Combine(context.ModDirectory, "mod.toml")).GetString("version");
        ModData data = new(context.ModId, Versions.Parse(text), () => context.Harmony.UnpatchAll(context.Harmony.Id));
        _mods.Add(data);
        return data;
    }

    internal static void TurnOff(ModData mod, string reason)
    {
        TurnedOff[mod.ModId] = reason;
        _mods.Remove(mod);
        Warn($"{mod.ModId} is turned off: {reason}");
    }

    internal static string EntryOf(string modId) => modId + _suffix;

    // The code of a mod is loaded before the game reads its data, and stays when the game then turns the mod off.
    private static IEnumerable<ModData> AtWork() =>
        _mods.Where(mod => GameBoot.ModFingerprints.Any(active => active.Id.Equals(mod.ModId, StringComparison.OrdinalIgnoreCase)));

    internal static void Gather(WorldData world)
    {
        List<(string, byte[])> all = [.. _absent];
        foreach (ModData mod in AtWork())
        {
            // An error of a mod must never cost the player the save.
            try
            {
                _last[mod.ModId] = Checked(mod, ToBytes(mod.Write()));
            }
            catch (Exception e)
            {
                Warn($"{mod.ModId}: its data could not be saved, {(_last.ContainsKey(mod.ModId) ? "this save keeps the last one that could" : "this save has none")}: {e}");
            }
            if (_last.TryGetValue(mod.ModId, out byte[]? text))
            {
                all.Add((EntryOf(mod.ModId), text));
            }
        }
        _gathered.AddOrUpdate(world, all);
    }

    private static byte[] Checked(ModData mod, byte[] text)
    {
        if (text.Length > _largest)
        {
            throw new InvalidDataException($"it has {text.Length >> 20} MB, and {_largest >> 20} MB is the most");
        }
        if (text.Length > _large && _toldLarge.Add(mod.ModId))
        {
            Warn(FormattableString.Invariant($"{mod.ModId}: it keeps {text.Length / (float)(1 << 20):0.0} MB, which slows down each save"));
        }
        return text;
    }

    // An error of the disk is the game's to report, as for its own files.
    internal static void WriteTo(ZipOutputStream zip, CompressedGameSave.CompressThread save)
    {
        if (save.WorldData is not { } world || !_gathered.TryGetValue(world, out var all))
        {
            return;
        }
        foreach ((string entry, byte[] text) in all)
        {
            zip.PutNextEntry(new ZipEntry(entry));
            zip.Write(text, 0, text.Length);
        }
    }

    internal static void Load(string path)
    {
        List<ModData> atWork = [.. AtWork()];
        Dictionary<string, XElement> found = [];
        _absent.Clear();
        _last.Clear();
        try
        {
            using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using ZipFile zip = new(file);
            KeepAbsent(zip, [.. atWork.Select(mod => EntryOf(mod.ModId))]);
            foreach (ModData mod in atWork)
            {
                string? former = null;
                ZipEntry? entry = zip.GetEntry(EntryOf(mod.ModId));
                if (entry is null)
                {
                    former = mod.FormerIds.FirstOrDefault(id => zip.GetEntry(EntryOf(id)) is not null);
                    if (former is null)
                    {
                        continue;
                    }
                    entry = zip.GetEntry(EntryOf(former));
                }
                try
                {
                    byte[] text = Bytes(zip, entry);
                    using XmlReader reader = XmlReader.Create(new MemoryStream(text));
                    XElement data = XElement.Load(reader, LoadOptions.PreserveWhitespace);
                    // The former mod may itself have kept, as it was, what it had from another id.
                    if (former is not null && data.Attribute(ModData.From) is null)
                    {
                        data.SetAttributeValue(ModData.From, former);
                    }
                    found[mod.ModId] = data;
                    _last[mod.ModId] = former is null ? text : ToBytes(data);
                }
                catch (Exception e)
                {
                    Warn($"{mod.ModId}: its data in this save cannot be read, it starts from its first values: {e.Message}");
                }
            }
        }
        catch (Exception e)
        {
            // The game opens the same file next, and tells the player what is wrong with it.
            Warn("the save cannot be opened: " + e.Message);
        }
        foreach (ModData mod in atWork)
        {
            mod.Read(found.GetValueOrDefault(mod.ModId));
        }
        // The file of a former id has done its work once the data is with the new one: it is not in the next save. Not when the former mod
        // is still at work, as its file is then not among these.
        _absent.RemoveAll(file =>
        {
            List<ModData> heirs = [.. atWork.Where(mod => mod.FormerIds.Any(id => EntryOf(id) == file.Entry))];
            return heirs.Count > 0 && heirs.All(mod => mod.HasTaken);
        });
    }

    private static void KeepAbsent(ZipFile zip, HashSet<string> known)
    {
        foreach (ZipEntry entry in zip)
        {
            if (!IsNamedAsOurs(entry) || known.Contains(entry.Name))
            {
                continue;
            }
            try
            {
                byte[] text = Bytes(zip, entry);
                // Not a file of the game that would one day have such a name: the game writes its own again.
                if (IsOurs(text))
                {
                    _absent.Add((entry.Name, text));
                }
            }
            catch (Exception e)
            {
                Warn($"{entry.Name}: its mod is not there, and it cannot be kept: {e.Message}");
            }
        }
    }

    /// <summary>The files of the mods in a save, whether these mods are there or not, by mod id. At most the first bytes of each.</summary>
    internal static List<SavedDataView.Page> Peek(string path, int most)
    {
        List<SavedDataView.Page> pages = [];
        try
        {
            using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using ZipFile zip = new(file);
            foreach (ZipEntry entry in zip)
            {
                if (!IsNamedAsOurs(entry))
                {
                    continue;
                }
                byte[] start = new byte[most];
                using Stream stream = zip.GetInputStream(entry);
                int length = stream.ReadAtLeast(start, most, throwOnEndOfStream: false);
                // One that cannot be read is shown too: it is what the modder is looking for.
                pages.Add(new SavedDataView.Page(entry.Name[..^_suffix.Length], start[..length], Math.Max(entry.Size, length)));
            }
        }
        catch (Exception e)
        {
            Warn("the data of the mods in this save cannot be shown: " + e.Message);
        }
        return [.. pages.OrderBy(page => page.ModId, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool IsNamedAsOurs(ZipEntry entry) => entry.IsFile && entry.Name.EndsWith(_suffix, StringComparison.Ordinal) && !entry.Name.Contains('/');

    private static byte[] Bytes(ZipFile zip, ZipEntry entry)
    {
        if (entry.Size is < 0 or > _largest)
        {
            throw new InvalidDataException($"it has {entry.Size} bytes, and {_largest} is the most");
        }
        byte[] text = new byte[entry.Size];
        using Stream stream = zip.GetInputStream(entry);
        stream.ReadExactly(text);
        return text;
    }

    private static bool IsOurs(byte[] text)
    {
        try
        {
            using XmlReader reader = XmlReader.Create(new MemoryStream(text));
            return reader.MoveToContent() == XmlNodeType.Element && reader.Name == ModData.Root;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    internal static void Ready()
    {
        // A copy: an action may load or start another game.
        foreach (ModData mod in AtWork().ToList())
        {
            mod.Ready();
        }
    }

    internal static void Forget()
    {
        _absent.Clear();
        _last.Clear();
        foreach (ModData mod in _mods)
        {
            mod.Read(null);
        }
    }

    private static byte[] ToBytes(XElement data)
    {
        using MemoryStream stream = new();
        // Entitize: a line break in a text comes back as it was.
        using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineHandling = NewLineHandling.Entitize, OmitXmlDeclaration = true }))
        {
            data.Save(writer);
        }
        return stream.ToArray();
    }
}

[HarmonyPatch]
internal static class Patches
{
    // The game checks what each mod requires, and turns off the ones with an error, with the reason in a window and in its list of mods.
    // It checks again without them: only the ones still there may be named.
    [HarmonyPatch(typeof(ModRelations), nameof(ModRelations.Check))]
    [HarmonyPostfix]
    public static void OnRelations(ModManifest active, DefLoadErrors errors)
    {
        foreach (ModEntry mod in active.Mods)
        {
            if (PersistentData.TurnedOff.TryGetValue(mod.Id, out string? reason))
            {
                errors.Add(mod.Id, DefLoadStage.Dependencies, reason);
            }
        }
    }

    [HarmonyPatch(typeof(GameSave), "SerializeData")]
    [HarmonyPostfix]
    public static void OnGathered(GameSave save)
    {
        if (save.WorldData is { } world)
        {
            PersistentData.Gather(world);
        }
    }

    [HarmonyPatch(typeof(CompressedGameSave.CompressThread), "WriteZip")]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> AddEntries(IEnumerable<CodeInstruction> code)
    {
        int found = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.operand is MethodInfo { Name: nameof(ZipOutputStream.Finish) } called && called.DeclaringType!.IsAssignableFrom(typeof(ZipOutputStream)))
            {
                found++;
                CodeInstruction again = new(OpCodes.Dup);
                again.MoveLabelsFrom(instruction);
                yield return again;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PersistentData), nameof(PersistentData.WriteTo)));
            }
            yield return instruction;
        }
        if (found != 1)
        {
            throw new InvalidOperationException($"{found} ends of the archive in CompressThread.WriteZip, 1 expected");
        }
    }

    // Only the loading of a game reads the world of a save.
    [HarmonyPatch(typeof(CompressedGameSave), nameof(CompressedGameSave.GetWorldData))]
    [HarmonyPrefix]
    public static void OnLoad(CompressedGameSave __instance) => PersistentData.Load(__instance.FilePath);

    // The game calls it when a save is loaded to the end: the objects are there, and what they were doing goes on. Not after a failure.
    [HarmonyPatch(typeof(LoadReport), nameof(LoadReport.Finish))]
    [HarmonyPostfix]
    public static void OnLoaded() => PersistentData.Ready();

    // The last step of a new game, before its first save. The scene behind the main menu starts a game too, but not this way.
    [HarmonyPatch(typeof(SaveTriggers), nameof(SaveTriggers.BeginNewGame))]
    [HarmonyPrefix]
    public static void OnNewGameReady() => PersistentData.Ready();

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.StartNewGame))]
    [HarmonyPrefix]
    public static void OnNewGame() => PersistentData.Forget();
}
