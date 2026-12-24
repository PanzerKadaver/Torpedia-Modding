using Brutal.ImGuiApi;
using Brutal.Numerics;
using Torpedia;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>
/// An error on the sonar's screen, as the instrument itself would show it: a frame in the lower half of the tube, headed by the
/// device in fault, in inverse video that blinks with the console's lamp. It leaves the vessel, in the middle, in sight.
/// ScopeShader.glsl draws it, before the game bends the picture and makes it jitter; its letters are those of <see cref="ScreenLetters"/>.
/// Only a scanner without any sonar, whose tube is dead, has it drawn here, over the glass.
/// </summary>
public static class ScreenError
{
    // Consoles.Orange, lighter, as phosphor.
    private const uint _phosphor = 0xFF3CA0FFu;

    private const uint _glow = 0x403CA0FFu;

    private const uint _dark = 0xE0080C0Eu;

    /// <summary>The frame's top edge and the farthest its corners go, as shares of the screen's radius.</summary>
    public const float Top = 0.1f;

    public const float Reach = 0.95f;

    private const float _headSize = 0.72f;

    // Around the text and between the lines, as shares of a line.
    private const float _pad = 0.3f;

    /// <summary>What the shader is told: 4 x the number of the error, from 1, and 64 when its heading is lit. 0 for no error.</summary>
    public static int Signal((string Device, string Text)? error, bool lit)
    {
        int index = IndexOf(error);
        return index < 0 ? 0 : 4 * (index + 1) + (lit ? 64 : 0);
    }

    public static int IndexOf((string Device, string Text)? error) =>
        error is { } told ? Array.FindIndex(ScreenErrors.All, known => known.Device == told.Device && known.Text == told.Text) : -1;

    /// <summary>Where the shader's frame lands on the window, or null when it draws none.</summary>
    public static (float2 At, float2 End)? Frame((string Device, string Text)? error, float2 centre, float unit, SonarScreenData? screen)
    {
        int index = IndexOf(error);
        if (index < 0 || screen is null)
        {
            return null;
        }
        ScreenErrors.Shown shown = ScreenErrors.All[index];
        float2 corner = new(shown.HalfWidth, ScreenErrors.Top + shown.Height);
        float length = corner.Length();
        corner *= Quarters.OnScreen(length, screen) / length;
        return (centre + new float2(-corner.X, Quarters.OnScreen(ScreenErrors.Top, screen)) * unit, centre + corner * unit);
    }

    /// <summary>The scale of the text whose frame, <paramref name="width"/> by <paramref name="height"/> at full size, just fits under the middle, at most <paramref name="most"/>.</summary>
    public static float Fit(float radius, float width, float height, float most)
    {
        // Its lower corners on the circle: (w s / 2)^2 + (top + h s)^2 = reach^2.
        float top = Top * radius;
        float reach = Reach * radius;
        float a = width * width * 0.25f + height * height;
        float b = top * height;
        return MathF.Min(most, (MathF.Sqrt(b * b + a * (reach * reach - top * top)) - b) / a);
    }

    public static void Draw(ImDrawListPtr list, float2 centre, float unit, in Link link, float scale)
    {
        if (link.Error is not { } error)
        {
            return;
        }
        float radius = SonarScope.ClipRadius * unit;
        // On one line or on two, whichever is written larger.
        var one = Measure(radius, error.Device, [error.Text.Replace('\n', ' ')]);
        var two = Measure(radius, error.Device, error.Text.Split('\n'));
        (string[] lines, float line, float wide, float high, float size) = one.Size >= two.Size ? one : two;
        (line, wide, high) = (line * size, wide * size, high * size);
        float2 at = new(MathF.Round(centre.X - wide * 0.5f), MathF.Round(centre.Y + Top * radius));
        float2 end = at + new float2(MathF.Round(wide), MathF.Round(high));
        float bar = line * (_headSize + _pad * 0.5f);
        float thin = MathF.Max(1f, HudLayout.Px(1f, scale));
        bool lit = Consoles.LitNow();
        list.AddRectFilled(at, end, _dark);
        if (lit)
        {
            list.AddRectFilled(at, new float2(end.X, at.Y + bar), _phosphor);
        }
        Write(list, error.Device, centre.X, at.Y + bar * 0.5f, size * _headSize, lit ? 0xFF080C0Eu : _phosphor);
        for (int i = 0; i < lines.Length; i++)
        {
            Write(list, lines[i], centre.X, at.Y + bar + line * (_pad * 0.5f + i + 0.5f), size, _phosphor);
        }
        // The lines of the tube, and the frame with its glow.
        for (float y = at.Y + 2f * thin; y < end.Y; y += 3f * thin)
        {
            list.AddLine(new float2(at.X, y), new float2(end.X, y), 0x38000000u, thin);
        }
        list.AddRect(at - new float2(thin), end + new float2(thin), _glow, 0f, ImDrawFlags.None, 3f * thin);
        list.AddRect(at, end, _phosphor, 0f, ImDrawFlags.None, thin);
    }

    private static (string[] Lines, float Line, float Wide, float High, float Size) Measure(float radius, string device, string[] lines)
    {
        // Capitals only: the room for the tails of small letters is not needed.
        float line = TextStyles.Measure(TextStyle.Control, "M").Y * 0.8f;
        float head = TextStyles.Measure(TextStyle.Control, device).X * _headSize;
        float wide = MathF.Max(head, lines.Max(text => TextStyles.Measure(TextStyle.Control, text).X)) + 2f * _pad * line;
        float high = line * (_headSize + _pad * 1.5f + lines.Length);
        return (lines, line, wide, high, Fit(radius, wide, high, 1.25f));
    }

    private static void Write(ImDrawListPtr list, string text, float middle, float y, float size, uint colour)
    {
        TextStyles.PushScaled(TextStyle.Control, size);
        float2 ink = ImGui.CalcTextSize(text);
        list.AddText(new float2(MathF.Round(middle - ink.X * 0.5f), MathF.Round(y - ink.Y * 0.5f)), colour, text);
        TextStyles.Pop();
    }
}
