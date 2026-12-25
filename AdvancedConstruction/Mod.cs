using HarmonyLib;
using TorpediaML;

namespace AdvancedConstruction;

public sealed class AdvancedConstructionMod : ITorpediaMod
{
    public void OnLoad(ModContext context)
    {
        context.Harmony.PatchAllUncategorized(typeof(AdvancedConstructionMod).Assembly);
        PatchSideLadders(context);
        context.Log("loaded");
        // Last: if a patch above fails, the game turns the mod off as well.
        context.RegisterDefTag(nameof(AdvancedConstructionNeedsTorpediaML), typeof(AdvancedConstructionNeedsTorpediaML));
    }

    /// <summary>
    /// The side steps lean on the inside of the game's path search, the likeliest to change. If they fail they go alone: with the
    /// whole mod off, a save would load without its Reinforced Walls.
    /// </summary>
    private static void PatchSideLadders(ModContext context)
    {
        Harmony harmony = new($"{context.ModId}.{SideLadders.Category}");
        try
        {
            harmony.PatchCategory(typeof(AdvancedConstructionMod).Assembly, SideLadders.Category);
        }
        catch (Exception e)
        {
            harmony.UnpatchAll(harmony.Id);
            context.LogWarning($"the crew will not step sideways off ladders, this version of the game is not supported: {e}");
        }
    }
}
