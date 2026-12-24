using System.Runtime.CompilerServices;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ocean;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>
/// The telescopic mast of a Snorkel Mk II, two cells wide: its own cell and the one at the left, or at the right when it is
/// mirrored. It also takes the two hull blocks below. The one of the second cell holds its own piece of pipe, which joins the
/// exhaust pipe below or beside it. Lengths are in cells: the snorkel fills its own cell when it is down, and its
/// head rises by <see cref="Extension"/> above that.
/// </summary>
public sealed class Mast
{
    public const string Id = "SnorkelMk2";

    /// <summary>The Osmotic Snorkel Mk III: the same mast, and a membrane that lets the exhaust out under water, at half power.</summary>
    public const string OsmoticId = "SnorkelMk3";

    public const float Longest = 4f;

    // How far the head stays above the crest of the waves.
    private const float _margin = 0.35f;

    // The mast comes down when the waves have fallen by this much, not at each trough.
    private const float _slack = 0.25f;

    private const float _crestFall = 0.15f;

    private const float _speed = 1.2f;

    // Deeper than this past its reach the mast goes down, out of harm's way.
    private const float _giveUp = 1.25f;

    // As drawn, in cells from the hull: where the tubes start, hidden in the base, where the base ends, and the length of a
    // piece of tube and of the head.
    private const float _start = 164f / 256f;

    private const float _base = 192f / 256f;

    private const float _tube = 378f / 256f;

    private const float _head = 336f / 256f;

    // The thick foot lifts the head by this much.
    private const float _lift = 24f / 256f;

    // The middle of both cells, and the exhaust tube, the thicker one, seen from it, towards the second cell.
    private const float _middle = 0.5f;

    private const float _exhaust = 0.32f;

    // Where the head takes in air as drawn, from the middle of the snorkel's cell: the foot of its brass mesh.
    private const float _intake = 0.5f;

    // The mast rises for the waves to come within this many seconds, in as many looks ahead.
    private const float _foresight = 1.6f;

    private const int _looks = 4;

    private static readonly ConditionalWeakTable<Light, Mast> _masts = [];

    private float _crest;

    private float _time;

    // The exhaust pipes that the snorkel joins, by itself or through the regulator below it.
    private readonly List<Pipe> _pipes = [];

    private float _wanted;

    public float Extension { get; private set; }

    /// <summary>
    /// The snorkels, Mk II and the Osmotic Mk III: upright, their foot in two solid hull blocks. A snorkel is asked for its own mark
    /// while its mast is out or has to rise, and for nothing at rest. Its second cell is on the side it was mirrored to.
    /// </summary>
    public sealed class MastFamily() : HullFamily("Snorkel", "SnorkelMk", 2, 3)
    {
        public override int Asked(Light snorkel) => IsAtRest(snorkel) ? 0 : MarkOf(snorkel.DefId);

        public override bool Upright => true;

        public override bool FootInHull => true;

        // The mast is in several pieces: the old snorkel stays whole in view until the crew has finished.
        public override bool HidesReplaced => false;

        public override Grid2[] Extra(Light snorkel) => [SecondOf(snorkel)];

        public override bool KeepsMirror => true;

        // Mirrored or not, a new snorkel can stand over an old one on either side.
        public override LocalGridCoord[] ReplaceCells(int mark, LocalGridCoord cell) => [cell, cell + Grid2.Left, cell + Grid2.Right];

        public override BuildResult Mount(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result) =>
            HullEquipment.StandUpright(cell, vessel, result, footInHull: true, "Needs two solid hull blocks");

        // Only the whole footprint tells which of the two blocks will hold the snorkel's own pipe.
        public override string? WhyNot(GridBase vessel, LocalGridCoord cell, bool mirrored) => SnorkelRules.HasPipe(vessel, cell, mirrored) ? "A pipe is in the way" : null;

        public override bool HoldsPipe(PoweredDevice piece, LocalGridCoord cell) => piece is Light snorkel && PipeCellOf(snorkel) == cell;

        public override void UpdateAll(GridBase vessel)
        {
            List<Light> lights = vessel.Lights;
            for (int i = 0; i < lights.Count; i++)
            {
                if (Is(lights[i]) && (bool)lights[i])
                {
                    Mast.Of(lights[i]).Update(lights[i]);
                }
            }
        }
    }

    public static readonly MastFamily Family = new();

    public static bool Is(Light light) => Family.Is(light);

    public static bool IsOsmotic(Light snorkel) => snorkel.DefId == OsmoticId;

    /// <summary>The mast of a snorkel. A new one, also after loading, is at its height at once: a generator must not stall.</summary>
    public static Mast Of(Light snorkel)
    {
        if (!_masts.TryGetValue(snorkel, out Mast? mast))
        {
            float2 foot = snorkel.Transform.Position;
            mast = new Mast { _crest = CrestAt(foot.X + SideOf(snorkel) * _middle), _time = GameTime.AnimationTime };
            mast._wanted = Wanted(foot.Y, mast._crest, 0f, Clearance(snorkel));
            // Not IsOnAndPowered: a new snorkel gets its power a moment later.
            mast.Extension = snorkel.IsOn ? mast._wanted : 0f;
            _masts.Add(snorkel, mast);
        }
        return mast;
    }

    /// <summary>The highest that the sea gets at a place, now and soon.</summary>
    private static float CrestAt(float x)
    {
        float now = GameTime.AnimationTime;
        float crest = OceanCurrent.SurfaceYAt(x, now);
        for (int i = 1; i <= _looks; i++)
        {
            crest = MathF.Max(crest, OceanCurrent.SurfaceYAt(x, now + _foresight * i / _looks));
        }
        return crest;
    }

    /// <summary>Whether the mast is down and has no reason to rise: at the surface, or too deep. Not before it was first seen.</summary>
    public static bool IsAtRest(Light snorkel) => _masts.TryGetValue(snorkel, out Mast? mast) && mast is { Extension: 0f, _wanted: 0f };

    /// <summary>How far the mast should be out, for a foot at height <paramref name="foot"/> and waves up to <paramref name="crest"/>.</summary>
    public static float Wanted(float foot, float crest, float current, float longest)
    {
        float need = crest + _margin - foot;
        if (need > longest + _giveUp)
        {
            return 0f;
        }
        need = Math.Clamp(need, 0f, longest);
        return need < current && need > current - _slack && need > 0f ? current : need;
    }

    /// <summary>The free cells above the snorkel, up to the mast's length.</summary>
    public static float Clearance(Light snorkel)
    {
        GridBase? vessel = snorkel.Parent;
        if (vessel is null || !vessel)
        {
            return 0f;
        }
        for (int i = 1; i <= (int)Longest; i++)
        {
            LocalGridCoord above = snorkel.LocalGridCoord + new Grid2(0, i);
            if (IsTaken(vessel, above) || IsTaken(vessel, above + SecondOf(snorkel)))
            {
                return i - 1;
            }
        }
        return Longest;
    }

    private static bool IsTaken(GridBase vessel, LocalGridCoord cell)
    {
        foreach (Structure piece in vessel.GetAllStructures(cell))
        {
            if (piece && piece is not Blueprint)
            {
                return true;
            }
        }
        return false;
    }

    private static float SideOf(Light snorkel) => snorkel.Transform.LocalScale.X < 0f ? 1f : -1f;

    /// <summary>The way from the cell that the game knows a snorkel by to its second one.</summary>
    public static Grid2 SecondOf(Light snorkel) => SideOf(snorkel) < 0f ? Grid2.Left : Grid2.Right;

    /// <summary>The hull block that holds the snorkel's own piece of pipe.</summary>
    public static LocalGridCoord PipeCellOf(Light snorkel) => snorkel.LocalGridCoord + SecondOf(snorkel) + Grid2.Down;

    /// <summary>
    /// The exhaust pipe that the snorkel joins, or null: the one below its own piece of pipe, else one that ends beside it. A
    /// line that only goes past is left alone. <paramref name="way"/> goes from the snorkel's piece to the pipe.
    /// </summary>
    public static Pipe? LinkOf(Light snorkel, out Grid2 way)
    {
        way = Grid2.Down;
        if (snorkel.Parent is not { } vessel || !vessel)
        {
            return null;
        }
        LocalGridCoord own = PipeCellOf(snorkel);
        if (vessel.Exists(own + way, out Pipe pipe) && pipe)
        {
            return pipe;
        }
        Grid2 outwards = SecondOf(snorkel);
        way = outwards == Grid2.Left ? Grid2.Right : Grid2.Left;
        if (vessel.Exists(own + way, out pipe) && pipe && pipe.IsOpenEnd)
        {
            return pipe;
        }
        way = outwards;
        return vessel.Exists(own + way, out pipe) && pipe && pipe.IsOpenEnd ? pipe : null;
    }

    /// <summary>Whether a snorkel joins a pipe, by itself or through the regulator below it. <paramref name="way"/> goes to the pipe.</summary>
    public static bool Joins(Light snorkel, Pipe pipe, out Grid2 way) =>
        Regulator.Under(snorkel) is { } console ? Regulator.Joins(console, pipe, out way) : ReferenceEquals(LinkOf(snorkel, out way), pipe);

    /// <summary>Moves the mast for the time since the last call. Without power it folds.</summary>
    public void Update(Light snorkel)
    {
        float now = GameTime.AnimationTime;
        float passed = Math.Clamp(now - _time, 0f, 0.25f);
        _time = now;
        float2 foot = snorkel.Transform.Position;
        _crest = MathF.Max(CrestAt(foot.X + SideOf(snorkel) * _middle), _crest - _crestFall * passed);
        _wanted = Wanted(foot.Y, _crest, Extension, Clearance(snorkel));
        float target = snorkel.IsOnAndPowered ? _wanted : 0f;
        Extension += Math.Clamp(target - Extension, -_speed * passed, _speed * passed);
        Draw(snorkel);
    }

    public void Draw(Light snorkel)
    {
        for (int i = 1; i <= 3; i++)
        {
            // Each tube slides out of the one below. What is still inside the base is clipped.
            float low = _base + Extension * i / 3f - _tube;
            Place(snorkel, "Stage" + i, low + _tube * 0.5f, MathF.Max(0f, _start - low) / _tube);
        }
        Place(snorkel, "Head", Extension + _lift + _head * 0.5f, 0f);
        if (IsOsmotic(snorkel))
        {
            ShowMembranes(snorkel, snorkel.IsOn && !snorkel.IsDisabledByDamage && SnorkelRules.Breath(snorkel) == SnorkelRules.Breathing.Osmotic);
        }
        ShowPipe(snorkel);
        FollowOverlay(snorkel);
        // The game remembers how far an object reaches, to leave out those off screen.
        snorkel.DrawReach = 0f;
    }

    /// <summary>In the view of the pipes, a snorkel stands out as they do: in front of everything, in colour.</summary>
    public static void FollowOverlay(Light snorkel)
    {
        SpriteVisual[] sprites = snorkel.Sprites!;
        bool wanted = ShipEditor.Overlay == OverlayMode.Pipe;
        if (wanted == (sprites[0].Layer == LayerGroup.Ui))
        {
            return;
        }
        if (!wanted)
        {
            NetworkedThing.ChangeNetworkedThingsLayer(false, snorkel);
            return;
        }
        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i].SetSorting(LayerGroup.Ui, sprites[i].SortingOrder);
            sprites[i].ForceUnlit = true;
        }
        SpriteSortSystem.MarkDirty(snorkel);
    }

    /// <summary>The snorkel's piece of pipe has a red rim, as any open pipe, until it is joined.</summary>
    private void ShowPipe(Light snorkel)
    {
        Radar? console = Regulator.Under(snorkel);
        Grid2 way = Grid2.Down;
        Pipe? pipe = console is null ? LinkOf(snorkel, out way) : null;
        bool joined = console is not null || pipe is not null;
        snorkel.SetHandleEnabled(snorkel.FindHandleIndex("Pipe"), !joined);
        Show(snorkel, "Linked", joined && way == Grid2.Down);
        Show(snorkel, "LinkedOut", joined && way == SecondOf(snorkel));
        Show(snorkel, "LinkedIn", joined && way != Grid2.Down && way != SecondOf(snorkel));

        _now.Clear();
        if (console is not null)
        {
            Regulator.AddPipes(console, _now);
        }
        else if (pipe is not null)
        {
            _now.Add(pipe);
        }
        if (!_now.SequenceEqual(_pipes))
        {
            Pipe[] changed = [.. _pipes.Union(_now)];
            _pipes.Clear();
            _pipes.AddRange(_now);
            Array.ForEach(changed, Refresh);
        }
    }

    private static readonly List<Pipe> _now = [];

    /// <summary>A snorkel is gone: its pipes are open again.</summary>
    public static void Forget(Light snorkel)
    {
        if (_masts.TryGetValue(snorkel, out Mast? mast))
        {
            mast._pipes.ForEach(Refresh);
        }
    }

    private static void Show(Light snorkel, string name, bool shown)
    {
        int handle = snorkel.FindHandleIndex(name);
        snorkel.SetHandleEnabled(handle, shown);
        if (snorkel.Sprites![handle].CachedTransform is { } transform)
        {
            transform.LocalScale = float2.One;
        }
    }

    private static void Refresh(Pipe? pipe)
    {
        if (pipe is not null && pipe)
        {
            pipe.RefreshSprite();
        }
    }

    /// <summary>The membranes of an Osmotic Snorkel light up while the exhaust goes through them, and show in the dark.</summary>
    private void ShowMembranes(Light snorkel, bool lit)
    {
        Place(snorkel, "HeadGlow", Extension + _lift + _head * 0.5f, 0f);
        int foot = snorkel.FindHandleIndex("BaseGlow");
        if (foot > 0 && snorkel.Sprites![foot].CachedTransform is { } transform)
        {
            transform.LocalScale = float2.One;
        }
        foreach (string name in (ReadOnlySpan<string>)["BaseGlow", "HeadGlow"])
        {
            int handle = snorkel.FindHandleIndex(name);
            if (handle > 0)
            {
                snorkel.SetHandleEnabled(handle, lit && snorkel.Sprites![0].Enabled);
                snorkel.Sprites![handle].ForceUnlit = true;
            }
        }
    }

    // Heights are from the hull. The pieces are drawn hanging from the top of their cell, as the game's hull lights.
    private static void Place(Light snorkel, string name, float height, float clipped)
    {
        int handle = snorkel.FindHandleIndex(name);
        if (handle >= 0 && snorkel.Sprites![handle].CachedTransform is { } transform)
        {
            transform.LocalPosition = new float2(_middle, 0.5f - height);
            transform.LocalScale = float2.One;
            snorkel.Sprites[handle].FillClip = clipped;
        }
    }

    /// <summary>Where the smoke comes out, in the world.</summary>
    public float2 Smoke(Light snorkel) => Mouth(snorkel) + new float2(SideOf(snorkel) * _exhaust, 0.6f + _lift - _intake);

    /// <summary>The height at which the mast breathes, in the world.</summary>
    public float2 Mouth(Light snorkel)
    {
        float2 foot = snorkel.Transform.Position;
        return new float2(foot.X + SideOf(snorkel) * _middle, foot.Y + Extension + _intake);
    }
}

/// <summary>In the game's view of the pipes, a snorkel stands out as they do (<see cref="Mast.FollowOverlay"/>).</summary>
[HarmonyPatch]
public static class MastInPipeView
{
    private static bool StandsOut(Thing thing) => ShipEditor.Overlay == OverlayMode.Pipe && thing is Light light && Mast.Is(light);

    /// <summary>The sea is not drawn over a snorkel in the view of the pipes: it would turn it blue.</summary>
    [HarmonyPatch(typeof(Device), nameof(Device.DistortionImmune), MethodType.Getter)]
    [HarmonyPostfix]
    public static void DistortionImmune(Device __instance, ref bool __result)
    {
        if (!__result && StandsOut(__instance))
        {
            __result = true;
        }
    }

    /// <summary>Nor does it take the colour grade of the outside there, but the one of the pipes.</summary>
    [HarmonyPatch(typeof(SubmarineThing), nameof(SubmarineThing.GradedIndoors), MethodType.Getter)]
    [HarmonyPostfix]
    public static void GradedIndoors(SubmarineThing __instance, ref bool __result)
    {
        if (!__result && StandsOut(__instance))
        {
            __result = true;
        }
    }

    /// <summary>What is open to the sea is drawn behind the vessel, whatever its layer. Not a snorkel among the pipes.</summary>
    [HarmonyPatch(typeof(Structure), nameof(Structure.DrawPriority), MethodType.Getter)]
    [HarmonyPostfix]
    public static void DrawPriority(Structure __instance, ref byte __result)
    {
        if (__result == SpriteSortSystem.OPEN_SEA_BAND && StandsOut(__instance))
        {
            __result = SpriteSortSystem.VESSEL_BAND;
        }
    }
}
