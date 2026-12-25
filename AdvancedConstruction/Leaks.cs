using System.Runtime.CompilerServices;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.EulerianWaterSim;
using Torpedia.Ui;

namespace AdvancedConstruction;

/// <summary>
/// A damaged Reinforced Wall leaks, as a block of hull does. The game already damages overloaded beams one by one, at random; only
/// blocks leak there, by opening their own cells between the sea and the room. A Reinforced Wall stands inside the room, so the water
/// comes in through it: the sea's pressure pushes it into the cell until the pressure is the same on both sides.
/// </summary>
[HarmonyPatch]
public static class Leaks
{
    /// <summary>
    /// Water per second, damage and pressure of 1. Set to leak about as much as the game's blocks do, measured from 20 to 200 m deep.
    /// </summary>
    private const float Flow = 30f;

    private const float TicksPerSecond = 10f;

    // The pieces that leak, to tell the player when one is sealed. Not saved: the damage is, and tells it again.
    private static readonly ConditionalWeakTable<StructuralBeam, object> _leaking = [];

    private static long _ticks;

    // The whole loop and not StructuralHull.OnPressureTick, which is small enough for the runtime to copy unpatched into its caller.
    [HarmonyPatch(typeof(GridTickManager), nameof(GridTickManager.Update))]
    [HarmonyPostfix]
    public static void AfterTicks()
    {
        int ticks = (int)Math.Clamp(GridTickManager.Ticks - _ticks, 0, GridTickManager.MAX_TICKS_PER_FRAME);
        _ticks = GridTickManager.Ticks;
        if (ticks > 0)
        {
            Tick(ticks);
        }
    }

    public static void Tick(int ticks)
    {
        foreach (GridBase vessel in GridBaseHandler.AllGridBases)
        {
            foreach (StructuralBeam piece in vessel.Beams)
            {
                if (ReinforcedWalls.IsReinforced(piece))
                {
                    Leak(vessel, piece, ticks);
                }
            }
        }
    }

    public static void Leak(GridBase vessel, StructuralBeam piece, int ticks)
    {
        // What hits the cell may find the wall behind first: both are one piece, so the damage is the piece's.
        if (vessel.PeekCell(piece.LocalGridCoord)?.Wall is { Damage: > 0f } wall && wall.WallDef == piece.HullDef.WallDef)
        {
            float damage = wall.Damage;
            wall.Damage = 0f;
            piece.ApplyDamage(damage);
        }
        // Taking a wall down raises its damage too: that is no leak.
        if (piece.Damage <= MoleManager.LEAK_DAMAGE_THRESHOLD || piece.IsDeconstructing)
        {
            if (_leaking.Remove(piece) && !piece.IsDeconstructing)
            {
                GameToasts.LeakSealed(piece);
            }
            return;
        }
        _leaking.TryAdd(piece, piece);
        float depth = vessel.AsWorldPosition(piece.LocalGridCoord).Y;
        if (depth > GameManager.SurfacePosition || !vessel.MoleManager.FillOcean)
        {
            return;
        }
        float inside = vessel.MoleManager.GetWaterTotal(piece.LocalGridCoord) / 9f, push = vessel.MoleManager.GetWaterPressure(depth) - inside;
        if (push > 0f)
        {
            vessel.MoleManager.AddWater(piece.LocalGridCoord.ToVector2(), push * Flow * piece.Damage * piece.Damage * ticks / TicksPerSecond);
        }
    }
}
