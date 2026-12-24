using System.Globalization;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Internal;
using Brutal.Numerics;
using HarmonyLib;
using ModPersistentData;
using Torpedia.Ui;
using TorpediaML;

namespace LargeSonar;

public sealed class LargeSonarMod : ITorpediaMod
{
    public void OnLoad(ModContext context)
    {
        SizeButtons.Failed = e => context.LogError("the size buttons are off until the next launch: " + e);
        context.Harmony.PatchAll(typeof(LargeSonarMod).Assembly);
        ModSetting<bool>[] shown = [.. SonarSize.All.Select(size =>
            context.Settings.Toggle("size-" + SizeButtons.Label(size), "Show the size button " + SizeButtons.Label(size), SonarSize.ShownFirst.Contains(size)))];
        void Offer() => SonarSize.Offer(SonarSize.All.Where((_, i) => shown[i].Value));
        Array.ForEach(shown, setting => setting.Changed += _ => Offer());
        Offer();
        PersistentData.For(context).Field("Dial", () => SonarSize.Wanted, scale => SonarSize.Wanted = scale, SonarSize.First);
        context.Log("size buttons on the sonar, the size kept in each saved game");
        // Last: if a patch above fails, the game turns the mod off as well.
        context.RegisterDefTag(nameof(LargeSonarNeedsTorpediaML), typeof(LargeSonarNeedsTorpediaML));
    }
}

/// <summary>
/// The sonar window's size and layout in the game's design units, before the UI scale. Only the dial grows; the buttons
/// keep their size at its right, below the row of size buttons. That row is in the very corner, on the title strip.
/// </summary>
public static class SonarSize
{
    private const float _edge = 8f;

    private const float _dial = 125.8f;

    public const float KeyHeight = 19f;

    // Wide enough for "x1.25".
    public const float KeyWidth = 25f;

    public const float KeyGap = 3f;

    // From the window's top and right edges to the row of size buttons.
    private const float _corner = 4f;

    // What the title strip keeps for the title, from the left, with room for the rounding to whole pixels.
    private const float _title = 88f;

    /// <summary>The sizes that the player can put on a button, in the game's Mod settings.</summary>
    public static readonly float[] All = [1f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f];

    /// <summary>Those on a button until the player chooses.</summary>
    public static readonly float[] ShownFirst = [1f, 1.5f, 2f];

    /// <summary>The sizes on the buttons, from the smallest.</summary>
    public static float[] Choices { get; private set; } = ShownFirst;

    /// <summary>The size in a new game, and in a save made without the mod.</summary>
    public const float First = 2f;

    /// <summary>The size chosen last. It is kept as it is when its button goes away, and comes back with it.</summary>
    public static float Wanted
    {
        get;
        set
        {
            field = value;
            Scale = Nearest(value);
        }
    } = First;

    /// <summary>The size of the dial: the nearest to the one wanted that has a button.</summary>
    public static float Scale { get; private set; } = First;

    /// <summary>Puts these sizes on the buttons. Without any, the dial has the game's size.</summary>
    public static void Offer(IEnumerable<float> sizes)
    {
        Choices = sizes.ToArray() is { Length: > 0 } some ? some : [1f];
        Scale = Nearest(Wanted);
    }

    /// <summary>The choice nearest to a size, the larger of two as near: a save may hold one that no button has.</summary>
    public static float Nearest(float scale) => Choices.OrderBy(choice => MathF.Abs(choice - scale)).ThenByDescending(choice => choice).First();

    public static float Dial => _dial * Scale;

    public static float2 Window => new(
        Width,
        MathF.Ceiling(MathF.Max(HudLayout.DockHeight, Strip + Dial + _edge)));

    // Many buttons make a small window wider.
    private static float Width => MathF.Ceiling(MathF.Max(MathF.Max(SonarWindow.DesignWidth, _title + Row + _corner), _edge + Dial + SonarWindow.ColumnGap + SonarWindow.ColumnWidth + _edge));

    private static float Row => (KeyWidth + KeyGap) * Choices.Length - KeyGap;

    /// <summary>What is above the dial: the title strip, or a little more when the row of buttons is long enough to touch the dial.</summary>
    private static float Strip
    {
        get
        {
            float radius = Dial * 0.5f;
            float across = MathF.Max(0f, Width - _corner - Row - _edge - radius);
            float up = HudWindow.LabelStrip + radius - _corner - KeyHeight;
            return across * across + up * up > (radius + 1f) * (radius + 1f) ? HudWindow.LabelStrip : _corner + KeyHeight + 1f;
        }
    }

    public static SonarWindow.SonarLayout Lay(float2 position, float scale, int buttons)
    {
        float dial = Dial * scale;
        float2 centre = new(
            position.X + HudLayout.Px(_edge, scale) + dial * 0.5f,
            position.Y + HudLayout.Px(Strip, scale) + dial * 0.5f);
        float2 button = new(HudLayout.Px(SonarWindow.ColumnWidth, scale), HudLayout.Px(SonarWindow.ButtonHeight, scale));
        float gap = HudLayout.Px(SonarWindow.ButtonGap, scale);
        float column = button.Y * buttons + gap * Math.Max(0, buttons - 1);
        float left = position.X + HudLayout.Px(Window.X, scale) - HudLayout.Px(_edge, scale) - button.X;
        float top = MathF.Max(
            MathF.Round(centre.Y - column * 0.5f),
            position.Y + HudLayout.Px(MathF.Max(HudWindow.LabelStrip, _corner + KeyHeight), scale) + gap);
        return new SonarWindow.SonarLayout(centre, dial, new float2(left, top), button, gap);
    }

    /// <summary>
    /// The top left corner and the size of size button <paramref name="index"/>, from the left.
    /// </summary>
    public static (float2 At, float2 Size) LayKey(float2 position, float scale, int index)
    {
        float2 size = new(HudLayout.Px(KeyWidth, scale), HudLayout.Px(KeyHeight, scale));
        float step = size.X + HudLayout.Px(KeyGap, scale);
        float right = position.X + HudLayout.Px(Window.X, scale) - HudLayout.Px(_corner, scale);
        return (new float2(right - size.X - step * (Choices.Length - 1 - index), position.Y + HudLayout.Px(_corner, scale)), size);
    }

    /// <summary>
    /// How much of the title strip the row of size buttons takes, from the right, in pixels.
    /// </summary>
    public static float RowWidth(float scale)
    {
        float2 origin = float2.Zero;
        return HudLayout.Px(Window.X, scale) - LayKey(origin, scale, 0).At.X + HudLayout.Px(KeyGap, scale);
    }
}

[HarmonyPatch]
public static class GrowSonarWindow
{
    [HarmonyPatch(typeof(HudWindow), "DesignSize", MethodType.Getter)]
    [HarmonyPostfix]
    public static void DesignSize(HudWindow __instance, ref float2 __result)
    {
        if (__instance is SonarWindow)
        {
            __result = SonarSize.Window;
        }
    }

    // In the bottom dock the game gives every window the dock's height, whatever its own.
    [HarmonyPatch(typeof(HudWindow), "Sizing", MethodType.Getter)]
    [HarmonyPostfix]
    public static void Sizing(HudWindow __instance, ref WindowSizing? __result)
    {
        if (__instance is SonarWindow && __result is { } sizing)
        {
            __result = sizing with { DesignSize = SonarSize.Window, MaxSize = SonarSize.Window };
        }
    }

    [HarmonyPatch(typeof(SonarWindow), nameof(SonarWindow.Lay))]
    [HarmonyPostfix]
    public static void Lay(float2 position, float scale, int buttons, ref SonarWindow.SonarLayout __result) =>
        __result = SonarSize.Lay(position, scale, buttons);

    /// <summary>
    /// The title strip is one wide handle for dragging the window, and it takes every click on it. It stops short of the
    /// size buttons.
    /// </summary>
    [HarmonyPatch(typeof(HudWindow), "DrawHandle")]
    [HarmonyPrefix]
    public static void DrawHandle(HudWindow __instance, ref float2 size)
    {
        if (__instance is SonarWindow && !SizeButtons.Off)
        {
            size.X = MathF.Max(1f, size.X - SonarSize.RowWidth(UiMetrics.UiScale));
        }
    }

    [HarmonyPatch(typeof(SonarWindow), "DrawBody")]
    [HarmonyPostfix]
    public static void DrawBody(SonarWindow __instance)
    {
        if (__instance.IsShown)
        {
            SizeButtons.TryDraw(ImGui.GetWindowDrawList(), ImGui.GetWindowPos(), UiMetrics.UiScale);
        }
    }

    /// <summary>
    /// The bottom dock places windows by their top. The taller sonar is raised so that its foot lines up with the others.
    /// </summary>
    [HarmonyPatch(typeof(HudWindow), "Resolve")]
    [HarmonyPrefix]
    public static void Resolve(HudWindow __instance, ref float2 position, bool bottom, ref bool slides, float ____frameScale)
    {
        if (__instance is not SonarWindow)
        {
            return;
        }
        if (_placedScale != SonarSize.Scale)
        {
            // A new size goes straight to its place. Sliding there would leave the foot below the bar for a moment.
            _placedScale = SonarSize.Scale;
            slides = false;
        }
        if (bottom && !IsDragged(__instance))
        {
            position.Y -= MathF.Max(0f, __instance.OwnSize.Y - HudLayout.Px(HudLayout.DockHeight, ____frameScale));
        }
    }

    private static float _placedScale;

    private static readonly Func<HudWindow, bool> _isDragged =
        AccessTools.PropertyGetter(typeof(HudWindow), "Dragging").CreateDelegate<Func<HudWindow, bool>>();

    private static bool IsDragged(HudWindow window) => _isDragged(window);
}

/// <summary>
/// The size buttons in the window's top right corner.
/// </summary>
public static class SizeButtons
{
    // The room left at each side of the widest label, in design units.
    private const float _inset = 1.5f;

    // The key's skirt shifts the middle of its face up by this much.
    private const float _lift = 1.5f;

    // The labels, and the sizes that they were written for.
    private static string[] _labels = [];

    private static float[]? _labelled;

    public static Action<Exception> Failed = _ => { };

    public static bool Off { get; private set; }

    public static string Label(float scale) => "x" + scale.ToString("0.##", CultureInfo.InvariantCulture);

    // An error here would stop the game's whole frame, so the first one turns the buttons off.
    public static void TryDraw(ImDrawListPtr list, float2 position, float scale)
    {
        if (Off)
        {
            return;
        }
        try
        {
            Draw(list, position, scale);
        }
        catch (Exception e)
        {
            Off = true;
            Failed(e);
        }
    }

    private static void Draw(ImDrawListPtr list, float2 position, float scale)
    {
        if (_labelled != SonarSize.Choices)
        {
            _labelled = SonarSize.Choices;
            _labels = [.. _labelled.Select(Label)];
        }
        string[] labels = _labels;
        float room = HudLayout.Px(SonarSize.KeyWidth, scale) - 2f * HudLayout.Px(_inset, scale);
        float widest = labels.Max(label => TextStyles.Measure(TextStyle.Control, label).X);
        float fit = widest > 0f ? MathF.Min(1f, room / widest) : 1f;
        // Every button is laid out for the size at the start of the frame, also when one of them changes it.
        float? picked = null;
        // The corner lies outside the window's inner area: the row needs its own clip, and must not count as content.
        ref ImGuiWindowTempData layout = ref ImGui.Internal.GetCurrentWindow().DC;
        float2 cursorMax = layout.CursorMaxPos;
        float2 idealMax = layout.IdealMaxPos;
        ImGui.PushClipRect(position, position + ImGui.GetWindowSize(), intersectWithCurrentClipRect: false);
        ImGui.PushID("largeSonarSize"u8);
        for (int i = 0; i < labels.Length; i++)
        {
            (float2 at, float2 size) = SonarSize.LayKey(position, scale, i);
            bool current = MathF.Abs(SonarSize.Choices[i] - SonarSize.Scale) < 0.01f;
            ImGui.SetCursorScreenPos(at);
            ImGui.PushID(i);
            if (LensWidgets.Button("size"u8, default, LensSet.Confirm, size, current, enabled: true))
            {
                picked = SonarSize.Choices[i];
            }
            ImGui.PopID();
            TextStyles.PushScaled(TextStyle.Control, fit);
            float2 text = ImGui.CalcTextSize(labels[i]);
            float2 middle = at + new float2(size.X * 0.5f, size.Y * 0.5f - HudLayout.Px(_lift, scale));
            list.AddText(new float2(MathF.Round(middle.X - text.X * 0.5f), MathF.Round(middle.Y - text.Y * 0.5f)), 0xFFFFFFFFu, labels[i]);
            TextStyles.Pop();
        }
        ImGui.PopID();
        ImGui.PopClipRect();
        layout.CursorMaxPos = cursorMax;
        layout.IdealMaxPos = idealMax;
        if (picked is { } choice)
        {
            SonarSize.Wanted = choice;
        }
    }
}
