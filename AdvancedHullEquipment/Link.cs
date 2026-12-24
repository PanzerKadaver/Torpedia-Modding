using Brutal.Numerics;
using Torpedia;

namespace AdvancedHullEquipment;

/// <summary>The ore scanner that works with a sonar, and whether it can.</summary>
/// <param name="Scanner">The vessel's scanner, or null when it has none.</param>
/// <param name="Sonar">The vessel's sonar, or null when it has none.</param>
/// <param name="SonarReach">How far the sonar hears in each quarter.</param>
/// <param name="OreReach">How far the Magnetron Domes reach in each quarter; ores are found only as far as <see cref="Found"/>.</param>
/// <param name="OddSonarDome">Whether a Sonar Dome is on that the sonar does not take.</param>
/// <param name="OddOreDome">Whether a Magnetron Dome is on that the scanner does not take.</param>
public readonly record struct Link(Sonar? Scanner, Sonar? Sonar, Reach SonarReach = default, Reach OreReach = default, bool OddSonarDome = false, bool OddOreDome = false)
{
    /// <summary>A scanner and a sonar with the domes of their vessel.</summary>
    public static Link On(GridBase? vessel, Sonar? scanner, Sonar? sonar) =>
        new(scanner, sonar, Domes.ReachOf(vessel, Domes.Sonar), Domes.ReachOf(vessel, Domes.Magnetron), Domes.HasTooAdvanced(vessel, Domes.Sonar), Domes.HasTooAdvanced(vessel, Domes.Magnetron));

    public int Mark => Scanner is { } scanner ? ScannerDevices.MarkOf(scanner.SonarDef) : 0;

    /// <summary>Only a Mk III has the selector.</summary>
    public bool HasSelector => Mark >= 3;

    /// <summary>A Mk I finds the common ores only.</summary>
    public bool FindsRares => Mark >= 2;

    public bool Fits => Scanner is { } scanner && Sonar is { } sonar && ScannerDevices.Fits(scanner.SonarDef, sonar.SonarDef);

    /// <summary>The sonar is on and powered. It pulses only through a Sonar Dome: see <see cref="SonarWorks"/>.</summary>
    public bool SonarPowered => Sonar is { IsOnAndPowered: true };

    /// <summary>The scanner reads the sonar's pulses: a silent or unpowered sonar, or one without a working Sonar Dome, sends none.</summary>
    public bool SonarWorks => SonarPowered && SonarReach.Widest > 0;

    /// <summary>Whether the scanner can be switched on and off: always, unless it is locked. In fault, it can still be switched off.</summary>
    public bool CanSwitch => Scanner is { IsLocked: false };

    /// <summary>Whether the scanner has all that it needs: a sonar that fits it and pulses, and a quarter where a Magnetron Dome meets a Sonar Dome.</summary>
    public bool Works => Fits && SonarWorks && Found.Widest > 0;

    /// <summary>Whether its ore controls answer: it can work, and is not locked.</summary>
    public bool Usable => Works && Scanner is { IsLocked: false };

    /// <summary>
    /// What a scanner that is on lacks, or null when nothing is wrong or it is off. With domes that are not compatible or not aligned it
    /// can still work, in the quarters that have two good ones.
    /// </summary>
    public (string Device, string Text)? ScannerError => Scanner is not { IsOn: true } ? null
        : Sonar is null ? ScreenErrors.NoSonar
        : !Fits ? (HasSelector ? ScreenErrors.NeedsSonarMk3 : ScreenErrors.NeedsSonarMk2)
        : !Sonar.IsOn ? ScreenErrors.SonarOff
        : !SonarPowered ? ScreenErrors.SonarUnpowered
        : !SonarWorks ? ScreenErrors.SonarDeaf
        : OddOreDome ? ScreenErrors.OreDomesNotCompatible
        : OreReach.Widest == 0 ? ScreenErrors.NoMagnetronDome
        : Misaligned ? ScreenErrors.DomesNotAligned
        : null;

    /// <summary>What a sonar that is on and powered lacks.</summary>
    private (string Device, string Text)? SonarError => !SonarPowered ? null
        : OddSonarDome ? ScreenErrors.SonarDomesNotCompatible
        : SonarReach.Widest == 0 ? ScreenErrors.NoSonarDome
        : null;

    /// <summary>The error on the screen. The sonar's comes first: nothing works without it.</summary>
    public (string Device, string Text)? Error => SonarError ?? ScannerError;

    /// <summary>Whether a Magnetron Dome works for nothing: no Sonar Dome covers its quarter.</summary>
    public bool Misaligned => OreReach.OpensMoreThan(SonarReach);

    /// <summary>How far ores are found in each quarter: the Magnetron Dome reads the Sonar Dome's pulses, so never farther than they go.</summary>
    public Reach Found => Reach.Min(SonarReach, OreReach);

    /// <summary>The widest range worth choosing. Without a working scanner its domes do not count.</summary>
    public int Widest => Math.Max(SonarReach.Widest, Fits && SonarWorks ? Found.Widest : 0);

    /// <summary>Whether an echo at <paramref name="offset"/> metres from the sonar is in a quarter that is open that far.</summary>
    public bool Hears(float2 offset, bool ore) => (!ore || SonarWorks) && offset.Length() <= (ore ? Found : SonarReach)[Reach.QuarterOf(offset)];

    /// <summary>The only ore to show, or 0 for all of them: only a Mk III can choose.</summary>
    public int Filter => HasSelector && Fits ? Ores.Selected : 0;
}
