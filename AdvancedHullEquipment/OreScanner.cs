using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>The ore scanners: they read the pulses of a sonar through the Magnetron Domes.</summary>
public sealed class ScannerFamily() : ConsoleFamily("Ore Scanner", "OreScannerMk", 1, 3)
{
    public override bool HasFault(PoweredDevice console) =>
        console is Sonar scanner && !Link.On(scanner.Parent, scanner, ScannerDevices.SonarFor(scanner.Parent, scanner.SonarDef)).Works;

    public override bool HasWarning(PoweredDevice console) => ScannerDevices.ReportsDomes(console.Parent);
}

/// <summary>
/// An ore scanner has no screen of its own. It adds the ores to the sweep of the sonars on its vessel, at their range.
/// It needs a sonar of its own mark or better: a Mk II works with a Sonar Mk II or III, a Mk III with a Sonar Mk III only.
/// </summary>
[HarmonyPatch]
public static class ScannerDevices
{
    public static bool IsScanner(SonarDef def) => Consoles.OreScanner.Is(def.Id);

    /// <summary>1, 2 or 3 for an ore scanner.</summary>
    public static int MarkOf(SonarDef scanner) => Consoles.OreScanner.MarkOf(scanner.Id);

    /// <summary>A scanner needs a sonar of its own mark or better.</summary>
    public static bool Fits(SonarDef scanner, SonarDef sonar) => sonar.Tier >= MarkOf(scanner);

    /// <summary>The best scanner of a vessel for a sonar: one that works with it first, then as the game ranks devices.</summary>
    public static Sonar? BestScanner(GridBase? vessel, SonarDef? sonar) =>
        Best(vessel, device => IsScanner(device.SonarDef) ? Rank(device) + (sonar is not null && Fits(device.SonarDef, sonar) ? 1000 : 0) : -1);

    public static Sonar? BestSonar(GridBase? vessel) => Best(vessel, device => IsScanner(device.SonarDef) ? -1 : Rank(device));

    /// <summary>The sonar that a scanner works with: one that fits it and is on first, then as the game ranks devices.</summary>
    public static Sonar? SonarFor(GridBase? vessel, SonarDef scanner) =>
        Best(vessel, device => IsScanner(device.SonarDef) ? -1 : Rank(device) + (Fits(scanner, device.SonarDef) && device.IsOnAndPowered ? 1000 : 0));

    /// <summary>Whether an ore scanner that is on and has all the rest says that domes are not compatible, or not aligned.</summary>
    public static bool ReportsDomes(GridBase? vessel)
    {
        if (vessel is null || !vessel)
        {
            return false;
        }
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Sonar { IsOnAndPowered: true } scanner && (bool)scanner && IsScanner(scanner.SonarDef)
                && Link.On(vessel, scanner, SonarFor(vessel, scanner.SonarDef)) is { Fits: true, SonarWorks: true } link && (link.OddOreDome || link.Misaligned))
            {
                return true;
            }
        }
        return false;
    }

    private static int Rank(Sonar device) => device.Tier * 2 + (device.IsOnAndPowered ? 1 : 0);

    private static Sonar? Best(GridBase? vessel, Func<Sonar, int> rank)
    {
        if (vessel is null || !vessel)
        {
            return null;
        }
        Sonar? best = null;
        int top = -1;
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Sonar device && (bool)device && rank(device) is var value && value > top)
            {
                (best, top) = (device, value);
            }
        }
        return best;
    }

    // The game ranks every sonar device together. A scanner is only shown in the sonar's window when there is no sonar.
    [HarmonyPatch(typeof(ThingWindows), "ResolveOnVessel")]
    [HarmonyPostfix]
    public static void ResolveOnVessel(ThingWindowKind kind, GridBase? vessel, ref Thing? __result)
    {
        if (kind == ThingWindowKind.Sonar && __result is Sonar found && IsScanner(found.SonarDef))
        {
            __result = BestSonar(vessel) ?? found;
        }
    }

    /// <summary>A scanner does not sweep by itself.</summary>
    [HarmonyPatch(typeof(SonarSweep), nameof(SonarSweep.Step))]
    [HarmonyPrefix]
    public static bool Step(SonarSweepData sweep) => !(Sonars.DefOf(sweep) is { } def && IsScanner(def));

    /// <summary>The sonar's beam also finds every ore it passes over, whatever stands in between.</summary>
    [HarmonyPatch(typeof(SonarSweep), nameof(SonarSweep.Step))]
    [HarmonyPostfix]
    public static void AddOres(ref SonarReturnRing ring, SonarSweepData sweep, GridBase? ownVessel, List<ResourceSource> deposits, float2 origin, float surface, float from, float step, int range, float now, ref uint seed)
    {
        if (Sonars.DefOf(sweep) is { } sonar && !IsScanner(sonar) && BestScanner(ownVessel, sonar) is { IsOnAndPowered: true } scanner && Fits(scanner.SonarDef, sonar))
        {
            Scan(ref ring, deposits, origin, surface, from, step, range, now, ref seed);
        }
    }

    public static void Scan(ref SonarReturnRing ring, List<ResourceSource> deposits, float2 origin, float surface, float from, float step, int range, float now, ref uint seed)
    {
        for (int i = 0; i < deposits.Count; i++)
        {
            ResourceSource deposit = deposits[i];
            if (!deposit || !Ores.TryKind(deposit.MinableDef.Id, out SonarKind kind))
            {
                continue;
            }
            float2 position = deposit.Transform.Position;
            float2 delta = position - origin;
            float distance = delta.Length();
            if (position.Y > surface || distance <= 0f || distance > range)
            {
                continue;
            }
            float ahead = SonarSweep.Wrap(SonarSweep.ScreenAngle(delta) - from);
            if (ahead > 0f && ahead <= step)
            {
                ring.Add(new SonarReturn { Position = position, Time = now, Jitter = SonarSweep.Next01(ref seed), Bin = -1, Kind = kind });
            }
        }
    }
}
