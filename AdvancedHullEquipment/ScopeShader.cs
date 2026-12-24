using System.Buffers;
using System.Text;
using HarmonyLib;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>
/// Draws the second beam of the Sonar Mk III and the errors on the sonar's screen. The game draws that screen in a shader,
/// SonarScope.comp. The mod does not carry a copy of it: when the game reads the player's own file, the lines of ScopeShader.glsl
/// are added to it in memory. If an update of the game has changed the places where they go, or if the result does not compile, the
/// screen stays the game's own: one beam, no error on it.
/// </summary>
[HarmonyPatch]
public static class ScopeShader
{
    private const string _file = "SonarScope.comp";

    // In ScopeShader.glsl, a line that starts so opens a block, and gives the start of the game's line that it goes before or after.
    private const string _before = "// @before ", _after = "// @after ";

    // The line of ScopeShader.glsl that the texts of the errors take the place of.
    private const string _errors = "// <errors>";

    [ThreadStatic]
    private static bool _asItIs;

    public static Action<string> Failed = _ => { };

    /// <summary>Whether the screen can show more than the game's own.</summary>
    public static bool Works { get; private set; }

    public static string Additions { get; } = ReadAdditions();

    private static string ReadAdditions()
    {
        using StreamReader reader = new(typeof(ScopeShader).Assembly.GetManifestResourceStream("ScopeShader.glsl")!);
        string[] parts = reader.ReadToEnd().ReplaceLineEndings("\n").Split(_errors);
        return parts[0] + ScreenErrors.ForShader() + parts[1][parts[1].IndexOf('\n')..];
    }

    /// <summary>The game's shader with the additions, or null when one of the places is not there exactly once.</summary>
    public static string? Extend(string game, string additions)
    {
        List<string> lines = [.. game.ReplaceLineEndings("\n").Split('\n')];
        foreach (string block in additions.ReplaceLineEndings("\n").Split("\n// @")[1..])
        {
            string[] own = ("// @" + block).Split('\n');
            bool before = own[0].StartsWith(_before, StringComparison.Ordinal);
            string place = own[0][(before ? _before : _after).Length..].Trim();
            int[] found = [.. Enumerable.Range(0, lines.Count).Where(i => lines[i].TrimStart().StartsWith(place, StringComparison.Ordinal))];
            if (found.Length != 1)
            {
                return null;
            }
            lines.InsertRange(before ? found[0] : found[0] + 1, own[1..]);
        }
        return string.Join('\n', lines);
    }

    [HarmonyPatch(typeof(ShaderCompiler), nameof(ShaderCompiler.TryReadSource))]
    [HarmonyPostfix]
    public static void TryReadSource(string path, ref ShaderSource source, bool __result)
    {
        if (!__result || _asItIs || !IsScope(path))
        {
            return;
        }
        Works = false;
        if (Extend(Encoding.UTF8.GetString(source.Span), Additions) is not { } text)
        {
            Failed("the game's sonar shader has changed: no second beam and no errors on the sonar's screen until an update of the mod");
            return;
        }
        // The game gives the buffer back to its pool.
        byte[] buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetByteCount(text));
        int length = Encoding.UTF8.GetBytes(text, buffer);
        ShaderCompiler.Release(in source);
        source = new ShaderSource(buffer, length);
        Works = true;
    }

    [HarmonyPatch(typeof(ShaderCache), nameof(ShaderCache.TryLoad))]
    [HarmonyPostfix]
    public static void TryLoad(string path, ref ShaderCompileRequest request, ref ShaderSpirv spirv, ref string error, ref bool __result)
    {
        if (__result || !Works || _asItIs || !IsScope(path))
        {
            return;
        }
        Works = false;
        Failed("the sonar's screen stays the game's own, its shader does not take the mod's lines: " + error);
        _asItIs = true;
        try
        {
            __result = ShaderCache.TryLoad(path, in request, out spirv, out error);
        }
        finally
        {
            _asItIs = false;
        }
    }

    private static bool IsScope(string path) => Path.GetFileName(path).Equals(_file, StringComparison.OrdinalIgnoreCase);
}
