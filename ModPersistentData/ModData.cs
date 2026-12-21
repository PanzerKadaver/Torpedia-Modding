using System.Xml.Linq;
using Torpedia;

namespace ModPersistentData;

/// <summary>
/// The fields that a mod keeps in each saved game, and how to bring the ones of an older version of the mod up to date.
/// Everything here runs on the game's main thread.
/// </summary>
public sealed class ModData
{
    internal const string Root = "ModData";

    // What a version of the mod newer than this one had saved, kept in the file beside the fields. No field can have this name.
    internal const string Newer = Root + ".Newer";

    // On the root, the id that the mod had when it wrote this data, if it is not the one it has now.
    internal const string From = "From";

    private sealed record Kept(string Name, Func<XElement?> Write, Action<XElement> Read, Action Reset, Func<XElement?> First)
    {
        /// <summary>What the save being played has for this field, for when the mod cannot give a new value.</summary>
        public XElement? Last { get; set; }
    }

    private readonly List<Kept> _fields = [];

    private readonly SortedList<VersionInfo, Action<SavedFields>> _upgrades = [];

    private readonly List<string> _formerIds = [];

    private readonly List<Action> _whenReady = [];

    // The data of this save that an upgrade could not bring up to date. It is written again as it is, for a version that can.
    private XElement? _untouched;

    private XElement? _newer;

    // The fields that this save did not have.
    private readonly HashSet<string> _missing = [];

    private readonly Action _stop;

    /// <param name="stop">Takes the mod's patches out of the game.</param>
    internal ModData(string modId, VersionInfo version, Action stop) => (ModId, Version, _stop) = (modId, version, stop);

    internal string ModId { get; }

    /// <summary>The version in the mod's mod.toml. It is written with the fields.</summary>
    private VersionInfo Version { get; }

    /// <summary>
    /// Declares a field. To add one in a new version of the mod, declare it: it has its first value in older saves. To remove one, stop
    /// declaring it: it is no longer read, and it is gone at the next save.
    /// </summary>
    /// <typeparam name="T">
    /// A text, a number, a bool, an enum, a Guid, a date, a public class of your own, a list of these, or an XElement. A class needs a
    /// constructor without parameters; its public fields and properties are kept. Never one of the game's objects.
    /// </typeparam>
    /// <param name="name">The name in the file. Do not change it without a <see cref="SavedFields.Rename"/> in an <see cref="Upgrade"/>.</param>
    /// <param name="get">Gives the value to keep when the game saves. Null keeps nothing.</param>
    /// <param name="set">
    /// Takes the value back just before the game loads the save. Its world does not exist yet, and the one being left may still be there.
    /// It also gets <paramref name="first"/>, in a new game and whenever the save has no such field or one that cannot be read.
    /// </param>
    /// <param name="first">The value in a new game.</param>
    public ModData Field<T>(string name, Func<T> get, Action<T> set, T first)
    {
        Values.CheckName(name);
        Values.CheckType(typeof(T));
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        if (_fields.Any(field => field.Name == name))
        {
            throw new InvalidOperationException($"{ModId}: the field \"{name}\" is declared twice");
        }
        // The mod may go on changing the object that it gave.
        T start = Values.Copy(first);
        void Lost(string what, string why) => PersistentData.Warn($"{ModId}: \"{what}\" in this save cannot be used, it has its first value: {why}");
        _fields.Add(new Kept(
            name,
            Write: () => Values.Write(name, get()),
            Read: saved => set(Values.Read<T>(saved, Lost)),
            Reset: () => set(Values.Copy(start)),
            First: () => Values.Write(name, start)));
        return this;
    }

    /// <summary>
    /// What to change in the fields saved by a version of the mod older than <paramref name="version"/>, before they are read. A save
    /// goes through each upgrade that is newer than it, from the oldest to the newest, so each one only knows the version before it.
    /// Keep them all: a player may come back with a save from any version.
    /// </summary>
    /// <param name="version">The first version of the mod with the new fields, such as "1.2.0". Not later than the mod's own.</param>
    /// <param name="change">Renames, removes, adds or converts fields.</param>
    public ModData Upgrade(string version, Action<SavedFields> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        VersionInfo to = Versions.Parse(version);
        if (to.CompareTo(Version) > 0)
        {
            throw new InvalidOperationException($"{ModId}: an upgrade to {Versions.Text(to)}, but the mod is at {Versions.Text(Version)}: it would never run");
        }
        if (!_upgrades.TryAdd(to, change))
        {
            throw new InvalidOperationException($"{ModId}: two upgrades to {Versions.Text(to)}");
        }
        return this;
    }

    /// <summary>
    /// An id that the mod had before. A save that has no data under the mod's id gives the data of this one. With several former ids, declare
    /// the latest first.
    /// </summary>
    /// <param name="id">The former id, as it was in mod.toml.</param>
    /// <param name="lastVersion">
    /// The last version that the mod had with this id. The versions must go on from there: they tell which upgrades a save needs. When the
    /// mod's own is not higher, the mod is turned off, and the log and the game's list of mods say why.
    /// </param>
    /// <exception cref="InvalidOperationException">The mod's version is not higher, or the id is its own or declared twice.</exception>
    public ModData FormerId(string id, string lastVersion)
    {
        if (string.IsNullOrEmpty(id) || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            throw new ArgumentException($"\"{id}\" is not a mod id");
        }
        if (id == ModId || _formerIds.Contains(id))
        {
            throw new InvalidOperationException($"{ModId}: the former id \"{id}\" is {(id == ModId ? "the one it has now" : "declared twice")}");
        }
        VersionInfo last = Versions.Parse(lastVersion);
        if (Version.CompareTo(last) <= 0)
        {
            string reason = $"its version {Versions.Text(Version)} must be higher than {Versions.Text(last)}, the last one it had as \"{id}\"";
            PersistentData.TurnOff(this, reason);
            _stop();
            // Nothing more of OnLoad runs.
            throw new InvalidOperationException($"{ModId}: {reason}");
        }
        _formerIds.Add(id);
        return this;
    }

    /// <summary>
    /// What to do once the game can be played: after the loading of a save, and at the start of a new game. The world is there, with all its
    /// objects, and the fields have their values: this is where to find an object again from the ReferenceId that a field kept, with
    /// Thing.Find. It runs once for each game, also when the save has nothing for the mod, and not when the player only goes to another place.
    /// </summary>
    public ModData WhenReady(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _whenReady.Add(action);
        return this;
    }

    internal void Ready()
    {
        foreach (Action action in _whenReady.ToArray())
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                PersistentData.Warn($"{ModId}: something failed once the game was loaded: {e}");
            }
        }
    }

    internal IReadOnlyList<string> FormerIds => _formerIds;

    /// <summary>Whether the save had data for the mod, and the mod could take it.</summary>
    internal bool HasTaken { get; private set; }

    // How to call the data in the log: its version, and the id it comes from.
    private static bool TryVersion(XElement data, out VersionInfo version, out string called)
    {
        bool readable = Versions.TryParse((string?)data.Attribute("Version"), out version);
        called = (string?)data.Attribute(From) is { } id ? $"{id} {Versions.Text(version)}" : Versions.Text(version);
        return readable;
    }

    internal XElement Write()
    {
        if (_untouched is not null)
        {
            return _untouched;
        }
        XElement data = new(Root, new XAttribute("Version", Versions.Text(Version)));
        foreach (Kept field in _fields.ToArray())
        {
            // The other fields are kept even when one fails, and that one keeps what it had.
            try
            {
                XElement? value = field.Write();
                // A text with a character that XML forbids fails here, and not when the whole file is written.
                _ = value?.ToString();
                // Not one that the newer version may have under another name, and that nobody has changed since: its upgrades would
                // take this first value for the player's.
                if (_newer is null || !_missing.Contains(field.Name) || !XNode.DeepEquals(value, field.First()))
                {
                    data.Add(value);
                    field.Last = value;
                }
            }
            catch (Exception e)
            {
                data.Add(field.Last);
                PersistentData.Warn($"{ModId}: \"{field.Name}\" could not be saved, {(field.Last is null ? "this save does not have it" : "this save keeps its last value")}: {e}");
            }
        }
        if (_newer is not null)
        {
            data.Add(new XElement(_newer) { Name = Newer });
        }
        return data;
    }

    internal void Read(XElement? data)
    {
        (_untouched, _newer) = (null, null);
        _missing.Clear();
        SavedFields? saved = data is null ? null : UpToDate(data);
        HasTaken = saved is not null;
        // Copies of the lists here and below: what the mod does with its values may declare something more.
        foreach (Kept field in _fields.ToArray())
        {
            field.Last = null;
            if (saved?.Find(field.Name) is { } value)
            {
                try
                {
                    field.Read(value);
                    field.Last = value;
                    continue;
                }
                catch (Exception e)
                {
                    PersistentData.Warn($"{ModId}: \"{field.Name}\" in this save cannot be used, it has its first value: {e.GetBaseException().Message}");
                }
            }
            else
            {
                _missing.Add(field.Name);
            }
            try
            {
                field.Reset();
            }
            catch (Exception e)
            {
                PersistentData.Warn($"{ModId}: \"{field.Name}\" could not go back to its first value: {e}");
            }
        }
    }

    // Null when the fields cannot be trusted: half of an upgrade would mix the meanings of two versions.
    private SavedFields? UpToDate(XElement data)
    {
        if (!TryVersion(data, out VersionInfo from, out string called))
        {
            PersistentData.Warn($"{ModId}: its data in this save has no version, it starts from its first values");
            return null;
        }
        if (data.Attribute(From) is not null && from.CompareTo(Version) >= 0)
        {
            // FormerId was given an earlier last version than the one that made this save.
            PersistentData.Warn($"{ModId}: this save comes from {called}, but the mod is at {Versions.Text(Version)}: with a new id, its versions must go on from the former ones. It starts from its first values, and this save keeps the data as it is");
            _untouched = data;
            return null;
        }
        if (from.CompareTo(Version) > 0)
        {
            PersistentData.Warn($"{ModId}: this save comes from version {called}, newer than {Versions.Text(Version)}: only the fields that this version knows are read, and the others are kept for the newer one");
            _newer = data;
            return new SavedFields(new XElement(data));
        }
        try
        {
            return Upgraded(data, from, called);
        }
        catch (Exception e)
        {
            PersistentData.Warn($"{ModId}: {e.Message} It starts from its first values, and this save keeps the data of {called} as it is until a version of the mod can read it: {e.InnerException}");
            (_untouched, _newer) = (data, null);
            return null;
        }
    }

    // Works on a copy: what cannot be upgraded must stay as it was.
    private SavedFields Upgraded(XElement data, VersionInfo from, string called)
    {
        XElement copy = new(data);
        XElement? newer = copy.Element(Newer);
        newer?.Remove();
        SavedFields fields = new(copy);
        foreach ((VersionInfo to, Action<SavedFields> change) in _upgrades)
        {
            if (to.CompareTo(from) <= 0)
            {
                continue;
            }
            try
            {
                change(fields);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"its data could not go from {called} to {Versions.Text(to)}.", e);
            }
        }
        if (newer is not null && TryVersion(newer, out VersionInfo later, out string laterCalled))
        {
            if (later.CompareTo(Version) > 0)
            {
                _newer = newer;
            }
            else
            {
                TakeBack(fields, newer, later, laterCalled);
            }
        }
        return fields;
    }

    // The mod is back at the newer version, or later: the older one has lived since, so what it wrote comes first.
    private void TakeBack(SavedFields fields, XElement newer, VersionInfo later, string called)
    {
        try
        {
            fields.Complete(Upgraded(newer, later, called));
        }
        catch (Exception e)
        {
            PersistentData.Warn($"{ModId}: {e.Message} These are the fields that version {called} had saved before an older one was used. This save keeps them until a version of the mod can read them: {e.InnerException}");
            _newer = newer;
        }
    }
}
