using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Rendering;
using Torpedia.Ui;
using Color = Torpedia.Util.Color;

namespace AdvancedConstruction;

/// <summary>
/// One of the game's walls or portholes, built over a Reinforced Wall, takes the place of the whole piece (<see cref="BeamPlacement.EndUnder"/>).
/// The game allows it, and shows its green square. Here the square turns orange, with a word of warning below. It can still be built.
/// </summary>
[HarmonyPatch]
public static class ReplaceWarning
{
    // The orange of what is at fault in Advanced Hull Equipment.
    private static readonly Color _orange = new(1f, 0.45f, 0.05f);

    // Between the square and the text, in pixels.
    private const float Margin = 4f;

    private static readonly GameString _wall = GameString.GetOrCreate("AdvancedConstruction.ReplacesWall", "Replaces the Reinforced Wall");

    private static readonly GameString _porthole = GameString.GetOrCreate("AdvancedConstruction.PortholeReplacesWall", "Replaces the Reinforced Wall.\nTo keep it, use a Reinforced Porthole");

    /// <summary>What to tell the player about the piece in hand, where the cursor is.</summary>
    private static string? _warning;

    /// <summary>The warning for a piece in a cell, or null.</summary>
    public static string? For(StructureDef? def, GridBase? vessel, Grid2 at) =>
        def is WallDef wall && WallKind.Of(wall) is null && vessel is not null && wall.LocalGridBounds().Exists(cell => WallSurfaces.At(vessel, at + cell) is not null)
            ? (wall.IsWindow ? _porthole : _wall).DisplayString
            : null;

    /// <summary>The game has just coloured its square, by whether the piece may be built.</summary>
    [HarmonyPatch(typeof(ShipEditor), nameof(ShipEditor.Update))]
    [HarmonyPostfix]
    public static void AfterUpdate(ShipEditor __instance, BuildResult ____buildResult)
    {
        _warning = __instance.EditorMode == EditorMode.Structures && ____buildResult.CanBuild ? For(__instance.CurrentStructure, GameManager.PlayerGridBase, CursorManager.LocalCursorGridCoord) : null;
        if (_warning is not null)
        {
            CursorManager.SetColor(_orange);
        }
    }

    /// <summary>The game writes here why a piece cannot be built.</summary>
    [HarmonyPatch(typeof(ShipEditor), nameof(ShipEditor.Draw))]
    [HarmonyPostfix]
    public static void AfterDraw()
    {
        if (_warning is not null)
        {
            Write(_warning);
        }
    }

    /// <summary>The game writes around a point: here it is far enough from the square for the whole text to be below, however many lines it has.</summary>
    private static void Write(string warning)
    {
        CursorManager.Instance.Cursor.LabelAnchor(0f, out Tilt tilt, out float2 at);
        float cell = MathF.Abs(WorldDraw.WorldToScreen(at).Y - WorldDraw.WorldToScreen(at + new float2(0f, 1f)).Y);
        at.Y -= (TextStyles.Measure(TextStyle.OverPicture, warning).Y * 0.5f + Margin * UiMetrics.UiScale) / MathF.Max(cell, 1f);
        WorldDraw.DrawTextInWorld("###replacewarning", in tilt, at, warning, _orange);
    }
}
