using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>Draws the scanner's part of the sonar window.</summary>
[HarmonyPatch]
public static class ScannerSection
{
    // The key's skirt shifts the middle of its face up by this much.
    private const float _lift = 1.5f;

    public static Action<Exception> Failed = _ => { };

    private static bool _off;

    private static bool IsShown(HudWindow window) => window is SonarWindow && ScannerScope.Current.Scanner is not null;

    // After Large Sonar, which sets the width of the sonar's own part.
    [HarmonyPatch(typeof(HudWindow), "DesignSize", MethodType.Getter)]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    public static void DesignSize(HudWindow __instance, ref float2 __result)
    {
        if (IsShown(__instance))
        {
            __result.X = SectionLayout.SonarWidth + SectionLayout.Extra(ScannerScope.Current.HasSelector);
        }
    }

    [HarmonyPatch(typeof(HudWindow), "Sizing", MethodType.Getter)]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    public static void Sizing(HudWindow __instance, ref WindowSizing? __result)
    {
        if (IsShown(__instance) && __result is { } sizing)
        {
            float width = SectionLayout.SonarWidth + SectionLayout.Extra(ScannerScope.Current.HasSelector);
            __result = sizing with { DesignSize = new float2(width, sizing.DesignSize.Y), MaxSize = new float2(width, sizing.MaxSize.Y) };
        }
    }

    /// <summary>The title strip is a handle that takes every click. It must stay clear of Large Sonar's size buttons.</summary>
    [HarmonyPatch(typeof(HudWindow), "DrawHandle")]
    [HarmonyPrefix]
    public static void DrawHandle(HudWindow __instance, ref float2 size)
    {
        if (IsShown(__instance))
        {
            size.X = MathF.Max(1f, size.X - HudLayout.Px(SectionLayout.Extra(ScannerScope.Current.HasSelector), UiMetrics.UiScale));
        }
    }

    [HarmonyPatch(typeof(SonarWindow), nameof(SonarWindow.Lay))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    public static void Lay(float2 position, float scale, int buttons, ref SonarWindow.SonarLayout __result) =>
        __result = SectionLayout.FitButtons(__result, position, scale, buttons);

    /// <summary>The closed quarters are dark on the scope.</summary>
    [HarmonyPatch(typeof(SonarWindow), "DrawScope")]
    [HarmonyPostfix]
    public static void DrawScope(ImDrawListPtr draw, Sonar sonar, float2 centre, float diameter)
    {
        if (ReferenceEquals(ScannerScope.Current.Sonar, sonar))
        {
            Try(() => Quarters.Draw(draw, centre, diameter / GaugeDial.Canvas, sonar, ScannerScope.Current, UiMetrics.UiScale));
        }
    }

    /// <summary>In place of the game's buttons: the ranges go as far as the domes.</summary>
    [HarmonyPatch(typeof(SonarWindow), "DrawControls")]
    [HarmonyPrefix]
    public static bool DrawControls(Sonar sonar, in SonarWindow.SonarLayout l)
    {
        SonarWindow.SonarLayout layout = l;
        return !(ReferenceEquals(ScannerScope.Current.Sonar, sonar) && Try(() => DrawButtons(sonar, layout, ScannerScope.Current.Widest)));
    }

    // Without a sonar the window is a scanner's, which has no picture of its own.
    [HarmonyPatch(typeof(SonarWindow), "DrawBody")]
    [HarmonyPrefix]
    public static bool BeforeBody() => !(ScannerScope.Current is { Sonar: null, Scanner: { } scanner } && Try(() => DrawDead(scanner)));

    [HarmonyPatch(typeof(SonarWindow), "DrawBody")]
    [HarmonyPostfix]
    public static void AfterBody()
    {
        if (ScannerScope.Current is { Scanner: { } scanner } link)
        {
            Try(() => Draw(scanner, link));
        }
    }

    // An error here would stop the game's whole frame, so the first one turns the section off. Returns whether it was drawn.
    private static bool Try(Action draw)
    {
        if (_off)
        {
            return false;
        }
        try
        {
            draw();
        }
        catch (Exception e)
        {
            _off = true;
            Failed(e);
        }
        return !_off;
    }

    // As the game's, but for the ranges that no dome reaches.
    private static void DrawButtons(Sonar sonar, SonarWindow.SonarLayout layout, int widest)
    {
        ReadOnlySpan<SonarRangeData> ranges = sonar.SonarDef.Settings.RangesView;
        bool enabled = !sonar.IsLocked;
        ImGui.PushID((int)sonar.ReferenceId);
        ImGui.SetCursorScreenPos(layout.Column);
        if (LensWidgets.Button("power"u8, (sonar.IsOn ? GameStrings.SonarActive : GameStrings.SonarSilent).DisplayString, LensSet.Confirm, layout.Button, sonar.IsOn, enabled))
        {
            sonar.SetActive(!sonar.IsOn);
        }
        for (int i = 0; i < ranges.Length; i++)
        {
            int metres = ranges[i].Metres;
            ImGui.SetCursorScreenPos(new float2(layout.Column.X, layout.Column.Y + (i + 1) * (layout.Button.Y + layout.Gap)));
            ImGui.PushID(i);
            if (LensWidgets.Button("range"u8, metres.ToString(), LensSet.Confirm, layout.Button, sonar.Range == metres, enabled && metres <= widest))
            {
                sonar.SetRange(metres);
            }
            ImGui.PopID();
        }
        ImGui.PopID();
    }

    private static void DrawDead(Sonar scanner)
    {
        ReadOnlySpan<SonarRangeData> ranges = scanner.SonarDef.Settings.RangesView;
        SonarWindow.SonarLayout layout = SonarWindow.Lay(ImGui.GetWindowPos(), UiMetrics.UiScale, ranges.Length + 1);
        DialPaint paint = DialPaint.Current;
        GaugeDial dial = new(ImGui.GetWindowDrawList(), layout.Centre, layout.Diameter / GaugeDial.Canvas);
        dial.Face(in paint);
        dial.Case(in paint);
        dial.Glass(in paint);
        ScreenError.Draw(ImGui.GetWindowDrawList(), layout.Centre, layout.Diameter / GaugeDial.Canvas, ScannerScope.Current, UiMetrics.UiScale);
        ImGui.PushID("noSonar"u8);
        for (int i = 0; i <= ranges.Length; i++)
        {
            ImGui.PushID(i);
            ImGui.SetCursorScreenPos(new float2(layout.Column.X, layout.Column.Y + i * (layout.Button.Y + layout.Gap)));
            LensWidgets.Button("button"u8, i == 0 ? GameStrings.SonarSilent.DisplayString : ranges[i - 1].Metres.ToString(), LensSet.Confirm, layout.Button, lit: false, enabled: false);
            ImGui.PopID();
        }
        ImGui.PopID();
    }

    private static void Draw(Sonar scanner, Link link)
    {
        ImDrawListPtr list = ImGui.GetWindowDrawList();
        float2 position = ImGui.GetWindowPos();
        float2 window = ImGui.GetWindowSize();
        float scale = UiMetrics.UiScale;
        float height = window.Y / scale;
        bool hasSelector = link.HasSelector;
        bool enabled = link.Usable;
        DrawTitle(list, position, window, scale, hasSelector);

        ImGui.PushID((int)scanner.ReferenceId);
        (float2 at, float2 size) = SectionLayout.Ores(position, scale, height, hasSelector);
        int hovered = hasSelector ? OreDial.Draw(list, at, size, enabled, scale) : DrawLegend(list, at, size, enabled, scale, link.FindsRares ? Ores.EveryOre : Ores.CommonOres);

        (at, size) = SectionLayout.Switch(position, scale, height, hasSelector);
        ImGui.SetCursorScreenPos(at);
        // The ore controls answer only when the scanner can work. Its switch always does, so that one in fault can be switched off.
        if (LensWidgets.Button("switch"u8, default, LensSet.Confirm, size, scanner.IsOn, link.CanSwitch))
        {
            scanner.SetActive(!scanner.IsOn);
        }
        ImGui.PopID();
        string text = hovered >= 0 ? Ores.NameOf(hovered) : hasSelector ? Ores.NameOf(Ores.Selected) : "ORES";
        float room = size.X - HudLayout.Px(10f, scale);
        float wide = TextStyles.Measure(TextStyle.Control, text).X;
        TextStyles.PushScaled(TextStyle.Control, wide > room ? room / wide : 1f);
        float2 ink = ImGui.CalcTextSize(text);
        float2 middle = at + new float2(size.X * 0.5f, size.Y * 0.5f - HudLayout.Px(_lift, scale));
        list.AddText(new float2(MathF.Round(middle.X - ink.X * 0.5f), MathF.Round(middle.Y - ink.Y * 0.5f)), enabled ? 0xFFFFFFFFu : 0x90FFFFFFu, text);
        TextStyles.Pop();
    }

    /// <summary>The colours of the ores that the scanner finds. The discs only name them: only a Mk III can choose.</summary>
    private static int DrawLegend(ImDrawListPtr list, float2 at, float2 size, bool enabled, float scale, int[] ores)
    {
        int hovered = -1;
        for (int place = 0; place < ores.Length; place++)
        {
            int i = ores[place];
            (float2 centre, float radius) = SectionLayout.Disc(at, size, place, ores.Length);
            ImGui.PushID(i);
            ImGui.SetCursorScreenPos(centre - new float2(radius));
            ImGui.InvisibleButton("ore"u8, new float2(radius * 2f));
            if (enabled && ImGui.IsItemHovered())
            {
                hovered = i + 1;
            }
            ImGui.PopID();
            OreDial.DrawDisc(list, centre, radius, i + 1, enabled, hot: false, scale);
        }
        return hovered;
    }

    private static void DrawTitle(ImDrawListPtr list, float2 position, float2 window, float scale, bool hasSelector)
    {
        (float2 at, float2 size) = SectionLayout.Title(position, scale, hasSelector);
        ref readonly TextColours ink = ref ColourSets.Text(TextColourId.HudLabel);
        // The strip lies outside the window's inner area.
        ImGui.PushClipRect(position, position + window, intersectWithCurrentClipRect: false);
        float rule = position.X + SectionLayout.Rule(scale);
        list.AddLine(new float2(rule, position.Y + HudLayout.Px(8f, scale)), new float2(rule, position.Y + window.Y - HudLayout.Px(8f, scale)), 0x30FFFFFFu, MathF.Max(1f, HudLayout.Px(1f, scale)));
        TextStyles.Paint(list, TextStyle.Label, new float2(at.X, at.Y + (size.Y - TextStyles.Line(TextStyle.Label)) * 0.5f), in ink, hasSelector ? "ORE SCANNER" : "ORES");
        ImGui.PopClipRect();
    }
}
