using System.Reflection;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.ModSystem;
using Torpedia.Rendering;
using Torpedia.Util;

namespace AdvancedConstruction;

/// <summary>
/// A Rung Ladder can be fixed to a Hull Corner. The game refuses it there in <see cref="HullLadder.CanFixTo(Cell)"/>, which
/// rules corners out by name. On a corner only one rung fits on the plate, cut short at its slanted edge: the sprite is one of four,
/// by the side the corner is open on.
/// </summary>
[HarmonyPatch]
public static class CornerLadders
{
    /// <summary>The side a corner is open on, as the four sprites are named.</summary>
    public static readonly string[] Opens = ["BR", "BL", "TL", "TR"];

    public static string TextureId(int open) => $"AdvancedConstruction.HullLadderCorner{Opens[open]}_Dif";

    private static readonly Dictionary<ThingDef, ushort[]> _frames = [];

    /// <summary>The game's rule (straight hull piece, door, hatch, airlock or back wall), with corners that stand. Written out in full.</summary>
    public static bool CanFixTo(Cell? cell)
    {
        if (cell is null)
        {
            return false;
        }
        if (cell.Hull is BlockCorner corner)
        {
            return !corner.IsDestroyed;
        }
        return HullLadder.CanFixTo(cell.Hull) || cell.Wall is { IsDestroyed: false };
    }

    /// <summary>All that asks the game's rule, with <see cref="DropLoose"/>: the build check and the building. They ask the mod's.</summary>
    public static IEnumerable<MethodBase> Askers() =>
        [AccessTools.Method(typeof(Thing), "DoPlacementCheck"), AccessTools.Method(typeof(ThingCreator), "CreateStructure")];

    [HarmonyPatch]
    public static class AskOurRule
    {
        public static IEnumerable<MethodBase> TargetMethods() => Askers();

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod) =>
            Redirects.One(code, AccessTools.Method(typeof(HullLadder), nameof(HullLadder.CanFixTo), [typeof(Cell)]), AccessTools.Method(typeof(CornerLadders), nameof(CanFixTo)), __originalMethod);
    }

    private static readonly Action<GridBase, Grid2> _dropBlueprints = AccessTools.MethodDelegate<Action<GridBase, Grid2>>(AccessTools.Method(typeof(GridBase), "DropHullLadderBlueprints"));

    /// <summary>GridBase.DropLooseHullLadders with the mod's rule: drops the ladders and their blueprints that nothing holds any more.</summary>
    public static void DropLoose(GridBase vessel, Hull hull, Hull? keep)
    {
        foreach (Grid2 grid in hull.GridBounds.CachedGrids)
        {
            if ((keep is null || !keep.GridBounds.Contains(grid)) && vessel.PeekCell(grid) is { } cell && !CanFixTo(cell))
            {
                cell.HullLadder?.HandleDestroyed();
                _dropBlueprints(vessel, grid);
            }
        }
    }

    /// <summary>The four callers of GridBase.DropLooseHullLadders, which they could hold a copy of: they call <see cref="DropLoose"/>.</summary>
    public static IEnumerable<MethodBase> Droppers() =>
    [
        AccessTools.Method(typeof(GridBase), "DeregisterWall"), AccessTools.Method(typeof(GridBase), "DeregisterHull"),
        AccessTools.Method(typeof(ThingCreator), "CreateWall"), AccessTools.Method(typeof(ThingCreator), "CreateHull"),
    ];

    [HarmonyPatch]
    public static class DropWithOurRule
    {
        public static IEnumerable<MethodBase> TargetMethods() => Droppers();

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod) =>
            Redirects.One(code, AccessTools.Method(typeof(GridBase), "DropLooseHullLadders"), AccessTools.Method(typeof(CornerLadders), nameof(DropLoose)), __originalMethod);
    }

    /// <summary>With someone selected indoors, the game hides the ladders that stand in front of the inside, all but those on a plain hull
    /// piece. A corner is plating too: its ladder stays.</summary>
    public static bool IsHidden(HullLadder ladder) =>
        ladder.HiddenBySelection && ladder.Parent?.PeekCell(ladder.LocalGridCoord)?.Hull is not BlockCorner { IsDestroyed: false };

    /// <summary>What asks whether a ladder is hidden: the drawing and the mouse.</summary>
    public static IEnumerable<MethodBase> Lookers() =>
        [AccessTools.Method(typeof(SpriteSubmitter), "SubmitUnit"), AccessTools.Method(typeof(CursorManager), "SortedCursorTarget")];

    [HarmonyPatch]
    public static class HideWithOurRule
    {
        public static IEnumerable<MethodBase> TargetMethods() => Lookers();

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod) =>
            Redirects.One(code, AccessTools.PropertyGetter(typeof(HullLadder), nameof(HullLadder.HiddenBySelection)), AccessTools.Method(typeof(CornerLadders), nameof(IsHidden)), __originalMethod);
    }

    /// <summary>The side the corner is open on, as the ladder sees it: 0 to 3 as <see cref="Opens"/>.</summary>
    public static int OpenSide(BlockCorner corner, Thing ladder) =>
        OpenSide(corner.Transform.Rotation, corner.Transform.LocalScale, ladder.Transform.Rotation, ladder.Transform.LocalScale);

    public static int OpenSide(float cornerRotation, float2 cornerScale, float ladderRotation, float2 ladderScale)
    {
        // The corner's open side, (1, -1) in its own frame (BlockCorner.CornerVector), into the world, then into the ladder's frame.
        float2 open = RocketMath.Rotate(new float2(cornerScale.X, -cornerScale.Y), cornerRotation);
        open = RocketMath.Rotate(open, -ladderRotation);
        open = new float2(open.X * MathF.Sign(ladderScale.X == 0f ? 1f : ladderScale.X), open.Y * MathF.Sign(ladderScale.Y == 0f ? 1f : ladderScale.Y));
        return open.X >= 0f ? open.Y < 0f ? 0 : 3 : open.Y < 0f ? 1 : 2;
    }

    /// <summary>The frame of the ladder's sprite on a corner open on <paramref name="open"/>, made once from the game's frame; 0 when it cannot be.</summary>
    public static ushort FrameFor(ThingDef def, int open)
    {
        if (def.FrameIds is not { Length: > 0 } frames)
        {
            return 0;
        }
        if (!_frames.TryGetValue(def, out ushort[]? made))
        {
            _frames[def] = made = new ushort[Opens.Length];
        }
        if (made[open] == 0 && GameBoot.Defs.TryFind<TextureDef>(TextureId(open), out TextureDef? texture) && texture is not null)
        {
            made[open] = SpriteFrameTable.ResolveVariant(frames[0], new SpriteFrameDef { TextureRef = DataRef<TextureDef>.Resolved(texture), Name = $"Corner{Opens[open]}" });
        }
        return made[open];
    }

    /// <summary>Draws a ladder or its blueprint (two drawings, tinted and filled) with the game's sprite, or its corner's.</summary>
    public static void Refresh(Structure piece)
    {
        if (piece.Parent is not { } vessel || piece.Sprites is not { Length: > 0 } sprites || piece.ThingDef.FrameIds is not { Length: > 0 } frames)
        {
            return;
        }
        ushort frame = frames[0];
        if (vessel.PeekCell(piece.LocalGridCoord)?.Hull is BlockCorner { IsDestroyed: false } corner && FrameFor(piece.ThingDef, OpenSide(corner, piece)) is var cornered and not 0)
        {
            frame = cornered;
        }
        for (int i = 0; i < sprites.Length; i++)
        {
            piece.SetHandleDef(i, frame);
        }
    }

    public static bool IsLadderBlueprint(Blueprint blueprint) => blueprint is { BuiltDef: HullLadderDef, IsDestroyed: false };

    public static void OnBuilt(GridBase vessel, Structure structure)
    {
        if (structure is HullLadder ladder)
        {
            Refresh(ladder);
        }
        RefreshOn(vessel, structure);
    }

    public static void OnGone(GridBase vessel, Structure structure) => RefreshOn(vessel, structure);

    /// <summary>The ladders and ladder blueprints in the cells of a piece of hull that comes or goes.</summary>
    private static void RefreshOn(GridBase vessel, Structure structure)
    {
        if (structure is Hull && structure.GridBounds?.CachedGrids is { } cells)
        {
            foreach (Grid2 cell in cells)
            {
                if (vessel.PeekCell(cell)?.HullLadder is { IsDestroyed: false } there)
                {
                    Refresh(there);
                }
            }
            foreach (Blueprint blueprint in vessel.Blueprints)
            {
                if (IsLadderBlueprint(blueprint) && cells.Contains((Grid2)blueprint.LocalGridCoord))
                {
                    Refresh(blueprint);
                }
            }
        }
    }

    public static void OnPlan(Blueprint plan)
    {
        if (IsLadderBlueprint(plan))
        {
            Refresh(plan);
        }
    }
}
