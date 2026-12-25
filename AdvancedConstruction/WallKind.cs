using Torpedia;
using Torpedia.App;

namespace AdvancedConstruction;

/// <summary>
/// One kind of Reinforced Wall, by its three pieces in Data/ReinforcedWalls.xml: the one that the player builds, a beam, which gives its id
/// to the kind; the wall behind it, that the game puts there by itself; and the plain wall that stands for it behind a hull corner.
/// </summary>
public sealed class WallKind(string id)
{
    /// <summary>Every kind. A new material is added here and in the data, and nowhere else.</summary>
    public static readonly WallKind[] All = [new("ReinforcedWoodWall"), new("ReinforcedMetalWall"), new("ReinforcedAlloyWall") { Uprights = 2 }, new("ReinforcedTitaniumWall") { Welded = true }];

    private readonly string _piece = id, _backing = id + "Backing", _corner = id + "Corner";

    /// <summary>How many upright beams its picture has, side by side: a surface takes them in turn, from left to right.</summary>
    public int Uprights { get; private init; } = 1;

    /// <summary>
    /// Whether its beams are one frame: flush with one another, they stop short of each other, and a node joins them where they cross
    /// (<see cref="WeldedFrame"/>).
    /// </summary>
    public bool Welded { get; private init; }

    public WallDef Backing => (WallDef)Find(_backing);

    public WallDef Corner => (WallDef)Find(_corner);

    public BeamDef Piece => (BeamDef)Find(_piece);

    /// <summary>The picture of the portholes in this material, and of the plating with a hole under them.</summary>
    public TextureDef Portholes => GameBoot.Defs.TryFind<TextureDef>($"AdvancedConstruction.{_piece}Portholes_Dif", out TextureDef? picture) && picture is not null
        ? picture : throw new KeyNotFoundException($"{_piece} has no picture of portholes in Data/ReinforcedWalls.xml");

    private static ThingDef Find(string id) =>
        GameBoot.Defs.TryFind<ThingDef>(id, out ThingDef? def) && def is not null ? def : throw new KeyNotFoundException($"{id} is not in Data/ReinforcedWalls.xml");

    /// <summary>The kind of a Reinforced Wall, or of the wall that stands for one behind a corner; null for anything else.</summary>
    public static WallKind? Of(StructureDef? def) => def switch
    {
        BeamDef => Array.Find(All, kind => kind._piece == def.Id),
        WallDef => Array.Find(All, kind => kind._corner == def.Id),
        _ => null,
    };

    // By what the piece is, first: a blueprint has the def of what it will become.
    public static WallKind? Of(Structure? piece) => piece is StructuralBeam or Wall ? Of(piece.StructureDef) : null;

    public static bool IsBacking(WallDef def) => Array.Exists(All, kind => kind._backing == def.Id);
}
