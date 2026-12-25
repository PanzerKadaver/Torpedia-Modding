using Torpedia;
using static AdvancedConstruction.WallPlan;

namespace AdvancedConstruction;

/// <summary>
/// The beams of a plain wall: the upright ones, each in one picture from the bottom to the top, stand over the ends of the crosswise ones,
/// each in one picture from an upright beam to the next. A beam is never cut at the side of a cell, so there is no seam to hide.
/// </summary>
public sealed class PlainFrame(List<List<Hull>> parts, float[] ribs, float size, MakingWay way, List<Area> portholes, int uprights)
{
    // How many cells high the picture of an upright beam is.
    private const int RibCells = 8;

    public IEnumerable<Picture> Plan() => Uprights().Concat(parts.SelectMany(Crosswise));

    private IEnumerable<Picture> Uprights()
    {
        List<Hull> surface = [.. parts.SelectMany(part => part)];
        HashSet<Grid2> cells = Cells(surface);
        (Grid2 low, Grid2 high) = Bounds(surface);
        for (int i = 0; i < ribs.Length; i++)
        {
            float column = i % uprights * Pixels;
            for (float bottom = low.y - 0.5f; bottom < high.y; bottom += RibCells)
            {
                Area whole = new(ribs[i] - size * 0.5f, bottom, ribs[i] + size * 0.5f, MathF.Min(bottom + RibCells, high.y + 0.5f));
                foreach (Area area in Visible(whole, cells, portholes))
                {
                    yield return new Picture(Coat.Rib, area, new Slice(column + (area.Left - whole.Left) / size * Pixels, (area.Bottom - whole.Bottom) * Pixels, area.Size.X / size * Pixels, area.Size.Y * Pixels));
                }
            }
        }
    }

    private IEnumerable<Picture> Crosswise(List<Hull> part)
    {
        HashSet<Grid2> cells = Cells(part);
        (Grid2 from, Grid2 to) = Bounds(part);
        float left = from.x - 0.5f, right = to.x + 0.5f;
        float[] ends = [left, .. ribs.Where(rib => rib > left && rib < right), right];
        (float Middle, float Thick)[] bars = Bars(from.y, to.y - from.y + 1);
        for (int i = 1; i < ends.Length; i++)
        {
            List<MakingWay.Place>[] places = way.Places([.. bars.Select(bar => bar.Middle)], from.y - 0.5f, to.y + 0.5f, ends[i - 1], ends[i]);
            for (int bar = 0; bar < bars.Length; bar++)
            {
                foreach ((float middle, float thickness) in places[bar])
                {
                    float thick = bars[bar].Thick * thickness;
                    Area whole = new(ends[i - 1], middle - thick * 0.5f, ends[i], middle + thick * 0.5f);
                    foreach (Area area in Visible(whole, cells, []))
                    {
                        yield return new Picture(Coat.Bar, area, new Slice(Along(area.Left), (area.Bottom - whole.Bottom) / thick * Pixels, area.Size.X * Pixels, area.Size.Y / thick * Pixels));
                    }
                }
            }
        }

        // The picture starts again at every cell.
        static float Along(float at) => (at + 0.5f - MathF.Floor(at + 0.5f)) * Pixels;
    }
}
