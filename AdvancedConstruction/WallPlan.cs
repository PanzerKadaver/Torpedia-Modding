using Brutal.Numerics;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// The plan of a surface of Reinforced Walls: which part of which picture goes where. The beams are worked out by <see cref="PlainFrame"/>, or
/// by <see cref="WeldedFrame"/>, and make way for the portholes (<see cref="MakingWay"/>). <see cref="WallDrawing"/> puts it on the pieces.
/// Lengths are in cells, a cell going from -0.5 to 0.5 around its place.
/// </summary>
public static class WallPlan
{
    public readonly record struct Area(float Left, float Bottom, float Right, float Top)
    {
        public float2 Size => new(Right - Left, Top - Bottom);

        public float2 Middle => new((Left + Right) * 0.5f, (Bottom + Top) * 0.5f);

        public bool Contains(float2 at) => at.X > Left && at.X < Right && at.Y > Bottom && at.Y < Top;
    }

    /// <summary>The part of a picture to show, in pixels from its lower left.</summary>
    public readonly record struct Slice(float X, float Y, float W, float H);

    public enum Coat { Bar, Rib, Shade }

    public readonly record struct Picture(Coat Coat, Area Area, Slice Slice);

    // The pictures, in Textures. An upright beam is 8 cells high, a crosswise one 4 cells long, both 1 across.
    internal const float Pixels = 192f, ShadePixels = 1024f;

    // How far a beam shows from its middle, its soft shadow included, for a thickness of 1.
    private const float RibReach = 0.38f;

    /// <summary>The middle of each upright beam of a surface: spread evenly over all of it, so they run on from deck to deck.</summary>
    public static float[] Ribs(int left, int width)
    {
        int count = Math.Max(1, (int)MathF.Round(width / 2.2f));
        return [.. Enumerable.Range(0, count).Select(i => left - 0.5f + width * (i + 0.5f) / count)];
    }

    /// <summary>The same beams, once they have made way for the portholes.</summary>
    public static float[] Ribs(List<Hull> surface, List<Area> portholes) => Ribs(surface, new MakingWay(Thickness(surface), portholes));

    private static float[] Ribs(List<Hull> surface, MakingWay way)
    {
        (Grid2 low, Grid2 high) = Bounds(surface);
        return way.StepAside(Ribs(low.x, high.x - low.x + 1), new Area(low.x - 0.5f, low.y - 0.5f, high.x + 0.5f, high.y + 0.5f));
    }

    /// <summary>Whether an upright beam, its shadow included, covers a part of a column of cells.</summary>
    public static bool ShowsRib(float[] ribs, int x) => Array.Exists(ribs, middle => MathF.Abs(middle - x) < 0.5f + RibReach);

    /// <summary>The middle and the thickness of each crosswise beam of a deck: closer together and thinner at the top and the bottom.</summary>
    public static (float Middle, float Thick)[] Bars(int low, int height)
    {
        int count = height > 1 ? Math.Max(1, (int)MathF.Round(height / 2f)) : 0;
        return [.. Enumerable.Range(1, count).Select(i => MathF.Sin(MathF.PI * (i / (count + 1f) - 0.5f)))
            .Select(slope => (low - 0.5f + (slope * 0.5f + 0.5f) * height, Thickness(height) * MathF.Sqrt(MathF.Max(0.2f, 1f - slope * slope))))];
    }

    private static float Thickness(int height) => MathF.Min(1.35f, 0.8f + 0.12f * height);

    /// <summary>The beams of a surface are as thick as those of its highest part.</summary>
    private static float Thickness(List<Hull> surface) => Thickness(WallSurfaces.Parts(surface).Max(Height));

    private static int Height(List<Hull> part) => Bounds(part) is var (from, to) ? to.y - from.y + 1 : 0;

    /// <summary>All the pictures of a surface but its plating. Without room to make way for a porthole, an upright beam stops at its frame and a crosswise one is left out.</summary>
    public static List<Picture> Plan(List<Hull> surface, List<Area> portholes)
    {
        List<List<Hull>> parts = WallSurfaces.Parts(surface);
        float size = Thickness(surface);
        MakingWay way = new(size, portholes);
        float[] ribs = Ribs(surface, way);
        WallKind? kind = WallKind.Of(surface[0]);
        IEnumerable<Picture> beams = kind?.Welded == true ? new WeldedFrame(parts, ribs, size, way).Plan() : new PlainFrame(parts, ribs, size, way, portholes, kind?.Uprights ?? 1).Plan();
        return [.. beams, .. parts.SelectMany(part => Shade(part, parts))];
    }

    private static IEnumerable<Picture> Shade(List<Hull> part, List<List<Hull>> parts)
    {
        (Grid2 from, Grid2 to) = Bounds(part);
        // A passage takes the darkest edge of the shade all over.
        float scale = WallSurfaces.IsPassage(part, parts) ? 4f : ShadePixels / Height(part);
        return Visible(new Area(from.x - 0.5f, from.y - 0.5f, to.x + 0.5f, to.y + 0.5f), Cells(part), []).Select(area => new Picture(Coat.Shade, area,
            new Slice(0f, (area.Bottom - from.y + 0.5f) * scale, 8f, area.Size.Y * scale)));
    }

    /// <summary>What can be seen of a picture through the cells of a wall, in as few pieces as can be: one, when nothing is in the way.</summary>
    public static List<Area> Visible(Area whole, HashSet<Grid2> cells, List<Area> openings)
    {
        float[] across = Cuts(whole.Left, whole.Right, openings.SelectMany(area => new[] { area.Left, area.Right }));
        float[] up = Cuts(whole.Bottom, whole.Top, openings.SelectMany(area => new[] { area.Bottom, area.Top }));
        List<Area> done = [], below = [];
        for (int y = 1; y < up.Length; y++)
        {
            List<Area> row = [];
            for (int x = 1; x < across.Length; x++)
            {
                Area area = new(across[x - 1], up[y - 1], across[x], up[y]);
                float2 middle = area.Middle;
                if (!cells.Contains(new Grid2((int)MathF.Round(middle.X), (int)MathF.Round(middle.Y))) || openings.Exists(opening => opening.Contains(middle)))
                {
                    continue;
                }
                if (row.Count > 0 && row[^1].Right == area.Left)
                {
                    row[^1] = row[^1] with { Right = area.Right };
                }
                else
                {
                    row.Add(area);
                }
            }
            // As wide as the one below: they are one.
            for (int i = 0; i < row.Count; i++)
            {
                int same = below.FindIndex(area => area.Left == row[i].Left && area.Right == row[i].Right);
                if (same >= 0)
                {
                    row[i] = row[i] with { Bottom = below[same].Bottom };
                    below.RemoveAt(same);
                }
            }
            done.AddRange(below);
            below = row;
        }
        return [.. done, .. below];

        static float[] Cuts(float from, float to, IEnumerable<float> more) =>
            [.. Enumerable.Range((int)MathF.Floor(from), (int)MathF.Ceiling(to - from) + 2).Select(cell => cell + 0.5f).Concat(more).Where(at => at > from && at < to).Append(from).Append(to).Distinct().Order()];
    }

    internal static HashSet<Grid2> Cells(List<Hull> pieces) => [.. pieces.Select(piece => (Grid2)piece.LocalGridCoord)];

    internal static (Grid2 Low, Grid2 High) Bounds(List<Hull> pieces) =>
        (new Grid2(pieces.Min(piece => piece.LocalGridCoord.X), pieces.Min(piece => piece.LocalGridCoord.Y)), new Grid2(pieces.Max(piece => piece.LocalGridCoord.X), pieces.Max(piece => piece.LocalGridCoord.Y)));
}
