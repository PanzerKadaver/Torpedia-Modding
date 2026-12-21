using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using Torpedia;

namespace ModPersistentData;

/// <summary>Versions as the game writes them, MAJOR.MINOR.PATCH. The last part may be left out: 1.2 is 1.2.0.</summary>
internal static class Versions
{
    public static bool TryParse(string? text, out VersionInfo version)
    {
        text = text?.Trim() ?? "";
        return VersionInfo.TryParse(text.Count(c => c == '.') == 1 ? text + ".0" : text, out version);
    }

    public static VersionInfo Parse(string text) =>
        TryParse(text, out VersionInfo version) ? version : throw new ArgumentException($"\"{text}\" is not a version such as 1.2.0");

    public static string Text(VersionInfo version) => version.ToNumericString();
}

/// <summary>Values in XML, the same on every computer whatever its language.</summary>
internal static class Values
{
    // One for each class: the game's memory would grow with every new one.
    private static readonly Dictionary<Type, XmlSerializer> _serializers = [];

    // The name that the serializers know. A field takes its own name after, and gives it up before.
    private const string _root = "Value";

    // An empty prefix, so that the file is not cluttered with namespaces.
    private static readonly XmlSerializerNamespaces _plain = new([XmlQualifiedName.Empty]);

    public static void CheckName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        XmlConvert.VerifyNCName(name);
        if (name == ModData.Newer)
        {
            throw new ArgumentException($"\"{name}\" is not free");
        }
    }

    public static void CheckType(Type type)
    {
        if (!IsSimple(Nullable.GetUnderlyingType(type) ?? type))
        {
            SerializerOf(type);
        }
    }

    private static bool IsSimple(Type type) =>
        type.IsEnum || type == typeof(XElement) || type == typeof(Guid) || Type.GetTypeCode(type) is not (TypeCode.Object or TypeCode.Empty or TypeCode.DBNull);

    private static XmlSerializer SerializerOf(Type type)
    {
        if (!_serializers.TryGetValue(type, out XmlSerializer? serializer))
        {
            try
            {
                serializer = new XmlSerializer(type, new XmlRootAttribute(_root));
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
            {
                throw new NotSupportedException($"a field cannot be a {type.Name}: {e.GetBaseException().Message}", e);
            }
            _serializers.Add(type, serializer);
        }
        return serializer;
    }

    public static XElement? Write<T>(string name, T value) => value switch
    {
        null => null,
        XElement inner => new XElement(name, new XElement(inner)),
        Enum choice => new XElement(name, choice.ToString()),
        // XElement would write the letter as it is, and lose a blank one.
        char letter => new XElement(name, XmlConvert.ToString((ushort)letter)),
        _ when !IsSimple(Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)) => FromObject(name, typeof(T), value),
        _ => new XElement(name, value),
    };

    private static XElement FromObject(string name, Type type, object value)
    {
        XDocument document = new();
        using (XmlWriter writer = document.CreateWriter())
        {
            SerializerOf(type).Serialize(writer, value, _plain);
        }
        XElement field = document.Root!;
        field.Remove();
        field.Name = name;
        return field;
    }

    private static object ToObject(Type type, XElement field, Action<string, string>? onLost)
    {
        XElement value = Tidy(new XElement(field) { Name = _root });
        try
        {
            return Deserialize(type, value);
        }
        catch (InvalidOperationException) when (onLost is not null)
        {
            // One value that cannot be read must not cost the whole object. The error does not say which one it is.
            TakeOutUnreadable(type, value, field.Name.LocalName, onLost);
            return Deserialize(type, value);
        }
    }

    private static object Deserialize(Type type, XElement value)
    {
        using XmlReader reader = value.CreateReader();
        return SerializerOf(type).Deserialize(reader) ?? throw new FormatException("it is empty");
    }

    private static void TakeOutUnreadable(Type type, XElement parent, string path, Action<string, string> onLost)
    {
        foreach (XElement child in parent.Elements().ToList())
        {
            string? why = WhyUnreadable(type, child);
            string at = $"{path}/{child.Name.LocalName}";
            if (why is not null && child.HasElements)
            {
                TakeOutUnreadable(type, child, at, onLost);
                why = WhyUnreadable(type, child);
            }
            if (why is not null)
            {
                child.Remove();
                onLost(at, why);
            }
        }
    }

    // Tried alone in the object: what an object does not have keeps the value that its class gives it.
    private static string? WhyUnreadable(Type type, XElement child)
    {
        XElement alone = new(child);
        foreach (XElement around in child.Ancestors())
        {
            alone = new XElement(around.Name, around.Attributes(), alone);
        }
        try
        {
            Deserialize(type, alone);
            return null;
        }
        catch (InvalidOperationException e)
        {
            return e.GetBaseException().Message;
        }
    }

    /// <param name="onLost">Told of each value inside an object that cannot be read, and why; the rest of the object is kept. Without it, the first one is an error.</param>
    public static T Read<T>(XElement field, Action<string, string>? onLost = null)
    {
        Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        object value = type == typeof(XElement) ? Tidy(new XElement(field.Elements().FirstOrDefault() ?? throw new FormatException("it is empty")))
            : IsSimple(type) ? FromText(type, field.Value)
            : ToObject(typeof(T), field, onLost);
        return (T)value;
    }

    // The blanks that set out the file between two elements are not part of the value.
    private static XElement Tidy(XElement value)
    {
        value.DescendantNodesAndSelf().OfType<XText>().Where(text => string.IsNullOrWhiteSpace(text.Value) && text.Parent!.HasElements).ToList().ForEach(text => text.Remove());
        return value;
    }

    // The first value is given out many times, and the mod may change the object it gets: each time a new one.
    public static T Copy<T>(T value) => value is null || (IsSimple(typeof(T)) && typeof(T) != typeof(XElement)) ? value : Read<T>(Write("Copy", value)!);

    private static object FromText(Type type, string text)
    {
        if (type.IsEnum)
        {
            // Enum.Parse takes any number, also one that is none of the choices. They are written by name.
            return text.Length > 0 && (char.IsLetter(text[0]) || text[0] == '_') && Enum.TryParse(type, text, out object? choice)
                ? choice
                : throw new FormatException($"\"{text}\" is not a {type.Name}");
        }
        if (type == typeof(Guid))
        {
            return XmlConvert.ToGuid(text);
        }
        return Type.GetTypeCode(type) switch
        {
            TypeCode.String => text,
            TypeCode.Boolean => XmlConvert.ToBoolean(text),
            TypeCode.Char => (char)XmlConvert.ToUInt16(text),
            TypeCode.Byte => XmlConvert.ToByte(text),
            TypeCode.SByte => XmlConvert.ToSByte(text),
            TypeCode.Int16 => XmlConvert.ToInt16(text),
            TypeCode.UInt16 => XmlConvert.ToUInt16(text),
            TypeCode.Int32 => XmlConvert.ToInt32(text),
            TypeCode.UInt32 => XmlConvert.ToUInt32(text),
            TypeCode.Int64 => XmlConvert.ToInt64(text),
            TypeCode.UInt64 => XmlConvert.ToUInt64(text),
            TypeCode.Single => XmlConvert.ToSingle(text),
            TypeCode.Double => XmlConvert.ToDouble(text),
            TypeCode.Decimal => XmlConvert.ToDecimal(text),
            TypeCode.DateTime => XmlConvert.ToDateTime(text, XmlDateTimeSerializationMode.RoundtripKind),
            _ => throw new NotSupportedException(type.Name),
        };
    }
}
