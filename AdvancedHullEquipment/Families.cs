using Torpedia;

namespace AdvancedHullEquipment;

/// <summary>
/// The marks of one piece of equipment, on the hull (<see cref="HullFamily"/>) or inside (<see cref="ConsoleFamily"/>). Its things
/// are named <see cref="Prefix"/> followed by the mark: <c>SonarDomeMk1</c>, <c>OreScannerMk3</c>. With a last mark of 0, there is
/// one thing only, named as the prefix.
/// </summary>
public abstract class EquipmentFamily(string name, string prefix, int firstMark, int lastMark)
{
    /// <summary>As the player reads it, for the messages.</summary>
    public string Name { get; } = name;

    public string Prefix { get; } = prefix;

    public int FirstMark { get; } = firstMark;

    public int LastMark { get; } = lastMark;

    /// <summary>The mark of a thing of this family (1 when it has a single thing), or 0 for anything else.</summary>
    public int MarkOf(string id) =>
        LastMark == 0 ? (id == Prefix ? 1 : 0)
        : id.Length == Prefix.Length + 1 && id.StartsWith(Prefix, StringComparison.Ordinal) && id[^1] - '0' is var mark && mark >= FirstMark && mark <= LastMark ? mark : 0;

    public bool Is(string id) => MarkOf(id) > 0;

    public string IdOf(int mark) => LastMark == 0 ? Prefix : Prefix + mark;

    /// <summary>One on a vessel, as one helm. Another mark can still go over the old one, to replace it.</summary>
    public virtual bool OnePerVessel => false;

    /// <summary>Whether the old piece is hidden behind the blueprint of the one that replaces it.</summary>
    public virtual bool HidesReplaced => true;

    /// <summary>The other cells of a piece, from the one the game knows it by. For a console, that one is enough.</summary>
    public virtual Grid2[] Extra(int mark) => [];

    /// <summary>The cells where a new piece of mark <paramref name="mark"/> in <paramref name="cell"/> takes the place of an old one.</summary>
    public virtual LocalGridCoord[] ReplaceCells(int mark, LocalGridCoord cell) => [cell, .. Extra(mark).Select(way => cell + way)];

    /// <summary>
    /// The family's own rule for a whole new piece in <paramref name="cell"/>, once each of its cells will do: why it cannot be
    /// placed, or null.
    /// </summary>
    public virtual string? WhyNot(GridBase vessel, LocalGridCoord cell, bool mirrored) => null;

    /// <summary>Whether a piece has its own pipe in <paramref name="cell"/>: the player can lay none there.</summary>
    public virtual bool HoldsPipe(PoweredDevice piece, LocalGridCoord cell) => false;

    /// <summary>Moves and shows the pieces of a vessel. At each frame, also while the game is paused.</summary>
    public virtual void UpdateAll(GridBase vessel)
    {
    }
}

/// <summary>
/// A family of hull equipment, such as the Sonar Domes Mk I to IV. Its things are lights in the game's data: they hang on the hull.
/// A family says only what is its own: what is asked of a piece now, how it stands on the hull, how wide it is.
/// <see cref="HullEquipment"/> draws every rule that follows from it, the same for all: see MODDING.md.
/// </summary>
public abstract class HullFamily(string name, string prefix, int firstMark, int lastMark) : EquipmentFamily(name, prefix, firstMark, lastMark)
{
    public bool Is(Light piece) => Is(piece.DefId);

    /// <summary>
    /// The mark of the work that is asked of <paramref name="piece"/> now, at most its own, or 0 when it is of no use. It draws
    /// the power of that mark, and nothing at 0: a Sonar Dome Mk IV that the sonar asks for 100 m draws as a Mk I.
    /// </summary>
    public abstract int Asked(Light piece);

    /// <summary>Upright on top of the hull, as the antennas; otherwise it hangs as the game's hull lights, as the domes.</summary>
    public virtual bool Upright => false;

    /// <summary>For an upright piece: whether its foot is in the hull row itself rather than on top of it.</summary>
    public virtual bool FootInHull => false;

    /// <summary>The other cells of a piece in place. A cable under any of them feeds it.</summary>
    public virtual Grid2[] Extra(Light piece) => Extra(MarkOf(piece.DefId));

    /// <summary>Whether a piece stays mirrored as the player placed it. The game builds its hull lights unmirrored.</summary>
    public virtual bool KeepsMirror => false;

    /// <summary>The family's own rule of placing, for one cell. The rules of every family are in <see cref="HullEquipment.CanBuild"/>.</summary>
    public abstract BuildResult Mount(StructureDef def, Grid2 cell, GridBase vessel, float rotation, BuildResult result);
}

/// <summary>
/// A family of consoles, such as the Sonars Mk I to III. One on a vessel, unless it says otherwise: the other marks are built over it
/// to replace it. It says when it is in fault; <see cref="Consoles"/> does the rest, the same for all.
/// </summary>
public class ConsoleFamily(string name, string prefix, int firstMark, int lastMark) : EquipmentFamily(name, prefix, firstMark, lastMark)
{
    public override bool OnePerVessel => true;

    /// <summary>Whether a console that is on and powered cannot do its work, for want of equipment.</summary>
    public virtual bool HasFault(PoweredDevice console) => false;

    /// <summary>Whether a console that is on and powered works, but with a piece of equipment that is of no use to it.</summary>
    public virtual bool HasWarning(PoweredDevice console) => false;
}
