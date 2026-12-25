using static AdvancedConstruction.WallPlan;

namespace AdvancedConstruction;

/// <summary>
/// How the beams of a wall make way for its portholes, whatever the material. An upright beam steps aside when it can. Between two of them, a
/// crosswise beam has five places to go, one in each fifth of the deck. One that has to leave the middle is replaced by two, at the top and at the bottom, or not drawn where there is no room.
/// </summary>
public sealed class MakingWay(float size, List<Area> portholes)
{
    /// <summary>Half the width of a beam with its welds or its shadow, for a thickness of 1.</summary>
    public const float Reach = 0.21f;

    // The gap to leave beside a porthole, and how close two upright beams may come, from middle to middle.
    private const float Gap = 0.07f, Apart = 1.05f;

    // Half the width of a beam up to its welds: nearer than that, the floor or the ceiling would cut it.
    private const float Body = 0.19f;

    // As thin as the beams nearest to the floor and the ceiling of a high deck.
    private const float Thin = 0.6f;

    /// <summary>A place for a crosswise beam, and its thickness there, 1 being its own. A thin one may hide its welds under the frame of a porthole.</summary>
    public readonly record struct Place(float Middle, float Thickness = 1f)
    {
        public float Reach => Thickness < 1f ? Body * Thickness : MakingWay.Reach;
    }

    /// <summary>
    /// Each upright beam goes to the nearest place that no porthole takes, if there is one between its neighbours. If not, it goes away
    /// when portholes hide half of it or more.
    /// </summary>
    public float[] StepAside(float[] ribs, Area wall)
    {
        float reach = (Reach + Gap) * size, apart = Apart * size;
        float[] places = [.. ribs];
        for (int i = 0; i < places.Length; i++)
        {
            float low = i > 0 ? places[i - 1] + apart : wall.Left + reach, high = i + 1 < places.Length ? places[i + 1] - apart : wall.Right - reach;
            IEnumerable<float> free = portholes.SelectMany(area => new[] { area.Left - reach, area.Right + reach }).Append(places[i])
                .Where(at => at >= low && at <= high && !portholes.Exists(area => at > area.Left - reach + 0.001f && at < area.Right + reach - 0.001f));
            places[i] = free.OrderBy(at => MathF.Abs(at - places[i])).FirstOrDefault(places[i]);
        }
        return [.. places.Where(rib => Hidden(rib) < wall.Size.Y * 0.5f - 0.001f)];

        float Hidden(float rib) => portholes.Where(area => rib > area.Left - Reach * size && rib < area.Right + Reach * size).Sum(area => area.Size.Y);
    }

    /// <summary>
    /// Where each crosswise beam goes between two upright ones. It has five places, evenly spread in its part of the deck, and takes the free one
    /// of the three in the middle. If portholes take these, two beams, at the top and at the bottom, take its place, thin ones if they must be.
    /// </summary>
    public List<Place>[] Places(float[] bars, float floor, float ceiling, float left, float right)
    {
        List<Place>[] places = new List<Place>[bars.Length];
        for (int i = 0; i < bars.Length; i++)
        {
            float own = bars[i], under = i > 0 ? bars[i - 1] : floor, over = i + 1 < bars.Length ? bars[i + 1] : ceiling;
            float last = i == 0 ? floor : places[i - 1].Count > 0 ? places[i - 1][^1].Middle : under;
            float near = own - (own - under) * 0.8f, far = own + (over - own) * 0.8f;
            Place[] choice = [new(own), new(own - (own - under) * 0.4f), new(own + (over - own) * 0.4f)];
            places[i] = [.. choice.Where(place => place.Middle == own || Fits(place)).Where(IsFree).Take(1)];
            if (places[i].Count == 0)
            {
                bool thin = !new[] { new Place(near), new Place(far) }.All(place => Fits(place) && IsFree(place));
                Place[] pair = thin ? [new(near, Thin), new(far, Thin)] : [new(near), new(far)];
                places[i].AddRange(pair.Where(place => Fits(place) && IsFree(place)));
            }

            bool Fits(Place place) => place.Middle >= last + (i > 0 ? size : Body * size * place.Thickness)
                && place.Middle <= over - (i + 1 < bars.Length ? size : Body * size * place.Thickness);

            bool IsFree(Place place) => !IsTaken(new Area(left, place.Middle - place.Reach * size, right, place.Middle + place.Reach * size));
        }
        return places;
    }

    public bool IsTaken(float rib, float bottom, float top) => IsTaken(new Area(rib - Reach * size, bottom, rib + Reach * size, top));

    public bool IsTaken(Area area) => portholes.Exists(porthole =>
        MathF.Min(area.Right, porthole.Right) - MathF.Max(area.Left, porthole.Left) > 0.002f && MathF.Min(area.Top, porthole.Top) - MathF.Max(area.Bottom, porthole.Bottom) > 0.002f);
}
