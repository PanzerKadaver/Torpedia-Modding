using HarmonyLib;
using Torpedia;

namespace AdvancedConstruction;

/// <summary>
/// Where things may be built, and what happens when the crew has finished. Each kind of object has its own rule: a new one is added to
/// <see cref="_rules"/>.
/// </summary>
[HarmonyPatch]
public static class Building
{
    /// <summary>What a rule makes of the game's yes, for one cell of a new piece.</summary>
    private delegate BuildResult Rule(StructureDef def, GridBase vessel, Grid2 at, BuildResult game);

    private static readonly Rule[] _rules = [Portholes.Check, BeamPlacement.Check];

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.OnDataLoad))]
    [HarmonyPostfix]
    public static void AfterDataLoad(StructureDef __instance) => BeamPlacement.OpenRules(__instance);

    [HarmonyPatch(typeof(StructureDef), nameof(StructureDef.CanBuild), typeof(Grid2), typeof(GridBase), typeof(float))]
    [HarmonyPostfix]
    public static void AfterCanBuild(StructureDef __instance, Grid2 grid, GridBase gridBase, ref BuildResult __result)
    {
        for (int i = 0; i < _rules.Length && __result.CanBuild; i++)
        {
            __result = _rules[i](__instance, gridBase, grid, __result);
        }
    }

    /// <summary>Returns whether the game goes on with the building, perhaps of another piece.</summary>
    [HarmonyPatch(typeof(ThingCreator), "CreateStructure")]
    [HarmonyPrefix]
    public static bool BeforeCreate(GridBase vessel, LocalGridCoord grid, ref StructureDef def, bool refund, ref Structure? __result) =>
        Portholes.IsPorthole(def) ? Portholes.Finish(vessel, grid, def) : BeamPlacement.MakeWay(vessel, grid, ref def, refund, ref __result);

    [HarmonyPatch(typeof(ThingCreator), "CreateStructure")]
    [HarmonyPostfix]
    public static void AfterCreate(GridBase vessel, LocalGridCoord grid, bool refund, Structure? __result)
    {
        if (__result is Wall wall)
        {
            BeamPlacement.EndUnder(vessel, grid, wall, refund);
        }
    }

    /// <summary>The game's own way to take out a piece that another one replaces, its materials given back or not.</summary>
    public static readonly Action<GridBase, Structure, bool> Replace =
        AccessTools.Method(typeof(ThingCreator), "Replace", [typeof(GridBase), typeof(Structure), typeof(bool)]).CreateDelegate<Action<GridBase, Structure, bool>>();
}
