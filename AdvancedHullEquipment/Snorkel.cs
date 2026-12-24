using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ocean;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>An exhaust pipe joined to a snorkel breathes at the head of the mast.</summary>
[HarmonyPatch]
public static class SnorkelRules
{
    private static Pipe? _pipe;

    private static Light? _snorkel;

    /// <summary>The working snorkel that a pipe is joined to, or null.</summary>
    public static Light? CapOf(Pipe pipe) => CapOf(pipe, out _);

    private static Light? CapOf(Pipe pipe, out Grid2 way)
    {
        way = Grid2.Down;
        if (pipe.Parent is not { } vessel || !vessel)
        {
            return null;
        }
        List<Light> lights = vessel.Lights;
        for (int i = 0; i < lights.Count; i++)
        {
            Light light = lights[i];
            if (Mast.Is(light) && (bool)light && !light.IsDisabledByDamage && Mast.Joins(light, pipe, out way))
            {
                return light;
            }
        }
        return null;
    }

    /// <summary>A pipe joined to a snorkel is drawn so, without a red rim on that side.</summary>
    [HarmonyPatch(typeof(NetworkedThing), nameof(NetworkedThing.RefreshSprite))]
    [HarmonyPostfix]
    public static void RefreshSprite(NetworkedThing __instance)
    {
        if (__instance is Pipe pipe && (bool)pipe && CapOf(pipe, out Grid2 way) is not null)
        {
            Grid2.DirectionFlag back = way == Grid2.Down ? Grid2.DirectionFlag.Up : way == Grid2.Left ? Grid2.DirectionFlag.Right : Grid2.DirectionFlag.Left;
            pipe.SetHandleDef(0, pipe.FindVariantDef(pipe.Directions | back));
        }
    }

    /// <summary>
    /// Generators look for a way out among the open ends only. A pipe joined to a snorkel is one, also where the line goes on.
    /// </summary>
    [HarmonyPatch(typeof(GridBase), nameof(GridBase.SetOpenPipe))]
    [HarmonyPrefix]
    public static void SetOpenPipe(Pipe pipe, ref bool isOpenEnd)
    {
        if (!isOpenEnd && (bool)pipe && CapOf(pipe) is not null)
        {
            isOpenEnd = true;
        }
    }

    [HarmonyPatch(typeof(Pipe), nameof(Pipe.OnDestroy))]
    [HarmonyPrefix]
    public static void BeforeDestroy(Pipe __instance, out GridBase? __state) => __state = __instance.Parent;

    // The game takes a pipe that goes off its list with the call above.
    [HarmonyPatch(typeof(Pipe), nameof(Pipe.OnDestroy))]
    [HarmonyPostfix]
    public static void AfterDestroy(Pipe __instance, GridBase? __state) => __state?.PipeEnds.Remove(__instance);

    public enum Breathing { None, Osmotic, Free }

    /// <summary>How a snorkel lets the exhaust out: through the head above the waves, through its membrane, or not at all.</summary>
    public static Breathing Breath(Light snorkel)
    {
        float2 mouth = Mast.Of(snorkel).Mouth(snorkel);
        if (OceanCurrent.IsAboveSurface(mouth.X, mouth.Y))
        {
            return Breathing.Free;
        }
        return Mast.IsOsmotic(snorkel) ? Breathing.Osmotic : Breathing.None;
    }

    private static readonly Func<SolidFuelEngine, Pipe, bool> _sharesPipeNetwork =
        AccessTools.Method(typeof(SolidFuelEngine), nameof(SolidFuelEngine.SharesPipeNetwork)).CreateDelegate<Func<SolidFuelEngine, Pipe, bool>>();

    [HarmonyPatch(typeof(SolidFuelEngine), nameof(SolidFuelEngine.PowerPerTick), MethodType.Getter)]
    [HarmonyPostfix]
    public static void PowerPerTick(SolidFuelEngine __instance, ref float __result)
    {
        // The Reactor has no exhaust: it is left alone.
        if (__instance is not Reactor && __instance.SolidFuelEngineDef.NeedsExhaustPipe && __instance.Parent is { } vessel && (bool)vessel)
        {
            __result *= ShareOf(__instance, vessel);
        }
    }

    /// <summary>
    /// The share of its power that a generator makes: half when it can only breathe through a membrane, or more with a
    /// <see cref="Regulator"/>, for as much fuel. One open way out is enough for full power.
    /// </summary>
    private static float ShareOf(SolidFuelEngine generator, GridBase vessel)
    {
        float best = 0f;
        foreach (Pipe end in vessel.PipeEnds)
        {
            if (!end || !end.VentsOutside || !_sharesPipeNetwork(generator, end))
            {
                continue;
            }
            Light? snorkel = CapOf(end);
            Breathing breath = snorkel is not null ? Breath(snorkel) : CursorManager.IsSurface(end.LocalGridCoord, vessel) ? Breathing.Free : Breathing.None;
            if (breath == Breathing.Free)
            {
                return 1f;
            }
            if (breath == Breathing.Osmotic)
            {
                best = MathF.Max(best, Regulator.ShareOf(snorkel!));
            }
        }
        // Without any way out the game stops it by itself.
        return best > 0f ? best : 1f;
    }

    [HarmonyPatch(typeof(Pipe), nameof(Pipe.VentsOutside), MethodType.Getter)]
    [HarmonyPostfix]
    public static void VentsOutside(Pipe __instance, ref bool __result)
    {
        if (!__result && CapOf(__instance) is not null)
        {
            __result = true;
        }
    }

    [HarmonyPatch(typeof(Pipe), nameof(Pipe.AboveSurface), MethodType.Getter)]
    [HarmonyPostfix]
    public static void AboveSurface(Pipe __instance, ref bool __result)
    {
        Light? snorkel = CapOf(__instance);
        (_pipe, _snorkel) = (__instance, snorkel);
        if (snorkel is not null)
        {
            // The membrane of an Osmotic Snorkel lets the exhaust out under water, at any depth.
            __result = Breath(snorkel) != Breathing.None;
        }
    }

    private const float _bubbleChance = 0.3f;

    // A generator asks whether a pipe is above the surface, then lets smoke out at its end.
    [HarmonyPatch(typeof(GameEffects), nameof(GameEffects.VentSmoke))]
    [HarmonyPrefix]
    public static bool VentSmoke(ref float2 position) =>
        _snorkel is not { } snorkel || _pipe is not { } pipe || !snorkel || !IsAtEnd(pipe, position) || LetOut(snorkel, ref position);

    /// <summary>Whether the game is about to draw smoke at the end of a pipe.</summary>
    private static bool IsAtEnd(Pipe pipe, float2 position)
    {
        Grid2 way = pipe.MouthDirection;
        float2 end = pipe.Transform.Position;
        float2 usual = VesselTilt.For(pipe.Transform).ToDrawn(new float2(end.X + way.x * 0.33f, end.Y + way.y * 0.33f));
        return (usual - position).Length() < 0.05f;
    }

    /// <summary>The smoke goes to the head of the mast. Under water, the membrane gives out bubbles instead, now and then: returns false.</summary>
    private static bool LetOut(Light snorkel, ref float2 position)
    {
        position = VesselTilt.For(snorkel.Transform).ToDrawn(Mast.Of(snorkel).Smoke(snorkel));
        if (Breath(snorkel) != Breathing.Osmotic)
        {
            return true;
        }
        if (Random.Shared.NextSingle() < _bubbleChance)
        {
            BubbleManager.EmitAt(position, 2, OceanCurrent.SurfaceYAt(position.X), indoors: false);
        }
        return false;
    }

    /// <summary>Whether the block for the snorkel's own pipe already holds one, for a snorkel in <paramref name="cell"/>.</summary>
    public static bool HasPipe(GridBase vessel, LocalGridCoord cell, bool mirrored) =>
        vessel.Exists<Pipe>(cell + (mirrored ? Grid2.Right : Grid2.Left) + Grid2.Down);

    [HarmonyPatch(typeof(GridBase), "RegisterLight")]
    [HarmonyPostfix]
    public static void RegisterLight(GridBase __instance, Light light)
    {
        if (Mast.Is(light))
        {
            LeaveHull(__instance, light);
        }
    }

    /// <summary>The hull blocks stay the hull's: they can be upgraded under the snorkel, as a block under any hull light.</summary>
    private static void LeaveHull(GridBase vessel, Light snorkel)
    {
        foreach (Grid2 cell in snorkel.GridBounds.CachedGrids)
        {
            if (cell.y < snorkel.LocalGridCoord.Y && vessel.GetCell((LocalGridCoord)cell) is { } hull && ReferenceEquals(hull.Light, snorkel))
            {
                hull.Light = null!;
            }
        }
    }

    [HarmonyPatch(typeof(GridBase), "DeregisterLight")]
    [HarmonyPostfix]
    public static void DeregisterLight(GridBase __instance, Light light)
    {
        if (Mast.Is(light))
        {
            OpenPipes(__instance, light);
        }
    }

    /// <summary>A snorkel is gone: the pipes around its own are open again.</summary>
    private static void OpenPipes(GridBase vessel, Light snorkel)
    {
        Mast.Forget(snorkel);
        LocalGridCoord own = Mast.PipeCellOf(snorkel);
        foreach (Grid2 way in new[] { Grid2.Down, Grid2.Left, Grid2.Right })
        {
            if (vessel.Exists(own + way, out Pipe pipe) && pipe)
            {
                pipe.RefreshSprite();
            }
        }
    }
}
