using System.Runtime.CompilerServices;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// Reinforced Walls make a compartment work like a round hull. The game works out the pressure and hands it from piece to piece as it does
/// for its own hull and beams; what it adds to one of these walls is spread evenly over all those of the compartment, and half of what it
/// adds to a piece of hull is spread over the ring of hull around it. Hull is all of a piece: rooms that have blocks in common have one ring.
/// </summary>
[HarmonyPatch(typeof(StructuralHull), "HandlePressureRecursive")]
public static class PressureSharing
{
    /// <summary>The part of its load that hull shares with its ring.</summary>
    private const float Rounding = 0.5f;

    /// <summary>The walls of a compartment, or a ring of hull, and the load that they still have to share.</summary>
    private sealed class Group(StructuralHull[] pieces)
    {
        public readonly StructuralHull[] Pieces = pieces;
        public float2 Load;
        public float Length;
    }

    /// <summary>For each piece of a vessel that shares its load, the group it shares it with.</summary>
    private static readonly ConditionalWeakTable<GridBase, Dictionary<StructuralHull, Group>> _groups = [];

    // Those with a load to share. The game hands the push of the sea on one piece from neighbour to neighbour, dozens of times: it is shared once, at the end.
    private static readonly HashSet<Group> _loaded = [];

    /// <summary>The hull, a wall or a door of a vessel was built, or loaded: the groups are worked out again at the next pressure.</summary>
    public static void OnBuilt(GridBase vessel, Structure structure)
    {
        if (structure is Hull built)
        {
            _groups.Remove(vessel);
            LinkToHull(vessel, built);
        }
    }

    public static void OnGone(GridBase vessel, Structure structure)
    {
        if (structure is Hull)
        {
            _groups.Remove(vessel);
        }
    }

    /// <param name="__state">Whether the game will add a load, as it drops the small ones, and whether this is the piece that the sea pushes.</param>
    [HarmonyPrefix]
    public static void Before(float2 pressure, out (bool Adds, bool IsPushed) __state) => __state =
        (pressure.X * pressure.X + pressure.Y * pressure.Y > StructuralHull.PressureDiffusionValue * StructuralHull.PressureDiffusionValue, StructuralHull.PressureVisitedBlocks.Count == 0);

    /// <param name="pressure">By now the part that the game has added to the piece.</param>
    [HarmonyPostfix]
    public static void After(StructuralHull structuralHull, float2 pressure, (bool Adds, bool IsPushed) __state)
    {
        if (__state.Adds && structuralHull.Parent is { } vessel && _groups.GetValue(vessel, Groups).TryGetValue(structuralHull, out Group? group))
        {
            Take(structuralHull, pressure, group);
        }
        if (__state.IsPushed)
        {
            foreach (Group loaded in _loaded)
            {
                Spread(loaded);
            }
            _loaded.Clear();
        }
    }

    /// <summary>Takes from a piece what it shares. Pushes from opposite sides squeeze the pieces between them: here they add up instead of cancelling out.</summary>
    private static void Take(StructuralHull piece, float2 pressure, Group group)
    {
        float2 shared = piece is Block ? pressure * Rounding : pressure;
        piece.Pressure -= shared;
        group.Load += new float2(MathF.Abs(shared.X), MathF.Abs(shared.Y));
        group.Length += shared.Length();
        _loaded.Add(group);
    }

    private static void Spread(Group group)
    {
        int standing = group.Pieces.Count(piece => !piece.IsDestroyed);
        float2 load = group.Load / standing;
        float length = group.Length / standing;
        foreach (StructuralHull piece in group.Pieces)
        {
            if (!piece.IsDestroyed)
            {
                // Hull in the water takes its share the way the water pushes it, or it would relieve the piece.
                float push = piece is Block ? piece.DirectPressure.Length() : 0f;
                piece.Pressure += push > 0f ? piece.DirectPressure * (length / push) : load;
            }
        }
        (group.Load, group.Length) = (float2.Zero, 0f);
    }

    private static Dictionary<StructuralHull, Group> Groups(GridBase vessel)
    {
        Dictionary<StructuralHull, Group> groups = new(ReferenceEqualityComparer.Instance);
        List<HashSet<StructuralHull>> rings = [];
        foreach (StructuralBeam wall in vessel.Beams)
        {
            if (!ReinforcedWalls.IsReinforced(wall) || groups.ContainsKey(wall))
            {
                continue;
            }
            List<Hull> compartment = WallSurfaces.Compartment(vessel, wall);
            Add([.. compartment.OfType<StructuralBeam>()]);
            if (!WallSurfaces.IsDoorway(vessel, wall.LocalGridCoord))
            {
                // Corners touch the walls by their tip.
                HashSet<StructuralHull> ring = [.. compartment.SelectMany(piece => Grid2.CardinalsCorners.Select(side => vessel.PeekCell((Grid2)piece.LocalGridCoord + side)?.Hull)).OfType<Block>()];
                foreach (HashSet<StructuralHull> met in rings.FindAll(ring.Overlaps))
                {
                    ring.UnionWith(met);
                    rings.Remove(met);
                }
                rings.Add(ring);
            }
        }
        rings.ForEach(ring => Add([.. ring]));
        return groups;

        void Add(StructuralHull[] pieces)
        {
            Group group = new(pieces);
            foreach (StructuralHull piece in pieces)
            {
                groups[piece] = group;
            }
        }
    }

    /// <summary>
    /// The game links pieces as they are built, and hull hands its load to those it is linked to. A wall built beside it would take a part
    /// that is lost, and hull built beside a Reinforced Wall would not find its beams. Here both end up as when a save is loaded.
    /// </summary>
    private static void LinkToHull(GridBase vessel, Hull built)
    {
        if (built is Wall { WallDef: { } def } && (WallKind.IsBacking(def) || WallKind.Of(built) is not null))
        {
            foreach (Hull beside in built.Neighbours)
            {
                beside.Neighbours.Remove(built);
            }
        }
        else if (built is StructuralHull and not StructuralBeam)
        {
            foreach (Grid2 cell in built.GridBounds.CachedGrids)
            {
                foreach (Grid2 side in (Grid2[])[.. Grid2.Cardinals, Grid2.Zero])
                {
                    if (vessel.PeekCell(cell + side)?.Beam is { } beams && ReinforcedWalls.IsReinforced(beams))
                    {
                        built.Neighbours.Add(beams);
                        beams.Neighbours.Add(built);
                    }
                }
            }
        }
    }
}

/// <summary>
/// The depth a vessel is rated to: the game takes its weakest piece. Reinforced Walls hold half of what hull of their material does but
/// carry far less, and give way after it, so they do not count.
/// </summary>
[HarmonyPatch(typeof(GridBase), nameof(GridBase.HullRatedDepth), MethodType.Getter)]
public static class RatedDepth
{
    [HarmonyPostfix]
    public static void Postfix(GridBase __instance, ref float __result)
    {
        if (float.IsFinite(__result) && __instance.Beams.Exists(ReinforcedWalls.IsReinforced))
        {
            __result = WeakestHull(__instance) * GameManager.Instance.HullRatedMetresPerPressure;
        }
    }

    private static float WeakestHull(GridBase vessel)
    {
        float weakest = float.PositiveInfinity;
        foreach (Hull piece in vessel.HullPieces)
        {
            if (piece is StructuralHull { IsDestroyed: false } hull && !ReinforcedWalls.IsReinforced(hull))
            {
                weakest = MathF.Min(weakest, hull.MaxPressure);
            }
        }
        return weakest;
    }
}
