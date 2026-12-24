using System.Globalization;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>
/// The errors that the sonar's screen can show, and the frame of each. <see cref="Link.Error"/> says which one. To change a text,
/// change it here: the frame and the dots are made from it when the game starts. The shader has room for 15 errors.
/// </summary>
public static class ScreenErrors
{
    // In heights of a capital: the size of the heading, the step from a line to the next, and the room around the text.
    private const float _head = 0.72f, _pitch = 1.36f, _pad = 0.4f;

    // On the scope, a dot is not larger than this.
    private const float _largest = 1.4f;

    private const string _sonar = "SONAR", _scanner = "ORE SCANNER";

    public static readonly (string Device, string Text)
        NoSonarDome = (_sonar, "NO SONAR\nDOME"),
        SonarDomesNotCompatible = (_sonar, "DOMES NOT\nCOMPATIBLE"),
        NeedsSonarMk2 = (_scanner, "SONAR MK II\nREQUIRED"),
        NeedsSonarMk3 = (_scanner, "SONAR MK III\nREQUIRED"),
        SonarOff = (_scanner, "SONAR OFF"),
        SonarUnpowered = (_scanner, "SONAR HAS\nNO POWER"),
        SonarDeaf = (_scanner, "NO SONAR\nDOME"),
        NoMagnetronDome = (_scanner, "NO MAGNETRON\nDOME"),
        DomesNotAligned = (_scanner, "DOMES NOT\nALIGNED"),
        OreDomesNotCompatible = (_scanner, "DOMES NOT\nCOMPATIBLE");

    /// <summary>Without a sonar there is no picture to write on: <see cref="ScreenError.Draw"/> shows this one, not the shader.</summary>
    public static readonly (string Device, string Text) NoSonar = (_scanner, "NO SONAR");

    /// <summary>The top edge of every frame, below the middle of the scope.</summary>
    public const float Top = ScreenError.Top * SonarScope.ClipRadius;

    /// <summary>An error, its lines as they are written, and its frame: half its width, its height, the height of its heading, and the size of a dot.</summary>
    public readonly record struct Shown(string Device, string Text, string[] Lines, float HalfWidth, float Height, float Heading, float Dot);

    public static readonly Shown[] All = [.. new[]
    {
        NoSonarDome, SonarDomesNotCompatible, NeedsSonarMk2, NeedsSonarMk3, SonarOff, SonarUnpowered, SonarDeaf, NoMagnetronDome, DomesNotAligned, OreDomesNotCompatible,
    }.Select(error => Lay(error.Device, error.Text))];

    /// <summary>On one line or on two, whichever is written larger.</summary>
    public static Shown Lay(string device, string text)
    {
        Shown one = Lay(device, text, [text.Replace('\n', ' ')]);
        Shown two = Lay(device, text, text.Split('\n'));
        return one.Dot >= two.Dot ? one : two;
    }

    private static Shown Lay(string device, string text, string[] lines)
    {
        const float cap = ScreenLetters.Cap;
        float wide = MathF.Max(WidthOf(device) * _head, lines.Max(WidthOf)) + 2f * _pad * cap;
        float heading = cap * (_head + 0.55f);
        float high = heading + cap * (_pad * 2f + 1f + _pitch * (lines.Length - 1));
        float dot = ScreenError.Fit(SonarScope.ClipRadius, wide, high, _largest);
        return new Shown(device, text, lines, wide * 0.5f * dot, high * dot, heading * dot, dot);
    }

    private static int WidthOf(string line) => ScreenLetters.Write(line)[0].Length;

    /// <summary>What the shader has to know of them, in its language.</summary>
    public static string ForShader()
    {
        List<string> lines = [];
        List<string> places = [];
        List<uint> dots = [];
        int Number(string line)
        {
            if (!lines.Contains(line))
            {
                // Without the empty rows: most lines have neither accent nor tail.
                string[] drawn = ScreenLetters.Write(line);
                int top = Math.Max(0, Array.FindIndex(drawn, row => row.Contains('#')));
                string[] used = drawn[top..(Array.FindLastIndex(drawn, row => row.Contains('#')) + 1)];
                places.Add($"ivec4({dots.Count}, {drawn[0].Length}, {top - ScreenLetters.Above}, {used.Length})");
                dots.AddRange(ScreenLetters.Pack(used));
                lines.Add(line);
            }
            return lines.IndexOf(line);
        }
        string[] frames = [.. All.Select(error => $"vec4({Text(error.HalfWidth)}, {Text(error.Height)}, {Text(error.Heading)}, {Text(error.Dot)})")];
        string[] texts = [.. All.Select(error => $"ivec3({Number(error.Device)}, {Number(error.Lines[0])}, {(error.Lines.Length > 1 ? Number(error.Lines[1]) : -1)})")];
        return $"""
            const int ERROR_CAP = {ScreenLetters.Cap};
            const float ERROR_TOP = {Text(Top)};
            const float ERROR_HEAD = {Text(_head)};
            const float ERROR_PITCH = {Text(_pitch * ScreenLetters.Cap)};
            const float ERROR_PAD = {Text(_pad * 1.1f * ScreenLetters.Cap)};
            // Half width, height, height of the heading and units per dot of each frame.
            {Table("vec4", "ERROR_FRAMES", frames)}
            // Its heading and its one or two lines.
            {Table("ivec3", "ERROR_TEXTS", texts)}
            // First word, dots across, first row from the top of the capitals, and rows of each line.
            {Table("ivec4", "ERROR_LINES", places)}
            {Table("uint", "ERROR_DOTS", [.. dots.Select(word => $"0x{word:x}u")])}
            """;
    }

    private static string Table(string type, string name, IReadOnlyCollection<string> values) => $"const {type} {name}[{values.Count}] = {type}[]({string.Join(", ", values)});";

    // With a point in every culture, and at least one decimal: the shader wants it.
    private static string Text(float value) => value.ToString("0.0###", CultureInfo.InvariantCulture);
}
