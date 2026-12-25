using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// The mouse finds neither walls nor beams: a right click opens the menu of the cell's wall, here the one behind, which has no Repair.
/// A Reinforced Wall that is damaged or being worked on answers instead.
/// </summary>
[HarmonyPatch(typeof(CursorManager), nameof(CursorManager.OpenInteractionMenu))]
public static class RepairMenu
{
    [HarmonyPrefix]
    public static void Prefix(ref Thing? target, Wall? wall)
    {
        if (!target!)
        {
            target = PieceAtWork(wall) ?? target;
        }
    }

    /// <summary>The Reinforced Wall before a wall, if it is damaged or being worked on.</summary>
    private static StructuralBeam? PieceAtWork(Wall? wall) =>
        wall?.Parent?.PeekCell(wall.LocalGridCoord)?.Beam is { } piece && ReinforcedWalls.IsReinforced(piece) && (piece.Damage > 0.01f || piece.Task is not null) ? piece : null;
}
