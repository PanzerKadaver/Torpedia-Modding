using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// When a hull piece is replaced, the game keeps the wall in its cell only if it is the wall that the old piece's def names.
/// No hull corner names one, so every replaced corner lost its wall, and the room it closed stopped being a room. Here a
/// corner that takes the place of another, turned the same way, leaves the wall alone.
/// </summary>
[HarmonyPatch(typeof(ThingCreator), "ReplaceHullAt")]
public static class CornerWalls
{
    [HarmonyPrefix]
    public static bool BeforeReplace(GridBase vessel, LocalGridCoord grid, Hull newHull, bool refund, ref bool __result)
    {
        if (newHull is not BlockCorner || vessel.HullSlotOccupant(grid, newHull) is not BlockCorner old || old.ThingDef == newHull.ThingDef || !IsTurnedAs(old, newHull))
        {
            return true;
        }
        __result = Replace(vessel, old, newHull, refund);
        return false;
    }

    /// <summary>As the game does, without its step that takes the wall out. Returns what the game does.</summary>
    private static bool Replace(GridBase vessel, BlockCorner old, Hull newHull, bool refund)
    {
        newHull.RemovedWallPrefab = old.RemovedWallPrefab;
        ReinforcedWalls.Keep(() => Building.Replace(vessel, old, refund));
        return !old.IsHollow;
    }

    // A corner that opens another way may leave the wall facing the sea: that case stays the game's.
    private static bool IsTurnedAs(Hull old, Hull piece)
    {
        float turn = MathF.IEEERemainder(old.Transform.Rotation - piece.Transform.Rotation, MathF.Tau);
        return MathF.Abs(turn) < 0.01f && old.Transform.LocalScale.XY.Equals(piece.Transform.LocalScale.XY);
    }
}
