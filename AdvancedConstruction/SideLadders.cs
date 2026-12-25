using System.Reflection;
using System.Runtime.CompilerServices;
using System.Reflection.Emit;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ui;
using Torpedia.Util;

namespace AdvancedConstruction;

/// <summary>
/// The crew may step sideways between the top or the bottom rung of a Rung Ladder column and the cell beside it, under the game's
/// own test for leaving a ladder at its ends (VesselNav.IsFaceEnd). Never from one ladder to the next.
/// The runtime can copy a small method into its callers, where a patch on it is never run. Each patch here sits in a method too large for
/// that, or with a stackalloc, or at the call site. They add steps to the game's search, and never change what a step costs.
/// </summary>
[HarmonyPatch, HarmonyPatchCategory(Category)]
public static class SideLadders
{
    /// <summary>Patched apart from the rest of the mod: every patch class in here has it.</summary>
    public const string Category = "side-ladders";

    public static readonly int[] Sides = [-1, 1];

    private static readonly AccessTools.FieldRef<TripSearchBuffers, VesselNav[]> _navs = AccessTools.FieldRefAccess<TripSearchBuffers, VesselNav[]>("Navs");

    // TripSearchBuffers.FaceOf: a vessel's face space is its slot + 128.
    private const int FaceSlots = 128;

    public static bool IsColumnEnd(ref VesselNav nav, Grid2 ladder) =>
        nav.IsFacePlace(ladder) && (!nav.IsFacePlace(ladder + Grid2.Up) || !nav.IsFacePlace(ladder + Grid2.Down));

    /// <summary>Whether one may step between <paramref name="ladder"/> and <paramref name="inside"/>, the cell beside it.</summary>
    public static bool IsSideEnd(ref VesselNav nav, Grid2 inside, Grid2 ladder) =>
        inside.y == ladder.y && Math.Abs(inside.x - ladder.x) == 1 && nav.AdmitsClimb && IsColumnEnd(ref nav, ladder) && nav.IsFaceEnd(inside, ladder);

    private static readonly Type _graph = AccessTools.TypeByName("Torpedia.TripGraph");

    /// <summary>
    /// TripGraph is an internal struct. The patches take it as <c>ref byte</c>, its first byte: no copy. Its fields are read at their
    /// offsets, measured once on a boxed test instance; its methods are called through function pointers, with the struct as <c>this</c>.
    /// </summary>
    private sealed class Box
    {
        public byte Data;
    }

    private delegate bool Probe(ref byte at, int offset);

    private static int OffsetOf(string field, object sentinel, Probe found)
    {
        object box = RuntimeHelpers.GetUninitializedObject(_graph);
        AccessTools.Field(_graph, field).SetValue(box, sentinel);
        ref byte data = ref Unsafe.As<Box>(box).Data;
        int size = (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(_graph).Invoke(null, null)!;
        int at = -1;
        for (int offset = 0; offset < size; offset += 4)
        {
            if (found(ref Unsafe.Add(ref data, offset), offset))
            {
                if (at >= 0)
                {
                    throw new InvalidOperationException($"SideLadders: TripGraph.{field} found twice");
                }
                at = offset;
            }
        }
        return at >= 0 ? at : throw new InvalidOperationException($"SideLadders: TripGraph.{field} not found");
    }

    private const int Sentinel = 0x5EA1C0DE;

    public static readonly int FromSlotOffset = Checked(OffsetOf("_fromSlot", Sentinel, (ref byte at, int _) => Unsafe.As<byte, int>(ref at) == Sentinel));

    /// <summary>The offset of _fromSlot, checked the other way: a value written there is the one reflection reads.</summary>
    private static int Checked(int offset)
    {
        object box = RuntimeHelpers.GetUninitializedObject(_graph);
        Unsafe.As<byte, int>(ref Unsafe.Add(ref Unsafe.As<Box>(box).Data, offset)) = 4242;
        return AccessTools.Field(_graph, "_fromSlot").GetValue(box) is 4242 ? offset : throw new InvalidOperationException("SideLadders: TripGraph._fromSlot offset does not read back");
    }

    private static readonly TripSearchBuffers _probe = (TripSearchBuffers)RuntimeHelpers.GetUninitializedObject(typeof(TripSearchBuffers));

    public static readonly int BuffersOffset = OffsetOf("_buffers", _probe, (ref byte at, int offset) => offset % Unsafe.SizeOf<nint>() == 0 && ReferenceEquals(Unsafe.As<byte, object>(ref at), _probe));

    private static unsafe readonly delegate*<ref byte, int, Grid2, bool> _allows =
        (delegate*<ref byte, int, Grid2, bool>)Pointer("Allows", typeof(bool), typeof(int), typeof(Grid2));

    private static unsafe readonly delegate*<ref byte, Span<NavNodeEdge>, int, int, Grid2, float, TripEdgeKind, int> _add =
        (delegate*<ref byte, Span<NavNodeEdge>, int, int, Grid2, float, TripEdgeKind, int>)Pointer("Add", typeof(int), typeof(Span<NavNodeEdge>), typeof(int), typeof(int), typeof(Grid2), typeof(float), typeof(TripEdgeKind));

    /// <summary>A call through a pointer is not checked: a method that no longer looks the same must fail here.</summary>
    private static nint Pointer(string method, Type returns, params Type[] takes) =>
        AccessTools.Method(_graph, method, takes) is { IsStatic: false } found && found.ReturnType == returns
            ? found.MethodHandle.GetFunctionPointer()
            : throw new MissingMethodException("TripGraph", method);

    private static int FromSlot(ref byte graph) => Unsafe.As<byte, int>(ref Unsafe.Add(ref graph, FromSlotOffset));

    private static TripSearchBuffers Buffers(ref byte graph) => Unsafe.As<byte, TripSearchBuffers>(ref Unsafe.Add(ref graph, BuffersOffset));

    /// <summary>The game's own TripGraph.Allows then TripGraph.Add, on the game's struct.</summary>
    private static unsafe int AddStep(ref byte graph, Span<NavNodeEdge> edges, int count, int space, Grid2 to, float cost) =>
        _allows(ref graph, space, to) ? _add(ref graph, edges, count, space, to, cost, TripEdgeKind.Step) : count;

    /// <summary>The steps to both sides of a cell, <paramref name="off"/> the ladder in it or onto one beside it. Returns how many edges there are then.</summary>
    private static int AddSteps(ref byte graph, ref VesselNav nav, Grid2 cell, Span<NavNodeEdge> edges, int count, int space, bool off)
    {
        foreach (int side in Sides)
        {
            Grid2 to = new(cell.x + side, cell.y);
            if (off ? IsSideEnd(ref nav, to, cell) : IsSideEnd(ref nav, cell, to))
            {
                count = AddStep(ref graph, edges, count, space, to, nav.FaceStepCost);
            }
        }
        return count;
    }

    /// <summary>
    /// Off a ladder: after TripGraph.AddExitsThrough, which FaceEdges calls last for a ladder cell (and AddExits for the portals of
    /// rooms). The ladder's face space is TripGraph._fromSlot, set by Neighbours.
    /// </summary>
    [HarmonyPatch, HarmonyPatchCategory(Category)]
    public static class OffTheLadder
    {
        public static MethodBase TargetMethod() => AccessTools.Method(_graph, "AddExitsThrough");

        public static void Postfix(ref byte __instance, ref VesselNav nav, Grid2 cell, Span<NavNodeEdge> edges, ref int __result)
        {
            if (IsColumnEnd(ref nav, cell) && FromSlot(ref __instance) is var face && face >= FaceSlots)
            {
                __result = AddSteps(ref __instance, ref nav, cell, edges, __result, face - FaceSlots, off: true);
            }
        }
    }

    /// <summary>Onto a ladder: after TripGraph.VesselEdges, the edges from a cell inside a vessel, in the space of its slot.</summary>
    [HarmonyPatch, HarmonyPatchCategory(Category)]
    public static class OntoTheLadder
    {
        public static MethodBase TargetMethod() => AccessTools.Method(_graph, "VesselEdges");

        public static void Postfix(ref byte __instance, int slot, Grid2 cell, Span<NavNodeEdge> edges, ref int __result)
        {
            ref VesselNav nav = ref _navs(Buffers(ref __instance))[slot];
            __result = AddSteps(ref __instance, ref nav, cell, edges, __result, slot + FaceSlots, off: false);
        }
    }

    /// <summary>A step as the crew walk it: a side step, else the game's StepGate.Step.</summary>
    public static NavBlock Step(in NavCell from, Grid2 to, bool toFace, PathfindCells mobility)
    {
        if (from.Space is GridBase vessel && from.Face != toFace)
        {
            VesselNav nav = VesselNav.OnMainThread(vessel, mobility);
            if (from.Face ? IsSideEnd(ref nav, to, from.Cell) : IsSideEnd(ref nav, from.Cell, to))
            {
                return NavBlock.None;
            }
        }
        return StepGate.Step(in from, to, toFace, mobility);
    }

    /// <summary>The crew check each step in Agent.HandleEnteringNewGridCell: its call to StepGate.Step goes to <see cref="Step"/>.</summary>
    [HarmonyPatch, HarmonyPatchCategory(Category)]
    public static class WalkSideSteps
    {
        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Agent), "HandleEnteringNewGridCell");

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) =>
            Redirects.One(code, AccessTools.Method(typeof(StepGate), nameof(StepGate.Step), [typeof(NavCell).MakeByRefType(), typeof(Grid2), typeof(bool), typeof(PathfindCells)]),
                AccessTools.Method(typeof(SideLadders), nameof(Step)), TargetMethod());
    }

    private static bool HasLadder(GridBase vessel, int x, int y) => vessel.HasHullLadder(new LocalGridCoord(x, y));

    /// <summary>A cell beside the top or the bottom rung, outside the rooms. Read from the vessel: the precheck may run off the main thread.</summary>
    public static bool IsReachSideEnd(GridBase vessel, Grid2 cell)
    {
        if (vessel.IsRoom(new LocalGridCoord(cell.x, cell.y)) || HasLadder(vessel, cell.x, cell.y))
        {
            return false;
        }
        return Sides.Any(side => HasLadder(vessel, cell.x + side, cell.y) && (!HasLadder(vessel, cell.x + side, cell.y + 1) || !HasLadder(vessel, cell.x + side, cell.y - 1)));
    }

    public static bool LeavesOrSideEnd(bool leaves, GridBase vessel, Grid2 cell) => leaves || IsReachSideEnd(vessel, cell);

    /// <summary>
    /// The precheck's flood leaves a region where TripReach.Leaves(vessel, reach, portals, cell, width, height) says so, or beside a
    /// ladder column's end: written in TripReach.Flood after that call, with the vessel and the cell loaded as Flood loads them for it.
    /// </summary>
    [HarmonyPatch, HarmonyPatchCategory(Category)]
    public static class LeaveBySide
    {
        public static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Torpedia.TripReach"), "Flood");

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod)
        {
            MethodInfo leaves = AccessTools.Method(__originalMethod.DeclaringType, "Leaves");
            List<CodeInstruction> list = [.. code];
            int at = list.FindIndex(instruction => instruction.Calls(leaves));
            if (at < 6 || list.FindLastIndex(instruction => instruction.Calls(leaves)) != at || list[at - 6] is not { } vessel || list[at - 3] is not { } cell
                || !(vessel.IsLdloc() || vessel.IsLdarg()) || !(cell.IsLdloc() || cell.IsLdarg()))
            {
                throw new InvalidOperationException("SideLadders: TripReach.Flood does not call Leaves once with the vessel and the cell in locals");
            }
            list.InsertRange(at + 1, [vessel.Clone(), cell.Clone(), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SideLadders), nameof(LeavesOrSideEnd)))]);
            return list;
        }
    }

    /// <summary>The game's path view (the green lines): after its walk paths and ladder links up and down, the side steps.</summary>
    [HarmonyPatch(typeof(GridBase), nameof(GridBase.DrawPathingOverlay))]
    [HarmonyPostfix]
    public static void AfterPaths(GridBase __instance) => DrawSideLinks(__instance);

    private static void DrawSideLinks(GridBase vessel)
    {
        VesselNav nav = VesselNav.OnMainThread(vessel, PathfindCells.Water | PathfindCells.Air);
        float thickness = UiMetrics.Hairline(GameSettings.Current.LineThickness * 2);
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        for (int y = 0; y < (int)vessel.GridSize.Y; y++)
        {
            for (int x = 0; x < (int)vessel.GridSize.X; x++)
            {
                foreach (int side in Sides)
                {
                    if (IsSideEnd(ref nav, new Grid2(x + side, y), new Grid2(x, y)))
                    {
                        float2 from = WorldDraw.WorldToScreen(vessel.AsWorldPosition(new LocalGridCoord(x, y)));
                        float2 to = WorldDraw.WorldToScreen(vessel.AsWorldPosition(new LocalGridCoord(x + side, y)));
                        list.AddLine(in from, in to, Colors.Green, thickness);
                    }
                }
            }
        }
    }
}
