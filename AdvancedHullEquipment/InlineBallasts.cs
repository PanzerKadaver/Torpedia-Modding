using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Animation;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>
/// The Inline Ballast Tanks, the game's ballast tanks built into the hull as a torpedo tube is. The game only knows "some hull" as a rule:
/// this asks for full blocks, Alloy or better, and keeps them so while the tank is there.
/// </summary>
[HarmonyPatch]
public static class InlineBallasts
{
    private const int AlloyTier = 3;

    private static readonly GameString _needsHull = GameString.GetOrCreate("AdvancedHullEquipment.InlineBallastNeedsHull", "Needs full hull blocks, Alloy or better");

    private static readonly Func<Thing, int> _slot = AccessTools.MethodDelegate<Func<Thing, int>>(AccessTools.PropertyGetter(typeof(Thing), "SignalAnimationSlot"));

    /// <summary>Every inline tank. A new one is added here and in the data, and nowhere else.</summary>
    private static readonly string[] _ids = ["InlineAlloyBallastTank", "InlineTitaniumBallastTank"];

    public static bool IsInline(StructureDef? def) => def is BuoyancyTankDef && Array.IndexOf(_ids, def.Id) >= 0;

    public static bool Holds(HullDef? hull) => hull is BlockDef { IsHollow: false } and not BlockCornerDef && hull.Tier >= AlloyTier;

    /// <summary>Whether the tank may go in this cell, or, for a hull piece, whether the tank already there may stay in it.</summary>
    public static BuildResult Check(StructureDef def, GridBase vessel, Grid2 at, BuildResult game)
    {
        if (vessel.PeekCell(at) is not { } cell)
        {
            return game;
        }
        if (IsInline(def))
        {
            return Holds(cell.Hull?.HullDef) ? game : BuildResult.Fail(_needsHull);
        }
        return def is HullDef hull and not WallDef and not BeamDef && IsInline(cell.Device?.StructureDef) && !Holds(hull)
            ? BuildResult.Fail(GameStrings.FailThingInLocation.AsString(cell.Device!))
            : game;
    }

    // The game's ballast tanks have no animation. Its own system does the work (clips in InlineBallasts.xml) once it is told of the signals and
    // given their values, all from 0 to 1: Direction, where the turbines are; Running, how fast they turn; Purging, where the heartbeat of the
    // osmotic cells is. The Xml binds them in that order.

    [HarmonyPatch(typeof(ThingDef), "CollectPublishedSignals")]
    [HarmonyPostfix]
    public static void AddSignals(ThingDef __instance, List<AnimSignalDef> into)
    {
        if (IsInline(__instance as StructureDef))
        {
            into.AddRange(__instance.Animations.Select(a => a.AnimSignalRef?.Def).OfType<AnimSignalDef>().Distinct());
        }
    }

    [HarmonyPatch(typeof(SignalAnimationSystem), nameof(SignalAnimationSystem.Register))]
    [HarmonyPostfix]
    public static void AddValues(Thing thing, IAnimatable?[] ____signals)
    {
        if (thing is BuoyancyTank tank && IsInline(tank.StructureDef) && _slot(tank) is >= 0 and int slot)
        {
            ____signals[slot] = new Pump(tank);
            LightUp(tank);
        }
    }

    /// <summary>What glows shows in the dark.</summary>
    private static void LightUp(BuoyancyTank tank)
    {
        foreach (string glow in (string[])["Glow", "Beat"])
        {
            if (tank.FindHandleIndex(glow) is >= 0 and int i && tank.Sprites is not null)
            {
                tank.Sprites[i].ForceUnlit = true;
            }
        }
    }

    /// <summary>The turbines have some weight: they gather speed when the pump starts, and run on for a while after it stops.</summary>
    private sealed class Pump(BuoyancyTank tank) : IAnimatable
    {
        // In blades a second, and seconds.
        private const float FullSpeed = 6f, StartTime = 0.5f, CoastTime = 2.5f;

        // The cells still beat while the turbine runs on, down to this speed.
        private const float BeatSpeed = 2f;

        private readonly float[] _values = new float[3];
        private double _last = GameTime.ElapsedTime;
        private float _position, _speed, _beat;

        public float[] AnimSignalValues
        {
            get
            {
                float passed = Math.Clamp((float)(GameTime.ElapsedTime - _last), 0f, 0.25f);
                _last = GameTime.ElapsedTime;
                float left = tank.TargetWaterWeight - tank.CurrentWaterWeight;
                int way = MathF.Abs(left) > 0.001f && (tank.IsOnAndPowered || tank.IsOperated) ? MathF.Sign(left) : 0;
                float change = FullSpeed / (way == 0 ? CoastTime : StartTime) * passed;
                _speed += Math.Clamp(way * FullSpeed - _speed, -change, change);
                _position += _speed * passed;
                _position -= MathF.Floor(_position);

                bool beating = _speed < -BeatSpeed;
                if (beating || _beat > 0f)
                {
                    // One beat a second. The last one goes on to its end.
                    _beat += passed;
                    _beat = _beat < 1f ? _beat : beating ? _beat - 1f : 0f;
                }
                _values[0] = _position;
                _values[1] = MathF.Abs(_speed) / FullSpeed;
                _values[2] = _beat;
                return _values;
            }
        }
    }

    // A tank can be placed mirrored: the game turns all of its pictures over. Its console must still read the right way.

    // The pictures of the consoles: where they are, and the middle of their console.
    private static readonly Dictionary<ushort, (float X, float Middle)> _console = [];

    [HarmonyPatch(typeof(ThingDef), nameof(ThingDef.BuildFrames))]
    [HarmonyPostfix]
    public static void AfterFrames(ThingDef __instance)
    {
        if (IsInline(__instance as StructureDef) && __instance.HandleIndexOf("Console") is >= 0 and int console)
        {
            FindConsole(__instance, console);
        }
    }

    private static void FindConsole(ThingDef tank, int console)
    {
        float middle = PlaceOf(tank, console);
        foreach (int handle in (int[])[console, tank.HandleIndexOf("WaterLevel")])
        {
            _console[tank.FrameIds![handle]] = (PlaceOf(tank, handle), middle);
        }
    }

    private static float PlaceOf(ThingDef def, int handle) => SpriteFrameTable.Pose(def.FrameIds![handle]).LocalPosition.X;

    /// <summary>
    /// Before the game draws a picture, of a tank as well as of its blueprint or its preview: in a mirrored one, the console and its
    /// gauge are turned over once more, each in its place around the middle of the console.
    /// </summary>
    [HarmonyPatch(typeof(SpriteSubmitter), "SubmitHandle")]
    [HarmonyPrefix]
    public static void BeforeDrawn(ref SpriteVisual sprite) => KeepUpright(ref sprite);

    private static void KeepUpright(ref SpriteVisual sprite)
    {
        if (sprite.Layer is LayerGroup.HullOver or LayerGroup.Ui && _console.TryGetValue(sprite.FrameId, out (float X, float Middle) place) && sprite.CachedTransform is { Parent: { } tank } picture)
        {
            sprite.FlipX = tank.LocalScale.X < 0f;
            picture.LocalPosition = new float2(sprite.FlipX ? 2f * place.Middle - place.X : place.X, picture.LocalPosition.Y);
        }
    }

    /// <summary>And the glow of the power lights, which is not a picture of the tank.</summary>
    [HarmonyPatch(typeof(PoweredDevice), nameof(PoweredDevice.TryGetLitPowerLamp))]
    [HarmonyPostfix]
    public static void AfterLamp(PoweredDevice __instance, bool __result, ref float2 position, bool isOn)
    {
        if (__result && __instance is BuoyancyTank tank && tank.Transform.LocalScale.X < 0f && IsInline(tank.StructureDef))
        {
            position = PlaceOfLamp(tank, isOn);
        }
    }

    private static float2 PlaceOfLamp(BuoyancyTank tank, bool isOn)
    {
        PowerLightsData lights = tank.PoweredDeviceDef.PowerLights!;
        Vector3Reference lamp = (isOn ? lights.Green : lights.Red)!;
        float middle = PlaceOf(tank.StructureDef, tank.FindHandleIndex("Console"));
        return VesselTilt.For(tank.Transform).ToDrawn(tank.TransformPoint(new float2(2f * middle - lamp.X, lamp.Y)));
    }
}
