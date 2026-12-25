using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// The one place where the mod learns that a piece of a vessel was built, loaded or taken down, or a blueprint placed. Each theme is told in turn.
/// </summary>
[HarmonyPatch]
public static class VesselChanges
{
    [HarmonyPatch(typeof(GridBase), "RegisterStructure")]
    [HarmonyPostfix]
    public static void AfterRegistered(GridBase __instance, Structure structure)
    {
        CornerLadders.OnBuilt(__instance, structure);
        PressureSharing.OnBuilt(__instance, structure);
        ReinforcedWalls.OnBuilt(__instance, structure);
        BeamWeight.OnChanged(__instance, structure);
    }

    [HarmonyPatch(typeof(GridBase), "DeregisterStructure")]
    [HarmonyPostfix]
    public static void AfterDeregistered(GridBase __instance, Structure structure)
    {
        CornerLadders.OnGone(__instance, structure);
        PressureSharing.OnGone(__instance, structure);
        ReinforcedWalls.OnGone(__instance, structure);
        BeamWeight.OnChanged(__instance, structure);
    }

    /// <summary>A blueprint is not registered as a structure: it is drawn when it joins its vessel, and once its two drawings exist.</summary>
    [HarmonyPatch(typeof(Blueprint), nameof(Blueprint.OnVesselRegistered))]
    [HarmonyPostfix]
    public static void AfterPlanRegistered(Blueprint __instance) => OnPlan(__instance);

    [HarmonyPatch(typeof(Blueprint), nameof(Blueprint.PlaceBlueprint))]
    [HarmonyPostfix]
    public static void AfterPlanPlaced(Blueprint __instance) => OnPlan(__instance);

    private static void OnPlan(Blueprint plan)
    {
        if (plan is { Parent: { } vessel, IsDestroyed: false })
        {
            CornerLadders.OnPlan(plan);
            Portholes.OnPlan(vessel, plan);
        }
    }
}

/// <summary>The game weighs a vessel again when a block comes or goes, not a beam: its weight waited for the next block or loading.</summary>
public static class BeamWeight
{
    public static void OnChanged(GridBase vessel, Structure structure)
    {
        if (structure is StructuralBeam && GameManager.IsInPlay && !vessel.DoNotCleanup)
        {
            vessel.CalculateBounds();
        }
    }
}
