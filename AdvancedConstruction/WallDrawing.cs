using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.ModSystem;
using Torpedia.Rendering;
using static AdvancedConstruction.WallPlan;

namespace AdvancedConstruction;

/// <summary>
/// How Reinforced Walls are drawn, a whole surface at a time and one coat after the other, as a painter would: the plating, cell by
/// cell; the crosswise beams, each in one picture from one upright beam to the next; the upright beams, each in one picture from the
/// bottom to the top; the portholes; the shade. A beam is never cut at the side of a cell, so there is no seam to hide.
/// The game sorts by layer, then by the order of the piece, then by age. The plating and the upright beams are drawn by the pieces, the
/// crosswise beams and the shade by the walls behind them, which come later: that makes the coats. Any piece can draw any picture of
/// its surface: the nearest one that is free does. Lengths are in cells, a cell going from -0.5 to 0.5 around its place.
/// </summary>
[HarmonyPatch]
public static class WallDrawing
{
    // The handles in Data/ReinforcedWalls.xml. 0 is the plain beam or an empty picture: the game changes that one by itself.
    public const int Plate = 1, Rib = 2, CornerShade = 3, Bar = 1, Shade = 2;

    // What the coats of one layer go by: the pieces, the portholes, the walls behind. The game's walls have -1 and its cables 0.
    public const int PieceOrder = -3, PortholeOrder = -2, BackingOrder = -1;

    // Makes the game draw a picture as cloth, but lying flat: cloth is the one thing whose edges it does not soften.
    private static readonly float4 _hardEdges = new(0f, 0f, 0f, 1f);

    private static readonly Dictionary<(ThingDef Def, int Handle, Slice Slice, TextureDef? Picture), ushort> _frames = [];

    // The frames of the pictures of many cells.
    private static readonly Dictionary<ushort, Coat> _coats = [];

    // Those that meet another one edge to edge: the shade, and the pieces of a welded frame.
    private static readonly HashSet<ushort> _hard = [];

    /// <summary>Draws the surface of a piece. To call whenever its pieces change, the walls behind them, a door or a porthole on it.</summary>
    public static void Draw(GridBase vessel, Hull start)
    {
        // Always in the same order: the same surface is drawn the same way, whichever piece it starts from.
        List<Hull> surface = [.. WallSurfaces.Surface(vessel, start).OrderBy(piece => piece.LocalGridCoord.X).ThenBy(piece => piece.LocalGridCoord.Y)];
        Dictionary<Coat, List<(Hull Piece, int Handle)>> free = new() { [Coat.Bar] = [], [Coat.Rib] = [], [Coat.Shade] = [] };
        foreach (Hull piece in surface)
        {
            Portholes.Part? porthole = Portholes.At(vessel, piece.LocalGridCoord);
            if (porthole is { } part && part.Cell == Grid2.Zero)
            {
                Portholes.Dress(part.Porthole, part.Whole, piece);
            }
            if (Clear(piece, PieceOrder))
            {
                piece.SetHandleDef(Plate, porthole is { } hole ? Portholes.Hole(piece, hole) : piece.ThingDef.FrameIds![Plate]);
                piece.Sprites![Plate].CachedTransform.LocalScale = float2.One;
                free[Coat.Rib].Add((piece, Rib));
            }
            if (Backing(vessel, piece) is { } behind && Clear(behind, BackingOrder))
            {
                free[Coat.Bar].Add((behind, Bar));
                free[Coat.Shade].Add((behind, Shade));
            }
        }
        if (free[Coat.Shade].Count == 0)
        {
            // Walls behind corners only.
            free[Coat.Shade].AddRange(surface.Where(piece => piece.Sprites?.Length > CornerShade).Select(piece => (piece, CornerShade)));
        }
        // In a small welded wall, two thin beams around a porthole can need more pieces than there are: upright beams lend theirs, once drawn.
        TextureDef? bars = free[Coat.Bar] is [var (behindOne, _), ..] ? behindOne.ThingDef.Sprites[Bar].TextureRef.Def : null;
        List<Picture> plan = Plan(surface, Portholes.Frames(vessel, surface));
        List<Picture> late = [.. plan.Where(picture => picture.Coat == Coat.Bar).Skip(free[Coat.Bar].Count)];
        foreach (Picture picture in plan.Except(late).Concat(late))
        {
            bool lent = picture.Coat == Coat.Bar && free[Coat.Bar].Count == 0;
            List<(Hull Piece, int Handle)> pieces = free[lent ? Coat.Rib : picture.Coat];
            if (pieces.Count == 0)
            {
                continue;
            }
            float2 middle = picture.Area.Middle;
            (Hull piece, int handle) = pieces.MinBy(entry => (middle - entry.Piece.LocalGridCoord.ToVector2()).Length());
            pieces.Remove((piece, handle));
            piece.Sprites![handle].CachedTransform.LocalPosition = middle - piece.LocalGridCoord.ToVector2();
            piece.Sprites[handle].CachedTransform.LocalScale = picture.Area.Size;
            ushort frame = FrameFor(piece.ThingDef, handle, picture.Slice, lent ? bars : null);
            piece.SetHandleDef(handle, frame);
            _coats[frame] = picture.Coat;
            if (picture.Coat == Coat.Shade || WallKind.Of(start)?.Welded == true)
            {
                _hard.Add(frame);
            }
        }
        foreach (Hull piece in surface)
        {
            ShowFor(vessel, piece, Hull.OverlayMode);
        }
    }

    private static Wall? Backing(GridBase vessel, Hull piece) =>
        WallKind.Of(piece) is { } kind && vessel.PeekCell(piece.LocalGridCoord)?.Wall is { } wall && wall.WallDef == kind.Backing ? wall : null;

    /// <summary>A piece ready to be drawn anew: a picture with a scale of 0 is not shown.</summary>
    private static bool Clear(Hull piece, int order)
    {
        if (piece.Sprites is not { Length: > Rib } || piece.ThingDef.FrameIds is not { Length: > Rib })
        {
            return false;
        }
        piece.ResolveHandleTransforms();
        for (int handle = 1; handle < piece.Sprites.Length; handle++)
        {
            piece.Sprites[handle].CachedTransform.LocalScale = float2.Zero;
        }
        piece.DrawOrderInLayer = order;
        // How far the game must look for what the piece draws, worked out again at the next frame.
        piece.DrawReach = 0f;
        return true;
    }

    /// <summary>
    /// In the Pressure and Hull Damage views the game colours a piece's first picture, the plain beam, which a Reinforced Wall never
    /// shows. In Pressure its beams take that colour and come to the front, as plain beams do. Damage is told cell by cell: the plating takes it.
    /// </summary>
    private static void ShowFor(GridBase vessel, Hull piece, OverlayMode view)
    {
        bool pressure = view == OverlayMode.Pressure && piece is StructuralBeam;
        // The game shows the damage of the player's vessel only.
        bool damage = view == OverlayMode.HullDamage && piece is StructuralBeam && vessel == GameManager.PlayerSubmarine;
        float4 colour = SpriteColours.BaseOf(piece, 0);
        piece.SetHandleEnabled(0, enabled: false);
        Show(piece, Plate, damage, LayerGroup.Walls);
        Show(piece, Rib, pressure, pressure ? LayerGroup.Ui : LayerGroup.Network);
        Show(piece, CornerShade, false, LayerGroup.Network);
        SpriteSortSystem.MarkDirty(piece);
        if (Backing(vessel, piece) is { } behind)
        {
            Show(behind, Bar, pressure, pressure ? LayerGroup.HullOver : LayerGroup.Walls);
            Show(behind, Shade, false, LayerGroup.Network);
            SpriteSortSystem.MarkDirty(behind);
        }
        // Its porthole too: beams can be missing behind it, and the wall is no less strong there.
        if (Portholes.At(vessel, piece.LocalGridCoord) is { Porthole: { Sprites: { Length: > 0 } window } porthole, Cell: var cell } && cell == Grid2.Zero)
        {
            porthole.SetHandleColor(0, pressure ? colour : float4.One);
            window[0].ForceUnlit = pressure;
        }

        void Show(Hull by, int handle, bool coloured, LayerGroup layer)
        {
            if (by.Sprites is { } sprites && handle < sprites.Length && sprites[handle].CachedTransform is { } place)
            {
                by.SetHandleEnabled(handle, place.LocalScale.Y > 0f);
                by.SetHandleColor(handle, coloured ? colour : float4.One);
                sprites[handle].ForceUnlit = coloured;
                sprites[handle].SetSorting(layer, by.ThingDef.Sprites[handle].Order);
            }
        }
    }

    /// <summary>A slice of a handle's picture, or of another one, cut once and kept.</summary>
    public static ushort FrameFor(ThingDef def, int handle, Slice slice, TextureDef? picture = null)
    {
        if (!_frames.TryGetValue((def, handle, slice, picture), out ushort frame))
        {
            frame = SpriteFrameTable.ResolveVariant(def.FrameIds![handle], new SpriteFrameDef
            {
                TextureRef = picture is null ? def.Sprites[handle].TextureRef : DataRef<TextureDef>.Resolved(picture), Name = $"{handle}.{picture?.Id}.{slice}", X = slice.X, Y = slice.Y, W = slice.W, H = slice.H,
            });
            if (frame != 0)
            {
                _frames[(def, handle, slice, picture)] = frame;
            }
        }
        return frame;
    }

    /// <summary>
    /// Called before the game draws a picture (<see cref="Pictures"/>). One of many cells shows neither the damage of the piece that draws it
    /// nor the mark of an order on that piece: the plating does. Where another wall stands in a deck its shade is in several pictures, and so is
    /// a welded frame: with softened edges, two of them would show a line where they meet.
    /// </summary>
    public static void Clean(ref SpriteVisual sprite, ref OutlineTint outline, ref float4 cloth)
    {
        if (sprite.Layer is LayerGroup.Walls or LayerGroup.Network or LayerGroup.HullOver or LayerGroup.Ui && _coats.ContainsKey(sprite.FrameId))
        {
            sprite.DamageRatio = 0f;
            outline = OutlineTint.None;
            if (_hard.Contains(sprite.FrameId))
            {
                cloth = _hardEdges;
            }
        }
    }

    [HarmonyPatch(typeof(Hull), "UpdateOverlay")]
    [HarmonyPostfix]
    public static void AfterOverlay(OverlayMode overlayMode)
    {
        foreach (GridBase vessel in GridBaseHandler.AllGridBases)
        {
            ShowFor(vessel, overlayMode);
        }
    }

    private static void ShowFor(GridBase vessel, OverlayMode view)
    {
        foreach (StructuralBeam beam in vessel.Beams)
        {
            if (ReinforcedWalls.IsReinforced(beam))
            {
                ShowFor(vessel, beam, view);
            }
        }
    }
}
