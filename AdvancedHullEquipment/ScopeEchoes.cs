using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>What the sonar's screen shows of the sweep: its own echoes, the ores and the crew outside, in the open quarters.</summary>
[HarmonyPatch]
public static class ScannerScope
{
    private static SonarReturn[] _rest = new SonarReturn[SonarReturnRing.Capacity];

    private static SonarReturn[] _dots = new SonarReturn[SonarReturnRing.Capacity];

    private static readonly HashSet<float2> _ores = [];

    public static ReadOnlySpan<SonarReturn> Dots => _dots;

    /// <summary>The sonar on screen and its scanner.</summary>
    public static Link Current;

    [HarmonyPatch(typeof(SonarWindow), nameof(SonarWindow.Present))]
    [HarmonyPostfix]
    public static void Present(Thing? subject) => Current = Of(subject as Sonar);

    public static Link Of(Sonar? shown)
    {
        if (shown is null || !shown)
        {
            return default;
        }
        if (ScannerDevices.IsScanner(shown.SonarDef))
        {
            return new Link(shown, null);
        }
        return Link.On(shown.Parent, ScannerDevices.BestScanner(shown.Parent, shown.SonarDef), shown);
    }

    // The game's echoes are soft glows, stretched across the bearing. The ores are taken out of them and drawn apart, as dots.
    // All of them are still swept: the selector acts at once, without waiting for the beam.
    [HarmonyPatch(typeof(SonarScope), nameof(SonarScope.BuildBlips))]
    [HarmonyPrefix]
    public static void BuildBlips(ref ReadOnlySpan<SonarReturn> returns, float2 origin, out int __state)
    {
        ReadOnlySpan<SonarReturn> all = returns;
        returns = Split(all, origin, Current, out __state);
    }

    [HarmonyPatch(typeof(SonarScope), nameof(SonarScope.BuildBlips))]
    [HarmonyPostfix]
    public static void AddDots(SonarSweepData sweep, float2 origin, int range, float now, Span<SonarBlip> into, int __state, ref int __result)
    {
        __result += OreDot.Build(_dots.AsSpan(0, __state), origin, range, now, sweep.FadeSeconds, into[__result..]);
        __result += DiverMark.Build(Current, origin, range, into[__result..]);
    }

    /// <summary>
    /// Puts the ores to show in <see cref="Dots"/>, and returns the echoes left to the game. Those of a quarter that no
    /// dome opens, or beyond its range, are left out of both.
    /// </summary>
    public static ReadOnlySpan<SonarReturn> Split(ReadOnlySpan<SonarReturn> returns, float2 origin, in Link link, out int dots)
    {
        int filter = link.Filter;
        dots = 0;
        _ores.Clear();
        if (_dots.Length < returns.Length)
        {
            _dots = new SonarReturn[returns.Length];
            _rest = new SonarReturn[returns.Length];
        }
        foreach (ref readonly SonarReturn item in returns)
        {
            // A rare ore that a Mk I does not find is left to the sonar's own echo, as without a scanner.
            if (!Ores.IsOre(item.Kind) || !link.FindsRares && Ores.IsRare(Ores.IndexOf(item.Kind)) || !link.Hears(item.Position - origin, ore: true))
            {
                continue;
            }
            _ores.Add(item.Position);
            if (filter == 0 || filter == Ores.IndexOf(item.Kind) + 1)
            {
                _dots[dots++] = item;
            }
        }
        int rest = 0;
        foreach (ref readonly SonarReturn item in returns)
        {
            // The sonar's own echo of an ore would wash out the ore's colour, and show the ores left out.
            if (!Ores.IsOre(item.Kind) && link.Hears(item.Position - origin, ore: false) && (item.Kind != SonarKind.Deposit || !_ores.Contains(item.Position)))
            {
                _rest[rest++] = item;
            }
        }
        return _rest.AsSpan(0, rest);
    }
}

/// <summary>
/// The ores on the scope: round dots with a soft edge. The game's shader only draws cones of light, added
/// together. Taking a narrower cone from a wider one of the same slope leaves a disc. Lengths are in the scope's canvas
/// units, 440 for the diameter of the range.
/// </summary>
public static class OreDot
{
    public const float Radius = 11f;

    /// <summary>The width of the edge, from full colour to nothing. Much less and the dots look stuck on the screen.</summary>
    private const float _edge = 6.5f;

    // How bright a fresh dot is on the screen, as a share of the ore's colour.
    private const float _bright = 0.92f;

    private const float _apart = 1.6f * Radius;

    // The screen's bloom: how much it adds to a colour, for the luma it has above a floor. From SonarCrt.comp.
    private const float _bloom = 1.2f;

    private const float _bloomFloor = 0.35f;

    private static readonly float4[] _lights = [.. Ores.All.Select(ore => ore.Colour * LightFor(ore.Colour))];

    private static readonly List<Dot> _placed = [];

    private record struct Dot(float2 Offset, int Ore, float Age);

    /// <summary>The light that the bloom brings to the wanted brightness, rather than to white.</summary>
    public static float LightFor(float4 colour)
    {
        float luma = 0.299f * colour.X + 0.587f * colour.Y + 0.114f * colour.Z;
        float light = _bright;
        for (int i = 0; i < 20; i++)
        {
            light = (light + _bright / (1f + _bloom * MathF.Max(0f, light * luma - _bloomFloor))) * 0.5f;
        }
        return light;
    }

    /// <summary>Writes the blips of every dot and returns their number.</summary>
    public static int Build(Span<SonarReturn> ores, float2 origin, int range, float now, float fadeSeconds, Span<SonarBlip> into)
    {
        Place(ores, origin, range, now, fadeSeconds);
        int count = 0;
        for (int i = 0; i < _placed.Count && count + 2 <= into.Length; i++)
        {
            Dot dot = _placed[i];
            // Lights add up: dots that overlap share theirs.
            float share = 1f;
            for (int k = 0; k < _placed.Count; k++)
            {
                if (k != i)
                {
                    share += MathF.Max(0f, 1f - (_placed[k].Offset - dot.Offset).Length() / (2f * Radius));
                }
            }
            // Gone when the game's echoes are, but clear for longer: those are almost dark for half of a turn.
            float faded = dot.Age / fadeSeconds;
            float4 light = _lights[dot.Ore] * ((1f - faded * faded) / share);
            float2 centre = new(SonarScope.Mid + dot.Offset.X, SonarScope.Mid - dot.Offset.Y);
            const float inner = Radius - _edge;
            into[count++] = new SonarBlip { Centre = centre, Radius = Radius, Smear = 1f, Light = light * (Radius / _edge) };
            into[count++] = new SonarBlip { Centre = centre, Radius = inner, Smear = 1f, Light = light * (-inner / _edge) };
        }
        return count;
    }

    // Two ores at the same place would mix into a colour that is neither: the second one gives way, by its own width at most.
    private static float2 Clear(float2 offset, int ore)
    {
        if (IsClear(offset, ore))
        {
            return offset;
        }
        // The nearest way out first, then a step in each direction.
        float2 near = offset;
        foreach (Dot other in _placed)
        {
            float2 away = near - other.Offset;
            float distance = away.Length();
            if (other.Ore != ore && distance < _apart)
            {
                near = other.Offset + (distance > 0.01f ? away / distance : new float2(1f, 0f)) * _apart;
            }
        }
        if ((near - offset).Length() <= 2f * Radius && IsClear(near, ore))
        {
            return near;
        }
        for (int i = 0; i < 12; i++)
        {
            float2 step = offset + SonarSweep.ScreenDirection(MathF.Tau * i / 12f) * (_apart * 1.1f);
            if (IsClear(step, ore))
            {
                return step;
            }
        }
        return offset;
    }

    private static bool IsClear(float2 offset, int ore)
    {
        foreach (Dot other in _placed)
        {
            if (other.Ore != ore && (other.Offset - offset).Length() < _apart * 0.98f)
            {
                return false;
            }
        }
        return offset.Length() <= SonarScope.ClipRadius - Radius;
    }

    // An ore has two echoes for a while, when the beam comes back before the last one is gone, and a vein has many nodes.
    // Those that would lie on each other become one dot. In order of place, so that the same one stays at every turn.
    private static void Place(Span<SonarReturn> ores, float2 origin, int range, float now, float fadeSeconds)
    {
        _placed.Clear();
        ores.Sort(static (a, b) => a.Position.X != b.Position.X ? a.Position.X.CompareTo(b.Position.X) : a.Position.Y.CompareTo(b.Position.Y));
        foreach (ref readonly SonarReturn item in ores)
        {
            float age = now - item.Time;
            float2 offset = (item.Position - origin) * (SonarScope.ScopeRadius / range);
            if (age < 0f || age >= fadeSeconds || offset.Length() > SonarScope.ClipRadius - Radius)
            {
                continue;
            }
            int ore = Ores.IndexOf(item.Kind);
            int same = -1;
            for (int i = 0; i < _placed.Count && same < 0; i++)
            {
                same = _placed[i].Ore == ore && (_placed[i].Offset - offset).Length() < Radius ? i : -1;
            }
            if (same < 0)
            {
                _placed.Add(new Dot(Clear(offset, ore), ore, age));
            }
            else
            {
                _placed[same] = _placed[same] with { Age = MathF.Min(_placed[same].Age, age) };
            }
        }
    }
}

/// <summary>
/// The crew out of the vessel, on the scope of an Ore Scanner Mk II or III: a white ring around a point, where they are now
/// rather than where the beam last saw them. Drawn with the same cones as the ores.
/// </summary>
public static class DiverMark
{
    public const float Radius = 17f;

    private const float _hole = 11f;

    private const float _point = 5f;

    private const float _edge = 3f;

    private const float _bright = 0.75f;

    public static int Build(in Link link, float2 origin, int range, Span<SonarBlip> into)
    {
        int count = 0;
        if (!link.FindsRares || !link.Usable || link.Scanner is not { IsOnAndPowered: true } scanner || scanner.Parent is not { } vessel)
        {
            return 0;
        }
        foreach (Human human in vessel.Crew)
        {
            if (!IsDiver(human, vessel))
            {
                continue;
            }
            float2 position = human.Transform.Position;
            float2 offset = (position - origin) * (SonarScope.ScopeRadius / range);
            if (position.Y > GameManager.SurfacePosition || !link.Hears(position - origin, ore: true) || offset.Length() > SonarScope.ClipRadius - Radius || count + 6 > into.Length)
            {
                continue;
            }
            float2 centre = new(SonarScope.Mid + offset.X, SonarScope.Mid - offset.Y);
            count += Disc(centre, Radius, _bright, into[count..]);
            count += Disc(centre, _hole, -_bright, into[count..]);
            count += Disc(centre, _point, _bright, into[count..]);
        }
        return count;
    }

    // As the game's MissionMoments.Diver, which stops at the first one, but not who swims in a flooded room of the vessel.
    private static bool IsDiver(Human human, GridBase vessel) =>
        (bool)human && human is { IsDead: false, IsGuest: false, IsHostile: false }
        && (!ReferenceEquals(human.EmbarkedGridBase, vessel) || vessel.IsOutside(human.LocalGridCoord));

    private static int Disc(float2 centre, float radius, float bright, Span<SonarBlip> into)
    {
        float inner = radius - _edge;
        float4 light = new float4(1f, 1f, 1f, 0f) * bright;
        into[0] = new SonarBlip { Centre = centre, Radius = radius, Smear = 1f, Light = light * (radius / _edge) };
        into[1] = new SonarBlip { Centre = centre, Radius = inner, Smear = 1f, Light = light * (-inner / _edge) };
        return 2;
    }
}
