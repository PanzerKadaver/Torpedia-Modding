using System.Reflection;
using System.Reflection.Emit;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>The sonars: they hear through the Sonar Domes on the hull.</summary>
public sealed class SonarFamily() : ConsoleFamily("Sonar", "SonarMk", 1, 3)
{
    public override bool HasFault(PoweredDevice console) => Domes.ReachOf(console.Parent, Domes.Sonar).Widest == 0;

    public override bool HasWarning(PoweredDevice console) => Domes.HasTooAdvanced(console.Parent, Domes.Sonar);
}

/// <summary>
/// The Sonar Mk III sweeps with two opposite beams: each point of the screen is swept twice a turn. The game sweeps a sonar in
/// <see cref="SonarSweep.Step"/>, one beam at a time, and draws its screen in a shader with one beam. The second beam is the same
/// step half a turn away, and the shader (<see cref="ScopeShader"/>) draws it when told so through the
/// <c>running</c> value it is given: 2 instead of 1. The same value carries the error to write on the screen (<see cref="ScreenError.Signal"/>).
/// </summary>
[HarmonyPatch]
public static class Sonars
{
    public const string TwoBeamsId = "SonarMk3";

    private static readonly Dictionary<SonarSweepData, SonarDef> _defs = [];

    [ThreadStatic]
    private static bool _inSecond;

    private static readonly FieldInfo _request = AccessTools.Field(typeof(SonarScopeRenderer), "_request");

    private static Sonar? _drawn;

    public static bool HasTwoBeams(SonarDef def) => def.Id == TwoBeamsId;

    /// <summary>Whose sweep it is, among the sonars and the ore scanners, or null.</summary>
    public static SonarDef? DefOf(SonarSweepData sweep) => _defs.GetValueOrDefault(sweep);

    /// <summary>Every sonar has the ranges of the domes.</summary>
    [HarmonyPatch(typeof(SonarDef), nameof(SonarDef.Normalize))]
    [HarmonyPostfix]
    public static void Normalize(SonarDef __instance)
    {
        if (__instance.Settings is { } settings)
        {
            _defs[settings] = __instance;
            settings.Ranges = [.. Domes.Ranges.Select(metres => new SonarRangeData { Metres = metres })];
        }
    }

    /// <summary>The second beam: the same step, half a turn away. Its own patches run for it too, the ore scanner's among them.</summary>
    [HarmonyPatch(typeof(SonarSweep), nameof(SonarSweep.Step))]
    [HarmonyPostfix]
    public static void SecondBeam(ref SonarReturnRing ring, SonarSweepData sweep, in SonarTerrain terrain, List<GridBase> vessels, GridBase? ownVessel, List<ResourceSource> deposits, List<Creature> creatures, float2 origin, float surface, float from, float step, int range, float now, ref uint seed)
    {
        if (_inSecond || DefOf(sweep) is not { } def || !HasTwoBeams(def))
        {
            return;
        }
        _inSecond = true;
        try
        {
            SonarSweep.Step(ref ring, sweep, in terrain, vessels, ownVessel, deposits, creatures, origin, surface, SonarSweep.Wrap(from + MathF.PI), step, range, now, ref seed);
        }
        finally
        {
            _inSecond = false;
        }
    }

    /// <summary>The sonar whose screen is drawn this frame: the renderer forgets it before it writes the shader's values.</summary>
    [HarmonyPatch(typeof(SonarScopeRenderer), nameof(SonarScopeRenderer.RecordCompute))]
    [HarmonyPrefix]
    public static void BeforeRecord() => _drawn = _request.GetValue(null) as Sonar;

    /// <summary>What the shader is told for <c>running</c>: the number of beams, and the error on the screen.</summary>
    public static float Running(float running)
    {
        if (_drawn is not { } sonar || !ScopeShader.Works)
        {
            return running;
        }
        Link link = ScannerScope.Current;
        return Beams(running, sonar.SonarDef) + (ReferenceEquals(link.Sonar, sonar) ? ScreenError.Signal(link.Error, Consoles.LitNow()) : 0);
    }

    public static int Beams(float running, SonarDef def) => running > 0.5f ? HasTwoBeams(def) ? 2 : 1 : 0;

    [HarmonyPatch(typeof(SonarScopeRenderer), nameof(SonarScopeRenderer.RecordCompute))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> TellBeams(IEnumerable<CodeInstruction> code)
    {
        MethodInfo running = AccessTools.Method(typeof(Sonars), nameof(Running));
        int found = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.opcode == OpCodes.Stfld && instruction.operand is FieldInfo { Name: "Running", DeclaringType.Name: "ScopeParams" })
            {
                found++;
                // The game writes `IsOnAndPowered ? 1f : 0f`: the 0 branch jumps straight to this store. Its label moves to the call,
                // or a sonar that is off or unpowered would skip it, and its screen would never show an error.
                CodeInstruction call = new(OpCodes.Call, running);
                instruction.MoveLabelsTo(call);
                yield return call;
            }
            yield return instruction;
        }
        if (found != 1)
        {
            throw new InvalidOperationException($"Sonars: {found} writes of ScopeParams.Running in SonarScopeRenderer.RecordCompute, 1 expected");
        }
    }
}
