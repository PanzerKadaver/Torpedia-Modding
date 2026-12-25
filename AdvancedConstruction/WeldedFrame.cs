using Torpedia;
using static AdvancedConstruction.WallPlan;

namespace AdvancedConstruction;

/// <summary>
/// The beams of a welded wall (<see cref="WallKind.Welded"/>): one frame, flush with one another, with a node where they cross.
/// What is still in the way of a porthole (<see cref="MakingWay"/>) is left out, from node to node, and the nodes around have a branch less.
/// Areas and pictures are those of <see cref="WallPlan"/>.
/// </summary>
public sealed class WeldedFrame
{
    // In the picture of the crosswise beam, the nodes come after it: four to a row, from the bottom, by their branches.
    // The first, that has none, is the crossing without its stud, for the nodes of one side.
    private const float NodeLeft = 772f, NodePitch = 200f;

    [Flags]
    private enum Branch { None = 0, Up = 1, Right = 2, Down = 4, Left = 8 }

    /// <summary>The side of an upright beam: both, unless the crosswise beams meet it at two heights.</summary>
    private enum Side { Both, Left, Right }

    private sealed class Node(float x, MakingWay.Place place, Side side, HashSet<Grid2> cells)
    {
        public readonly MakingWay.Place Place = place;
        public readonly Side Side = side;
        public readonly float X = x, Y = place.Middle;
        public readonly HashSet<Grid2> Cells = cells;
        public Branch Branches;
    }

    /// <summary>A length of beam from a node to the next, or to the edge of the wall.</summary>
    private sealed record Length(Node? From, Node? To, float Start, float End, MakingWay.Place Place, bool Upright, Side Side, HashSet<Grid2> Cells)
    {
        public bool Out;

        public float Middle => Place.Middle;
    }

    private readonly float _size;
    private readonly MakingWay _way;
    private readonly List<Node> _nodes = [];
    private readonly List<Length> _lengths = [];

    public WeldedFrame(List<List<Hull>> parts, float[] ribs, float size, MakingWay way)
    {
        (_size, _way) = (size, way);
        HashSet<Grid2> cells = Cells([.. parts.SelectMany(part => part)]);
        float bottom = cells.Min(cell => cell.y) - 0.5f, top = cells.Max(cell => cell.y) + 0.5f;
        foreach (List<Hull> part in parts)
        {
            HashSet<Grid2> own = Cells(part);
            (Grid2 from, Grid2 to) = Bounds(part);
            float left = from.x - 0.5f, right = to.x + 0.5f;
            float[] between = [left, .. ribs.Where(rib => rib > left && rib < right), right];
            float[] bars = [.. Bars(from.y, to.y - from.y + 1).Select(bar => bar.Middle)];
            // Beside an upright beam that is itself cut, they all stay (see LeaveOut).
            List<MakingWay.Place>[][] places = [.. Enumerable.Range(1, between.Length - 1).Select(i =>
                between[(i - 1)..(i + 1)].Any(rib => rib > left && rib < right && way.IsTaken(rib, bottom, top))
                    ? [.. bars.Select(bar => new List<MakingWay.Place> { new(bar) })] : way.Places(bars, from.y - 0.5f, to.y + 0.5f, between[i - 1], between[i]))];
            for (int bar = 0; bar < bars.Length; bar++)
            {
                Node?[] starts = [.. places[0][bar].Select(_ => (Node?)null)];
                for (int i = 0; i < places.Length; i++)
                {
                    List<MakingWay.Place> here = places[i][bar], next = i + 1 < places.Length ? places[i + 1][bar] : [];
                    Node?[] ends = [.. here.Select(_ => (Node?)null)], after = [.. next.Select(_ => (Node?)null)];
                    if (i + 1 < places.Length)
                    {
                        (ends, after) = Meet(between[i + 1], here, next, own);
                        _nodes.AddRange(ends.Concat(after).OfType<Node>().Distinct());
                    }
                    for (int k = 0; k < here.Count; k++)
                    {
                        _lengths.Add(new Length(starts[k], ends[k], between[i], between[i + 1], here[k], false, Side.Both, own));
                    }
                    starts = after;
                }
            }
        }
        foreach (float rib in ribs)
        {
            List<Length> left = Upright(rib, Side.Left, bottom, top, cells), right = Upright(rib, Side.Right, bottom, top, cells);
            foreach (Length length in left)
            {
                bool same = right.RemoveAll(other => other.From == length.From && other.To == length.To) > 0;
                _lengths.Add(same ? length with { Side = Side.Both } : length);
            }
            _lengths.AddRange(right);
        }
        LeaveOut();
    }

    /// <summary>The nodes of an upright beam with the crosswise beams on its left and on its right: one node for both sides, unless they meet it at different places.</summary>
    private static (Node?[] Left, Node?[] Right) Meet(float rib, List<MakingWay.Place> left, List<MakingWay.Place> right, HashSet<Grid2> cells)
    {
        List<MakingWay.Place> all = [.. left.Concat(right).Distinct()];
        if (all is [{ Thickness: 1f } level])
        {
            Node node = new(rib, level, Side.Both, cells);
            return ([.. left.Select(_ => node)], [.. right.Select(_ => node)]);
        }
        return ([.. left.Select(place => new Node(rib, place, Side.Left, cells))], [.. right.Select(place => new Node(rib, place, Side.Right, cells))]);
    }

    /// <summary>The lengths of an upright beam, as one of its sides has them.</summary>
    private List<Length> Upright(float rib, Side side, float bottom, float top, HashSet<Grid2> cells)
    {
        Node?[] nodes = [null, .. _nodes.Where(node => node.X == rib && (node.Side == Side.Both || node.Side == side)).OrderBy(node => node.Y), null];
        return [.. Enumerable.Range(1, nodes.Length - 1).Select(i => new Length(nodes[i - 1], nodes[i], nodes[i - 1]?.Y ?? bottom, nodes[i]?.Y ?? top, new(rib), true, side, cells))];
    }

    private Area Along(Length length, float start, float end, float half) => length.Upright
        ? new Area(length.Middle - half, start, length.Middle + half, end) : new Area(start, length.Middle - half, end, length.Middle + half);

    private void LeaveOut()
    {
        foreach (Length length in _lengths)
        {
            length.Out = _way.IsTaken(Along(length, length.Start, length.End, length.Place.Reach * _size));
        }
        // Then what leads nowhere: to a node that nothing else holds.
        bool more = true;
        while (more)
        {
            foreach (Node node in _nodes)
            {
                node.Branches = _lengths.Where(length => !length.Out).Aggregate(Branch.None, (all, length) =>
                    all | (length.From == node ? length.Upright ? Branch.Up : Branch.Right : length.To == node ? length.Upright ? Branch.Down : Branch.Left : Branch.None));
            }
            more = false;
            foreach (Length length in _lengths.Where(length => !length.Out && (IsEnd(length.From) || IsEnd(length.To))))
            {
                length.Out = more = true;
            }
        }

        static bool IsEnd(Node? node) => node?.Branches is Branch.Up or Branch.Right or Branch.Down or Branch.Left;
    }

    public IEnumerable<Picture> Plan()
    {
        float half = _size * 0.5f, scale = Pixels / _size;
        foreach (Node node in _nodes.Where(node => node.Branches != Branch.None))
        {
            // A thin beam has the same node, less high: that changes nothing in the upright one.
            float high = half * node.Place.Thickness, scaleUp = scale / node.Place.Thickness;
            Area whole = new(node.X - half, node.Y - high, node.X + half, node.Y + high);
            int picture = node.Side == Side.Both ? (int)node.Branches : 0;
            (float left, float bottom) = (NodeLeft + NodePitch * (picture % 4), NodePitch * (picture / 4));
            foreach (Area area in Visible(Only(node.Side, whole), node.Cells, []))
            {
                yield return new Picture(Coat.Bar, area, new Slice(left + (area.Left - whole.Left) * scale, bottom + (area.Bottom - whole.Bottom) * scaleUp, area.Size.X * scale, area.Size.Y * scaleUp));
            }
        }
        foreach (Length length in _lengths.Where(length => !length.Out))
        {
            float start = length.Start + Half(length.From), end = length.End - Half(length.To), thickness = length.Place.Thickness;
            // No longer than the pictures.
            for (float most = length.Upright ? 7f : 3f; end - start > 0.002f; start += most)
            {
                Area whole = Along(length, start, MathF.Min(end, start + most), half * thickness);
                foreach (Area area in Visible(Only(length.Side, whole), length.Cells, []))
                {
                    yield return length.Upright ? new Picture(Coat.Rib, area, Recessed(area, (area.Left - whole.Left) * scale, area.Size.X * scale, length.Side == Side.Both))
                        : new Picture(Coat.Bar, area, new Slice((area.Left - MathF.Floor(area.Left)) * Pixels, (area.Bottom - whole.Bottom) * scale / thickness, area.Size.X * Pixels, area.Size.Y * scale / thickness));
                }
            }

            float Half(Node? node) => node is null ? 0f : length.Upright ? half * node.Place.Thickness : half;
        }
    }

    private static Area Only(Side side, Area area) => side switch
    {
        Side.Left => area with { Right = area.Middle.X },
        Side.Right => area with { Left = area.Middle.X },
        _ => area,
    };

    /// <summary>A length of upright beam, from the middle of its picture, where the recess is: none, a short or a long one.</summary>
    private static Slice Recessed(Area area, float left, float width, bool whole)
    {
        float length = area.Size.Y;
        int recess = !whole || length < 0.55f ? 0 : length < 1f ? 1 : 2;
        return new Slice(recess * Pixels + left, (4f - length * 0.5f) * Pixels, width, length * Pixels);
    }
}
