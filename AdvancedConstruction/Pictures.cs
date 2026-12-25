using Brutal.Numerics;
using HarmonyLib;
using Torpedia.Rendering;

namespace AdvancedConstruction;

/// <summary>The one place where the mod sees each picture before the game draws it.</summary>
[HarmonyPatch(typeof(SpriteSubmitter), "SubmitHandle")]
public static class Pictures
{
    [HarmonyPrefix]
    public static void BeforeDrawn(ref SpriteVisual sprite, ref OutlineTint outline, ref float4 cloth)
    {
        WallDrawing.Clean(ref sprite, ref outline, ref cloth);
    }
}
