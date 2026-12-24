using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.Rendering;
using Torpedia.Rendering.Lighting;

namespace AdvancedHullEquipment;

/// <summary>
/// The consoles that work with the hull equipment. One rule for all: a console that is on but cannot do its work, for want of
/// equipment, is in fault. Its green power lamp blinks orange, and it draws <see cref="FaultDraw"/> at most
/// (<see cref="HullEquipment.BasePowerUsage"/>). Each family says when (<see cref="ConsoleFamily.HasFault"/>).
/// The game draws the lamp's glow in <see cref="PowerLampGlow.Submit"/>. Its call to <see cref="PoweredDevice.TryGetLitPowerLamp"/>
/// is replaced in the caller's IL (a patch on the small callee could be bypassed by inlining), and the orange glow is drawn after.
/// </summary>
[HarmonyPatch]
public static class Consoles
{
    public static readonly ConsoleFamily Sonar = new SonarFamily();

    public static readonly ConsoleFamily OreScanner = new ScannerFamily();

    /// <summary>A single thing: it gets better with its antenna.</summary>
    public static readonly ConsoleFamily RadarStation = new("Radar Station", "RadarStation", 0, 0);

    /// <summary>Every family of consoles. A new one is added here, and nowhere else.</summary>
    public static readonly ConsoleFamily[] Families = [Sonar, OreScanner, RadarStation, Regulator.Family];

    public static ConsoleFamily? Of(string id)
    {
        foreach (ConsoleFamily family in Families)
        {
            if (family.Is(id))
            {
                return family;
            }
        }
        return null;
    }

    // Every console of the mod is one or the other in the game's data. A sonar of another mod needs its domes too.
    private static ConsoleFamily? Of(PoweredDevice device) => device is Torpedia.Sonar ? Of(device.DefId) ?? Sonar : device is Radar ? Of(device.DefId) : null;

    /// <summary>Whether a vessel has a console of the family that is on and powered.</summary>
    public static bool HasPowered(GridBase? vessel, ConsoleFamily family)
    {
        if (vessel is null || !vessel)
        {
            return false;
        }
        List<Device> devices = vessel.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is PoweredDevice { IsOnAndPowered: true } device && (bool)device && family.Is(device.DefId))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Blinks per second; the lamp is orange for the first half of each.</summary>
    public const float Rate = 1.25f;

    public static readonly float4 Orange = new(1f, 0.45f, 0.05f, 1f);

    private static readonly List<(PoweredDevice Device, float2 At)> _faulty = [];

    private static int _texture;
    private static float2 _uvOffset;
    private static float2 _uvScale;
    private static float4 _uvClip;

    /// <summary>Whether <paramref name="device"/>, switched on and powered, cannot do its work.</summary>
    public static bool HasFault(PoweredDevice device) => Of(device) is { } family && (bool)device && device.IsOnAndPowered && family.HasFault(device);

    /// <summary>
    /// Whether the lamp of a console blinks orange: it is in fault, or a piece of its equipment is of no use to it. It then works with
    /// the others, and draws its full power.
    /// </summary>
    public static bool Blinks(PoweredDevice device) =>
        Of(device) is { } family && (bool)device && device.IsOnAndPowered && (family.HasFault(device) || family.HasWarning(device));

    /// <summary>What a console in fault still draws, in kW: it waits, powered, for what it lacks.</summary>
    public const float FaultDraw = 2f;

    /// <summary>Orange half of the blink.</summary>
    public static bool Lit(double seconds) => seconds * Rate % 1.0 < 0.5;

    public static bool LitNow() => Lit(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

    /// <summary>Stands for <see cref="PoweredDevice.TryGetLitPowerLamp"/> in the game's glow pass: a faulty device's green glow is kept back.</summary>
    public static bool Lamp(PoweredDevice device, out float2 position, out bool isOn)
    {
        if (!device.TryGetLitPowerLamp(out position, out isOn))
        {
            return false;
        }
        if (isOn && Blinks(device))
        {
            _faulty.Add((device, position));
            return false;
        }
        return true;
    }

    [HarmonyPatch(typeof(PowerLampGlow), nameof(PowerLampGlow.Submit))]
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> UseLamp(IEnumerable<CodeInstruction> code)
    {
        MethodInfo game = AccessTools.Method(typeof(PoweredDevice), nameof(PoweredDevice.TryGetLitPowerLamp));
        MethodInfo ours = AccessTools.Method(typeof(Consoles), nameof(Lamp));
        int replaced = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.Calls(game))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = ours;
                replaced++;
            }
            yield return instruction;
        }
        if (replaced != 1)
        {
            throw new InvalidOperationException($"Consoles: {replaced} calls to TryGetLitPowerLamp in PowerLampGlow.Submit, 1 expected");
        }
    }

    [HarmonyPatch(typeof(PowerLampGlow), nameof(PowerLampGlow.Submit))]
    [HarmonyPostfix]
    public static void AfterGlow()
    {
        if (_faulty.Count > 0)
        {
            DrawOrange();
        }
    }

    private static void DrawOrange()
    {
        try
        {
            LightTuningRow tuning = LightingSettingsDef.Current.LightTuning;
            if (!LitNow() || tuning.PowerLampGlowSize <= 0f || tuning.PowerLampGlowOpacity <= 0f || !Resolve())
            {
                return;
            }
            float4 basis = SpriteQuad.BuildBasis(new float2(tuning.PowerLampGlowSize, tuning.PowerLampGlowSize));
            float4 on = tuning.PowerLampOnColor.Value;
            float bright = MathF.Max(on.X, MathF.Max(on.Y, on.Z));
            foreach ((PoweredDevice device, float2 at) in _faulty)
            {
                SpriteDrawData data = new()
                {
                    Instance = new SpriteInstanceData
                    {
                        Quad = new SpriteQuad
                        {
                            TextureIndex = _texture,
                            Position = new float3(at.X, at.Y, 0f),
                            Basis = basis,
                            UvOffset = _uvOffset,
                            UvScale = _uvScale,
                            UvClip = _uvClip,
                        },
                        Tint = new float4(Orange.X * bright, Orange.Y * bright, Orange.Z * bright, tuning.PowerLampGlowOpacity),
                    },
                    Layer = LayerGroup.Devices,
                    Flags = (SpriteDrawFlags)((device.DistortionImmune ? 1 : 0) | 0x100 | 4),
                    Outline = Director.HidesUi ? OutlineTint.None : HighlightRenderer.GetOutline(device),
                    OutlineId = (byte)(device.ReferenceId & 0xF),
                };
                SpriteDrawSystem.Submit(in data);
            }
        }
        finally
        {
            _faulty.Clear();
        }
    }

    private static bool Resolve()
    {
        if (_texture != 0)
        {
            return true;
        }
        if (!GameBoot.Defs.TryFind<TextureDef>("SoftParticle_Dif", out TextureDef? def) || def is null || !def.IsResident)
        {
            return false;
        }
        float4 page = def.PageRect;
        (_uvOffset, _uvScale, _uvClip, _texture) = (new float2(page.X, page.Y), new float2(page.Z, page.W), def.PageClip, def.TextureId);
        return true;
    }
}
