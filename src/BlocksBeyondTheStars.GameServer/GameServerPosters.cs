// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Posters (#4141): camera photos hung flat on walls. A poster is an entity of its own, not a block — it lies on the side
/// faces of existing blocks (its <b>backing</b> cells), looks into the cells in front of them (its <b>front</b> cells) and
/// owns neither, so the block grid, the mesher and every system that reads blocks never meet one. Where its cells are is
/// <see cref="PosterGeometry"/>; what its picture is, <see cref="PosterFormat"/>.
/// <para>Each resident world keeps a <see cref="PosterBoard"/> (posters by id plus an index from every backing and front
/// cell to the posters touching it) and one board per parked own ship (<c>GameServerPosters.Ship.cs</c>). The index is what
/// makes support loss free: the world's block-set event looks the written cell up and finds nothing on a world without
/// posters, so fluids and fire pay one dictionary miss at most.</para>
/// <para>The world rule (<see cref="PosterPolicy"/>, #4144) decides who may hang one; taking one down is never blocked by
/// the rule, so an operator who switches posters off can still clear the walls.</para>
/// <para>#4584: a picture with a frame style (<see cref="PhotoFrameStyles"/>) is a poster in a photo frame: another item,
/// everything else the same.</para>
/// <para>#4249: a wooden sign with text is the board's second kind (<see cref="PosterKinds.Sign"/>, <c>GameServerSigns.cs</c>):
/// one cell, its own item, rule and caps, the same support, lists and storage. Code here that differs by kind asks
/// <see cref="StoredPoster.Kind"/>.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Posters one world holds at most — a poster is some kilobytes that every visitor downloads.</summary>
    internal const int MaxPostersPerWorld = 64;

    /// <summary>The item a poster is made from and turns back into.</summary>
    internal const string PosterItem = "poster";

    /// <summary>#4584: the item a poster in a photo frame is made from and turns back into (<see cref="PhotoFrameStyles"/>).</summary>
    internal const string PhotoFrameItem = "photo_frame";

    /// <summary>Pixel characters per list page: a page stays near 200 KB of JSON, far below the 1 MiB message cap, also on
    /// the browser's uncompressed path (the world textures' page size).</summary>
    internal const int PosterPageChars = 200_000;

    /// <summary>Seconds between two posters one player hangs (the paintbrush's pacing).</summary>
    private const double PosterPlaceCooldownSeconds = 2.0;

    /// <summary>The posters of one frame — a world (cells canonical around its wrap) or one ship (ship-local cells).</summary>
    internal sealed class PosterBoard
    {
        public readonly Dictionary<int, StoredPoster> ById = new();

        /// <summary>Every backing and every front cell → the ids of the posters touching it.</summary>
        public readonly Dictionary<Vector3i, List<int>> ByCell = new();

        public int NextId = 1;

        /// <summary>The world's circumference for canonical cells; 0 for a ship's local grid, which does not wrap.</summary>
        public int Circumference;

        public int Count => ById.Count;

        public void Clear()
        {
            ById.Clear();
            ByCell.Clear();
            NextId = 1;
        }
    }

    /// <summary>A resident world's posters: its own walls, and the boards of the own ships parked on it, by owner.</summary>
    internal sealed class PosterState
    {
        public PosterBoard World { get; } = new();
        public Dictionary<string, ShipPosterFrame> Ships { get; } = new(StringComparer.Ordinal);
    }

    // ------------------------------------------------------------------------------------------------------
    // The world rule (#4144)
    // ------------------------------------------------------------------------------------------------------

    /// <summary>The rule as it applies on this server: Auto is Off on an instance of the hosted-worlds fleet (strangers
    /// meet there, and nobody can vouch for a photo) and Everyone everywhere else.</summary>
    private PosterPolicy EffectivePosterPolicy => Rules.Posters == PosterPolicy.Auto
        ? (OfficialHostedWorld ? PosterPolicy.Off : PosterPolicy.Everyone)
        : Rules.Posters;

    /// <summary>Whether this player may hang posters right now (what <c>ServerRules.PostersAllowed</c> tells the client).</summary>
    private bool MayHangPosters(PlayerSession session) => EffectivePosterPolicy switch
    {
        PosterPolicy.Everyone => true,
        PosterPolicy.Admins => session.State.IsAdmin || session.IsFleetAdmin,
        _ => false,
    };

    /// <summary>The world admin's live edit of the rule (from <see cref="SetWorldRulesIntent.Posters"/>); empty or an
    /// unknown name leaves it.</summary>
    private void ApplyPosterRule(SetWorldRulesIntent intent)
    {
        if (!string.IsNullOrEmpty(intent.Posters)
            && Enum.TryParse<PosterPolicy>(intent.Posters, ignoreCase: true, out var policy)
            && Enum.IsDefined(typeof(PosterPolicy), policy)) // the non-generic form: this project also builds for netstandard2.1
        {
            Rules.Posters = policy;
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // The board: posters by id and the cell index
    // ------------------------------------------------------------------------------------------------------

    private static Vector3i PosterCanon(PosterBoard board, Vector3i cell)
        => board.Circumference > 0 ? WorldConstants.CanonicalBlock(cell, board.Circumference) : cell;

    /// <summary>Every (backing, front) cell pair of a poster, picture row by row, in the board's cells.</summary>
    private static List<(Vector3i Backing, Vector3i Front)> PosterCellsOf(PosterBoard board, Vector3i anchor, int face, int w, int h)
    {
        var cells = new List<(Vector3i, Vector3i)>(w * h);
        for (int j = 0; j < h; j++)
        {
            for (int i = 0; i < w; i++)
            {
                cells.Add((PosterCanon(board, PosterGeometry.Backing(anchor, face, i, j)),
                    PosterCanon(board, PosterGeometry.Front(anchor, face, i, j))));
            }
        }

        return cells;
    }

    private static List<(Vector3i Backing, Vector3i Front)> PosterCellsOf(PosterBoard board, StoredPoster poster)
        => PosterKinds.TakesOneCell(poster.Kind, poster.Face) // a sign, an item frame, a standing screen (#4337/#4338)
            ? SignCellsOf(board, new Vector3i(poster.X, poster.Y, poster.Z), poster.Face)
            : PosterCellsOf(board, new Vector3i(poster.X, poster.Y, poster.Z), poster.Face, poster.W, poster.H);

    /// <summary>#4249: a sign's one (backing, front) pair — the block it hangs on or stands on, and the cell it takes.</summary>
    private static List<(Vector3i Backing, Vector3i Front)> SignCellsOf(PosterBoard board, Vector3i anchor, int face)
        => new() { (PosterCanon(board, anchor), PosterCanon(board, SignFormat.Front(anchor, face))) };

    /// <summary>How many things of one kind the board holds (pictures and signs have caps of their own).</summary>
    private static int CountOfKind(PosterBoard board, int kind)
    {
        int n = 0;
        foreach (var poster in board.ById.Values)
        {
            if (poster.Kind == kind)
            {
                n++;
            }
        }

        return n;
    }

    /// <summary>How many things of the board are pictures a player supplied — posters and screens showing an own photo
    /// (#4337): they share the picture caps.</summary>
    private static int CountPictures(PosterBoard board)
        => board.ById.Values.Count(p => PosterKinds.CarriesPlayerPicture(p.Kind, p.Text));

    /// <summary>The item a thing of the board is made from and turns back into: a blank poster or — in a frame, #4584 — a
    /// photo frame, a pinboard (#4585), a sign, or — for a sign of a
    /// holo style (#4258) — a holo sign; a flat or a holo screen (#4337); an item frame (#4338). The one place that maps kind
    /// and style to the item, for taking and giving back.</summary>
    private static string ItemOf(int kind, int style) => kind switch
    {
        PosterKinds.Sign => SignStyles.IsHolo(style) ? HoloSignItem : SignItem,
        PosterKinds.Screen => style == ScreenStyles.Holo ? HoloScreenItem : FlatScreenItem,
        PosterKinds.ItemFrame => ItemFrameItem,
        PosterKinds.Pinboard => PinboardItem,
        _ => PhotoFrameStyles.IsFramed(style) ? PhotoFrameItem : PosterItem,
    };

    /// <summary>The item a thing on the board turns back into (<see cref="ItemOf(int, int)"/>).</summary>
    private static string ItemOf(StoredPoster poster) => ItemOf(poster.Kind, poster.Style);

    /// <summary>A refusal key of the kind's family: <c>@srv.poster.&lt;tail&gt;</c>, <c>@srv.sign.&lt;tail&gt;</c>, or for a
    /// screen, an item frame (#4337/#4338) and a pinboard (#4585) <c>@srv.furnish.&lt;tail&gt;</c>.</summary>
    private static string BoardKey(int kind, string tail) => kind switch
    {
        PosterKinds.Sign => "@srv.sign.",
        PosterKinds.Screen or PosterKinds.ItemFrame or PosterKinds.Pinboard => "@srv.furnish.",
        _ => "@srv.poster.",
    } + tail;

    /// <summary>The reject category of a kind.</summary>
    private static string BoardCategory(int kind) => kind switch
    {
        PosterKinds.Sign => "sign",
        PosterKinds.Screen => "screen",
        PosterKinds.ItemFrame => "item_frame",
        PosterKinds.Pinboard => "pinboard",
        _ => "poster",
    };

    private static void AddToBoard(PosterBoard board, StoredPoster poster)
    {
        board.ById[poster.Id] = poster;
        board.NextId = Math.Max(board.NextId, poster.Id + 1);
        foreach (var (backing, front) in PosterCellsOf(board, poster))
        {
            IndexPosterCell(board, backing, poster.Id);
            IndexPosterCell(board, front, poster.Id);
        }
    }

    private static void IndexPosterCell(PosterBoard board, Vector3i cell, int id)
    {
        if (!board.ByCell.TryGetValue(cell, out var ids))
        {
            ids = new List<int>(2);
            board.ByCell[cell] = ids;
        }

        if (!ids.Contains(id))
        {
            ids.Add(id);
        }
    }

    /// <summary>Takes a poster off the board and out of the index (memory only).</summary>
    private static StoredPoster? TakeFromBoard(PosterBoard board, int id)
    {
        if (!board.ById.Remove(id, out var poster))
        {
            return null;
        }

        foreach (var (backing, front) in PosterCellsOf(board, poster))
        {
            foreach (var cell in new[] { backing, front })
            {
                if (board.ByCell.TryGetValue(cell, out var ids) && ids.Remove(id) && ids.Count == 0)
                {
                    board.ByCell.Remove(cell);
                }
            }
        }

        return poster;
    }

    /// <summary>Whether another poster of the board already lies on one of these backing cells, on the same face.</summary>
    private static bool PosterFaceTaken(PosterBoard board, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        foreach (var (backing, _) in cells)
        {
            if (!board.ByCell.TryGetValue(backing, out var ids))
            {
                continue;
            }

            foreach (int id in ids)
            {
                if (board.ById.TryGetValue(id, out var other) && other.Face == face
                    && PosterCellsOf(board, other).Exists(c => c.Backing == backing))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static NetPoster ToNetPoster(StoredPoster p) => new()
    {
        Id = p.Id,
        X = p.X,
        Y = p.Y,
        Z = p.Z,
        Face = p.Face,
        W = p.W,
        H = p.H,
        Palette = p.Palette,
        Pixels = p.Pixels,
        Owner = p.OwnerName,
        Kind = p.Kind,
        Text = p.Text,
        Dir = p.Dir,
        Style = p.Style,
    };

    /// <summary>A new poster row for the intent's picture (and its frame, #4584), by this player, with the board's next id.</summary>
    private StoredPoster NewPoster(PlayerSession session, PosterBoard board, string scope, Vector3i anchor, PlacePosterIntent intent)
        => new()
        {
            Scope = scope,
            Id = board.NextId++,
            X = anchor.X,
            Y = anchor.Y,
            Z = anchor.Z,
            Face = intent.Face,
            W = intent.W,
            H = intent.H,
            Palette = intent.Palette.ToLowerInvariant(),
            Pixels = intent.Pixels.ToLowerInvariant(),
            Style = PhotoFrameStyles.Normalize(intent.Style),
            OwnerId = session.State.PlayerId,
            OwnerName = session.State.Name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };

    // ------------------------------------------------------------------------------------------------------
    // Loading
    // ------------------------------------------------------------------------------------------------------

    /// <summary>Rebuilds the active world's board from its rows (on every world load). A row whose picture does not pass
    /// <see cref="PosterFormat.IsValid"/> is left out with a warning — and its id is never handed out again, so the row is
    /// not overwritten either.</summary>
    private void LoadPosters()
    {
        var world = _worlds.Active;
        var board = world.Posters.World;
        board.Clear();
        board.Circumference = world.World.Circumference;
        foreach (var row in _repo.ListPosters(world.LocationId))
        {
            board.NextId = Math.Max(board.NextId, row.Id + 1);
            if (!IsLoadablePoster(row))
            {
                continue;
            }

            row.X = WorldConstants.CanonicalBlock(new Vector3i(row.X, row.Y, row.Z), board.Circumference).X;
            AddToBoard(board, row);
        }
    }

    /// <summary>Whether a stored row may go on a board. Also settles its style (#4258): a sign's unknown style reads wood, a
    /// picture's reads no frame (#4584) — so nothing past loading meets a style that maps to no item.</summary>
    private bool IsLoadablePoster(StoredPoster row)
    {
        row.Style = row.Kind switch
        {
            PosterKinds.Sign => SignStyles.Normalize(row.Style),
            PosterKinds.Screen or PosterKinds.ItemFrame => row.Style, // checked by the shape below (#4337/#4338)
            PosterKinds.Picture => PhotoFrameStyles.Normalize(row.Style),
            _ => 0,
        };
        bool ok = row.Kind switch
        {
            PosterKinds.Picture => PosterFormat.IsValid(row.W, row.H, row.Palette, row.Pixels) && PosterFormat.IsWallFace(row.Face),
            PosterKinds.Sign => IsWellFormedSign(row.Face, row.Dir, row.Text),
            PosterKinds.Screen => IsWellFormedScreen(row),
            PosterKinds.ItemFrame => IsWellFormedItemFrame(row),
            PosterKinds.Pinboard => IsWellFormedPinboard(row),
            _ => false,
        };
        if (ok)
        {
            return true;
        }

        _log.Warn($"Poster #{row.Id} of '{row.Scope}' is malformed ({row.W}×{row.H}, face {row.Face}) — not loaded.");
        return false;
    }

    // ------------------------------------------------------------------------------------------------------
    // Hanging a poster in the world
    // ------------------------------------------------------------------------------------------------------

    private void HandlePlacePoster(PlayerSession session, PlacePosterIntent intent)
    {
        if (intent.Kind == PosterKinds.Sign)
        {
            HandlePlaceSign(session, intent); // #4249 (GameServerSigns.cs)
            return;
        }

        if (intent.Kind is PosterKinds.Screen or PosterKinds.ItemFrame)
        {
            HandlePlaceFurnishing(session, intent); // #4337/#4338 (GameServerScreens.cs, GameServerItemFrames.cs)
            return;
        }

        if (intent.Kind == PosterKinds.Pinboard)
        {
            HandlePlacePinboard(session, intent); // #4585 (GameServerPinboards.cs)
            return;
        }

        if (intent.Kind != PosterKinds.Picture || !PosterIntakeAccepted(session, intent))
        {
            return;
        }

        if (!string.IsNullOrEmpty(intent.Frame))
        {
            HandlePlaceShipPoster(session, intent); // #4142: aboard the own ship
            return;
        }

        var world = _worlds.Active;
        var board = world.Posters.World;
        var anchor = WorldConstants.CanonicalBlock(new Vector3i(intent.X, intent.Y, intent.Z), board.Circumference);
        var cells = PosterCellsOf(board, anchor, intent.Face, intent.W, intent.H);
        if (WorldPosterRefusal(session, board, cells, intent.Face) is { } refusal)
        {
            Reject(session, "poster", refusal);
            return;
        }

        if (!TryTakeBoardItem(session, PosterKinds.Picture, PhotoFrameStyles.Normalize(intent.Style)))
        {
            return;
        }

        var poster = NewPoster(session, board, world.LocationId, anchor, intent);
        _repo.SavePoster(poster);
        AddToBoard(board, poster);
        session.Throttles.NextPosterAt = _uptime + PosterPlaceCooldownSeconds;
        SendInventoryIfCharged(session);
        SendPosterDelta(world, string.Empty, board, new PosterAdded { Frame = string.Empty, Poster = ToNetPoster(poster) });
    }

    /// <summary>The checks every placement starts with, world or ship: the rule, the payload (a malformed one is dropped
    /// without a word — a client of ours never sends it), the pace.</summary>
    private bool PosterIntakeAccepted(PlayerSession session, PlacePosterIntent intent)
    {
        if (!MayHangPosters(session))
        {
            Reject(session, "poster", EffectivePosterPolicy == PosterPolicy.Admins ? "@srv.poster.admins_only" : "@srv.poster.off");
            return false;
        }

        if (!PosterFormat.IsValid(intent.W, intent.H, intent.Palette, intent.Pixels) || !PosterFormat.IsWallFace(intent.Face))
        {
            return false;
        }

        if (_uptime < session.Throttles.NextPosterAt)
        {
            Reject(session, "poster", "@srv.poster.too_fast");
            return false;
        }

        return true;
    }

    /// <summary>Why a poster may not hang on these world cells, or null. Reach first, then the wall, the space in front,
    /// the other posters, the protection a paintbrush meets (a village's walls take posters), the cap.</summary>
    private string? WorldPosterRefusal(PlayerSession session, PosterBoard board, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        var p = session.State;
        if (!cells.Exists(c => WithinReach(p, c.Backing)))
        {
            return "@srv.poster.out_of_reach";
        }

        if (!cells.TrueForAll(c => IsPosterWall(_world, c.Backing, load: true) && !DoorFillsCell(c.Backing)))
        {
            return "@srv.poster.no_wall";
        }

        if (!cells.TrueForAll(c => IsPosterFrontOpen(_world, c.Front, load: true) && !DoorFillsCell(c.Front)))
        {
            return "@srv.poster.blocked";
        }

        if (PosterFaceTaken(board, cells, face))
        {
            return "@srv.poster.occupied";
        }

        if (cells.Exists(c => IsFactoryProtected(c.Backing, p.PlayerId, p.IsAdmin) || IsBaseProtected(c.Backing, p.PlayerId, p.IsAdmin)))
        {
            return "@srv.poster.protected";
        }

        return CountPictures(board) >= MaxPostersPerWorld ? "@srv.poster.cap" : null; // photo screens count too (#4337)
    }

    /// <summary>A wall a poster can lie on: a solid block that is a full cube (a facing or painted cube counts), not a
    /// door. The support check (inside every block write) reads loaded chunks only; a placement may load the chunk.</summary>
    private static bool IsPosterWall(ServerWorld world, Vector3i cell, bool load = false)
    {
        var id = load ? world.GetBlock(cell) : world.GetBlockIfLoaded(cell);
        return !id.IsAir
               && world.Definition(id) is { Solid: true } def
               && !DoorBlocks.IsDoorBlock(def.Key)
               && ShapeCode.IsCube(load ? world.GetShape(cell) : world.GetShapeIfLoaded(cell));
    }

    /// <summary>Room in front of a poster: air, a fluid or anything that is not solid (a flower, a torch).</summary>
    private static bool IsPosterFrontOpen(ServerWorld world, Vector3i cell, bool load = false)
    {
        var id = load ? world.GetBlock(cell) : world.GetBlockIfLoaded(cell);
        return id.IsAir || world.Definition(id) is not { Solid: true };
    }

    // ------------------------------------------------------------------------------------------------------
    // The blank poster: taken when one is hung, given back when one comes down
    // ------------------------------------------------------------------------------------------------------

    /// <summary>Whether hanging costs this player a blank poster (not in creative mode, not with admin instant build).</summary>
    private bool PosterCostsItem(PlayerSession session)
        => Rules.CraftingCostsMaterialsFor(session.State.ModeOverride) && !session.State.InstantBuild;

    /// <summary>Takes the item of the kind and <paramref name="style"/> (<see cref="ItemOf(int, int)"/>) from the
    /// player's inventory (refused without one). Checked last, so nothing is consumed for one that would not go up.</summary>
    private bool TryTakeBoardItem(PlayerSession session, int kind, int style)
    {
        if (!PosterCostsItem(session))
        {
            return true;
        }

        string item = ItemOf(kind, style);
        if (session.State.Inventory.CountOf(item) < 1 || !session.State.Inventory.Remove(item, 1))
        {
            Reject(session, BoardCategory(kind), MissingBoardItemKey(kind, item));
            return false;
        }

        return true;
    }

    /// <summary>The refusal for a placement whose item is missing: each item names itself.</summary>
    private static string MissingBoardItemKey(int kind, string item) => item switch
    {
        HoloSignItem => "@srv.sign.no_holo_item",
        FlatScreenItem => "@srv.screen.no_item",
        HoloScreenItem => "@srv.screen.no_holo_item",
        ItemFrameItem => "@srv.item_frame.no_item",
        PhotoFrameItem => "@srv.poster.no_frame_item",
        PinboardItem => "@srv.pinboard.no_item",
        _ => BoardKey(kind, "no_item"),
    };

    private void SendInventoryIfCharged(PlayerSession session)
    {
        if (PosterCostsItem(session))
        {
            SendInventory(session);
        }
    }

    /// <summary>Puts the blank poster (the sign, the holo sign) of <paramref name="poster"/> back into the inventory; a full
    /// inventory refuses (nothing is taken down then).</summary>
    private bool TryGivePosterBack(PlayerSession session, StoredPoster poster)
    {
        if (poster.Kind == PosterKinds.ItemFrame)
        {
            // #4338: the frame and what it shows — spilled at the feet when full. An admin who takes down somebody else's
            // frame gets neither: both go back to the owner.
            if (IsOwnItemFrame(session, poster))
            {
                GiveItemFrameBack(session, poster);
            }
            else
            {
                ReturnItemFrameToOwner(poster, fallback: null);
            }

            return true;
        }

        if (!PosterCostsItem(session))
        {
            return true;
        }

        int kind = poster.Kind;
        string item = ItemOf(poster);
        if (session.State.Inventory.Add(item, 1, _content.MaxStackOf(item)) > 0)
        {
            Reject(session, BoardCategory(kind), "@inventory_full");
            return false;
        }

        SendInventory(session);
        return true;
    }

    // ------------------------------------------------------------------------------------------------------
    // Taking one down
    // ------------------------------------------------------------------------------------------------------

    private void HandleRemovePoster(PlayerSession session, RemovePosterIntent intent)
    {
        if (!string.IsNullOrEmpty(intent.Frame))
        {
            HandleRemoveShipPoster(session, intent); // #4142
            return;
        }

        var world = _worlds.Active;
        var board = world.Posters.World;
        if (!board.ById.TryGetValue(intent.Id, out var poster))
        {
            Reject(session, "poster", "@srv.poster.gone");
            return;
        }

        int kind = poster.Kind;
        var cells = PosterCellsOf(board, poster);
        var p = session.State;
        if (!cells.Exists(c => WithinReach(p, c.Backing)))
        {
            Reject(session, BoardCategory(kind), BoardKey(kind, "out_of_reach"));
            return;
        }

        // The owner and the admins always; anybody else wherever they could build — a poster on a foreign base stays. An
        // item frame (#4338) holds somebody's item: only its owner and the admins take it down.
        bool mayTake = poster.OwnerId == p.PlayerId || p.IsAdmin || session.IsFleetAdmin
                       || (poster.Kind != PosterKinds.ItemFrame
                           && !cells.Exists(c => IsFactoryProtected(c.Backing, p.PlayerId, false) || IsBaseProtected(c.Backing, p.PlayerId, false)));
        if (!mayTake)
        {
            Reject(session, BoardCategory(kind), BoardKey(kind, "not_yours"));
            return;
        }

        if (TryGivePosterBack(session, poster))
        {
            DropWorldPoster(world, poster, spill: false);
        }
    }

    /// <summary>Removes a world poster for good: the row, the board, every client of that world. With
    /// <paramref name="spill"/> the blank poster falls to the ground in front of it — only on the active world, where the
    /// drop packets live. An item frame (#4338) never falls: with <paramref name="spill"/> the frame and its item go back
    /// to its owner, on any world (<see cref="ReturnItemFrameToOwner"/>).</summary>
    private void DropWorldPoster(LoadedWorld world, StoredPoster poster, bool spill)
    {
        var board = world.Posters.World;
        var front = PosterCellsOf(board, poster)[0].Front;
        TakeFromBoard(board, poster.Id);
        _repo.DeletePoster(world.LocationId, poster.Id);
        SendPosterDelta(world, string.Empty, board, new PosterRemoved { Frame = string.Empty, Id = poster.Id });
        bool active = ReferenceEquals(world, _worlds.Active);
        if (spill && poster.Kind == PosterKinds.ItemFrame)
        {
            ReturnItemFrameToOwner(poster, active ? front : null);
        }
        else if (spill && active)
        {
            SpillToGround(front, ItemOf(poster), 1);
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // Support loss: hooked at the world's block-set event, so no caller needs to know about posters
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A cell of a resident world was written. If it is a backing cell that is no solid full cube any more, every
    /// poster it held comes off and drops as an item — whoever wrote it: a miner, fire, a fluid, falling sand, a bomb, a
    /// stamp. A front cell only counts when a PLAYER built there (<paramref name="byPlayer"/>): snow that settles in front
    /// of a poster, or sand that slides there, merely covers it, and the picture is back when the snow melts — the weather
    /// must not take a child's poster down. Costs one dictionary lookup on a world with posters and nothing on one without.</summary>
    private void OnPosterCellSet(LoadedWorld world, Vector3i cell, bool byPlayer)
    {
        var board = world.Posters.World;
        if (board.ById.Count == 0 || !board.ByCell.TryGetValue(cell, out var ids))
        {
            return;
        }

        List<StoredPoster>? fallen = null;
        foreach (int id in ids)
        {
            if (board.ById.TryGetValue(id, out var poster) && !PosterStillHangs(world.World, board, poster, cell, byPlayer))
            {
                (fallen ??= new List<StoredPoster>()).Add(poster);
            }
        }

        foreach (var poster in fallen ?? Enumerable.Empty<StoredPoster>())
        {
            DropWorldPoster(world, poster, spill: true);
        }
    }

    /// <summary>Whether the poster still hangs after <paramref name="cell"/> changed — only the role that cell plays for
    /// it is checked; its other cells did not change. The front role is checked for a player's build only.</summary>
    private bool PosterStillHangs(ServerWorld world, PosterBoard board, StoredPoster poster, Vector3i cell, bool byPlayer)
    {
        foreach (var (backing, front) in PosterCellsOf(board, poster))
        {
            if ((backing == cell && !IsPosterWall(world, backing)) || (byPlayer && front == cell && !IsPosterFrontOpen(world, front)))
            {
                return false;
            }
        }

        return true;
    }
}
