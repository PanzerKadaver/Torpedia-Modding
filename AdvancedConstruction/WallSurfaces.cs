using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// The surfaces that Reinforced Walls make: walls of one kind that touch, doors or not. They are drawn as a whole (<see cref="WallDrawing"/>).
/// For the pressure a surface is cut into compartments, as the game cuts its rooms: a door or a hatch parts them, open or closed.
/// </summary>
public static class WallSurfaces
{
    // The share of the longer row that two rows must have in common to be one wall.
    private const float Overlap = 0.6f;

    /// <summary>The surface that <paramref name="start"/> belongs to: pieces of the same kind, side by side.</summary>
    public static List<Hull> Surface(GridBase vessel, Hull start) => Around(vessel, start, _ => true);

    /// <summary>The part of its surface that a piece shares its load with. The pieces behind a door or an airlock are a part of their own.</summary>
    public static List<Hull> Compartment(GridBase vessel, Hull start)
    {
        Hull? door = Doorway(start.LocalGridCoord);
        return Around(vessel, start, cell => ReferenceEquals(Doorway(cell), door));

        Hull? Doorway(Grid2 cell) => vessel.PeekCell(cell)?.Hull is { } hull && IsFrame(hull) ? hull : null;
    }

    /// <summary>Doors, hatches, airlocks and docking ports.</summary>
    public static bool IsFrame(Hull? piece) => piece is Door or Airlock or DockingPort;

    public static bool IsDoorway(GridBase vessel, Grid2 cell) => IsFrame(vessel.PeekCell(cell)?.Hull);

    private static List<Hull> Around(GridBase vessel, Hull start, Func<Grid2, bool> enters)
    {
        WallKind? kind = WallKind.Of(start);
        List<Hull> pieces = [start];
        HashSet<Hull> seen = [start];
        for (int i = 0; i < pieces.Count; i++)
        {
            foreach (Grid2 side in Grid2.Cardinals)
            {
                Grid2 cell = (Grid2)pieces[i].LocalGridCoord + side;
                if (At(vessel, cell) is { } next && WallKind.Of(next) == kind && enters(cell) && seen.Add(next))
                {
                    pieces.Add(next);
                }
            }
        }
        return pieces;
    }

    /// <summary>The Reinforced Wall in a cell, or the wall that stands for it.</summary>
    public static Hull? At(GridBase vessel, Grid2 cell) => vessel.PeekCell(cell) switch
    {
        { Beam: { } beam } when WallKind.Of(beam) is not null => beam,
        { Wall: { } wall } when WallKind.Of(wall) is not null => wall,
        _ => null,
    };

    /// <summary>
    /// A surface cut into parts that each look like one wall: a row joins the part below it when they mostly overlap. So a small pit
    /// under a long deck is a wall of its own, and does not shift the deck's curve.
    /// </summary>
    public static List<List<Hull>> Parts(List<Hull> surface)
    {
        List<(int Left, int Right, int Top, List<Hull> Pieces)> parts = [];
        foreach (IGrouping<int, Hull> row in surface.GroupBy(piece => piece.LocalGridCoord.Y).OrderBy(row => row.Key))
        {
            List<List<Hull>> runs = [];
            foreach (Hull piece in row.OrderBy(piece => piece.LocalGridCoord.X))
            {
                // One cell of another wall does not cut a deck in two.
                if (runs.Count == 0 || runs[^1][^1].LocalGridCoord.X < piece.LocalGridCoord.X - 2)
                {
                    runs.Add([]);
                }
                runs[^1].Add(piece);
            }
            foreach (List<Hull> run in runs)
            {
                int left = run[0].LocalGridCoord.X, right = run[^1].LocalGridCoord.X;
                int below = parts.FindIndex(part => part.Top == row.Key - 1
                    && Math.Min(part.Right, right) - Math.Max(part.Left, left) + 1 >= Overlap * (Math.Max(part.Right - part.Left, right - left) + 1));
                if (below < 0)
                {
                    parts.Add((left, right, row.Key, run));
                    continue;
                }
                List<Hull> pieces = parts[below].Pieces;
                pieces.AddRange(run);
                parts[below] = (Math.Min(parts[below].Left, left), Math.Max(parts[below].Right, right), row.Key, pieces);
            }
        }
        return [.. parts.Select(part => part.Pieces)];
    }

    private static int Height(List<Hull> part) => part.Max(piece => piece.LocalGridCoord.Y) - part.Min(piece => piece.LocalGridCoord.Y) + 1;

    /// <summary>One row that opens on a wider part, a hatch or a pit: it stays as dark as the edge it opens on.</summary>
    public static bool IsPassage(List<Hull> part, List<List<Hull>> parts) => Height(part) == 1 && parts.Exists(other =>
        other.Count(piece => Math.Abs(piece.LocalGridCoord.Y - part[0].LocalGridCoord.Y) == 1
            && piece.LocalGridCoord.X >= part[0].LocalGridCoord.X - 1 && piece.LocalGridCoord.X <= part[^1].LocalGridCoord.X + 1) >= part.Count
        && other.Max(piece => piece.LocalGridCoord.X) - other.Min(piece => piece.LocalGridCoord.X) + 1 > part.Count);
}
