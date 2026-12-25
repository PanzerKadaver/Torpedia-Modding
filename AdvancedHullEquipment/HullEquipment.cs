using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>
/// The rules that every piece of hull equipment follows, whatever its family:
/// <list type="number">
/// <item>Power: it draws the power of the mark asked of it, and nothing when it is of no use (<see cref="BasePowerUsage"/>).</item>
/// <item>Working: it works while it is on, powered, and something is asked of it (<see cref="IsWorking"/>).</item>
/// <item>Replacing: another mark of the same family is built over it, as hull pieces are, and takes its place.</item>
/// <item>Placing: its family's rule, and an upright piece stands on solid blocks that no hatch or door may take the place of.</item>
/// <item>Cables: a cable under any of its cells feeds it.</item>
/// <item>One per vessel, for a family that says so.</item>
/// <item>Each frame: its family moves and shows it (<see cref="EquipmentFamily.UpdateAll"/>).</item>
/// </list>
/// All but the first two and the cables hold for the consoles too (<see cref="Consoles.Families"/>). Their other rules are in <see cref="Consoles"/>.
/// </summary>
[HarmonyPatch]
public static class HullEquipment
{
    /// <summary>Every family of the hull. A new one is added here, and nowhere else.</summary>
    public static readonly HullFamily[] Families = [Domes.Sonar, Domes.Magnetron, Antennas.Family, Mast.Family];

    public static HullFamily? Of(string id)
    {
        foreach (HullFamily family in Families)
        {
            if (family.Is(id))
            {
                return family;
            }
        }
        return null;
    }

    public static HullFamily? Of(Light piece) => Of(piece.DefId);

    /// <summary>The family of a thing, on the hull or a console.</summary>
    public static EquipmentFamily? FamilyOf(string id) => (EquipmentFamily?)Of(id) ?? Consoles.Of(id);

    /// <summary>The mark of the work asked of a piece of hull equipment, 0 for anything else.</summary>
    public static int Asked(Light piece) => Of(piece) is { } family ? family.Asked(piece) : 0;

    public static bool IsWorking(Light piece) => piece.IsOnAndPowered && Asked(piece) > 0;

    // ---- Power ----

    /// <summary>
    /// What a piece of hull equipment draws: the power of the mark asked of it, and nothing when it is of no use. A console that
    /// cannot work draws little (<see cref="Consoles.FaultDraw"/>). Every reading of the game, from the network to the voyage
    /// estimate, starts from this number.
    /// </summary>
    [HarmonyPatch(typeof(PoweredDevice), nameof(PoweredDevice.BasePowerUsage), MethodType.Getter)]
    [HarmonyPostfix]
    public static void BasePowerUsage(PoweredDevice __instance, ref float __result)
    {
        if (__instance is Light piece && Of(piece) is { } family)
        {
            __result = Draw(family, piece, __result);
        }
        else if (__result > Consoles.FaultDraw && Consoles.HasFault(__instance))
        {
            __result = Consoles.FaultDraw;
        }
    }

    private static float Draw(HullFamily family, Light piece, float own)
    {
        int asked = family.Asked(piece);
        if (asked <= 0)
        {
            return 0f;
        }
        int mark = family.MarkOf(piece.DefId);
        return asked < mark && GameBoot.Defs.TryFind<ThingDef>(family.IdOf(asked), out ThingDef? lesser) && lesser is PoweredDeviceDef { BasePowerUsage: { } draw } ? draw : own;
    }

    // ---- Replacing ----

    private static readonly Action<GridBase, Structure, bool> _replace =
        AccessTools.Method(typeof(ThingCreator), "Replace", [typeof(GridBase), typeof(Structure), typeof(bool)]).CreateDelegate<Action<GridBase, Structure, bool>>();

    private static readonly Func<GridBase, LocalGridCoord, StructureDef, float, float2, Structure> _place =
        AccessTools.Method(typeof(ThingCreator), "Place", [typeof(GridBase), typeof(LocalGridCoord), typeof(StructureDef), typeof(float), typeof(float2)]).CreateDelegate<Func<GridBase, LocalGridCoord, StructureDef, float, float2, Structure>>();

    /// <summary>Whether the two are different marks of one family.</summary>
    public static bool CanReplace(string def, string existing) => def != existing && FamilyOf(def) is { } family && family.Is(existing);

    /// <summary>What a new piece takes the place of. A wide antenna can stand over two others.</summary>
    public static List<PoweredDevice> Replaced(GridBase? vessel, LocalGridCoord grid, StructureDef def)
    {
        List<PoweredDevice> all = [];
        if (vessel is not null && FamilyOf(def.Id) is { } family)
        {
            foreach (LocalGridCoord cell in family.ReplaceCells(family.MarkOf(def.Id), grid))
            {
                if (PieceIn(vessel, cell, family) is { } old && CanReplace(def.Id, old.DefId) && !all.Contains(old))
                {
                    all.Add(old);
                }
            }
        }
        return all;
    }

    /// <summary>What a cell holds where the family's pieces go: its light for the hull, its device for a console.</summary>
    private static PoweredDevice? PieceIn(GridBase vessel, LocalGridCoord cell, EquipmentFamily family) =>
        family is HullFamily ? (vessel.Exists(cell, out Light light) ? light : null) : vessel.DeviceInCell(cell, out Device device) ? device as PoweredDevice : null;

    [HarmonyPatch(typeof(StructureDef), "AllowUnion")]
    [HarmonyPostfix]
    public static void AllowUnion(StructureDef __instance, Structure existing, ref bool __result)
    {
        if (!__result && existing is PoweredDevice old && CanReplace(__instance.Id, old.DefId))
        {
            __result = true;
        }
    }

    /// <summary>The blueprint is drawn in the place of the old piece, which comes back if the blueprint is cancelled.</summary>
    [HarmonyPatch(typeof(ThingCreator), nameof(ThingCreator.Build), typeof(GridBase), typeof(LocalGridCoord), typeof(StructureDef), typeof(float), typeof(float2))]
    [HarmonyPostfix]
    public static void Build(GridBase vessel, LocalGridCoord grid, StructureDef def, Blueprint? __result)
    {
        // The blueprint can bring back one only: a second one stays in view until the crew has finished.
        if (__result is not null && Replaced(vessel, grid, def) is [{ } old, ..] && FamilyOf(old.DefId) is { HidesReplaced: true })
        {
            old.SetHandleEnabled(0, enabled: false);
            __result.PreReplacementThing = old;
            __result.PreReplacementHandleIndex = 0;
        }
    }

    /// <summary>The old one makes way for the new, and a mirrored piece is built as it was placed.</summary>
    [HarmonyPatch(typeof(ThingCreator), "CreateStructure")]
    [HarmonyPrefix]
    public static bool BeforeCreate(GridBase vessel, LocalGridCoord grid, StructureDef def, float rotation, float2 scale, bool refund, ref Structure? __result, out bool __state)
    {
        __state = TakeOutReplaced(vessel, grid, def, refund);
        if (Of(def.Id) is not { KeepsMirror: true })
        {
            return true;
        }
        __result = vessel.Exists<Light>(grid) ? null : _place(vessel, grid, def, rotation, scale);
        return false;
    }

    /// <summary>The old ones work until the crew has finished, then give their materials back. Returns whether one was switched off.</summary>
    public static bool TakeOutReplaced(GridBase vessel, LocalGridCoord grid, StructureDef def, bool refund)
    {
        bool off = false;
        foreach (PoweredDevice old in Replaced(vessel, grid, def))
        {
            off |= !old.IsOn;
            _replace(vessel, old, refund);
        }
        return off;
    }

    /// <summary>A piece that was switched off stays off.</summary>
    [HarmonyPatch(typeof(ThingCreator), "CreateStructure")]
    [HarmonyPostfix]
    public static void AfterCreate(Structure? __result, bool __state)
    {
        if (__state && __result is PoweredDevice piece)
        {
            piece.IsOn = false;
        }
    }

    // What StructureDef.CanBuild is judging, for the check below, which is not told.
    [ThreadStatic]
    private static StructureDef? _judged;

    /// <summary>The game refuses a device where there is one, before it asks <see cref="AllowUnion"/>. Not a console over another of its family.</summary>
    [HarmonyPatch(typeof(Thing), "DoPlacementCheck")]
    [HarmonyPrefix]
    public static void DoPlacementCheck(LocalGridCoord grid, GridBase? submarine, ref PlacementMode placementModes)
    {
        if (_judged is { } def && submarine is not null && Consoles.Of(def.Id) is not null && submarine.DeviceInCell(grid, out Device old) && CanReplace(def.Id, old.DefId))
        {
            placementModes &= ~PlacementMode.Devices;
        }
    }

    // ---- Placing ----

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.CanBuild), typeof(Grid2), typeof(GridBase), typeof(float))]
    [HarmonyPostfix]
    public static void CanBuild(StructureDef __instance, Grid2 grid, GridBase gridBase, float rotation, ref BuildResult __result)
    {
        _judged = null;
        if (gridBase is not null)
        {
            __result = Judge(__instance, grid, gridBase, rotation, __result);
            __result = __result.CanBuild ? InlineBallasts.Check(__instance, gridBase, grid, __result) : __result;
        }
    }

    /// <summary>For one cell: the family's own rule, and no hollow block (a hatch, a door, a corner) under an upright piece.</summary>
    private static BuildResult Judge(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result)
    {
        if (Of(def.Id) is { } family)
        {
            return family.Mount(def, cell, vessel, rotation, result);
        }
        return result.CanBuild && def is HullDef { IsHollow: true } and not WallDef and not BeamDef && UprightOn(vessel, cell) is { } piece
            ? BuildResult.Fail(GameStrings.FailThingInLocation.AsString(piece)) : result;
    }

    /// <summary>The upright piece that stands on the block in <paramref name="cell"/>, if any.</summary>
    private static Light? UprightOn(GridBase vessel, LocalGridCoord cell)
    {
        foreach ((LocalGridCoord at, bool inHull) in new[] { (cell, true), (cell + Grid2.Up, false) })
        {
            foreach (Structure structure in vessel.GetAllStructures(at))
            {
                if (structure is Light piece && Of(piece) is { Upright: true } family && family.FootInHull == inHull)
                {
                    return piece;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// The rule of the upright pieces, for one cell: it is a solid hull block of its foot (when <paramref name="footInHull"/>), or a
    /// free cell over a solid block; and open water above. A hatch, an airlock or a docking port is hull too, but must stay clear.
    /// </summary>
    public static BuildResult StandUpright(Grid2 grid, GridBase vessel, BuildResult result, bool footInHull, string needs)
    {
        bool solid = vessel.Exists(grid, out Hull block) ? footInHull && IsSolid(block) : vessel.Exists(grid + Grid2.Down, out Hull below) && IsSolid(below);
        if (!solid)
        {
            return BuildResult.Fail(needs);
        }
        return result.CanBuild && vessel.Exists<Hull>(grid + Grid2.Up) ? BuildResult.Fail("Needs open water above") : result;
    }

    public static bool IsSolid(Hull block) => block.AllowMounting && !block.IsHollow;

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.CanBuild), typeof(GridBase))]
    [HarmonyPostfix]
    public static void CanBuildOnVessel(StructureDef __instance, GridBase gridBase, ref BuildResult __result)
    {
        if (__result.CanBuild && FamilyOf(__instance.Id) is { } family && gridBase is not null
            && WhyNot(family, gridBase, __instance, CursorManager.LocalCursorGridCoord, CursorManager.CursorTransform.LocalScale.X < 0f) is { } reason)
        {
            __result = BuildResult.Fail(reason);
        }
    }

    /// <summary>
    /// Why a whole piece cannot go in <paramref name="cell"/>, or null. Only one piece of some families per vessel: the place decides, a
    /// new one can go where it takes the place of every other. Then the family's own rule.
    /// </summary>
    private static string? WhyNot(EquipmentFamily family, GridBase vessel, StructureDef def, LocalGridCoord cell, bool mirrored) =>
        family.OnePerVessel && HasAnother(vessel, family, def, cell) ? $"Only one {family.Name} per vessel" + (family.LastMark > family.FirstMark ? ": build over it to replace it" : "")
        : family.WhyNot(vessel, cell, mirrored);

    /// <summary>No pipe goes where a piece has its own.</summary>
    [HarmonyPatch(typeof(NetworkedThingDef), nameof(NetworkedThingDef.CanBuild), typeof(Grid2), typeof(GridBase), typeof(float))]
    [HarmonyPostfix]
    public static void CanBuildPipe(NetworkedThingDef __instance, Grid2 grid, GridBase gridBase, ref BuildResult __result)
    {
        if (__result.CanBuild && __instance is PipeDef && gridBase is not null && PipeHolderIn(gridBase, grid) is { } holder)
        {
            __result = BuildResult.Fail(GameStrings.FailThingInLocation.AsString(holder));
        }
    }

    private static PoweredDevice? PipeHolderIn(GridBase vessel, LocalGridCoord cell)
    {
        if (Holds(vessel.PeekCell(cell)?.Device) is { } console)
        {
            return console;
        }
        foreach (Structure structure in vessel.GetAllStructures(cell))
        {
            if (Holds(structure) is { } piece)
            {
                return piece;
            }
        }
        return null;

        PoweredDevice? Holds(Structure? structure) => structure is PoweredDevice piece && FamilyOf(piece.DefId) is { } family && family.HoldsPipe(piece, cell) ? piece : null;
    }

    /// <summary>Whether a vessel has or awaits a piece of the family that a new one in <paramref name="cell"/> would not replace.</summary>
    public static bool HasAnother(GridBase? vessel, EquipmentFamily family, StructureDef def, LocalGridCoord cell)
    {
        if (vessel is null || !vessel || !family.Is(def.Id))
        {
            return false;
        }
        foreach (Blueprint blueprint in vessel.Blueprints)
        {
            if ((bool)blueprint && family.Is(blueprint.BuiltDef.Id))
            {
                return true;
            }
        }
        LocalGridCoord[] covered = CellsOf(family, family.MarkOf(def.Id), cell);
        foreach (Device piece in family is HullFamily ? vessel.Lights : vessel.Devices.AsEnumerable())
        {
            if ((bool)piece && family.Is(piece.DefId) && !CellsOf(family, family.MarkOf(piece.DefId), piece.LocalGridCoord).Any(covered.Contains))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The cells a piece of mark <paramref name="mark"/> stands in, from <paramref name="cell"/>.</summary>
    public static LocalGridCoord[] CellsOf(EquipmentFamily family, int mark, LocalGridCoord cell) => [cell, .. family.Extra(mark).Select(way => cell + way)];

    /// <summary>An upright piece is placed upright on the hull, where the game's hull lights hang from it: half a turn.</summary>
    private static bool IsUpright(StructureDef def) => Of(def.Id) is { Upright: true };

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.PlacedRotation), MethodType.Getter)]
    [HarmonyPostfix]
    public static void PlacedRotation(StructureDef __instance, ref float __result)
    {
        if (IsUpright(__instance))
        {
            __result = MathF.PI;
        }
    }

    // Choosing another kind of object resets the cursor's rotation.
    [HarmonyPatch(typeof(CursorManager), nameof(CursorManager.SetCursor), typeof(StructureDef))]
    [HarmonyPostfix]
    public static void SetCursor(StructureDef structureDef)
    {
        if (IsUpright(structureDef))
        {
            CursorManager.CursorTransform.Rotation = MathF.PI;
        }
    }

    [HarmonyPatch(typeof(ThingCreator), nameof(ThingCreator.Build), typeof(GridBase), typeof(LocalGridCoord), typeof(StructureDef), typeof(float), typeof(float2))]
    [HarmonyPrefix]
    public static void BuildUpright(StructureDef def, ref float rotation)
    {
        if (IsUpright(def))
        {
            rotation = MathF.PI;
        }
    }

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.CanBuild), typeof(Grid2), typeof(GridBase), typeof(float))]
    [HarmonyPrefix]
    public static void CanBuildUpright(StructureDef __instance, ref float rotation)
    {
        _judged = __instance;
        if (IsUpright(__instance))
        {
            rotation = MathF.PI;
        }
    }

    // ---- Cables ----

    [HarmonyPatch(typeof(Light), nameof(Light.WritePowerAdjacentCells))]
    [HarmonyPostfix]
    public static void WritePowerAdjacentCells(Light __instance, Span<Grid2> cells, ref int __result)
    {
        if (__result == 1 && Of(__instance) is { } family)
        {
            __result = AddCells(family.Extra(__instance), cells);
        }
    }

    /// <summary>A cable under any cell of a piece will do. Returns the number of cells, the first one included.</summary>
    private static int AddCells(Grid2[] others, Span<Grid2> cells)
    {
        int count = Math.Min(1 + others.Length, cells.Length);
        for (int i = 1; i < count; i++)
        {
            cells[i] = cells[0] + others[i - 1];
        }
        return count;
    }

    // ---- Each frame ----

    [HarmonyPatch(typeof(GridBase), nameof(GridBase.EachFrame))]
    [HarmonyPostfix]
    public static void EachFrame(GridBase __instance, bool __result)
    {
        if (__result)
        {
            UpdateAll(__instance);
        }
    }

    /// <summary>A paused game still draws, and it starts paused after loading: the equipment must show as it is then too.</summary>
    [HarmonyPatch(typeof(SpriteSortSystem), nameof(SpriteSortSystem.ApplyPendingMutations))]
    [HarmonyPrefix]
    public static void BeforeDrawing()
    {
        if (GameManager.GameState == GameState.Paused)
        {
            UpdateEveryVessel();
        }
    }

    private static void UpdateEveryVessel()
    {
        List<GridBase> vessels = GridBaseHandler.AllGridBases;
        for (int i = 0; i < vessels.Count; i++)
        {
            if (vessels[i])
            {
                UpdateAll(vessels[i]);
            }
        }
    }

    // The hull first: a regulator shows what the mast above it does.
    private static void UpdateAll(GridBase vessel)
    {
        foreach (HullFamily family in Families)
        {
            family.UpdateAll(vessel);
        }
        foreach (ConsoleFamily family in Consoles.Families)
        {
            family.UpdateAll(vessel);
        }
    }
}
