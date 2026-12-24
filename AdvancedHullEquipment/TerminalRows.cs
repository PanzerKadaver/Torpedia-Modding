using System.Reflection.Emit;
using Brutal.ImGuiApi;
using HarmonyLib;
using Torpedia;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>
/// The list of a Terminal writes in orange the name of a device that is in error: a console whose lamp blinks, or a dome that is
/// of no use to it. It also writes the whole name of the hull equipment, on two lines if need be: the game cuts the end, where a dome
/// says which quarter it opens. The game's own call is replaced by the same one with these changes.
/// </summary>
[HarmonyPatch("Torpedia.Ui.VesselTerminalUi+Window", "DrawDeviceRow")]
public static class TerminalRows
{
    // The orange of the lamps, as the interface wants it: alpha, blue, green, red.
    public const uint Orange = 0xFF0D73FFu;

    private static PoweredDevice? _device;

    public static bool IsInError(PoweredDevice device) => device is Light dome ? Domes.IsAtFault(dome) : Consoles.Blinks(device);

    [HarmonyPrefix]
    public static void Prefix(PoweredDevice device) => _device = device;

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
    {
        int replaced = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.operand is System.Reflection.MethodInfo { Name: nameof(TableWidgets.ListRow) })
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(TerminalRows), nameof(ListRow));
                replaced++;
            }
            yield return instruction;
        }
        if (replaced != 1)
        {
            throw new InvalidOperationException($"TerminalRows: {replaced} calls to ListRow in the Terminal's DrawDeviceRow, 1 expected");
        }
    }

    // The same arguments as the game's.
    public static bool ListRow(ImString id, SpriteIcon icon, ImString label, bool selected, ImGuiSelectableFlags flags, bool enabled, float height, bool rowHovered, bool wrap)
    {
        RowColours colours = ColourSets.Row(RowColourId.List);
        if (_device is { } device && IsInError(device))
        {
            colours = colours with { Ink = Orange };
        }
        if (_device is Light piece && HullEquipment.Of(piece) is not null)
        {
            label = piece.DisplayName;
            wrap = true;
        }
        return TableWidgets.ListRow(id, icon, label, selected, in colours, flags, enabled, height, rowHovered, wrap);
    }
}
