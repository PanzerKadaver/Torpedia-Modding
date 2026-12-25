using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// Where beams may be built. A Reinforced Wall goes behind doors, hatches, airlocks and docking ports, whichever is built first; a
/// plain beam does not. Behind a hull corner it goes where the game takes a wall. A beam or a Reinforced Wall takes the place of another
/// one, whose materials come back.
/// </summary>
public static class BeamPlacement
{
    /// <summary>
    /// The rules are set here and not in XML. Without this code the game would refuse the pieces only once built, materials gone.
    /// Doors and the like no longer exclude beams (<see cref="Check"/> still does, for plain ones), and beams may replace hull
    /// pieces, which is how the game names a build in place.
    /// </summary>
    public static void OpenRules(StructureDef def)
    {
        if (def is BeamDef)
        {
            AccessTools.Property(typeof(StructureDef), nameof(StructureDef.PlacementRule)).SetValue(def, def.PlacementRule | PlacementRules.HullReplacement);
        }
        else if (def is DoorDef or AirlockDef or DockingPortDef or BlockCornerDef)
        {
            AccessTools.Property(typeof(StructureDef), nameof(StructureDef.ExcludeRule)).SetValue(def, def.ExcludeRule & ~PlacementMode.Beam);
        }
    }

    public static BuildResult Check(StructureDef def, GridBase vessel, Grid2 at, BuildResult game)
    {
        if (vessel.PeekCell(at) is not { } cell)
        {
            return game;
        }
        if (cell.Hull is BlockCorner && def is BeamDef && WallKind.Of(def) is { } kind)
        {
            return kind.Corner.CanBuild(at, vessel, 0f);
        }
        return InTheWay(def, cell) is { } other ? BuildResult.Fail(GameStrings.FailThingInLocation.AsString(other)) : game;
    }

    /// <summary>What keeps a beam out of a cell, or a door or a corner out of the cell of a beam.</summary>
    private static Structure? InTheWay(StructureDef def, Cell cell)
    {
        bool plain = WallKind.Of(def) is null;
        return def switch
        {
            BeamDef when cell.Hull is { } hull && (BuildPlacement.HasFlag(hull.Placement, PlacementMode.Beam) || plain && (WallSurfaces.IsFrame(hull) || hull is BlockCorner)) => hull,
            // It would take the wall away with the Reinforced Wall and leave a hole.
            BeamDef when plain && ReinforcedWalls.IsReinforced(cell.Beam) => cell.Beam,
            DoorDef or AirlockDef or DockingPortDef or BlockCornerDef when cell.Beam is { } beam && !ReinforcedWalls.IsReinforced(beam) => beam,
            _ => null,
        };
    }

    /// <summary>
    /// The game builds no beam in a cell that has one: the old one goes first, unless it is the same. Behind a corner a wall is built
    /// instead. Returns whether the game goes on; if not, <paramref name="built"/> is what stands there.
    /// </summary>
    public static bool MakeWay(GridBase vessel, LocalGridCoord at, ref StructureDef def, bool refund, ref Structure? built)
    {
        if (IsBroughtAlong(vessel, at, def) && WallSurfaces.At(vessel, at) is not null)
        {
            built = null;
            return false;
        }
        if (def is BeamDef && WallKind.Of(def) is { } kind && vessel.PeekCell(at)?.Hull is BlockCorner)
        {
            def = kind.Corner;
        }
        if (def is not BeamDef || vessel.PeekCell(at)?.Beam is not { } old)
        {
            return true;
        }
        if (old.ThingDef == def)
        {
            built = null;
            return false;
        }
        if (ReinforcedWalls.IsReinforced(old) && WallKind.Of(def) is not null)
        {
            built = Exchange(vessel, old, def, refund);
            return false;
        }
        Building.Replace(vessel, old, refund);
        return true;
    }

    /// <summary>
    /// A docking port brings a wall of its own along when it is built or loaded, before it counts among the hull of its vessel. No one
    /// has ordered that wall: a Reinforced Wall that is there stays.
    /// </summary>
    private static bool IsBroughtAlong(GridBase vessel, Grid2 at, StructureDef def) =>
        def is WallDef && vessel.PeekCell(at)?.Hull is { } hull && hull.HullDef.WallDef == def && !vessel.HullPieces.Contains(hull);

    /// <summary>A Reinforced Wall of another kind takes the place of one: the cell keeps a wall all along.</summary>
    private static Structure? Exchange(GridBase vessel, StructuralBeam old, StructureDef def, bool refund)
    {
        LocalGridCoord at = old.LocalGridCoord;
        if (refund)
        {
            old.RefundResource();
        }
        old.Damage = 0f;
        ReinforcedWalls.Swap(vessel, old, def);
        return vessel.PeekCell(at)?.Beam;
    }

    /// <summary>
    /// A wall built over a Reinforced Wall takes the place of the whole piece. The game only swaps the free wall behind, which would
    /// leave the beams there and give nothing back. The new wall stands before the piece goes, so the room never opens.
    /// </summary>
    public static void EndUnder(GridBase vessel, LocalGridCoord at, Wall wall, bool refund)
    {
        if (vessel.PeekCell(at)?.Beam is { } piece && WallKind.Of(piece) is { } kind && wall.WallDef != kind.Backing)
        {
            Building.Replace(vessel, piece, refund);
        }
    }
}
