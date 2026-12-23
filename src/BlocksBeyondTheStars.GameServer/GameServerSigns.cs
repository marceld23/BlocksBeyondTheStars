// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Moderation;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Wooden signs with text (#4249). A sign is the poster board's second kind (<see cref="PosterKinds.Sign"/>): it hangs on a
/// wall face like a 1 × 1 poster or stands on top of a block on a post (<see cref="SignFormat"/>), takes the one cell in
/// front of its block, and shares everything a poster has — the board and its cell index (so support loss, a block built
/// into its cell and a ship's edits take it down for free), the paged lists, the rows of table <c>poster</c>, the ship
/// frames. What is its own: the item (<see cref="SignItem"/>), the rule (<see cref="SignPolicy"/>: Auto is Everyone,
/// also on hosted worlds), the caps, and the text — screened like every line a player writes
/// (<see cref="ScreenSignText"/>), changeable later by its owner or an admin (<see cref="EditSignIntent"/>), and
/// reportable (<c>/reportsign</c>) and removable (<c>/signwipe</c>) like a poster.
/// <para>#4258: a holo sign is the same sign in another look — <see cref="StoredPoster.Style"/> 1..5, a glow colour
/// (<see cref="SignStyles"/>) — made from its own item (<see cref="HoloSignItem"/>). Caps, the rule, the screen, the report
/// and the wipe count both looks together; an edit may change a holo sign's colour but never turns wood into holo or back.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Signs one world holds at most — a few dozen bytes each, so far more than pictures.</summary>
    internal const int MaxSignsPerWorld = 200;

    /// <summary>Signs one ship holds at most.</summary>
    internal const int MaxSignsPerShip = 32;

    /// <summary>The item a sign is made from and turns back into.</summary>
    internal const string SignItem = "sign";

    /// <summary>#4258: the item a holo sign (a sign of a holo <see cref="SignStyles"/> colour) is made from and turns back
    /// into. Which of the two a sign takes and gives back is <see cref="ItemOf(int, int)"/>.</summary>
    internal const string HoloSignItem = "holo_sign";

    // ------------------------------------------------------------------------------------------------------
    // The world rule
    // ------------------------------------------------------------------------------------------------------

    /// <summary>The rule as it applies: Auto is Everyone everywhere — a sign's text is screened like chat, a photo is not.</summary>
    private SignPolicy EffectiveSignPolicy => Rules.Signs == SignPolicy.Auto ? SignPolicy.Everyone : Rules.Signs;

    /// <summary>Whether this player may put up signs and write on them right now (what <c>ServerRules.SignsAllowed</c> tells
    /// the client).</summary>
    private bool MayPutUpSigns(PlayerSession session) => EffectiveSignPolicy switch
    {
        SignPolicy.Everyone => true,
        SignPolicy.Admins => session.State.IsAdmin || session.IsFleetAdmin,
        _ => false,
    };

    private string SignRuleRefusal => EffectiveSignPolicy == SignPolicy.Admins ? "@srv.sign.admins_only" : "@srv.sign.off";

    /// <summary>The world admin's live edit of the rule (from <see cref="SetWorldRulesIntent.Signs"/>); empty or an unknown
    /// name leaves it.</summary>
    private void ApplySignRule(SetWorldRulesIntent intent)
    {
        if (!string.IsNullOrEmpty(intent.Signs)
            && Enum.TryParse<SignPolicy>(intent.Signs, ignoreCase: true, out var policy)
            && Enum.IsDefined(typeof(SignPolicy), policy)) // the non-generic form: this project also builds for netstandard2.1
        {
            Rules.Signs = policy;
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // Shape and text
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A sign row as it may be loaded: a face a sign goes on, a direction when it stands, a normalised text.</summary>
    private static bool IsWellFormedSign(int face, int dir, string? text)
        => SignFormat.IsSignFace(face)
           && (!SignFormat.IsStanding(face) || PosterFormat.IsWallFace(dir))
           && !string.IsNullOrEmpty(text)
           && SignFormat.Normalize(text) == text;

    /// <summary>The text a sign gets, or null when refused: normalised (<see cref="SignFormat.Normalize"/>), not empty, and
    /// through the chat screen of this world. A blocked line is refused; a masked one is stored masked — except on a world
    /// with safe chat (family worlds, the strictest level), where anything the screen would mask is refused too.</summary>
    private string? ScreenSignText(PlayerSession session, string? raw)
        => ScreenBoardText(session, raw, "sign", "@srv.sign.empty", "@srv.sign.text_refused");

    /// <summary>The same screen for anything a player writes on the board (a sign, a pinboard's note #4585), refused with the
    /// caller's own lines.</summary>
    private string? ScreenBoardText(PlayerSession session, string? raw, string category, string emptyKey, string refusedKey)
    {
        string text = SignFormat.Normalize(raw);
        if (text.Length == 0)
        {
            Reject(session, category, emptyKey);
            return null;
        }

        var mode = EffectiveChatMode;
        if (mode == ChatMode.Open)
        {
            return text;
        }

        var result = ChatContentScreen.Screen(text, mode);
        if (result.Verdict == ChatVerdict.Block || (result.Verdict == ChatVerdict.Mask && mode == ChatMode.Safe))
        {
            _log.Info($"Sign filter: refused a {category} text from '{session.State.Name ?? "?"}' " +
                      $"({(result.Pii ? "personal data: " : "term: ")}{result.MatchedTerm}).");
            Reject(session, category, refusedKey);
            return null;
        }

        if (result.Verdict != ChatVerdict.Mask)
        {
            return text;
        }

        if (!session.Chat.ChatMaskNoticeSent)
        {
            session.Chat.ChatMaskNoticeSent = true;
            Send(session, new ServerMessage { Text = "@srv.chat.masked" });
        }

        return SignFormat.Normalize(result.Text);
    }

    // ------------------------------------------------------------------------------------------------------
    // Putting one up
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A sign in the world or aboard the own parked ship (a <see cref="PlacePosterIntent"/> of kind 1).</summary>
    private void HandlePlaceSign(PlayerSession session, PlacePosterIntent intent)
    {
        if (!SignIntakeAccepted(session, intent) || ScreenSignText(session, intent.Text) is not { } text)
        {
            return;
        }

        if (!string.IsNullOrEmpty(intent.Frame))
        {
            HandlePlaceShipSign(session, intent, text);
            return;
        }

        var world = _worlds.Active;
        var board = world.Posters.World;
        var anchor = WorldConstants.CanonicalBlock(new Vector3i(intent.X, intent.Y, intent.Z), board.Circumference);
        var cells = SignCellsOf(board, anchor, intent.Face);
        if (WorldSignRefusal(session, board, cells, intent.Face) is { } refusal)
        {
            Reject(session, "sign", refusal);
            return;
        }

        if (TryTakeBoardItem(session, PosterKinds.Sign, SignStyles.Normalize(intent.Style)))
        {
            CommitSign(session, world, string.Empty, board, NewSign(session, board, world.LocationId, anchor, intent, text));
        }
    }

    /// <summary>The checks every sign starts with: the rule, the shape (a malformed one is dropped without a word — a client
    /// of ours never sends it), the pace (shared with posters).</summary>
    private bool SignIntakeAccepted(PlayerSession session, PlacePosterIntent intent)
    {
        if (!MayPutUpSigns(session))
        {
            Reject(session, "sign", SignRuleRefusal);
            return false;
        }

        if (!SignFormat.IsSignFace(intent.Face) || (SignFormat.IsStanding(intent.Face) && !PosterFormat.IsWallFace(intent.Dir)))
        {
            return false;
        }

        if (_uptime < session.Throttles.NextPosterAt)
        {
            Reject(session, "sign", "@srv.sign.too_fast");
            return false;
        }

        return true;
    }

    /// <summary>Why a sign may not go on these world cells, or null: reach, the block that carries it, its cell, the other
    /// things on the board, protection, the cap.</summary>
    private string? WorldSignRefusal(PlayerSession session, PosterBoard board, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        var p = session.State;
        var (backing, front) = cells[0];
        if (!WithinReach(p, backing))
        {
            return "@srv.sign.out_of_reach";
        }

        if (!IsPosterWall(_world, backing, load: true) || DoorFillsCell(backing))
        {
            return "@srv.sign.no_wall";
        }

        if (!IsPosterFrontOpen(_world, front, load: true) || DoorFillsCell(front))
        {
            return "@srv.sign.blocked";
        }

        if (PosterFaceTaken(board, cells, face) || SignFrontTaken(board, front))
        {
            return "@srv.sign.occupied";
        }

        if (IsFactoryProtected(backing, p.PlayerId, p.IsAdmin) || IsBaseProtected(backing, p.PlayerId, p.IsAdmin))
        {
            return "@srv.sign.protected";
        }

        return CountOfKind(board, PosterKinds.Sign) >= MaxSignsPerWorld ? "@srv.sign.cap" : null;
    }

    /// <summary>A sign aboard the own parked ship.</summary>
    private void HandlePlaceShipSign(PlayerSession session, PlacePosterIntent intent, string text)
    {
        if (OwnShipPosterFrame(session, intent.Frame) is not { } frame)
        {
            Reject(session, "sign", "@srv.sign.not_your_ship");
            return;
        }

        var anchor = new Vector3i(intent.X, intent.Y, intent.Z);
        var cells = SignCellsOf(frame.Board, anchor, intent.Face);
        if (ShipSignRefusal(session, frame, cells, intent.Face) is { } refusal)
        {
            Reject(session, "sign", refusal);
            return;
        }

        if (TryTakeBoardItem(session, PosterKinds.Sign, SignStyles.Normalize(intent.Style)))
        {
            CommitSign(session, frame.World, frame.StructureId, frame.Board, NewSign(session, frame.Board, frame.StoreId, anchor, intent, text));
        }
    }

    private string? ShipSignRefusal(PlayerSession session, ShipPosterFrame frame, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        var (backing, front) = cells[0];
        if (!WithinReach(session.State, ShipCellToWorld(frame.Rec, backing)))
        {
            return "@srv.sign.out_of_reach";
        }

        if (!IsShipPosterWall(frame.Rec, backing))
        {
            return "@srv.sign.no_wall";
        }

        if (!IsShipPosterFrontOpen(frame.Rec, front))
        {
            return "@srv.sign.blocked";
        }

        if (PosterFaceTaken(frame.Board, cells, face) || SignFrontTaken(frame.Board, front))
        {
            return "@srv.sign.occupied";
        }

        return CountOfKind(frame.Board, PosterKinds.Sign) >= MaxSignsPerShip ? "@srv.sign.cap" : null;
    }

    /// <summary>Whether another sign already takes this cell (a hung one in front of a wall and a standing one on the floor
    /// below would share it) — or anything else that takes one cell: an item frame, a standing screen (#4337/#4338).</summary>
    private static bool SignFrontTaken(PosterBoard board, Vector3i front)
    {
        if (!board.ByCell.TryGetValue(front, out var ids))
        {
            return false;
        }

        foreach (int id in ids)
        {
            if (board.ById.TryGetValue(id, out var other) && PosterKinds.TakesOneCell(other.Kind, other.Face)
                && PosterCellsOf(board, other)[0].Front == front)
            {
                return true;
            }
        }

        return false;
    }

    private StoredPoster NewSign(PlayerSession session, PosterBoard board, string scope, Vector3i anchor, PlacePosterIntent intent, string text)
        => new()
        {
            Scope = scope,
            Id = board.NextId++,
            X = anchor.X,
            Y = anchor.Y,
            Z = anchor.Z,
            Face = intent.Face,
            W = 1,
            H = 1,
            Kind = PosterKinds.Sign,
            Text = text,
            Dir = SignFormat.IsStanding(intent.Face) ? intent.Dir : 0,
            Style = SignStyles.Normalize(intent.Style),
            OwnerId = session.State.PlayerId,
            OwnerName = session.State.Name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };

    /// <summary>Stores a new sign, puts it on the board and tells everyone who sees its frame.</summary>
    private void CommitSign(PlayerSession session, LoadedWorld world, string frame, PosterBoard board, StoredPoster sign)
    {
        _repo.SavePoster(sign);
        AddToBoard(board, sign);
        session.Throttles.NextPosterAt = _uptime + PosterPlaceCooldownSeconds;
        SendInventoryIfCharged(session);
        SendPosterDelta(world, frame, board, new PosterAdded { Frame = frame, Poster = ToNetPoster(sign) });
    }

    // ------------------------------------------------------------------------------------------------------
    // Writing on it later
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A sign's new text: its owner or an admin, in reach, while the rule lets them put up signs; screened like a
    /// new one. Aboard a ship only the owner's own ship. A holo sign's colour may change with it, or alone (#4258,
    /// <see cref="EditedSignStyle"/>).</summary>
    private void HandleEditSign(PlayerSession session, EditSignIntent intent)
    {
        if (TryEditFurnishing(session, intent))
        {
            return; // #4337/#4338: the same intent switches a screen's channel or puts an item into a frame
        }

        if (!MayPutUpSigns(session))
        {
            Reject(session, "sign", SignRuleRefusal);
            return;
        }

        if (!TryFindEditableSign(session, intent, out var world, out var board, out var sign, out Func<Vector3i, Vector3i> toWorld))
        {
            return;
        }

        var p = session.State;
        if (!WithinReach(p, toWorld(PosterCellsOf(board, sign)[0].Backing)))
        {
            Reject(session, "sign", "@srv.sign.out_of_reach");
            return;
        }

        if (sign.OwnerId != p.PlayerId && !p.IsAdmin && !session.IsFleetAdmin)
        {
            Reject(session, "sign", "@srv.sign.not_yours");
            return;
        }

        if (_uptime < session.Throttles.NextPosterAt)
        {
            Reject(session, "sign", "@srv.sign.too_fast");
            return;
        }

        if (ScreenSignText(session, intent.Text) is not { } text)
        {
            return;
        }

        int style = EditedSignStyle(sign.Style, intent.Style);
        if (text == sign.Text && style == sign.Style)
        {
            return;
        }

        sign.Text = text;
        sign.Style = style;
        _repo.SavePoster(sign);
        session.Throttles.NextPosterAt = _uptime + PosterPlaceCooldownSeconds;
        string frame = intent.Frame ?? string.Empty;
        SendPosterDelta(world, frame, board, new PosterAdded { Frame = frame, Poster = ToNetPoster(sign) });
    }

    /// <summary>#4258: the look a sign has after an edit asking for <paramref name="requested"/>: a holo sign takes another
    /// holo colour; anything else — wood asked to glow, holo asked to turn wooden (also the 0 of a client from before holo
    /// signs), an unknown number — keeps <paramref name="current"/>, so the item it gives back never changes.</summary>
    internal static int EditedSignStyle(int current, int requested)
        => SignStyles.IsHolo(current) && SignStyles.IsHolo(requested) ? requested : current;

    /// <summary>The sign an edit names: on the world's board, or on the own parked ship's (with the map from its cells to
    /// world cells for the reach check). Refuses with a line when it is not there.</summary>
    private bool TryFindEditableSign(PlayerSession session, EditSignIntent intent, out LoadedWorld world, out PosterBoard board,
        out StoredPoster sign, out Func<Vector3i, Vector3i> toWorld)
    {
        world = _worlds.Active;
        board = world.Posters.World;
        toWorld = static c => c;
        if (!string.IsNullOrEmpty(intent.Frame))
        {
            if (OwnShipPosterFrame(session, intent.Frame) is not { } frame)
            {
                Reject(session, "sign", "@srv.sign.not_your_ship");
                sign = null!;
                return false;
            }

            world = frame.World;
            board = frame.Board;
            var rec = frame.Rec;
            toWorld = c => ShipCellToWorld(rec, c);
        }

        if (!board.ById.TryGetValue(intent.Id, out var found) || found.Kind != PosterKinds.Sign)
        {
            Reject(session, "sign", "@srv.sign.gone");
            sign = null!;
            return false;
        }

        sign = found;
        return true;
    }

    // ------------------------------------------------------------------------------------------------------
    // Moderation: /reportsign and /signwipe
    // ------------------------------------------------------------------------------------------------------

    /// <summary><c>/reportsign</c>: the nearest sign or pinboard (#4585) within <see cref="PosterReportRange"/> goes to the server log, the
    /// operator notification, the world's admin reports and, on hosted worlds, the maintainers' inbox — with its text.</summary>
    private void HandleSignReport(PlayerSession session)
    {
        if (NearestPoster(session, PosterKinds.Sign) is not { } hit)
        {
            Send(session, new ServerMessage { Text = "@srv.sign.report_none" });
            return;
        }

        var p = session.State;
        var sign = hit.Poster;
        string words = sign.Kind == PosterKinds.Pinboard ? PinboardWords(sign) : sign.Text; // #4585: every note and its author
        _log.Warn($"SIGN REPORT: '{p.Name}' ({p.PlayerId}) reported sign #{sign.Id} of '{sign.Scope}' put up by " +
                  $"'{sign.OwnerName}' ({sign.OwnerId}) at {hit.At.X},{hit.At.Y},{hit.At.Z}: \"{words}\".");
        ForwardContentReport("sign", session, hit.OnShip ? 0 : sign.Id, sign.OwnerId, sign.OwnerName,
            _worlds.Active.LocationId, hit.At.X, hit.At.Y, hit.At.Z, detail: "Text: \"" + words + "\"");
        Send(session, new ServerMessage { Text = "@srv.sign.report_sent" });
    }

    /// <summary>Admin command <c>/signwipe &lt;Player|#id|all&gt;</c> — <see cref="WipeBoardKind"/> for signs.</summary>
    private void AdminSignWipe(PlayerSession session, string? arg) => WipeBoardKind(session, arg, PosterKinds.Sign);

    // ------------------------------------------------------------------------------------------------------
    // Test seams
    // ------------------------------------------------------------------------------------------------------

    /// <summary>Test seam: runs an edit for a player, skipping the network.</summary>
    internal void EditSignForTest(PlayerSession session, EditSignIntent intent)
    {
        Serve(session);
        HandleEditSign(session, intent);
    }

    /// <summary>Test seam: what <c>ServerRules.SignsAllowed</c> says for this player.</summary>
    internal bool MayPutUpSignsForTest(PlayerSession session) => MayPutUpSigns(session);
}
