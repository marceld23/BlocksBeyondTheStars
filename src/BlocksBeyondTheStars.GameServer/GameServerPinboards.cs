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

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Pinboards (#4585): the poster board's fifth kind (<see cref="PosterKinds.Pinboard"/>), a cork board 3 × 2 on a wall with
/// notes the players write themselves and strings between them. Everything a poster has is shared — the board and its cell
/// index, support loss, the paged lists, table <c>poster</c>, the ship frames — and the content is the entry's text
/// (<see cref="PinboardFormat"/>). What is its own:
/// <list type="bullet">
/// <item><b>Many hands.</b> Whoever may put up a sign at that spot may change the board, not only its owner: the sign rule,
/// reach and build protection decide (aboard a ship, only its owner, as for signs). Everybody reads it.</item>
/// <item><b>One change at a time.</b> An <see cref="EditPinboardIntent"/> is one operation, applied to the server's own
/// state (<see cref="Pinboard"/>), so two players at one board lose nothing.</item>
/// <item><b>Texts</b> go through the signs' screen, at the pace everything on the board shares; <c>/reportsign</c> and
/// <c>/signwipe</c> mean pinboards too.</item>
/// <item><b>Caps</b> of their own.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Pinboards one world holds at most.</summary>
    internal const int MaxPinboardsPerWorld = 24;

    /// <summary>Pinboards one ship holds at most.</summary>
    internal const int MaxPinboardsPerShip = 6;

    /// <summary>The item a pinboard is made from and turns back into.</summary>
    internal const string PinboardItem = "pinboard";

    private const string PinboardCategory = "pinboard";

    /// <summary>A pinboard row as it may be loaded: its shape, and a content <see cref="PinboardFormat"/> would have written.</summary>
    private static bool IsWellFormedPinboard(StoredPoster row)
        => PinboardFormat.IsShape(row.Face, row.W, row.H) && PinboardFormat.TryParse(row.Text, out _);

    // ------------------------------------------------------------------------------------------------------
    // Hanging one
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A new, empty pinboard in the world or aboard the own parked ship (a <see cref="PlacePosterIntent"/> of kind 4;
    /// a text in it is ignored — notes come one by one, through the screen).</summary>
    private void HandlePlacePinboard(PlayerSession session, PlacePosterIntent intent)
    {
        if (!PinboardFormat.IsShape(intent.Face, intent.W, intent.H))
        {
            return; // a client of ours never sends it
        }

        if (!PinboardRuleAccepted(session) || !PaceAccepted(session, PinboardCategory)
            || !TryBoardTarget(session, intent.Frame, PinboardCategory, out var target))
        {
            return;
        }

        var anchor = BoardAnchor(target, intent);
        var cells = FurnishingCellsOf(target.Board, PosterKinds.Pinboard, anchor, intent);
        if (PinboardPlaceRefusal(session, target, cells, intent.Face) is { } refusal)
        {
            Reject(session, PinboardCategory, refusal);
            return;
        }

        if (TryTakeBoardItem(session, PosterKinds.Pinboard, style: 0))
        {
            CommitSign(session, target.World, target.Frame, target.Board, NewPinboard(session, target, anchor, intent.Face));
        }
    }

    /// <summary>The sign rule, in the pinboard's words.</summary>
    private bool PinboardRuleAccepted(PlayerSession session)
    {
        if (MayPutUpSigns(session))
        {
            return true;
        }

        Reject(session, PinboardCategory, EffectiveSignPolicy == SignPolicy.Admins ? "@srv.pinboard.admins_only" : "@srv.pinboard.off");
        return false;
    }

    private string? PinboardPlaceRefusal(PlayerSession session, BoardTarget target, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        if (FurnishingCellsRefusal(session, target, cells, face) is { } refusal)
        {
            return refusal == "@srv.furnish.no_wall" ? "@srv.pinboard.no_wall" : refusal;
        }

        int cap = target.OnShip ? MaxPinboardsPerShip : MaxPinboardsPerWorld;
        return CountOfKind(target.Board, PosterKinds.Pinboard) >= cap ? "@srv.pinboard.cap" : null;
    }

    private static StoredPoster NewPinboard(PlayerSession session, BoardTarget target, Vector3i anchor, int face)
        => new()
        {
            Scope = target.Scope,
            Id = target.Board.NextId++,
            X = anchor.X,
            Y = anchor.Y,
            Z = anchor.Z,
            Face = face,
            W = PinboardFormat.Width,
            H = PinboardFormat.Height,
            Kind = PosterKinds.Pinboard,
            OwnerId = session.State.PlayerId,
            OwnerName = session.State.Name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };

    // ------------------------------------------------------------------------------------------------------
    // Changing it
    // ------------------------------------------------------------------------------------------------------

    /// <summary>One change to a pinboard (<see cref="PinboardOps"/>): the rule, the board, who may, the pace, then the change
    /// itself on the server's own state. The changed board goes out under its id to everyone who sees its frame.</summary>
    private void HandleEditPinboard(PlayerSession session, EditPinboardIntent intent)
    {
        if (!PinboardRuleAccepted(session) || !TryBoardTarget(session, intent.Frame, PinboardCategory, out var target))
        {
            return;
        }

        if (!target.Board.ById.TryGetValue(intent.Id, out var row) || row.Kind != PosterKinds.Pinboard
            || !PinboardFormat.TryParse(row.Text, out var board))
        {
            Reject(session, PinboardCategory, "@srv.pinboard.gone");
            return;
        }

        if (PinboardEditRefusal(session, target, row) is { } refusal)
        {
            Reject(session, PinboardCategory, refusal);
            return;
        }

        if (!PaceAccepted(session, PinboardCategory) || ApplyPinboardOp(session, board, intent) is not { } result)
        {
            return; // too fast, or a text the screen refused: the player was told
        }

        if (result == PinboardResult.Changed)
        {
            row.Text = PinboardFormat.Write(board);
            SaveChangedFurnishing(session, target, row);
        }
        else if (PinboardResultKey(result) is { } key)
        {
            Reject(session, PinboardCategory, key);
        }
    }

    /// <summary>Why this player may not change the board, or null: the reach and the build protection a new sign there would
    /// meet. The board aboard a ship is only reached by the ship's owner (<see cref="TryBoardTarget"/>).</summary>
    private string? PinboardEditRefusal(PlayerSession session, BoardTarget target, StoredPoster row)
    {
        var p = session.State;
        var cells = PosterCellsOf(target.Board, row);
        if (!cells.Exists(c => WithinReach(p, BoardCellToWorld(target, c.Backing))))
        {
            return "@srv.furnish.out_of_reach";
        }

        bool shielded = !target.OnShip
            && cells.Exists(c => IsFactoryProtected(c.Backing, p.PlayerId, p.IsAdmin) || IsBaseProtected(c.Backing, p.PlayerId, p.IsAdmin));
        return shielded ? "@srv.pinboard.protected" : null;
    }

    /// <summary>Applies the operation; null when a text was refused by the screen (the line is sent).</summary>
    private PinboardResult? ApplyPinboardOp(PlayerSession session, Pinboard board, EditPinboardIntent intent)
    {
        string text = string.Empty;
        if (intent.Op is PinboardOps.Add or PinboardOps.Write)
        {
            if (ScreenBoardText(session, intent.Text, PinboardCategory, "@srv.pinboard.empty", "@srv.pinboard.text_refused") is not { } screened)
            {
                return null;
            }

            text = screened;
        }

        string author = PinboardFormat.NormalizeAuthor(session.State.Name);
        return intent.Op switch
        {
            PinboardOps.Add => board.Add(intent.Column, intent.Row, intent.Colour, text, author),
            PinboardOps.Write => board.Write(intent.Note, intent.Colour, text, author),
            PinboardOps.Move => board.Move(intent.Note, intent.Column, intent.Row),
            PinboardOps.Remove => board.Remove(intent.Note),
            PinboardOps.Connect => board.Connect(intent.Note, intent.Other),
            PinboardOps.Disconnect => board.Disconnect(intent.Note, intent.Other),
            _ => PinboardResult.Invalid,
        };
    }

    /// <summary>The line for a change that did not happen; none for "already so" and for what no client of ours sends.</summary>
    private static string? PinboardResultKey(PinboardResult result) => result switch
    {
        PinboardResult.NoteGone => "@srv.pinboard.note_gone",
        PinboardResult.Full => "@srv.pinboard.full",
        PinboardResult.StringsFull => "@srv.pinboard.strings_full",
        _ => null,
    };

    // ------------------------------------------------------------------------------------------------------
    // Moderation and test seams
    // ------------------------------------------------------------------------------------------------------

    /// <summary>What a pinboard says, for a report: every note with whoever wrote it (often not the board's owner).</summary>
    private static string PinboardWords(StoredPoster row)
        => PinboardFormat.TryParse(row.Text, out var board)
            ? "Pinboard — " + string.Join(" | ", board.Notes.Select(n => n.Author + ": " + n.Text))
            : "Pinboard";

    /// <summary>Test seam: runs a pinboard edit for a player, skipping the network.</summary>
    internal void EditPinboardForTest(PlayerSession session, EditPinboardIntent intent)
    {
        Serve(session);
        HandleEditPinboard(session, intent);
    }
}
