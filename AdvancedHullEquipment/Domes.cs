using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Rendering;

namespace AdvancedHullEquipment;

/// <summary>The range in metres of each quarter of the screen, 0 where it is closed. Clockwise from the upper right.</summary>
public readonly record struct Reach(int UpRight, int DownRight, int DownLeft, int UpLeft)
{
    public const int Quarters = 4;

    public int this[int quarter] => quarter switch { 0 => UpRight, 1 => DownRight, 2 => DownLeft, _ => UpLeft };

    public int Widest => Math.Max(Math.Max(UpRight, DownRight), Math.Max(DownLeft, UpLeft));

    /// <summary>The quarter a direction lies in, y up.</summary>
    public static int QuarterOf(float2 direction) => direction.X >= 0f ? (direction.Y >= 0f ? 0 : 1) : (direction.Y < 0f ? 2 : 3);

    /// <summary>Quarter by quarter, the shorter of the two.</summary>
    public static Reach Min(Reach a, Reach b) => new(Math.Min(a.UpRight, b.UpRight), Math.Min(a.DownRight, b.DownRight), Math.Min(a.DownLeft, b.DownLeft), Math.Min(a.UpLeft, b.UpLeft));

    /// <summary>Whether a quarter that is open here is closed in the other.</summary>
    public bool OpensMoreThan(Reach other) =>
        UpRight > 0 && other.UpRight == 0 || DownRight > 0 && other.DownRight == 0 || DownLeft > 0 && other.DownLeft == 0 || UpLeft > 0 && other.UpLeft == 0;

    public Reach With(int quarter, int metres) => quarter switch
    {
        0 => this with { UpRight = Math.Max(UpRight, metres) },
        1 => this with { DownRight = Math.Max(DownRight, metres) },
        2 => this with { DownLeft = Math.Max(DownLeft, metres) },
        _ => this with { UpLeft = Math.Max(UpLeft, metres) },
    };
}

/// <summary>
/// The hull domes: Sonar Domes for the sonar, Magnetron Domes for the ore scanner, four marks each. They are mounted as the game's
/// underwater lights are, but on a hull corner only, and open the quarter of the screen that the corner faces.
/// </summary>
[HarmonyPatch]
public static class Domes
{
    private const int _metresPerMark = 100;

    /// <summary>
    /// The domes of one kind, four marks, and the console that they work for. A dome is asked for the mark that is enough for the range
    /// of its sonar: it draws nothing while its station is switched off, and a Mk IV asked for 100 m draws as a Mk I. It hangs on an
    /// outside hull corner only.
    /// </summary>
    public sealed class DomeFamily(string name, string prefix, ConsoleFamily console) : HullFamily(name, prefix, 1, 4)
    {
        public ConsoleFamily Console { get; } = console;

        public override int Asked(Light dome)
        {
            int metres = AskedRange(dome, this);
            return metres <= 0 ? 0 : Math.Min(MarkOf(dome.DefId), Math.Max(1, (metres + _metresPerMark - 1) / _metresPerMark));
        }

        public override BuildResult Mount(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result) =>
            DiagonalMount.CanMount(vessel, cell, rotation) ? result
            : BuildResult.Fail(vessel.Exists<BlockCorner>(cell) ? "Rotate it to face out of the corner" : "Must be placed on an outside hull corner");

        /// <summary>Lights the domes that work and blinks those at fault: the game's power ticks are too far apart for that, and stop in a pause.</summary>
        public override void UpdateAll(GridBase vessel)
        {
            List<Light> lights = vessel.Lights;
            for (int i = 0; i < lights.Count; i++)
            {
                if (Is(lights[i]) && (bool)lights[i])
                {
                    ShowLamps(lights[i], IsLit(lights[i]));
                }
            }
        }
    }

    /// <summary>Open the quarters of the screen to the sonar.</summary>
    public static readonly DomeFamily Sonar = new("Sonar Dome", "SonarDomeMk", Consoles.Sonar);

    /// <summary>Open the quarters of the screen to the ore scanner, as far as the Sonar Dome of the quarter.</summary>
    public static readonly DomeFamily Magnetron = new("Magnetron Dome", "MagnetronDomeMk", Consoles.OreScanner);

    /// <summary>The ranges of every sonar: one for each mark. The game allows four.</summary>
    public static readonly int[] Ranges = [100, 200, 300, 400];

    private static DomeFamily? FamilyOf(Light light) => Sonar.Is(light) ? Sonar : Magnetron.Is(light) ? Magnetron : null;

    private static bool IsDome(Light light) => FamilyOf(light) is not null;

    /// <summary>
    /// The highest mark of dome that the consoles of a vessel take: one more than their own, so a Mk III takes them all. With several
    /// of them on, the best counts. With none on there is nothing to say: every dome will do.
    /// </summary>
    private static int HighestTaken(GridBase vessel, DomeFamily family)
    {
        int best = 0;
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Sonar { IsOn: true } console && (bool)console)
            {
                best = Math.Max(best, family.Console.MarkOf(console.DefId));
            }
        }
        return best == 0 ? int.MaxValue : best + 1;
    }

    /// <summary>Whether the console that this dome works for is of too low a mark for it. It is then of no use.</summary>
    private static bool IsTooAdvanced(Light dome, DomeFamily family) =>
        dome.Parent is { } vessel && (bool)vessel && family.MarkOf(dome.DefId) > HighestTaken(vessel, family);

    /// <summary>Whether a vessel has a dome of this kind on that its console does not take.</summary>
    public static bool HasTooAdvanced(GridBase? vessel, DomeFamily family)
    {
        if (vessel is null || !vessel)
        {
            return false;
        }
        int highest = HighestTaken(vessel, family);
        List<Light> lights = vessel.Lights;
        for (int i = 0; i < lights.Count; i++)
        {
            if (family.MarkOf(lights[i].DefId) > highest && IsOpen(lights[i]))
            {
                return true;
            }
        }
        return false;
    }

    // On, powered, and facing a quarter.
    private static bool IsOpen(Light dome) => (bool)dome && dome.IsOnAndPowered && DiagonalMount.IsDiagonal(dome.Transform.Rotation);

    private static int QuarterOf(Light dome) => Reach.QuarterOf(DiagonalMount.Down(dome.Transform.Rotation));

    /// <summary>How far the working domes of one kind reach. One that its console does not take opens nothing.</summary>
    public static Reach ReachOf(GridBase? vessel, DomeFamily family)
    {
        Reach reach = default;
        if (vessel is null || !vessel)
        {
            return reach;
        }
        int highest = HighestTaken(vessel, family);
        List<Light> lights = vessel.Lights;
        for (int i = 0; i < lights.Count; i++)
        {
            int mark = family.MarkOf(lights[i].DefId);
            if (mark > 0 && mark <= highest && IsOpen(lights[i]))
            {
                reach = reach.With(QuarterOf(lights[i]), mark * _metresPerMark);
            }
        }
        return reach;
    }

    // Top or bottom, left or right: the quarters of the screen, clockwise from the upper right.
    private static readonly string[] _corners = [" (TR)", " (BR)", " (BL)", " (TL)"];

    private static readonly Dictionary<(string Name, int Quarter), string> _names = [];

    /// <summary>
    /// The name of a dome says which quarter of the screen it opens. The list of a Terminal, among others, shows nothing but names.
    /// </summary>
    [HarmonyPatch(typeof(Structure), nameof(Structure.DisplayName), MethodType.Getter)]
    [HarmonyPostfix]
    public static void DisplayName(Structure __instance, ref string __result)
    {
        if (__instance is Light dome && IsDome(dome) && DiagonalMount.IsDiagonal(dome.Transform.Rotation))
        {
            __result = NameIn(QuarterOf(dome), __result);
        }
    }

    // Asked for at each frame: each name is made once.
    private static string NameIn(int quarter, string name)
    {
        if (!_names.TryGetValue((name, quarter), out string? full))
        {
            _names.Add((name, quarter), full = name + _corners[quarter]);
        }
        return full;
    }

    /// <summary>The lamps of a dome, and the light they shed, are on while it works (<see cref="HullEquipment.IsWorking"/>).</summary>
    [HarmonyPatch(typeof(PoweredDevice), nameof(PoweredDevice.OnPowerTick))]
    [HarmonyPostfix]
    public static void OnPowerTick(PoweredDevice __instance)
    {
        if (__instance is Light dome && IsDome(dome))
        {
            ShowLamps(dome, IsLit(dome));
        }
    }

    /// <summary>
    /// Whether a console complains about this dome, which is on: it is of too high a mark for the console, or it is a Magnetron Dome in a
    /// quarter without a working Sonar Dome. Its lamps blink then, with the lamp of the console. They shed no light around, as nothing
    /// is asked of the dome (<see cref="Power"/>).
    /// </summary>
    public static bool IsAtFault(Light dome) =>
        FamilyOf(dome) is { } family && IsOpen(dome) && (family == Sonar
            ? IsTooAdvanced(dome, family) && Consoles.HasPowered(dome.Parent, family.Console)
            : (IsTooAdvanced(dome, family) || ReachOf(dome.Parent, Sonar)[QuarterOf(dome)] == 0) && ScannerDevices.ReportsDomes(dome.Parent));

    private static bool IsLit(Light dome) => HullEquipment.IsWorking(dome) || Consoles.LitNow() && IsAtFault(dome);

    [HarmonyPatch(typeof(Light), nameof(Light.Power), MethodType.Getter)]
    [HarmonyPostfix]
    public static void Power(Light __instance, ref float __result)
    {
        if (IsDome(__instance) && HullEquipment.Asked(__instance) == 0)
        {
            __result = 0f;
        }
    }

    private static void ShowLamps(Light dome, bool shown)
    {
        int glow = dome.FindHandleIndex("Glow");
        // A dome hidden behind the blueprint that replaces it keeps its lamps hidden too.
        if (glow > 0)
        {
            dome.SetHandleEnabled(glow, shown && dome.Sprites![0].Enabled);
            if (!dome.Sprites![glow].Color.Equals(_lamps))
            {
                SpriteColours.SetBase(dome, glow, _lamps);
            }
        }
    }

    // How bright the lamps are. The emissive below cannot go under their full colour, so this dims them.
    private static readonly float4 _lamps = new(0.75f, 0.75f, 0.75f, 1f);

    // Full colour without any light on it, and a little more.
    private const float _emissive = 0.25f;

    /// <summary>The lamps shine by themselves, so that they show at night and at depth.</summary>
    [HarmonyPatch(typeof(Thing), nameof(Thing.SpriteEmissive), MethodType.Getter)]
    [HarmonyPostfix]
    public static void SpriteEmissive(Thing __instance, ref float __result)
    {
        if (__instance is Light dome && IsDome(dome) && (HullEquipment.IsWorking(dome) || IsAtFault(dome)))
        {
            __result = _emissive;
        }
    }

    /// <summary>The layer that shines: the lamps only, not the body.</summary>
    [HarmonyPatch(typeof(Thing), nameof(Thing.GlowHandle), MethodType.Getter)]
    [HarmonyPostfix]
    public static void GlowHandle(Thing __instance, ref int __result)
    {
        if (__instance is Light dome && IsDome(dome))
        {
            __result = dome.FindHandleIndex("Glow");
        }
    }

    /// <summary>
    /// The range that the dome's sonar is set to, or 0 when the dome is of no use: too advanced, no sonar switched on or, for a Magnetron
    /// Dome, no ore scanner switched on that fits it, or no working Sonar Dome in its quarter. With several sonars, the widest range counts.
    /// A Magnetron Dome asks no farther than the Sonar Dome of its quarter reaches.
    /// </summary>
    private static int AskedRange(Light dome, DomeFamily family)
    {
        GridBase? vessel = dome.Parent;
        if (vessel is null || !vessel || IsTooAdvanced(dome, family))
        {
            return 0;
        }
        bool ofOre = family == Magnetron;
        int widest = 0;
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Sonar { IsOn: true } sonar && (bool)sonar && !ScannerDevices.IsScanner(sonar.SonarDef) && sonar.Range > widest && (!ofOre || HasScannerFor(devices, sonar)))
            {
                widest = sonar.Range;
            }
        }
        // A Magnetron Dome reads the pulses of the Sonar Dome of its quarter: it never asks farther, and is of no use without one.
        return ofOre && widest > 0 && DiagonalMount.IsDiagonal(dome.Transform.Rotation) ? Math.Min(widest, ReachOf(vessel, Sonar)[QuarterOf(dome)]) : widest;
    }

    private static bool HasScannerFor(List<Device> devices, Sonar sonar)
    {
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Sonar { IsOn: true } scanner && (bool)scanner && ScannerDevices.IsScanner(scanner.SonarDef) && ScannerDevices.Fits(scanner.SonarDef, sonar.SonarDef))
            {
                return true;
            }
        }
        return false;
    }
}
