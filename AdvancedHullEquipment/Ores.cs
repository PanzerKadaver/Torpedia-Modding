using Brutal.Numerics;
using Torpedia;

namespace AdvancedHullEquipment;

/// <summary>
/// The ores the scanner shows, clockwise around the selector, and oil. Tar is left to the sonar's own echoes. Each one is a sonar kind of its own, past the game's.
/// </summary>
public static class Ores
{
    public readonly record struct Ore(string Mineable, string Label, string Symbol, float4 Colour);

    public const byte FirstKind = 64;

    // Apart from each other, also when they fade, and from the sonar's own echoes: no red, which is a threat.
    public static readonly Ore[] All =
    [
        new("CoalVein", "COAL", "C", Rgb(0x8C6CD8)),
        new("IronVein", "IRON", "Fe", Rgb(0xF04CD0)),
        new("CopperVein", "COPPER", "Cu", Rgb(0xFF7A20)),
        new("NickelVein", "NICKEL", "Ni", Rgb(0x2CD0B8)),
        new("SilicaVein", "SILICA", "Si", Rgb(0xF4F8FF)),
        new("TitaniumVein", "TITANIUM", "Ti", Rgb(0x3090FF)),
        new("GoldVein", "GOLD", "Au", Rgb(0xFFF030)),
        new("UraniumVein", "URANIUM", "U", Rgb(0x58F03C)),
        new("OilDespot", "OIL", "Oil", Rgb(0xFFA890)),
    ];

    /// <summary>The selector's place, shared by every Mk III: 0 shows every ore, n shows only the nth.</summary>
    public static int Selected;

    private static readonly Dictionary<string, int> _byMineable = All.Select((ore, i) => (ore.Mineable, i)).ToDictionary(x => x.Mineable, x => x.i);

    public static bool TryKind(string mineable, out SonarKind kind)
    {
        bool found = _byMineable.TryGetValue(mineable, out int index);
        kind = (SonarKind)(FirstKind + index);
        return found;
    }

    public static bool IsOre(SonarKind kind) => (byte)kind >= FirstKind && (byte)kind < FirstKind + All.Length;

    public static int IndexOf(SonarKind kind) => (byte)kind - FirstKind;

    /// <summary>Nickel, titanium, gold, uranium and oil: an Ore Scanner Mk I does not find them. The others (coal, iron, copper, silica) are common.</summary>
    public static bool IsRare(int index) => All[index].Mineable is "NickelVein" or "TitaniumVein" or "GoldVein" or "UraniumVein" or "OilDespot";

    /// <summary>Those that a Mk II and a Mk III find, and those of a Mk I.</summary>
    public static readonly int[] EveryOre = [.. Enumerable.Range(0, All.Length)];

    public static readonly int[] CommonOres = [.. EveryOre.Where(index => !IsRare(index))];

    internal const string Everything = "ALL";

    /// <summary>The ore chosen with the selector, by the name kept in each saved game. A name that is not known shows all of them.</summary>
    internal static string Chosen
    {
        get => Selected == 0 ? Everything : All[Selected - 1].Label;
        set => Selected = 1 + Array.FindIndex(All, ore => ore.Label.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    public static string NameOf(int step) => step == 0 ? "ALL ORES" : All[step - 1].Label;

    private static float4 Rgb(int hex) => new(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);
}
