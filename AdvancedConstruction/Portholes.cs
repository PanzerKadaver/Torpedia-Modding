using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.InputSystem;
using Torpedia.Rendering;

namespace AdvancedConstruction;

/// <summary>
/// The Reinforced Porthole, centred on the corner of 4 cells or on the side of 2. It is a thing of its own put on Reinforced Walls, with its own
/// damage: the game builds, repairs, saves and takes it down as any structure. To the game it is an attach point, the one kind of structure that
/// fills no slot of its cells: anything else can still go there. The walls only show a hole where it is, and it goes with them.
/// </summary>
[HarmonyPatch]
public static class Portholes
{
    /// <summary>A cell of a porthole, counted from its lower left.</summary>
    public readonly record struct Part(AttachPoint Porthole, Grid2 Cell)
    {
        public StructureDef Whole => Porthole.StructureDef;
    }

    private const string Name = "ReinforcedPorthole";

    // The shapes in the order the key goes through, 4 cells, one above the other, side by side, and where the walls of each start in the picture.
    private static readonly string[] _shapes = [Name, Name + "Tall", Name + "Wide"];

    private static readonly int[] _firstHole = [0, 4, 6];

    private static readonly GameString _needsWall = GameString.GetOrCreate("AdvancedConstruction.PortholeNeedsWall", "Needs a Reinforced Wall without a porthole or a door");

    public static bool IsPorthole(StructureDef? def) => def is AttachPointDef && Array.IndexOf(_shapes, def.Id) >= 0;

    public static bool IsPorthole(Structure structure) => structure is AttachPoint && IsPorthole(structure.StructureDef);

    public static StructureDef? Next(StructureDef whole) =>
        GameBoot.Defs.TryFind<ThingDef>(_shapes[(Array.IndexOf(_shapes, whole.Id) + 1) % _shapes.Length], out ThingDef? next) ? next as StructureDef : null;

    /// <summary>The porthole over a cell.</summary>
    public static Part? At(GridBase vessel, Grid2 cell)
    {
        if (vessel.PeekCell(cell) is { } found)
        {
            foreach (Structure structure in found.StructureList)
            {
                if (structure is AttachPoint porthole && IsPorthole(porthole))
                {
                    return new Part(porthole, cell - (Grid2)porthole.LocalGridCoord);
                }
            }
        }
        return null;
    }

    public static BuildResult Check(StructureDef def, GridBase vessel, Grid2 at, BuildResult game) => IsPorthole(def) ? CanBuild(vessel, at) : game;

    /// <summary>A porthole goes on Reinforced Walls that have none yet, and not behind a door or a corner.</summary>
    private static BuildResult CanBuild(GridBase vessel, Grid2 cell) =>
        vessel.PeekCell(cell) is { Hull: null or Ladder, Beam: { } beam } && ReinforcedWalls.IsReinforced(beam) && At(vessel, cell) is null
            ? BuildResult.Success()
            : BuildResult.Fail(_needsWall);

    /// <summary>If a wall went while the porthole was being built, there is no porthole and the glass comes back.</summary>
    public static bool Finish(GridBase vessel, Grid2 at, StructureDef whole)
    {
        if (whole.LocalGridBounds().TrueForAll(cell => CanBuild(vessel, at + cell).CanBuild))
        {
            return true;
        }
        foreach (ResourceRequirement material in whole.ResourceRequirements)
        {
            material.Create(vessel, at);
        }
        return false;
    }

    /// <summary>Between the coats of paint of its walls.</summary>
    public static void PutInOrder(Structure porthole)
    {
        porthole.DrawOrderInLayer = WallDrawing.PortholeOrder;
        SpriteSortSystem.MarkDirty(porthole);
    }

    /// <summary>A wall under a porthole is gone: the porthole goes too.</summary>
    public static void End(GridBase vessel, Grid2 cell)
    {
        if (At(vessel, cell) is { } part)
        {
            vessel.RefundThenDestroy(part.Porthole);
        }
    }

    /// <summary>The rotate key changes the shape of the porthole in hand. The game turns nothing then: it has no rotation of its own.</summary>
    [HarmonyPatch(typeof(ShipEditor), "HandleStructuresPlacement")]
    [HarmonyPostfix]
    public static void AfterPlacement(ShipEditor __instance)
    {
        if (Controls.RotateStructure.WasPressedThisFrame && IsPorthole(__instance.CurrentStructure) && Next(__instance.CurrentStructure) is { } next)
        {
            ShipEditor.SetConstruction(next);
        }
    }

    /// <summary>The plating of a wall with its part of the hole: the picture of each material has them side by side under its portholes.</summary>
    public static ushort Hole(Hull wall, Part part)
    {
        int column = _firstHole[Array.IndexOf(_shapes, part.Whole.Id)] + part.Cell.y * part.Whole.FootprintWidth + part.Cell.x;
        return WallDrawing.FrameFor(wall.ThingDef, WallDrawing.Plate, new WallPlan.Slice(4f + 200f * column, 4f, 192f, 192f), WallKind.Of(wall)!.Portholes);
    }

    /// <summary>A porthole, or its blueprint, takes the material of the wall under its lower left cell.</summary>
    public static void Dress(Structure porthole, StructureDef shape, Hull wall)
    {
        SpriteFrameDef own = shape.Sprites[0];
        ushort frame = WallDrawing.FrameFor(shape, 0, new WallPlan.Slice(own.X, own.Y, own.W, own.H), WallKind.Of(wall)!.Portholes);
        for (int i = 0; frame != 0 && i < porthole.Sprites?.Length; i++)
        {
            porthole.SetHandleDef(i, frame);
        }
    }

    public static void OnPlan(GridBase vessel, Blueprint plan)
    {
        if (IsPorthole(plan.BuiltDef) && WallSurfaces.At(vessel, plan.LocalGridCoord) is { } wall)
        {
            Dress(plan, plan.BuiltDef, wall);
        }
    }

    /// <summary>The frames of the portholes on a surface, each of them once.</summary>
    public static List<WallPlan.Area> Frames(GridBase vessel, List<Hull> surface) =>
        [.. surface.Select(piece => At(vessel, piece.LocalGridCoord)?.Porthole).OfType<AttachPoint>().Distinct().Select(Frame)];

    /// <summary>The frame of a porthole, in the cells of its vessel: its collider in the data, which is as large as the frame in the pictures.</summary>
    public static WallPlan.Area Frame(AttachPoint porthole)
    {
        ColliderData frame = porthole.StructureDef.Colliders[0];
        float2 middle = porthole.LocalGridCoord.ToVector2() + frame.Centre, half = frame.Extents * 0.5f;
        return new WallPlan.Area(middle.X - half.X, middle.Y - half.Y, middle.X + half.X, middle.Y + half.Y);
    }
}
