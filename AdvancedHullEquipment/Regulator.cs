using System.Runtime.CompilerServices;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.Ocean;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>
/// The Osmotic Regulator, a console right below the pipe of an Osmotic Snorkel. While someone operates it, the generators that breathe
/// through that snorkel win back with the depth what the membrane costs them: from half power at the surface to full power at
/// <see cref="FullDepth"/>. It holds its own two pieces of pipe, one in each of its cells, between the snorkel and the exhaust pipes.
/// In the game's data it is a radar that widens nothing: it has all that an operated console needs.
/// </summary>
[HarmonyPatch]
public static class Regulator
{
    public const string Id = "OsmoticRegulator";

    /// <summary>What a generator makes through a membrane alone.</summary>
    public const float MembraneShare = 0.5f;

    /// <summary>In metres.</summary>
    public const float FullDepth = 240f;

    // As drawn, in pixels: the two ends of the curve, and the top and height of the picture it is cut from.
    private static readonly float2 _curveStart = new(44f, 190f);

    private static readonly float2 _curveEnd = new(212f, 118f);

    private const float _screenTop = 102f;

    private const float _screenHeight = 126f;

    // The needle is drawn upwards. It goes from this far to the left of that to as far to the right.
    private const float _needleSwing = MathF.PI * 0.75f;

    // How much of their way the point and the needle go in a second.
    private const float _speed = 0.6f;

    private sealed class State
    {
        public float Gain;

        public float Depth;

        public float Time;
    }

    private static readonly ConditionalWeakTable<Radar, State> _states = [];

    /// <summary>One thing, as many on a vessel as it has Osmotic Snorkels.</summary>
    public sealed class RegulatorFamily() : ConsoleFamily("Osmotic Regulator", Id, 0, 0)
    {
        public override bool OnePerVessel => false;

        public override bool HasFault(PoweredDevice console) => console is Radar radar && (SnorkelOf(radar) is null || !IsJoined(radar));

        public override string? WhyNot(GridBase vessel, LocalGridCoord cell, bool mirrored) => Regulator.WhyNot(vessel, cell);

        public override bool HoldsPipe(PoweredDevice piece, LocalGridCoord cell) => true;

        public override void UpdateAll(GridBase vessel)
        {
            List<Device> devices = vessel.Devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] is Radar radar && (bool)radar && Regulator.Is(radar))
                {
                    Update(radar);
                }
            }
        }
    }

    public static readonly RegulatorFamily Family = new();

    private static bool Is(Thing thing) => thing.DefId == Id;

    /// <summary>The share of its power that a generator makes through a membrane at a depth, with a regulator at work.</summary>
    public static float ShareAt(float depth) => MembraneShare + (1f - MembraneShare) * PartOf(depth);

    private static float PartOf(float depth) => Math.Clamp(depth / FullDepth, 0f, 1f);

    /// <summary>How deep a snorkel breathes, below the calm sea: the waves do not make the power waver.</summary>
    public static float DepthOf(Light snorkel) => MathF.Max(0f, OceanCurrent.Level - Mast.Of(snorkel).Mouth(snorkel).Y);

    /// <summary>The share of its power that a generator makes through the membrane of a snorkel, now.</summary>
    public static float ShareOf(Light snorkel) => Under(snorkel) is { IsOperated: true, IsOnAndPowered: true } ? ShareAt(DepthOf(snorkel)) : MembraneShare;

    /// <summary>The regulator right below the pipe of a snorkel, or null.</summary>
    public static Radar? Under(Light snorkel)
    {
        LocalGridCoord top = Mast.PipeCellOf(snorkel) + Grid2.Down;
        return snorkel.Parent is { } vessel && (bool)vessel && vessel.PeekCell(top)?.Device is Radar radar && Is(radar) && (bool)radar
            && radar.LocalGridCoord + Grid2.Up == top ? radar : null;
    }

    /// <summary>The Osmotic Snorkel whose pipe is right above a regulator in <paramref name="cell"/>, or null.</summary>
    public static Light? SnorkelAbove(GridBase? vessel, LocalGridCoord cell)
    {
        if (vessel is null || !vessel)
        {
            return null;
        }
        foreach (Light light in vessel.Lights)
        {
            if (Mast.IsOsmotic(light) && (bool)light && Mast.PipeCellOf(light) == cell + Grid2.Up + Grid2.Up)
            {
                return light;
            }
        }
        return null;
    }

    private static Light? SnorkelOf(Radar radar) => SnorkelAbove(radar.Parent, radar.LocalGridCoord) is { IsDisabledByDamage: false } snorkel ? snorkel : null;

    // Where an exhaust pipe can be, from the lower cell: in the console, as those built before it had its own, below it, or beside it.
    private static readonly Grid2[] _around = [Grid2.Up, Grid2.Zero, Grid2.Down, Grid2.Left, Grid2.Right, new(-1, 1), new(1, 1)];

    /// <summary>
    /// Whether the console joins an exhaust pipe: the one below, and those that end beside one of its cells. A line that only goes past
    /// is left alone. <paramref name="way"/> goes from the console to the pipe.
    /// </summary>
    public static bool Joins(Radar radar, Pipe pipe, out Grid2 way)
    {
        LocalGridCoord from = pipe.LocalGridCoord - radar.LocalGridCoord;
        way = from.X < 0 ? Grid2.Left : from.X > 0 ? Grid2.Right : Grid2.Down;
        if (from.X == 0 && from.Y == 1)
        {
            return true;
        }
        if (HasPipe(radar, Grid2.Up))
        {
            return false;
        }
        if (from.X == 0 && from.Y == 0)
        {
            return true;
        }
        if (HasPipe(radar, Grid2.Zero))
        {
            return false;
        }
        // A single piece of pipe, between the console and a generator, has no end for the game.
        return from.X == 0 ? from.Y == -1 : from.X is 1 or -1 && from.Y is 0 or 1 && (pipe.IsOpenEnd || pipe.DirectionValue == Grid2.DirectionFlag.Center);
    }

    private static bool HasPipe(Radar radar, Grid2 at) => radar.Parent is { } vessel && (bool)vessel && vessel.Exists(radar.LocalGridCoord + at, out Pipe pipe) && pipe;

    /// <summary>The exhaust pipes that the console joins.</summary>
    public static void AddPipes(Radar radar, List<Pipe> into)
    {
        foreach (Grid2 at in _around)
        {
            if (radar.Parent is { } vessel && (bool)vessel && vessel.Exists(radar.LocalGridCoord + at, out Pipe pipe) && pipe && Joins(radar, pipe, out _))
            {
                into.Add(pipe);
            }
        }
    }

    private static readonly List<Pipe> _joined = [];

    private static bool IsJoined(Radar radar)
    {
        _joined.Clear();
        AddPipes(radar, _joined);
        return _joined.Count > 0;
    }

    /// <summary>Why a regulator cannot be placed in <paramref name="cell"/>, its lower one, or null.</summary>
    public static string? WhyNot(GridBase vessel, LocalGridCoord cell) =>
        SnorkelAbove(vessel, cell) is null ? "Needs the pipe of an Osmotic Snorkel right above"
        : vessel.Exists<Pipe>(cell) || vessel.Exists<Pipe>(cell + Grid2.Up) ? "A pipe is in the way"
        : null;

    /// <summary>The console's own two pieces of pipe, drawn as the game's: with a red rim where nothing is joined.</summary>
    private static void ShowPipes(Radar radar)
    {
        _joined.Clear();
        AddPipes(radar, _joined);
        Grid2.DirectionFlag top = Grid2.DirectionFlag.Center | Grid2.DirectionFlag.Down, bottom = Grid2.DirectionFlag.Center | Grid2.DirectionFlag.Up;
        if (SnorkelAbove(radar.Parent, radar.LocalGridCoord) is not null)
        {
            top |= Grid2.DirectionFlag.Up;
        }
        foreach (Pipe pipe in _joined)
        {
            Joins(radar, pipe, out Grid2 way);
            Grid2.DirectionFlag side = way == Grid2.Down ? Grid2.DirectionFlag.Down : way == Grid2.Left ? Grid2.DirectionFlag.Left : Grid2.DirectionFlag.Right;
            if (pipe.LocalGridCoord.Y > radar.LocalGridCoord.Y)
            {
                top |= side;
            }
            else
            {
                bottom |= side;
            }
        }
        ShowPipe(radar, "PipeTop", top, HasPipe(radar, Grid2.Up));
        ShowPipe(radar, "PipeBottom", bottom, HasPipe(radar, Grid2.Zero));
    }

    private static void ShowPipe(Radar radar, string name, Grid2.DirectionFlag ways, bool hidden)
    {
        int handle = radar.FindHandleIndex(name);
        radar.SetHandleEnabled(handle, !hidden);
        if (GameBoot.Defs.TryFind<ThingDef>("Pipe", out ThingDef? pipe) && pipe is not null && SpriteVariantTable.Find(pipe.Hash, 0, (int)ways) is > 0 and ushort frame)
        {
            radar.SetHandleDef(handle, frame);
        }
        // In the view of the pipes they stand out in front of everything, as the others do.
        bool view = ShipEditor.Overlay == OverlayMode.Pipe;
        ref SpriteVisual sprite = ref radar.Sprites![handle];
        if (view != (sprite.Layer == LayerGroup.Ui))
        {
            sprite.SetSorting(view ? LayerGroup.Ui : LayerGroup.Network, 1);
            sprite.ForceUnlit = view;
            SpriteSortSystem.MarkDirty(radar);
        }
    }

    /// <summary>Shows the depth on the dial, and on the screen the power that the operator gets from it.</summary>
    private static void Update(Radar radar)
    {
        ShowPipes(radar);
        bool on = radar.IsOnAndPowered;
        Light? snorkel = on ? SnorkelOf(radar) : null;
        bool submerged = snorkel is not null && SnorkelRules.Breath(snorkel) == SnorkelRules.Breathing.Osmotic;
        bool working = submerged && radar.IsOperated;
        float part = snorkel is null ? 0f : PartOf(DepthOf(snorkel));

        float now = GameTime.AnimationTime;
        if (!_states.TryGetValue(radar, out State? state))
        {
            state = new State { Gain = working ? part : 0f, Depth = part };
            _states.Add(radar, state);
        }
        float step = _speed * Math.Clamp(now - state.Time, 0f, 0.25f);
        state.Time = now;
        state.Gain += Math.Clamp((working ? part : 0f) - state.Gain, -step, step);
        state.Depth += Math.Clamp(part - state.Depth, -step, step);

        float2 point = _curveStart + (_curveEnd - _curveStart) * state.Gain;
        Show(radar, "Screen", on);
        Show(radar, "Glow", working);
        if (Show(radar, "Dot", submerged) is { } dot)
        {
            dot.LocalPosition = PlaceOf(point);
        }
        // The curve is lit up to the point: what is above it is cut off.
        Show(radar, "Curve", submerged);
        radar.Sprites![radar.FindHandleIndex("Curve")].FillClip = (point.Y - _screenTop) / _screenHeight;
        if (radar.Sprites[radar.FindHandleIndex("Needle")].CachedTransform is { } needle)
        {
            needle.LocalRotation = _needleSwing * (1f - 2f * state.Depth);
        }
    }

    /// <summary>From pixels of the drawing to cells from the middle of the console's lower cell.</summary>
    private static float2 PlaceOf(float2 pixel) => new((pixel.X - 128f) / 256f, (384f - pixel.Y) / 256f);

    // What shines shows in the dark.
    private static Torpedia.Compat.Transform? Show(Radar radar, string name, bool shown)
    {
        int handle = radar.FindHandleIndex(name);
        radar.SetHandleEnabled(handle, shown);
        radar.Sprites![handle].ForceUnlit = true;
        return radar.Sprites[handle].CachedTransform;
    }

    [HarmonyPatch(typeof(Radar), nameof(Radar.DrawTooltip))]
    [HarmonyPostfix]
    public static void DrawTooltip(Radar __instance)
    {
        if (Is(__instance))
        {
            ValueWidgets.Row("Generators", Describe(__instance));
        }
    }

    public static string Describe(Radar radar)
    {
        if (SnorkelOf(radar) is not { } snorkel)
        {
            return "Needs an Osmotic Snorkel right above";
        }
        if (!IsJoined(radar))
        {
            return "Needs an exhaust pipe";
        }
        if (SnorkelRules.Breath(snorkel) != SnorkelRules.Breathing.Osmotic)
        {
            return "Full power, snorkel out of the water";
        }
        string share = MathF.Round(ShareAt(DepthOf(snorkel)) * 100f) + "% power";
        return radar.IsOperated && radar.IsOnAndPowered ? share : share + " when operated";
    }
}
