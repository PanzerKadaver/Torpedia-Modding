using System.Xml.Linq;

namespace ModPersistentData;

/// <summary>The fields of a save made by an older version of a mod, to bring up to date in <see cref="ModData.Upgrade"/>.</summary>
public sealed class SavedFields
{
    private readonly XElement _data;

    internal SavedFields(XElement data) => _data = data;

    public bool Has(string name) => Find(name) is not null;

    /// <summary>
    /// The value of a field, or <paramref name="otherwise"/> when the save does not have it. It throws when the field holds something else:
    /// the upgrade then fails, unless you catch it.
    /// </summary>
    public T Get<T>(string name, T otherwise)
    {
        Values.CheckType(typeof(T));
        return Find(name) is { } field ? Values.Read<T>(field) : otherwise;
    }

    /// <summary>Adds a field, or changes the one with this name. Null removes it.</summary>
    public SavedFields Set<T>(string name, T value)
    {
        Values.CheckName(name);
        Values.CheckType(typeof(T));
        XElement? field = Values.Write(name, value);
        Remove(name);
        _data.Add(field);
        return this;
    }

    /// <summary>Gives a field its new name. Does nothing when the save does not have it.</summary>
    /// <exception cref="InvalidOperationException">There is already a field with the new name.</exception>
    public SavedFields Rename(string name, string to)
    {
        Values.CheckName(to);
        if (Find(name) is { } field && name != to)
        {
            if (Has(to))
            {
                throw new InvalidOperationException($"\"{name}\" cannot become \"{to}\": there is already one");
            }
            field.Name = to;
        }
        return this;
    }

    /// <summary>Removes a field. Only needed to free its name: a field that is no longer declared is not read.</summary>
    public SavedFields Remove(string name)
    {
        Find(name)?.Remove();
        return this;
    }

    /// <summary>
    /// Puts a field, with all that it holds, inside the object of another field, under the same name. The object is made when the save
    /// does not have it. Does nothing when the save does not have the field.
    /// </summary>
    /// <exception cref="InvalidOperationException">The object already has a field with this name.</exception>
    public SavedFields MoveInto(string name, string parent)
    {
        Values.CheckName(parent);
        if (Find(name) is { } field)
        {
            // Out first: the object may take the name that the field had.
            field.Remove();
            XElement? into = Find(parent);
            if (into is null)
            {
                _data.Add(into = new XElement(parent));
            }
            new SavedFields(into).Take(field);
        }
        return this;
    }

    /// <summary>The reverse of <see cref="MoveInto"/>. The object stays, with the rest of what it holds.</summary>
    /// <exception cref="InvalidOperationException">There is already a field with this name.</exception>
    public SavedFields MoveOut(string parent, string name)
    {
        if (Find(parent) is { } from && new SavedFields(from).Find(name) is { } field)
        {
            field.Remove();
            Take(field);
        }
        return this;
    }

    private void Take(XElement field)
    {
        if (Has(field.Name.LocalName))
        {
            throw new InvalidOperationException($"\"{field.Name}\" cannot be moved into \"{_data.Name}\": there is already one");
        }
        _data.Add(field);
    }

    /// <summary>
    /// Changes what is inside a field that holds an object: each of the object's own fields and properties is a field here. Does nothing
    /// when the save does not have it.
    /// </summary>
    public SavedFields Inside(string name, Action<SavedFields> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Find(name) is { } field)
        {
            change(new SavedFields(field));
        }
        return this;
    }

    /// <summary>The same for a list of objects: <paramref name="change"/> runs once for each of them.</summary>
    public SavedFields Each(string name, Action<SavedFields> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        foreach (XElement item in Find(name)?.Elements().ToList() ?? [])
        {
            change(new SavedFields(item));
        }
        return this;
    }

    /// <summary>Takes the fields that this one does not have.</summary>
    internal void Complete(SavedFields other)
    {
        foreach (XElement field in other._data.Elements().Where(field => !Has(field.Name.LocalName)).ToList())
        {
            _data.Add(new XElement(field));
        }
    }

    internal XElement? Find(string name) => _data.Elements().FirstOrDefault(field => field.Name == name);
}
