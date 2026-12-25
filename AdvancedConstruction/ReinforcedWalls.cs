using Brutal.Numerics;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// Reinforced Walls: beams with their own wall behind (<see cref="WallKind"/>). Behind a hull corner the piece is a plain wall with the
/// same drawing: a beam there would hide the corner from the game, which walks on it and joins the hull to it.
/// Here, what happens to them when a piece of the vessel comes or goes (<see cref="VesselChanges"/>).
/// </summary>
public static class ReinforcedWalls
{
    // A piece is changing into another: the wall behind stays, and the new piece draws the surface.
    private static bool _swapping;

    public static bool IsReinforced(Structure? piece) => piece is StructuralBeam && WallKind.Of(piece) is not null;

    /// <summary>A piece was built, or loaded.</summary>
    public static void OnBuilt(GridBase vessel, Structure structure)
    {
        if (WallKind.Of(structure) is not null)
        {
            WallDrawing.Draw(vessel, (Hull)structure);
            // The game hides the hull that a plan is over, to be replaced once built. The corner or the door before this wall stays.
            vessel.PeekCell(structure.LocalGridCoord)?.Hull?.SetHandleEnabled(0, enabled: true);
        }
        else if (structure is BlockCorner && vessel.PeekCell(structure.LocalGridCoord)?.Beam is { } covered && WallKind.Of(covered) is { } kind)
        {
            Swap(vessel, covered, kind.Corner);
        }
        else if (Portholes.IsPorthole(structure))
        {
            Portholes.PutInOrder(structure);
            DrawBehind(vessel, structure);
        }
        else if (structure is Wall { WallDef: { } plating } && WallSurfaces.At(vessel, structure.LocalGridCoord) is { } front && WallKind.Of(front)?.Backing == plating)
        {
            WallDrawing.Draw(vessel, front);
        }
        else if (WallSurfaces.IsFrame(structure as Hull))
        {
            GiveBackWalls(vessel, structure);
            DrawBehind(vessel, structure);
        }
    }

    /// <summary>A door that takes another's place takes the wall behind along: a Reinforced Wall gets its own back.</summary>
    private static void GiveBackWalls(GridBase vessel, Structure door)
    {
        foreach (Grid2 cell in door.GridBounds.CachedGrids)
        {
            if (vessel.PeekCell(cell) is { Wall: null, Beam: { } piece } && WallKind.Of(piece) is { } kind)
            {
                ThingCreator.Create(vessel, cell, kind.Backing);
            }
        }
    }

    /// <summary>A piece is gone: the surfaces left around are drawn again, and the wall behind goes with the piece.</summary>
    public static void OnGone(GridBase vessel, Structure structure)
    {
        if (vessel.DoNotCleanup || _swapping)
        {
            return;
        }
        Grid2 cell = structure.LocalGridCoord;
        Wall? wall = vessel.PeekCell(cell)?.Wall;
        if (structure is BlockCorner && WallKind.Of(wall) is { } built)
        {
            Swap(vessel, wall!, built.Piece);
            return;
        }
        if (WallSurfaces.IsFrame(structure as Hull) || Portholes.IsPorthole(structure))
        {
            DrawBehind(vessel, structure);
        }
        if (WallKind.Of(structure) is { } kind)
        {
            Portholes.End(vessel, cell);
            if (structure is StructuralBeam && wall is not null && wall.WallDef == kind.Backing)
            {
                vessel.RefundThenDestroy(wall);
            }
            DrawAround(vessel, cell);
        }
    }

    /// <summary>Draws the surfaces on the four sides of a cell.</summary>
    private static void DrawAround(GridBase vessel, Grid2 cell)
    {
        foreach (Grid2 side in Grid2.Cardinals)
        {
            if (WallSurfaces.At(vessel, cell + side) is { } next)
            {
                WallDrawing.Draw(vessel, next);
            }
        }
    }

    /// <summary>A door came or went, and the compartments on both sides change, or a porthole did, and the walls under it.</summary>
    private static void DrawBehind(GridBase vessel, Structure front)
    {
        foreach (Grid2 cell in front.GridBounds.CachedGrids)
        {
            if (WallSurfaces.At(vessel, cell) is { } piece)
            {
                WallDrawing.Draw(vessel, piece);
            }
        }
    }

    /// <summary>A corner takes another's place: the piece behind stays as it is.</summary>
    public static void Keep(Action replace)
    {
        _swapping = true;
        try
        {
            replace();
        }
        finally
        {
            _swapping = false;
        }
    }

    /// <summary>
    /// A piece changes into another at no cost, as damaged as it was. The cell keeps a wall all along: the game's water runs on a thread of
    /// its own, and the sea fills a cell the moment it has none. A porthole stays on it, unless a corner comes.
    /// </summary>
    public static void Swap(GridBase vessel, Structure old, StructureDef with)
    {
        LocalGridCoord cell = old.LocalGridCoord;
        // Taking a wall down raises its damage: that is no damage to keep.
        float damage = old.IsDeconstructing ? 0f : old.Damage;
        _swapping = true;
        try
        {
            if (old is Wall)
            {
                ThingCreator.CreateInstantly(vessel, cell, ((BeamDef)with).WallDef!, 0f, float2.One);
            }
            else
            {
                Building.Replace(vessel, old, false);
            }
        }
        finally
        {
            _swapping = false;
        }
        if (ThingCreator.CreateInstantly(vessel, cell, with, 0f, float2.One) is { } piece)
        {
            piece.Damage = damage;
        }
        if (with is WallDef)
        {
            Portholes.End(vessel, cell);
        }
        // The new piece has drawn its own surface: if it is of another kind, the one that lost a cell is still to be drawn.
        DrawAround(vessel, cell);
    }
}
