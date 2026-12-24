using Brutal.ImGuiApi;
using Brutal.Numerics;
using Torpedia;
using Torpedia.Rendering;
using Torpedia.Ui;

namespace AdvancedHullEquipment;

/// <summary>Shows on the scope which quarters are open, and how far.</summary>
public static class Quarters
{
    // Clear of the submarine at the centre.
    private const float _hub = 26f;

    private const uint _closed = 0xB0060806u;

    // Where the scanner finds ores but the sonar hears nothing.
    private const uint _deaf = 0x60060806u;

    private const uint _sonarLimit = 0x9070E090u;

    private const uint _oreLimit = 0xB030A0FFu;

    /// <summary>Where a length on the scope lands on the curved screen. The inverse of SonarCrt.comp, near enough.</summary>
    public static float OnScreen(float length, SonarScreenData screen)
    {
        float share = length / GaugeDial.Canvas;
        return length * (1f + screen.Curvature * (0.25f + 0.25f * screen.CornerFit)) / (1f + screen.Curvature * share * share);
    }

    public static void Draw(ImDrawListPtr list, float2 centre, float unit, Sonar sonar, in Link link, float scale)
    {
        SonarScreenData? screen = sonar.SonarDef.Settings.Screen;
        (Reach hears, Reach finds) = (link.SonarReach, link.Found);
        bool ores = link.Fits && link.SonarWorks && link.Scanner is { IsOnAndPowered: true };
        float rim = SonarScope.ClipRadius * unit;
        float At(int metres) => metres <= 0 ? _hub * unit : metres >= sonar.Range || screen is null ? rim : MathF.Min(rim, OnScreen(SonarScope.ScopeRadius * metres / sonar.Range, screen) * unit);
        // The tube shows the error itself, under this shade: the shade goes around it.
        if (ScreenError.Frame(link.Error, centre, unit, screen) is not { } frame)
        {
            Shade();
            return;
        }
        float2 far = new(rim + 2f);
        (float2 low, float2 high) = (centre - far, centre + far);
        Within(low, new float2(high.X, frame.At.Y));
        Within(new float2(low.X, frame.End.Y), high);
        Within(new float2(low.X, frame.At.Y), new float2(frame.At.X, frame.End.Y));
        Within(new float2(frame.End.X, frame.At.Y), new float2(high.X, frame.End.Y));

        void Within(float2 from, float2 to)
        {
            list.PushClipRect(from, to, true);
            Shade();
            list.PopClipRect();
        }

        void Shade()
        {
            for (int quarter = 0; quarter < Reach.Quarters; quarter++)
            {
                // Clockwise from the upper right, as the angles of the draw list.
                float from = (quarter - 1) * MathF.PI * 0.5f;
                int heard = hears[quarter];
                int found = ores ? finds[quarter] : 0;
                float sonarEdge = At(heard);
                float oreEdge = At(found);
                Ring(list, centre, MathF.Max(sonarEdge, oreEdge), rim, from, _closed);
                Ring(list, centre, sonarEdge, oreEdge, from, _deaf);
                float line = MathF.Max(1f, HudLayout.Px(1.2f, scale));
                Edge(list, centre, sonarEdge, rim, heard, from, _sonarLimit, line);
                Edge(list, centre, oreEdge, rim, found, from, _oreLimit, line);
            }
        }
    }

    private static void Ring(ImDrawListPtr list, float2 centre, float inner, float outer, float from, uint colour)
    {
        if (outer - inner > 1f)
        {
            list.PathArcTo(centre, (inner + outer) * 0.5f, from, from + MathF.PI * 0.5f, 32);
            list.PathStroke(colour, ImDrawFlags.None, outer - inner);
        }
    }

    private static void Edge(ImDrawListPtr list, float2 centre, float radius, float rim, int metres, float from, uint colour, float width)
    {
        if (metres > 0 && radius < rim)
        {
            list.PathArcTo(centre, radius, from, from + MathF.PI * 0.5f, 32);
            list.PathStroke(colour, ImDrawFlags.None, width);
        }
    }
}
