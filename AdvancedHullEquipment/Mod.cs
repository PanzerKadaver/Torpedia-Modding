using ModPersistentData;
using TorpediaML;

namespace AdvancedHullEquipment;

public sealed class AdvancedHullEquipmentMod : ITorpediaMod
{
    public void OnLoad(ModContext context)
    {
        ScannerSection.Failed = e => context.LogError("the scanner's controls are off until the next launch: " + e);
        ScopeShader.Failed = context.LogWarning;
        context.Harmony.PatchAll(typeof(AdvancedHullEquipmentMod).Assembly);
        PersistentData.For(context).Field("Ore", () => Ores.Chosen, name => Ores.Chosen = name, Ores.Everything);
        context.Log("ore scanners linked to the sonar, domes on the hull corners");
        // Last: if a patch above fails, the game turns the mod off as well.
        context.RegisterDefTag(nameof(AdvancedHullEquipmentNeedsTorpediaML), typeof(AdvancedHullEquipmentNeedsTorpediaML));
    }
}
