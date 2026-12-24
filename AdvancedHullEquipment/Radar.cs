using System.Globalization;
using System.Runtime.CompilerServices;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ocean;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>
/// The Radar Antennas, three marks, upright on the hull. The Radar Station widens the view only while someone operates it and an
/// antenna works: the best one counts. A Mk I works down to 20 m and a Mk II
/// down to 50 m; a Mk III, at any depth.
/// </summary>
[HarmonyPatch]
public static class Antennas
{
    public const string Prefix = "RadarAntennaMk";

    private const int _uneven = 2;

    // The first view is not trimmed: two cells, 256 pixels each.
    private const float _viewWidth = 512f;

    private sealed class State
    {
        public float Angle;

        public float Time;
    }

    private static readonly ConditionalWeakTable<Light, State> _states = [];

    private static readonly Dictionary<(string Def, int Handle), ushort[]> _frames = [];

    /// <summary>
    /// Three marks, upright on solid hull blocks with open water above, one per vessel. An antenna is asked for its own mark while
    /// someone operates a radar and it is not too deep. Past the Mk I it stands in two cells.
    /// </summary>
    public sealed class AntennaFamily() : HullFamily("Radar Antenna", Antennas.Prefix, 1, 3)
    {
        public override int Asked(Light antenna) => IsOperated(antenna.Parent) && CanSee(antenna) ? MarkOf(antenna.DefId) : 0;

        public override bool Upright => true;

        public override bool OnePerVessel => true;

        public override Grid2[] Extra(int mark) => mark > 1 ? [Grid2.Left] : [];

        public override void UpdateAll(GridBase vessel) => Antennas.UpdateAll(vessel);

        public override BuildResult Mount(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result) =>
            HullEquipment.StandUpright(cell, vessel, result, footInHull: false, MarkOf(def.Id) > 1 ? "Needs two solid hull blocks below" : "Needs a solid hull block below");
    }

    public static readonly AntennaFamily Family = new();

    /// <summary>The mark of an antenna, 1 to 3, or 0 for anything else.</summary>
    public static int MarkOf(string id) => Family.MarkOf(id);

    public static float RangeOf(int mark) => mark switch { 1 => 1.5f, 2 => 2f, 3 => 3f, _ => 1f };

    /// <summary>How deep an antenna works, in metres.</summary>
    public static float DepthLimitOf(int mark) => mark switch { 1 => 20f, 2 => 50f, _ => float.PositiveInfinity };

    /// <summary>Radians a second.</summary>
    private static float TurnOf(int mark) => MathF.Tau / (mark == 3 ? 3f : 4f);

    /// <summary>The cells an antenna stands in: the one the game knows it by and, past the Mk I, the one at its left.</summary>
    public static LocalGridCoord[] CellsOf(int mark, LocalGridCoord cell) => HullEquipment.CellsOf(Family, mark, cell);

    /// <summary>
    /// Where a view is on its sheet, from the first one, at the top left. The game counts Y from the bottom. The sheet of the
    /// halos is the same, smaller.
    /// </summary>
    public static SpriteFrameDef CutOf(SpriteHandleDef first, int mark, int view)
    {
        (int x, int row, int start, int end) = RadarViews.PlaceOf(mark, view);
        float scale = first.W / _viewWidth;
        SpriteFrameDef cut = first.CloneAtOffset(x * scale, first.Y - row * first.H);
        cut.W = (end - start) * scale;
        return cut;
    }

    /// <summary>The frames of the views of a head or its halo, made from the first one. Empty while its image is not there yet.</summary>
    public static ushort[] FramesOf(LightDef def, int handle)
    {
        if (!_frames.TryGetValue((def.Id, handle), out ushort[]? frames))
        {
            if (def.FrameIds is not { } ids || handle >= ids.Length || SpriteFrameTable.Get(ids[handle]).TextureId == 0)
            {
                return [];
            }
            frames = new ushort[RadarViews.CountOf(MarkOf(def.Id))];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = SpriteFrameTable.ResolveVariant(ids[handle], CutOf(def.Sprites[handle], MarkOf(def.Id), i));
            }
            _frames.Add((def.Id, handle), frames);
        }
        return frames;
    }

    /// <summary>
    /// The view of a head that has turned by <paramref name="angle"/>, and how to stretch it and shift it to the right, in cells,
    /// so that its two sides go without a jump to where they are in the next view. The head of a Mk II is not symmetrical, and
    /// its middle would sway: it has more views, shown as they are.
    /// </summary>
    public static (int View, float Stretch, float Shift) ViewAt(int mark, float angle)
    {
        int count = RadarViews.CountOf(mark);
        float turns = angle / MathF.Tau;
        turns -= MathF.Floor(turns);
        // The last view at or before this angle. The first one is at 0.
        int view = 0;
        for (int step = 128; step > 0; step >>= 1)
        {
            if (view + step < count && RadarViews.AngleOf(mark, view + step) <= turns)
            {
                view += step;
            }
        }
        float from = RadarViews.AngleOf(mark, view);
        float to = view + 1 < count ? RadarViews.AngleOf(mark, view + 1) : 1f;
        float part = (turns - from) / (to - from);
        if (mark == _uneven)
        {
            return (part < 0.5f ? view : (view + 1) % count, 1f, 0f);
        }
        (float left, float right) = RadarViews.EdgesOf(mark, view);
        (float nextLeft, float nextRight) = RadarViews.EdgesOf(mark, (view + 1) % count);
        float wantedLeft = left + (nextLeft - left) * part;
        float wantedRight = right + (nextRight - right) * part;
        float stretch = (wantedLeft + wantedRight) / (left + right);
        return (view, stretch, wantedRight - stretch * right);
    }

    /// <summary>Whether a radar serves to see farther. A regulator is a radar only in the game's data.</summary>
    private static bool Widens(Radar radar) => !Regulator.Family.Is(radar.DefId);

    /// <summary>Whether someone operates a radar that has power on this vessel.</summary>
    public static bool IsOperated(GridBase? vessel)
    {
        if (vessel is null || !vessel)
        {
            return false;
        }
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Radar { IsOperated: true, IsOnAndPowered: true } radar && (bool)radar && Widens(radar))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether an antenna can serve a radar: it has power and is not too deep for its mark.</summary>
    public static bool IsReady(Light antenna) => antenna.IsOnAndPowered && CanSee(antenna);

    // The depth of the cell it is placed in, below the calm sea: the waves do not make it come and go at its limit.
    private static bool CanSee(Light antenna) => OceanCurrent.Level - antenna.Transform.Position.Y <= DepthLimitOf(MarkOf(antenna.DefId));

    /// <summary>How much the antennas of a vessel widen the view for an operated radar. 1 when none can.</summary>
    public static float Widening(GridBase? vessel)
    {
        float best = 1f;
        if (vessel is null || !vessel)
        {
            return best;
        }
        List<Light> lights = vessel.Lights;
        for (int i = 0; i < lights.Count; i++)
        {
            int mark = MarkOf(lights[i].DefId);
            if (mark > 0 && (bool)lights[i] && RangeOf(mark) > best && IsReady(lights[i]))
            {
                best = RangeOf(mark);
            }
        }
        return best;
    }

    [HarmonyPatch(typeof(Radar), "WantedRange", MethodType.Getter)]
    [HarmonyPostfix]
    public static void WantedRange(Radar __instance, ref float __result)
    {
        __result = __instance.IsOperated && __instance.IsOnAndPowered && Widens(__instance) && __instance.Parent == GameManager.PlayerGridBase ? Widening(__instance.Parent) : 1f;
    }

    /// <summary>Turns the antennas that work, and shows on the screens of the radars what they do.</summary>
    public static void UpdateAll(GridBase vessel)
    {
        bool seeing = false;
        float beam = 0f;
        int best = 0;
        List<Light> lights = vessel.Lights;
        for (int i = 0; i < lights.Count; i++)
        {
            if (MarkOf(lights[i].DefId) > 0 && (bool)lights[i])
            {
                bool working = HullEquipment.IsWorking(lights[i]);
                seeing |= working;
                float angle = Turn(lights[i], working);
                if (working && MarkOf(lights[i].DefId) > best)
                {
                    // The beam on the screen goes round with the antenna that counts.
                    (best, beam) = (MarkOf(lights[i].DefId), angle);
                }
            }
        }
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Radar radar && (bool)radar && Widens(radar))
            {
                ShowScreen(radar, radar.IsOnAndPowered, seeing && radar.IsOperated, beam);
            }
        }
    }

    private static float Turn(Light antenna, bool working)
    {
        State state = _states.GetOrCreateValue(antenna);
        int mark = MarkOf(antenna.DefId);
        float now = GameTime.AnimationTime;
        float passed = Math.Clamp(now - state.Time, 0f, 0.25f);
        state.Time = now;
        if (working)
        {
            state.Angle = (state.Angle + TurnOf(mark) * passed) % MathF.Tau;
        }
        (int view, float stretch, float shift) = ViewAt(mark, state.Angle);
        // Its image is trimmed, so not always centred on the axis.
        (_, _, int start, int end) = RadarViews.PlaceOf(mark, view);
        shift += stretch * ((start + end) / _viewWidth - 1f);
        stretch *= (end - start) / _viewWidth;
        // The antenna is placed upside down: its right is the left of the world.
        float across = (mark > 1 ? 0.5f : 0f) - shift;
        Pose(antenna, "Head", view, stretch, across);
        Pose(antenna, "Halo", view, stretch, across);
        int foot = antenna.FindHandleIndex("FootHalo");
        if (foot > 0)
        {
            Open(antenna.Sprites!, foot);
            antenna.SetHandleEnabled(foot, antenna.Sprites![0].Enabled);
        }
        return state.Angle;
    }

    private static void Pose(Light antenna, string name, int view, float stretch, float across)
    {
        int handle = antenna.FindHandleIndex(name);
        if (handle <= 0 || antenna.Sprites![handle].CachedTransform is not { } transform)
        {
            return;
        }
        if (FramesOf(antenna.LightDef, handle) is { Length: > 0 } frames)
        {
            antenna.SetHandleDef(handle, frames[view]);
        }
        transform.LocalPosition = new float2(across, transform.LocalPosition.Y);
        transform.LocalScale = new float2(stretch, 1f);
        // All go together behind the blueprint of another mark.
        antenna.SetHandleEnabled(handle, antenna.Sprites[0].Enabled);
    }

    /// <summary>
    /// A blueprint is outlined all along, as a task. The game has just tinted its images: the halos must be clear again before they
    /// open. A blueprint shows the first view, which fills its image.
    /// </summary>
    [HarmonyPatch(typeof(Blueprint), nameof(Blueprint.PlaceBlueprint))]
    [HarmonyPostfix]
    public static void PlaceBlueprint(Blueprint __instance)
    {
        if (MarkOf(__instance.BuiltDef.Id) == 0 || __instance.Sprites is not { } sprites)
        {
            return;
        }
        Open(sprites, __instance.BuiltDef.HandleIndexOf("Halo"));
        Open(sprites, __instance.BuiltDef.HandleIndexOf("FootHalo"));
    }

    private static void Open(SpriteVisual[] sprites, int halo)
    {
        if (halo > 0 && halo < sprites.Length && sprites[halo].CachedTransform is { } transform)
        {
            sprites[halo].Color = default;
            transform.LocalScale = float2.One;
        }
    }

    private static void ShowScreen(Radar radar, bool lit, bool seeing, float beam)
    {
        int sweep = radar.FindHandleIndex("Sweep");
        radar.SetHandleEnabled(radar.FindHandleIndex("Screen"), lit);
        radar.SetHandleEnabled(sweep, lit && seeing);
        if (sweep > 0 && radar.Sprites![sweep].CachedTransform is { } transform)
        {
            transform.LocalRotation = -beam;
        }
    }

    /// <summary>The station's range comes from the antennas, so its tooltip says what it gets, or what it lacks.</summary>
    [HarmonyPatch(typeof(RadarDef), nameof(RadarDef.DrawFowRange))]
    [HarmonyPrefix]
    public static bool DrawFowRange(RadarDef __instance)
    {
        if (!Regulator.Family.Is(__instance.Id))
        {
            ValueWidgets.Row(GameStrings.FowRange.DisplayString, Describe(GameManager.PlayerGridBase));
        }
        return false;
    }

    public static string Describe(GridBase? vessel)
    {
        bool any = false;
        bool powered = false;
        if (vessel is not null && vessel)
        {
            foreach (Light light in vessel.Lights)
            {
                if (MarkOf(light.DefId) > 0 && (bool)light)
                {
                    any = true;
                    powered |= light.IsOnAndPowered;
                }
            }
        }
        if (!any)
        {
            return "Needs a Radar Antenna";
        }
        float range = Widening(vessel);
        if (range <= 1f)
        {
            return powered ? "Antenna too deep" : "Antenna without power";
        }
        string times = range.ToString("0.#", CultureInfo.InvariantCulture) + "x";
        return IsOperated(vessel) ? times : times + " when operated";
    }

    /// <summary>The build menu gives any radar a range of its own, which is that of its antenna. Only the first line stays, its power draw.</summary>
    [HarmonyPatch(typeof(BuildMenuUi), "CollectStats")]
    [HarmonyPostfix]
    public static void CollectStats(ThingDef def, ref int __result)
    {
        if (def is RadarDef)
        {
            __result = Math.Min(__result, 1);
        }
    }
}
