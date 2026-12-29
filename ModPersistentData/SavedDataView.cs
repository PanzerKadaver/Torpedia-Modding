using System.Reflection.Emit;
using System.Text;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.Ui;
using TorpediaML;

namespace ModPersistentData;

/// <summary>
/// The "debug" setting, for modders: the Load Game screen shows what each mod has in the chosen save, one folded heading per mod.
/// It only reads the save. The mod does its work without it: if a new version of the game changes that screen, only this is lost.
/// </summary>
internal static class SavedDataView
{
    // In bytes. A file can have many MB, and this is read while the game draws its screen.
    private const int _shown = 1 << 16;

    private const int _lines = 18;

    private static ModSetting<bool>? _debug;

    private static Func<CompressedGameSave?>? _pickedSave;

    private static Func<SaveWorld?>? _pickedWorld;

    private static CompressedGameSave? _save;

    private static DateTime _written;

    private static List<Page> _pages = [];

    internal static void Install(ModContext context)
    {
        _debug = context.Settings.Toggle("debug", "Debug: show the data of the mods in the Load Game screen", false);
        try
        {
            _pickedSave = AccessTools.MethodDelegate<Func<CompressedGameSave?>>(AccessTools.PropertyGetter(typeof(LoadGameUi), "PickedSave"));
            _pickedWorld = AccessTools.MethodDelegate<Func<SaveWorld?>>(AccessTools.PropertyGetter(typeof(LoadGameUi), "PickedWorld"));
            context.Harmony.Patch(
                AccessTools.Method(AccessTools.Inner(typeof(LoadGameUi), "Window"), "DrawDetail"),
                transpiler: new HarmonyMethod(typeof(SavedDataView), nameof(AddView)));
        }
        catch (Exception e)
        {
            context.LogWarning("the data of the mods cannot be shown in the Load Game screen: " + e.Message);
        }
    }

    // Between the picture of the save and the list of the saves.
    private static IEnumerable<CodeInstruction> AddView(IEnumerable<CodeInstruction> code)
    {
        int found = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.LoadsField(AccessTools.Field(typeof(GameStrings), nameof(GameStrings.SaveHeadHeading))))
            {
                found++;
                CodeInstruction draw = new(OpCodes.Call, AccessTools.Method(typeof(SavedDataView), nameof(Draw)));
                yield return draw.MoveLabelsFrom(instruction);
            }
            yield return instruction;
        }
        if (found != 1)
        {
            throw new InvalidOperationException($"{found} headings of the head save, 1 expected");
        }
    }

    private static void Draw()
    {
        // The save that the screen describes when none is chosen in the list.
        if (_debug is not { Value: true } || (_pickedSave!() ?? _pickedWorld!()?.HeadOrNewest) is not { } save)
        {
            return;
        }
        Read(save);
        HeadingWidgets.Heading("Mod data");
        if (_pages.Count == 0)
        {
            TextWidgets.Reading("No mod has data in this save.", TextColourId.Dim);
        }
        foreach (Page page in _pages)
        {
            if (Heading(page.ModId))
            {
                DrawPage(page);
            }
        }
    }

    // The game writes its headings in capitals, and an id has to be shown as it is. So the heading gets no text, and the id goes over it.
    private static bool Heading(string modId)
    {
        bool open = HeadingWidgets.CollapsingHeading("ModPersistentData." + modId, "", defaultOpen: false);
        float2 min = ImGui.GetItemRectMin();
        float2 max = ImGui.GetItemRectMax();
        float x = ImGui.GetCursorScreenPos().X + ImGui.GetFontSize() + (3 * ImGui.GetStyle().FramePadding.X);
        float height = TextWidgets.MeasureText(modId, TextStyle.Body, 0, wrap: false).Y;
        TextColours ink = new(ColourSets.Heading(HeadingColourId.Collapsing).Enabled.Label, 0, 0, 0);
        TextWidgets.PaintText(ImGui.GetWindowDrawList(), modId, in ink, new float2(x, MathF.Round((min.Y + max.Y - height) / 2)), TextStyle.Body);
        return open;
    }

    // A text field that cannot be changed: the text can be selected and copied. It is as large as its text, in a region that scrolls
    // both ways: a field of ImGui has no bar to scroll sideways.
    private static void DrawPage(Page page)
    {
        ref readonly InputColours.FieldState colours = ref ColourSets.Input(InputColourId.Field).Field;
        ImGui.PushFont(Fonts.Mono, TextStyles.Size(TextStyle.Small));
        float2 padding = ImGui.GetStyle().FramePadding * 2;
        float line = ImGui.GetTextLineHeight();
        float2 text = new(ImGui.CalcTextSize(page.Text.Value).X + padding.X + line, (page.Lines * line) + padding.Y + 1);
        float height = (Math.Min(page.Lines, _lines) * line) + padding.Y + 1 + ImGui.GetStyle().ScrollbarSize;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, colours.Fill);
        ImGui.BeginChild(
            "ModPersistentData.Text." + page.ModId,
            new float2(0, height),
            ImGuiChildFlags.None,
            ImGuiWindowFlags.AlwaysVerticalScrollbar | ImGuiWindowFlags.AlwaysHorizontalScrollbar);
        float2 room = ImGui.GetContentRegionAvail();
        GreyBars(text.X <= room.X, text.Y <= room.Y + 0.5f, colours.Fill);
        ImGui.PushStyleColor(ImGuiCol.Text, colours.Ink);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, 0u);
        ImGui.PushStyleColor(ImGuiCol.TextSelectedBg, colours.Selection);
        ImGui.InputTextMultiline("##text", page.Text, new float2(MathF.Max(text.X, room.X), MathF.Max(text.Y, room.Y)), ImGuiInputTextFlags.ReadOnly);
        ImGui.PopStyleColor(3);
        ImGui.EndChild();
        ImGui.PopStyleColor();
        ImGui.PopFont();
        if (page.Note is not null)
        {
            TextWidgets.Reading(page.Note, TextColourId.Dim);
        }
    }

    // ImGui has no bar that is off. The one with nothing to scroll is painted over, in grey.
    private static void GreyBars(bool sideways, bool down, uint back)
    {
        float2 min = ImGui.GetWindowPos();
        float2 max = min + ImGui.GetWindowSize();
        float size = ImGui.GetStyle().ScrollbarSize;
        ImDrawListPtr list = ImGui.GetWindowDrawList();
        list.PushClipRect(in min, in max);
        if (sideways)
        {
            Grey(new float2(min.X, max.Y - size), new float2(max.X - size, max.Y));
        }
        if (down)
        {
            Grey(new float2(max.X - size, min.Y), new float2(max.X, max.Y - size));
        }
        list.PopClipRect();

        void Grey(float2 from, float2 to)
        {
            list.AddRectFilled(in from, in to, back | 0xFF000000);
            list.AddRectFilled(in from, in to, ImGui.GetColorU32(ImGuiCol.ScrollbarBg));
            float2 inside = new(MathF.Round(size / 4));
            list.AddRectFilled(from + inside, to - inside, ImGui.GetColorU32(ImGuiCol.ScrollbarGrab, 0.35f), ImGui.GetStyle().ScrollbarRounding);
        }
    }

    // Once for each save chosen, and again when the game has written it anew.
    private static void Read(CompressedGameSave save)
    {
        DateTime written = save.FileInfo.LastWriteTimeUtc;
        if (ReferenceEquals(save, _save) && written == _written)
        {
            return;
        }
        _save = save;
        _written = written;
        _pages = PersistentData.Peek(save.FilePath, _shown);
    }

    /// <summary>What a mod has in a save, or the start of it.</summary>
    internal sealed class Page
    {
        public Page(string modId, byte[] start, long size)
        {
            ModId = modId;
            string text = Encoding.UTF8.GetString(start).Replace("\r\n", "\n");
            if (size > start.Length)
            {
                // Not in the middle of a character.
                text = text.TrimEnd('\uFFFD');
                Note = FormattableString.Invariant($"Only the first {start.Length >> 10} KB of {size >> 10} KB are shown.");
            }
            Lines = text.Count(c => c == '\n') + 1;
            Text = new ImInputString(Encoding.UTF8.GetByteCount(text) + 1, text);
        }

        public string ModId { get; }

        public ImInputString Text { get; }

        public int Lines { get; }

        public string? Note { get; }
    }
}
