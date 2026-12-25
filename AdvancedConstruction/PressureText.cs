using System.Runtime.CompilerServices;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.Ui;
using Torpedia.Util;

namespace AdvancedConstruction;

/// <summary>
/// The Pressure view writes a number on every piece. The Reinforced Walls of a compartment share one load, so they get one
/// number, however many decks they cover: outside the vessel, with a line to one of them that is on the screen.
/// Where a door stands before a wall, only the door writes its number.
/// </summary>
[HarmonyPatch(typeof(StructuralHull), nameof(StructuralHull.DrawPressureColored))]
public static class PressureText
{
    // In cells: from the last piece crossed to the number, and the room a number keeps around it.
    private const float Gap = 1.5f, RoomX = 2.5f, RoomY = 1.5f;

    // What a line would rather avoid, counted in cells of hull crossed.
    private const float OtherWall = 6f, OtherNumber = 50f, OnBeam = 1f, Sideways = 1f, OffCentre = 0.15f;

    // In pixels: how close to the edge of the screen a number may come.
    private const float ScreenMargin = 70f;

    private const long RefreshMilliseconds = 500;

    /// <summary>A vessel's numbers: for each beam that writes one, the way from it to the number.</summary>
    private sealed class Numbers
    {
        public Dictionary<StructuralHull, float2> ByBeam = [];

        public long Until;
    }

    private static readonly ConditionalWeakTable<GridBase, Numbers> _numbers = [];

    /// <param name="inView">The beams a line may start from.</param>
    public static Dictionary<StructuralHull, float2> Plan(GridBase vessel, Func<StructuralBeam, bool> inView)
    {
        List<List<Hull>> walls = [];
        HashSet<Hull> seen = [];
        foreach (StructuralBeam beam in vessel.Beams)
        {
            if (ReinforcedWalls.IsReinforced(beam) && !seen.Contains(beam) && !WallSurfaces.IsDoorway(vessel, beam.LocalGridCoord))
            {
                walls.Add(WallSurfaces.Compartment(vessel, beam));
                seen.UnionWith(walls[^1]);
            }
        }

        Dictionary<StructuralHull, float2> numbers = [];
        if (walls.Count == 0)
        {
            return numbers;
        }
        List<(float2 From, float2 To)> lines = [];
        HashSet<Grid2> built = Built(vessel);
        Grid2 low = new(built.Min(cell => cell.x), built.Min(cell => cell.y)), high = new(built.Max(cell => cell.x), built.Max(cell => cell.y));
        Dictionary<Grid2, int> wallAt = [];
        for (int i = 0; i < walls.Count; i++)
        {
            walls[i].ForEach(piece => wallAt[piece.LocalGridCoord] = i);
        }
        // The smallest walls have the least choice: they go first.
        foreach (List<Hull> wall in walls.OrderBy(wall => wall.Count).ThenBy(wall => wall[0].LocalGridCoord.X))
        {
            List<Hull> surface = WallSurfaces.Surface(vessel, wall[0]);
            float[] ribs = WallPlan.Ribs(surface, Portholes.Frames(vessel, surface));
            float2 middle = new((float)wall.Average(piece => piece.LocalGridCoord.X), (float)wall.Average(piece => piece.LocalGridCoord.Y));
            (StructuralHull? Beam, float2 Way, float Cost) best = (null, default, float.MaxValue);
            foreach (StructuralBeam beam in wall.OfType<StructuralBeam>().Where(inView))
            {
                float2 from = beam.LocalGridCoord.ToVector2(), off = from - middle;
                float cost = OffCentre * (MathF.Abs(off.X) + MathF.Abs(off.Y));
                cost += WallPlan.ShowsRib(ribs, beam.LocalGridCoord.X) ? OnBeam : 0f;
                foreach (Grid2 side in Grid2.Cardinals)
                {
                    (int length, float crossed) = Cross(beam.LocalGridCoord, side);
                    float2 way = side.ToVector2() * (length + Gap);
                    float total = cost + crossed + (side.x != 0 ? Sideways : 0f) + OtherNumber * lines.Count(line => Clash(from, from + way, line.From, line.To));
                    if (total < best.Cost)
                    {
                        best = (beam, way, total);
                    }
                }
            }
            if (best.Beam is { } writer)
            {
                float2 from = writer.LocalGridCoord.ToVector2();
                numbers[writer] = best.Way;
                lines.Add((from, from + best.Way));
            }
        }
        return numbers;

        // How far the vessel goes from a cell towards a side, with room for a number after it, and what a line would cross.
        (int Length, float Crossed) Cross(Grid2 from, Grid2 side)
        {
            Grid2 across = new(side.y, side.x);
            int length = 0, own = wallAt.GetValueOrDefault(from, -1);
            float crossed = 0f;
            Grid2 at = from + side;
            for (int step = 1; at.x >= low.x && at.x <= high.x && at.y >= low.y && at.y <= high.y; step++, at += side)
            {
                bool here = built.Contains(at);
                if (here || built.Contains(at + across) || built.Contains(at - across))
                {
                    length = step;
                }
                crossed += !here ? 0f : wallAt.TryGetValue(at, out int other) && other != own ? OtherWall : 1f;
            }
            return (length, crossed);
        }
    }

    private static HashSet<Grid2> Built(GridBase vessel)
    {
        HashSet<Grid2> cells = [];
        foreach (Hull piece in vessel.HullPieces)
        {
            cells.UnionWith(piece.GridBounds.CachedGrids);
        }
        foreach (Device device in vessel.Devices)
        {
            cells.UnionWith(device.GridBounds.CachedGrids);
        }
        foreach (Wall wall in vessel.Walls)
        {
            cells.Add(wall.LocalGridCoord);
        }
        return cells;
    }

    /// <summary>Two numbers too close to each other, or a line that runs through the other's number.</summary>
    private static bool Clash(float2 from, float2 to, float2 otherFrom, float2 otherTo) => Near(from, to, otherTo) || Near(otherFrom, otherTo, to);

    private static bool Near(float2 from, float2 to, float2 number) =>
        number.X > MathF.Min(from.X, to.X) - RoomX && number.X < MathF.Max(from.X, to.X) + RoomX
        && number.Y > MathF.Min(from.Y, to.Y) - RoomY && number.Y < MathF.Max(from.Y, to.Y) + RoomY;

    [HarmonyPrefix]
    public static bool Before(StructuralHull __instance, out Bounds? __state)
    {
        __state = null;
        return !ReinforcedWalls.IsReinforced(__instance) || MoveNumber(__instance, out __state);
    }

    /// <summary>The game writes at the centre of the piece's bounds, so they are moved for the time of the call.</summary>
    /// <returns>Whether this beam writes the number of its compartment.</returns>
    private static bool MoveNumber(StructuralHull beam, out Bounds? own)
    {
        own = null;
        if (beam.Parent is not { } vessel || !NumbersOf(vessel).TryGetValue(beam, out float2 way))
        {
            return false;
        }
        own = beam.Bounds;
        beam.Bounds = new Bounds(new float3(DrawLine(beam, way), 0f), float3.Zero);
        return true;
    }

    [HarmonyFinalizer]
    public static void After(StructuralHull __instance, Bounds? __state)
    {
        if (__state is { } bounds)
        {
            __instance.Bounds = bounds;
        }
    }

    private static Dictionary<StructuralHull, float2> NumbersOf(GridBase vessel)
    {
        Numbers numbers = _numbers.GetOrCreateValue(vessel);
        if (Environment.TickCount64 >= numbers.Until)
        {
            numbers.ByBeam = Plan(vessel, IsInView);
            numbers.Until = Environment.TickCount64 + RefreshMilliseconds;
        }
        return numbers.ByBeam;
    }

    private static float2 ToScreen(StructuralHull beam, float2 offset) =>
        WorldDraw.WorldToScreen(beam.OverlayTilt.ToDrawn(beam.Transform.Position + RocketMath.Rotate(offset, beam.Transform.Rotation)));

    private static bool IsInView(StructuralBeam beam)
    {
        float2 at = ToScreen(beam, float2.Zero);
        float margin = ScreenMargin * UiMetrics.UiScale;
        return at.X > margin && at.X < Screen.Width - margin && at.Y > margin && at.Y < Screen.Height - margin;
    }

    /// <summary>Draws the line from a beam towards its number.</summary>
    /// <returns>The way to the number, shorter when it would leave the screen.</returns>
    private static float2 DrawLine(StructuralHull beam, float2 way)
    {
        float scale = UiMetrics.UiScale;
        float2 from = ToScreen(beam, float2.Zero), to = ToScreen(beam, way);
        way *= Visible(from, to, new float2(Screen.Width, Screen.Height), ScreenMargin * scale);
        to = ToScreen(beam, way);

        float2 line = to - from;
        float length = MathF.Sqrt(line.X * line.X + line.Y * line.Y), room = (MathF.Abs(line.X) > MathF.Abs(line.Y) ? 38f : 26f) * scale;
        float4 ink = GameManager.GetPressureGradient(beam.PressureRatio), edge = new(0f, 0f, 0f, 0.8f);
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        if (length > room)
        {
            float2 end = to - line * (room / length);
            list.AddLine(in from, in end, ImGui.ColorConvertFloat4ToU32(in edge), WorldDraw.LineWidth + 3f * scale);
            list.AddLine(in from, in end, ImGui.ColorConvertFloat4ToU32(in ink), WorldDraw.LineWidth);
        }
        list.AddCircleFilled(in from, 6.5f * scale, ImGui.ColorConvertFloat4ToU32(in edge));
        list.AddCircleFilled(in from, 4.5f * scale, ImGui.ColorConvertFloat4ToU32(in ink));
        return way;
    }

    /// <summary>The part of a line to keep so that its end stays on the screen, when its start is there.</summary>
    public static float Visible(float2 from, float2 to, float2 screen, float margin)
    {
        float Part(float start, float end, float size) =>
            start < margin || start > size - margin ? 1f
            : end < margin ? (start - margin) / (start - end)
            : end > size - margin ? (size - margin - start) / (end - start)
            : 1f;
        return MathF.Min(Part(from.X, to.X, screen.X), Part(from.Y, to.Y, screen.Y));
    }
}
