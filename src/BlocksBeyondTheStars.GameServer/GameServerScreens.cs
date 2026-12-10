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
/// Screens (#4337): the poster board's third kind (<see cref="PosterKinds.Screen"/>). A flat screen or a holo screen
/// (<see cref="ScreenStyles"/>, its own item each) hangs on a wall in one of the six poster sizes, or — the holo screen —
/// stands 1 × 1 on a projector on top of a block. It shows a built-in channel (<see cref="ScreenChannels"/>, the text of
/// the entry) or, with no channel, its owner's own photo (the pixels, like a poster). Everything a poster has is shared:
/// the board and its cell index, support loss, the paged lists, table <c>poster</c>, the ship frames. No new message and no
/// new column: hanging is a <see cref="PlacePosterIntent"/>, switching the channel the sign's <see cref="EditSignIntent"/>.
/// <para><b>No new world rule.</b> A channel is no player content, so a screen on a channel goes up on every world (build
/// protection applies as always). A photo is: it follows the poster rule, counts against the picture caps and is what
/// <c>/reportposter</c> and <c>/posterwipe</c> mean. Screens on a channel share a cap of their own with the item frames
/// (<see cref="MaxFurnishingsPerWorld"/>, <see cref="MaxFurnishingsPerShip"/>).</para>
/// <para>This file also holds what screens and item frames (<c>GameServerItemFrames.cs</c>) share: where a placement goes
/// (<see cref="BoardTarget"/>), the checks of its cells, the caps, and who may change one later.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Screens on a channel and item frames one world holds at most, together.</summary>
    internal const int MaxFurnishingsPerWorld = 64;

    /// <summary>Screens on a channel and item frames one ship holds at most, together.</summary>
    internal const int MaxFurnishingsPerShip = 16;

    /// <summary>The item a flat screen is made from and turns back into.</summary>
    internal const string FlatScreenItem = "flat_screen";

    /// <summary>The item a holo screen is made from and turns back into.</summary>
    internal const string HoloScreenItem = "holo_screen";

    /// <summary>Most characters a stored channel key may have — a loaded row with a channel this server does not know (a
    /// newer server's) stays and shows "no signal".</summary>
    private const int MaxChannelChars = 64;

    /// <summary>Where a screen or an item frame goes: the world's board (<see cref="Rec"/> null, world cells) or the board
    /// of the player's own parked ship (ship-local cells).</summary>
    private readonly record struct BoardTarget(LoadedWorld World, PosterBoard Board, string Frame, string Scope, LandedShip? Rec)
    {
        public bool OnShip => Rec != null;
    }

    // ------------------------------------------------------------------------------------------------------
    // Shape and kind
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A screen row as it may be loaded: a known look and shape; a photo that passes <see cref="PosterFormat.IsValid"/>
    /// or a channel key of sane length.</summary>
    private static bool IsWellFormedScreen(StoredPoster row)
        => BoardFurnishing.IsScreenShape(row.Style, row.Face, row.W, row.H, row.Dir)
           && (string.IsNullOrEmpty(row.Text)
               ? PosterFormat.IsValid(row.W, row.H, row.Palette, row.Pixels)
               : row.Text.Length <= MaxChannelChars);

    /// <summary>True for a thing of the board that counts against the shared cap of channel screens and item frames.</summary>
    private static bool IsFurnishing(StoredPoster p)
        => p.Kind == PosterKinds.ItemFrame || (p.Kind == PosterKinds.Screen && !string.IsNullOrEmpty(p.Text));

    // ------------------------------------------------------------------------------------------------------
    // Putting one up
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A screen or an item frame (a <see cref="PlacePosterIntent"/> of kind 2 or 3), in the world or aboard the own
    /// parked ship.</summary>
    private void HandlePlaceFurnishing(PlayerSession session, PlacePosterIntent intent)
    {
        if (intent.Kind == PosterKinds.ItemFrame)
        {
            HandlePlaceItemFrame(session, intent); // GameServerItemFrames.cs
            return;
        }

        if (!ScreenIntakeAccepted(session, intent) || !TryBoardTarget(session, intent.Frame, "screen", out var target))
        {
            return;
        }

        var anchor = BoardAnchor(target, intent);
        if (FindScreenAt(target.Board, anchor, intent) is { } existing)
        {
            RetuneScreen(session, target, existing, intent); // the dialog's photo tab on a hung screen
            return;
        }

        var cells = FurnishingCellsOf(target.Board, PosterKinds.Screen, anchor, intent);
        bool photo = string.IsNullOrEmpty(intent.Text);
        if ((FurnishingCellsRefusal(session, target, cells, intent.Face) ?? FurnishingCapRefusal(target, photo, exceptId: 0)) is { } refusal)
        {
            Reject(session, "screen", refusal);
            return;
        }

        if (TryTakeBoardItem(session, PosterKinds.Screen, intent.Style))
        {
            CommitSign(session, target.World, target.Frame, target.Board, NewScreen(session, target, anchor, intent));
        }
    }

    /// <summary>The checks every screen starts with: its shape (a malformed one is dropped without a word — a client of ours
    /// never sends it); a photo — the poster rule and a well-formed picture — or a known channel; the pace (shared with
    /// posters and signs).</summary>
    private bool ScreenIntakeAccepted(PlayerSession session, PlacePosterIntent intent)
    {
        if (!BoardFurnishing.IsScreenShape(intent.Style, intent.Face, intent.W, intent.H, intent.Dir))
        {
            return false;
        }

        if (string.IsNullOrEmpty(intent.Text))
        {
            if (!MayHangPosters(session))
            {
                Reject(session, "screen", EffectivePosterPolicy == PosterPolicy.Admins ? "@srv.screen.photo_admins_only" : "@srv.screen.photo_off");
                return false;
            }

            if (!PosterFormat.IsValid(intent.W, intent.H, intent.Palette, intent.Pixels))
            {
                return false;
            }
        }
        else if (!ScreenChannels.IsKnown(intent.Text))
        {
            Reject(session, "screen", "@srv.screen.unknown_channel");
            return false;
        }

        return PaceAccepted(session, "screen");
    }

    /// <summary>The shared 2 s pace of everything on the board; refused with the furnishing family's line.</summary>
    private bool PaceAccepted(PlayerSession session, string category)
    {
        if (_uptime < session.Throttles.NextPosterAt)
        {
            Reject(session, category, "@srv.furnish.too_fast");
            return false;
        }

        return true;
    }

    /// <summary>The board a placement or an edit names: the world's (empty frame) or the own parked ship's. Refuses with a
    /// line for any other ship.</summary>
    private bool TryBoardTarget(PlayerSession session, string? frame, string category, out BoardTarget target)
    {
        if (string.IsNullOrEmpty(frame))
        {
            var world = _worlds.Active;
            target = new BoardTarget(world, world.Posters.World, string.Empty, world.LocationId, null);
            return true;
        }

        if (OwnShipPosterFrame(session, frame) is { } ship)
        {
            target = new BoardTarget(ship.World, ship.Board, ship.StructureId, ship.StoreId, ship.Rec);
            return true;
        }

        Reject(session, category, "@srv.furnish.not_your_ship");
        target = default;
        return false;
    }

    /// <summary>The intent's anchor in the board's cells: canonical around a world's wrap, as sent on a ship.</summary>
    private static Vector3i BoardAnchor(BoardTarget target, PlacePosterIntent intent)
    {
        var anchor = new Vector3i(intent.X, intent.Y, intent.Z);
        return target.OnShip ? anchor : WorldConstants.CanonicalBlock(anchor, target.Board.Circumference);
    }

    /// <summary>A board cell as a world cell (for the reach check).</summary>
    private Vector3i BoardCellToWorld(BoardTarget target, Vector3i cell) => target.Rec is { } rec ? ShipCellToWorld(rec, cell) : cell;

    /// <summary>The (backing, front) cells a new screen or item frame takes.</summary>
    private static List<(Vector3i Backing, Vector3i Front)> FurnishingCellsOf(PosterBoard board, int kind, Vector3i anchor, PlacePosterIntent intent)
        => PosterKinds.TakesOneCell(kind, intent.Face)
            ? SignCellsOf(board, anchor, intent.Face)
            : PosterCellsOf(board, anchor, intent.Face, intent.W, intent.H);

    /// <summary>Why a screen or an item frame may not take these cells, or null: reach, the wall (solid full cubes, no
    /// doors), the space in front, the other things on the board, the protection a paintbrush meets (world only — aboard,
    /// only the owner reaches the board at all).</summary>
    private string? FurnishingCellsRefusal(PlayerSession session, BoardTarget target, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        var p = session.State;
        if (!cells.Exists(c => WithinReach(p, BoardCellToWorld(target, c.Backing))))
        {
            return "@srv.furnish.out_of_reach";
        }

        bool wall = target.Rec is { } rec
            ? cells.TrueForAll(c => IsShipPosterWall(rec, c.Backing))
            : cells.TrueForAll(c => IsPosterWall(_world, c.Backing, load: true) && !DoorFillsCell(c.Backing));
        if (!wall)
        {
            return "@srv.furnish.no_wall";
        }

        bool open = target.Rec is { } ship
            ? cells.TrueForAll(c => IsShipPosterFrontOpen(ship, c.Front))
            : cells.TrueForAll(c => IsPosterFrontOpen(_world, c.Front, load: true) && !DoorFillsCell(c.Front));
        if (!open)
        {
            return "@srv.furnish.blocked";
        }

        if (PosterFaceTaken(target.Board, cells, face) || (cells.Count == 1 && SignFrontTaken(target.Board, cells[0].Front)))
        {
            return "@srv.furnish.occupied";
        }

        bool shielded = !target.OnShip
            && cells.Exists(c => IsFactoryProtected(c.Backing, p.PlayerId, p.IsAdmin) || IsBaseProtected(c.Backing, p.PlayerId, p.IsAdmin));
        return shielded ? "@srv.furnish.protected" : null;
    }

    /// <summary>The cap a screen or an item frame meets, or null: a photo counts with the pictures (the poster caps), a
    /// channel screen and an item frame with each other. <paramref name="exceptId"/> leaves one entry out of the count (a
    /// screen whose content changes from the one family to the other).</summary>
    private static string? FurnishingCapRefusal(BoardTarget target, bool picture, int exceptId)
    {
        int count = target.Board.ById.Values.Count(p => p.Id != exceptId
            && (picture ? PosterKinds.CarriesPlayerPicture(p.Kind, p.Text) : IsFurnishing(p)));
        if (picture)
        {
            return count >= (target.OnShip ? MaxPostersPerShip : MaxPostersPerWorld) ? "@srv.furnish.picture_cap" : null;
        }

        return count >= (target.OnShip ? MaxFurnishingsPerShip : MaxFurnishingsPerWorld) ? "@srv.furnish.cap" : null;
    }

    /// <summary>A new screen row: a photo's lower-cased pixels, or a channel with no picture.</summary>
    private StoredPoster NewScreen(PlayerSession session, BoardTarget target, Vector3i anchor, PlacePosterIntent intent)
    {
        bool photo = string.IsNullOrEmpty(intent.Text);
        return new StoredPoster
        {
            Scope = target.Scope,
            Id = target.Board.NextId++,
            X = anchor.X,
            Y = anchor.Y,
            Z = anchor.Z,
            Face = intent.Face,
            W = intent.W,
            H = intent.H,
            Palette = photo ? intent.Palette.ToLowerInvariant() : string.Empty,
            Pixels = photo ? intent.Pixels.ToLowerInvariant() : string.Empty,
            Kind = PosterKinds.Screen,
            Text = photo ? string.Empty : intent.Text,
            Dir = SignFormat.IsStanding(intent.Face) ? intent.Dir : 0,
            Style = intent.Style,
            OwnerId = session.State.PlayerId,
            OwnerName = session.State.Name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
    }

    // ------------------------------------------------------------------------------------------------------
    // Changing what a hung screen shows
    // ------------------------------------------------------------------------------------------------------

    /// <summary>The screen a placement lands exactly on (same anchor, face and size): the dialog of a hung screen sends its
    /// new photo as a placement, since the edit intent carries no picture.</summary>
    private static StoredPoster? FindScreenAt(PosterBoard board, Vector3i anchor, PlacePosterIntent intent)
        => board.ById.Values.FirstOrDefault(p => p.Kind == PosterKinds.Screen && p.X == anchor.X && p.Y == anchor.Y
            && p.Z == anchor.Z && p.Face == intent.Face && p.W == intent.W && p.H == intent.H);

    /// <summary>A hung screen gets a new photo or channel from a placement on it: no item moves, its look stays.</summary>
    private void RetuneScreen(PlayerSession session, BoardTarget target, StoredPoster screen, PlacePosterIntent intent)
    {
        if (!MayChangeFurnishing(session, target, screen, "screen"))
        {
            return;
        }

        bool photo = string.IsNullOrEmpty(intent.Text);
        if (PosterKinds.CarriesPlayerPicture(screen.Kind, screen.Text) != photo
            && FurnishingCapRefusal(target, photo, screen.Id) is { } cap)
        {
            Reject(session, "screen", cap);
            return;
        }

        screen.Text = photo ? string.Empty : intent.Text;
        screen.Palette = photo ? intent.Palette.ToLowerInvariant() : string.Empty;
        screen.Pixels = photo ? intent.Pixels.ToLowerInvariant() : string.Empty;
        SaveChangedFurnishing(session, target, screen);
    }

    /// <summary>An edit intent that names a screen or an item frame (on the world's board or the own parked ship's) is
    /// handled here; false for anything else, which the sign edit takes.</summary>
    private bool TryEditFurnishing(PlayerSession session, EditSignIntent intent)
    {
        BoardTarget target;
        if (string.IsNullOrEmpty(intent.Frame))
        {
            var world = _worlds.Active;
            target = new BoardTarget(world, world.Posters.World, string.Empty, world.LocationId, null);
        }
        else if (OwnShipPosterFrame(session, intent.Frame) is { } ship)
        {
            target = new BoardTarget(ship.World, ship.Board, ship.StructureId, ship.StoreId, ship.Rec);
        }
        else
        {
            return false;
        }

        if (!target.Board.ById.TryGetValue(intent.Id, out var row) || row.Kind is not (PosterKinds.Screen or PosterKinds.ItemFrame))
        {
            return false;
        }

        if (row.Kind == PosterKinds.ItemFrame)
        {
            EditItemFrame(session, target, row, intent.Text); // GameServerItemFrames.cs
        }
        else
        {
            SwitchChannel(session, target, row, intent.Text);
        }

        return true;
    }

    /// <summary>The owner or an admin switches a screen to a channel (from a photo too — that needs room under the shared
    /// cap). An empty or unknown channel is refused: a photo comes through the placement.</summary>
    private void SwitchChannel(PlayerSession session, BoardTarget target, StoredPoster screen, string? channel)
    {
        if (!ScreenChannels.IsKnown(channel))
        {
            Reject(session, "screen", "@srv.screen.unknown_channel");
            return;
        }

        if (!MayChangeFurnishing(session, target, screen, "screen") || screen.Text == channel)
        {
            return;
        }

        if (string.IsNullOrEmpty(screen.Text) && FurnishingCapRefusal(target, picture: false, screen.Id) is { } cap)
        {
            Reject(session, "screen", cap);
            return;
        }

        screen.Text = channel;
        screen.Palette = string.Empty;
        screen.Pixels = string.Empty;
        SaveChangedFurnishing(session, target, screen);
    }

    /// <summary>Who may change a screen or an item frame: its owner, a world admin or the fleet admin, in reach and at the
    /// shared pace. Refuses with a line otherwise.</summary>
    private bool MayChangeFurnishing(PlayerSession session, BoardTarget target, StoredPoster row, string category)
    {
        var p = session.State;
        if (row.OwnerId != p.PlayerId && !p.IsAdmin && !session.IsFleetAdmin)
        {
            Reject(session, category, "@srv.furnish.not_yours");
            return false;
        }

        if (!PosterCellsOf(target.Board, row).Exists(c => WithinReach(p, BoardCellToWorld(target, c.Backing))))
        {
            Reject(session, category, "@srv.furnish.out_of_reach");
            return false;
        }

        return PaceAccepted(session, category);
    }

    /// <summary>Stores a changed screen or item frame and sends it again under its id to everyone who sees its frame.</summary>
    private void SaveChangedFurnishing(PlayerSession session, BoardTarget target, StoredPoster row)
    {
        _repo.SavePoster(row);
        session.Throttles.NextPosterAt = _uptime + PosterPlaceCooldownSeconds;
        SendPosterDelta(target.World, target.Frame, target.Board, new PosterAdded { Frame = target.Frame, Poster = ToNetPoster(row) });
    }
}
