using Brutal.ImGuiApi;
using Brutal.Numerics;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>
/// The scanner's part of the sonar window, at the right of the sonar's own, in the game's design units unless said otherwise.
/// </summary>
public static class SectionLayout
{
    private const float _edge = 8f;

    // From the rule between the two parts to the scanner's controls.
    private const float _lead = 6f;

    private const float _gap = 4f;

    private const float _top = HudWindow.LabelStrip + 2f;

    private const float _button = 20f;

    private const float _selector = 134f;

    private const float _legend = 62f;

    private const float _largestDisc = 11f;

    private static float Width(bool hasSelector) => hasSelector ? _selector : _legend;

    /// <summary>What the scanner adds to the sonar window's width.</summary>
    public static float Extra(bool hasSelector) => _lead + Width(hasSelector) + _edge;

    /// <summary>The sonar's own width, whatever mod lays it out.</summary>
    public static float SonarWidth
    {
        get
        {
            SonarWindow.SonarLayout own = SonarWindow.Lay(float2.Zero, 1f, 1);
            return own.Column.X + own.Button.X + _edge;
        }
    }

    // The selector gives way in the game's own window height only.
    private static float Side(float height) => MathF.Min(_selector, height - _top - _gap - _button - _edge);

    // Level with the scope's middle, as far as the window's foot allows.
    private static float Top(float height)
    {
        float block = Side(height) + _gap + _button;
        float middle = HudWindow.LabelStrip + (height - HudWindow.LabelStrip - _edge) * 0.5f;
        return MathF.Max(_top, MathF.Min(middle - block * 0.5f, height - _edge - block));
    }

    public static float Rule(float scale) => HudLayout.Px(SonarWidth, scale);

    /// <summary>The selector of a Mk III, or the legend of the others.</summary>
    public static (float2 At, float2 Size) Ores(float2 position, float scale, float height, bool hasSelector) =>
        Box(position, scale, (Width(hasSelector) - (hasSelector ? Side(height) : _legend)) * 0.5f, Top(height), hasSelector ? Side(height) : _legend, Side(height));

    public static (float2 At, float2 Size) Switch(float2 position, float scale, float height, bool hasSelector) =>
        Box(position, scale, 0f, Top(height) + Side(height) + _gap, Width(hasSelector), _button);

    public static (float2 At, float2 Size) Title(float2 position, float scale, bool hasSelector) =>
        Box(position, scale, 0f, 0f, Width(hasSelector), HudWindow.LabelStrip);

    /// <summary>The place of disc <paramref name="index"/> of <paramref name="count"/> in the legend: two columns, and the last of an odd number in the middle.</summary>
    public static (float2 Centre, float Radius) Disc(float2 at, float2 size, int index, int count)
    {
        float pitch = size.Y / ((count + 1) / 2);
        float across = count % 2 == 1 && index == count - 1 ? 0.5f : index % 2 == 0 ? 0.27f : 0.73f;
        return (at + new float2(size.X * across, pitch * (index / 2 + 0.5f)), MathF.Min(pitch * 0.41f, size.X * _largestDisc / _legend));
    }

    /// <summary>Five buttons are too many for the game's own window height: they give way a little.</summary>
    public static SonarWindow.SonarLayout FitButtons(SonarWindow.SonarLayout layout, float2 position, float scale, int buttons)
    {
        // Below Large Sonar's size buttons, which reach out of the title strip.
        const float top = 27f;
        float height = MathF.Max(HudLayout.DockHeight, HudWindow.LabelStrip + layout.Diameter / scale + _edge);
        float room = height - top - _edge;
        float full = buttons * (SonarWindow.ButtonHeight + SonarWindow.ButtonGap) - SonarWindow.ButtonGap;
        if (buttons < 5 || layout.Column.Y >= position.Y + top * scale && layout.Column.Y + full * scale <= position.Y + (height - _edge) * scale)
        {
            return layout;
        }
        float button = MathF.Min(SonarWindow.ButtonHeight, MathF.Floor((room - SonarWindow.ButtonGap * (buttons - 1)) / buttons));
        float column = buttons * (button + SonarWindow.ButtonGap) - SonarWindow.ButtonGap;
        float middle = (layout.Centre.Y - position.Y) / scale;
        float at = MathF.Max(top, MathF.Min(middle - column * 0.5f, height - _edge - column));
        return layout with { Column = new float2(layout.Column.X, position.Y + HudLayout.Px(at, scale)), Button = new float2(layout.Button.X, HudLayout.Px(button, scale)) };
    }

    private static (float2 At, float2 Size) Box(float2 position, float scale, float x, float y, float width, float height) =>
        (position + new float2(HudLayout.Px(SonarWidth + _lead + x, scale), HudLayout.Px(y, scale)), new float2(HudLayout.Px(width, scale), HudLayout.Px(height, scale)));
}

/// <summary>
/// The rotary ore selector: every ore, or one alone. The discs around the knob are the legend, and each one can be clicked to
/// turn the knob to it. Lengths are shares of the dial's radius.
/// </summary>
public static class OreDial
{
    /// <summary>Everything first, at the top, then the ores clockwise.</summary>
    public static readonly int Steps = Ores.All.Length + 1;

    private const float _ring = 0.83f;

    private const float _disc = 0.165f;

    private const float _knob = 0.56f;

    private static bool _turning;

    public static float AngleOf(int step) => MathF.Tau * step / Steps - MathF.PI * 0.5f;

    public static int StepAt(float2 fromCentre)
    {
        float turn = (MathF.Atan2(fromCentre.Y, fromCentre.X) + MathF.PI * 0.5f) / MathF.Tau * Steps;
        return (((int)MathF.Round(turn)) % Steps + Steps) % Steps;
    }

    public static (float2 Centre, float Radius) Disc(float2 centre, float radius, int step)
    {
        float angle = AngleOf(step);
        return (centre + new float2(MathF.Cos(angle), MathF.Sin(angle)) * (radius * _ring), radius * _disc);
    }

    /// <summary>Draws the selector and takes its input. Returns the place under the mouse, or -1.</summary>
    public static int Draw(ImDrawListPtr list, float2 at, float2 size, bool enabled, float scale)
    {
        float radius = size.X * 0.5f;
        float2 centre = at + new float2(radius);
        int hovered = -1;
        bool knobHot = false;
        if (enabled)
        {
            for (int step = 0; step < Steps; step++)
            {
                (float2 middle, float disc) = Disc(centre, radius, step);
                ImGui.PushID(step);
                ImGui.SetCursorScreenPos(middle - new float2(disc));
                bool clicked = ImGui.InvisibleButton("disc"u8, new float2(disc * 2f));
                UiFeedbackItems.Report(clicked);
                if (ImGui.IsItemHovered())
                {
                    hovered = step;
                }
                if (clicked)
                {
                    Ores.Selected = step;
                }
                ImGui.PopID();
            }
            knobHot = DrivesKnob(centre, radius * _knob, ImGui.GetMousePos() - centre);
        }
        for (int step = 0; step < Steps; step++)
        {
            (float2 middle, float disc) = Disc(centre, radius, step);
            DrawDisc(list, middle, disc, step, enabled && (Ores.Selected == 0 || Ores.Selected == step), step == hovered, scale);
        }
        DrawKnob(list, centre, radius * _knob, AngleOf(Ores.Selected), enabled, knobHot, scale);
        return hovered;
    }

    // The knob points at the mouse while it is held, and the wheel moves it by one place.
    private static bool DrivesKnob(float2 centre, float radius, float2 mouse)
    {
        ImGui.SetCursorScreenPos(centre - new float2(radius));
        ImGui.InvisibleButton("knob"u8, new float2(radius * 2f));
        bool hovered = ImGui.IsItemHovered() && mouse.Length() <= radius;
        if (ImGui.IsItemActivated())
        {
            _turning = hovered;
        }
        _turning &= ImGui.IsItemActive();
        int step = Ores.Selected;
        int next = step;
        if (_turning && mouse.Length() > radius * 0.2f)
        {
            next = StepAt(mouse);
        }
        else if (hovered)
        {
            float wheel = ImGui.GetIO().MouseWheel;
            next = wheel == 0f ? step : (step + (wheel < 0f ? 1 : Steps - 1)) % Steps;
        }
        UiFeedbackItems.Report(next != step);
        Ores.Selected = next;
        return hovered || _turning;
    }

    public static void DrawDisc(ImDrawListPtr list, float2 middle, float disc, int step, bool lit, bool hot, float scale)
    {
        float4 colour = step == 0 ? new float4(1f, 0.62f, 0.2f, 1f) : Ores.All[step - 1].Colour;
        float shade = lit ? 0.86f : hot ? 0.45f : 0.26f;
        if (lit)
        {
            // Lit discs are a little greyer than the dots on the scope, which they would outshine.
            float grey = (colour.X + colour.Y + colour.Z) / 3f;
            colour = new float4(colour.X + (grey - colour.X) * 0.12f, colour.Y + (grey - colour.Y) * 0.12f, colour.Z + (grey - colour.Z) * 0.12f, 1f);
        }
        list.AddCircleFilled(middle + new float2(0f, HudLayout.Px(1f, scale)), disc + HudLayout.Px(1f, scale), 0xA0000000u, 32);
        if (lit)
        {
            list.AddCircleFilled(middle, disc + HudLayout.Px(1.5f, scale), ImGui.ColorConvertFloat4ToU32(new float4(colour.X, colour.Y, colour.Z, 0.14f)), 32);
        }
        list.AddCircleFilled(middle, disc, ImGui.ColorConvertFloat4ToU32(new float4(colour.X * shade, colour.Y * shade, colour.Z * shade, 1f)), 32);
        list.AddCircle(middle, disc, hot ? 0xFFFFFFFFu : 0xC0000000u, 32, MathF.Max(1f, HudLayout.Px(1f, scale)));
        string symbol = step == 0 ? "ALL" : Ores.All[step - 1].Symbol;
        TextStyles.PushScaled(TextStyle.Control, symbol.Length > 2 ? 0.58f : 0.72f);
        float2 text = ImGui.CalcTextSize(symbol);
        list.AddText(new float2(MathF.Round(middle.X - text.X * 0.5f), MathF.Round(middle.Y - text.Y * 0.5f)), lit ? 0xFF101010u : 0xB0FFFFFFu, symbol);
        TextStyles.Pop();
    }

    private static void DrawKnob(ImDrawListPtr list, float2 centre, float radius, float angle, bool enabled, bool hot, float scale)
    {
        DialPaint paint = DialPaint.Current;
        float2 forward = new(MathF.Cos(angle), MathF.Sin(angle));
        list.AddCircleFilled(centre + new float2(0f, radius * 0.1f), radius * 1.05f, 0x90000000u, 48);
        // The grip turns with the knob.
        const int teeth = 24;
        list.AddCircleFilled(centre, radius * 0.97f, paint.CaseDark | 0xFF000000u, 48);
        for (int i = 0; i < teeth; i++)
        {
            float a = angle + MathF.Tau * (i + 0.5f) / teeth;
            float2 way = new(MathF.Cos(a), MathF.Sin(a));
            list.AddLine(centre + way * (radius * 0.8f), centre + way * radius, paint.CaseMid | 0xFF000000u, radius * 0.12f);
        }
        const int rings = 12;
        for (int i = 0; i < rings; i++)
        {
            float t = i / (rings - 1f);
            list.AddCircleFilled(centre - new float2(radius * 0.12f * t, radius * 0.16f * t), radius * (0.8f - 0.55f * t), ImGuiHelper.LerpColor(paint.CaseDark | 0xFF000000u, (hot ? paint.CaseLight : paint.CaseMid) | 0xFF000000u, t), 48);
        }
        list.AddCircle(centre, radius * 0.8f, 0x80000000u, 48, MathF.Max(1f, HudLayout.Px(1f, scale)));
        float width = radius * 0.13f;
        list.AddLine(centre + forward * (radius * 0.3f), centre + forward * (radius * 0.98f), 0xFF000000u, width + HudLayout.Px(2f, scale));
        list.AddLine(centre + forward * (radius * 0.32f), centre + forward * (radius * 0.95f), enabled ? 0xFF30A0FFu : 0xFF606060u, width);
    }
}
