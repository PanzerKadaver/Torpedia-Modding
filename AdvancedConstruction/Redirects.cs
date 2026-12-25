using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace AdvancedConstruction;

/// <summary>Transpiler helper: a game method calls the mod's method instead of one of the game's, with the same arguments.</summary>
public static class Redirects
{
    public static IEnumerable<CodeInstruction> One(IEnumerable<CodeInstruction> code, MethodInfo game, MethodInfo ours, MethodBase where)
    {
        List<CodeInstruction> list = [.. code];
        List<CodeInstruction> calls = [.. list.Where(instruction => instruction.Calls(game))];
        if (calls.Count != 1)
        {
            throw new InvalidOperationException($"{calls.Count} calls of {game.DeclaringType?.Name}.{game.Name} in {where.DeclaringType?.Name}.{where.Name}, 1 expected");
        }
        calls[0].opcode = OpCodes.Call;
        calls[0].operand = ours;
        return list;
    }
}
