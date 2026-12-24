using System.Text;

namespace AdvancedHullEquipment;

/// <summary>
/// The alphabet of the sonar's screen, read from ScreenLetters.txt: capitals, with the accents of the Latin languages, and Cyrillic.
/// A shader knows no font, so the texts are given to it as dots, a line of text after the other.
/// </summary>
public static class ScreenLetters
{
    /// <summary>The rows of a capital, and those above it for the accents.</summary>
    public const int Cap = 30, Above = 12;

    private const int _space = 8;

    private static readonly Dictionary<char, string[]> _letters = Read();

    /// <summary>The rows of a letter, from the top of the highest accent to the lowest tail.</summary>
    public static int Rows { get; } = _letters['A'].Length;

    private static Dictionary<char, string[]> Read()
    {
        using StreamReader reader = new(typeof(ScreenLetters).Assembly.GetManifestResourceStream("ScreenLetters.txt")!);
        // A block starts with "=", a space and its letter. What comes before the first one is for the reader.
        return reader.ReadToEnd().ReplaceLineEndings("\n").Split("\n= ")[1..]
            .Select(block => block.TrimEnd('\n').Split('\n')).ToDictionary(rows => rows[0][0], rows => rows[1..]);
    }

    /// <summary>
    /// A line of text in dots, <see cref="Rows"/> rows with one dot free at each side. A letter that the alphabet lacks loses its
    /// accent, or else becomes a question mark.
    /// </summary>
    public static string[] Write(string text)
    {
        StringBuilder[] rows = [.. Enumerable.Range(0, Rows).Select(_ => new StringBuilder("."))];
        foreach (char letter in text.Replace("ß", "SS").ToUpperInvariant().Normalize(NormalizationForm.FormC))
        {
            string[]? dots = letter is ' ' or '\u00A0' or '\u202F' ? null : Find(letter);
            for (int row = 0; row < Rows; row++)
            {
                rows[row].Append(dots is null ? new string('.', _space) : dots[row]);
            }
        }
        return [.. rows.Select(row => row.Append('.').ToString())];
    }

    public static bool Knows(char letter) => _letters.ContainsKey(letter);

    private static string[] Find(char letter) =>
        _letters.TryGetValue(letter, out string[]? dots)
        || _letters.TryGetValue(letter.ToString().Normalize(NormalizationForm.FormD)[0], out dots) ? dots : _letters['?'];

    /// <summary>The dots of some lines, 32 to a word, each row starting a new word, for the shader.</summary>
    public static IEnumerable<uint> Pack(string[] line) =>
        line.SelectMany(row => row.Chunk(32).Select(dots => dots.Select((dot, i) => dot == '#' ? 1u << i : 0u).Aggregate((a, b) => a | b)));
}
