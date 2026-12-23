// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Poster moderation (#4144). A poster is a picture a player supplies — the server cannot tell a game photo from anything
/// else, and at poster resolution writing and real pictures are recognisable. So, like paint, shapes and world textures:
/// <list type="bullet">
/// <item><c>/reportposter</c> (any player, travels as chat): the nearest poster within <see cref="PosterReportRange"/>
/// blocks — on a wall of the world or aboard a ship standing here — goes to the server log, the operator notification,
/// the world's admin reports and, on hosted worlds, the maintainers' inbox.</item>
/// <item><c>/posterwipe &lt;Player|#id|all&gt;</c> (admins): takes the matching posters down in the current world and in the
/// ships standing in it, for everyone at once. No item comes back.</item>
/// </list>
/// Signs (#4249) have the same two with their own names, <c>/reportsign</c> and <c>/signwipe</c> (<c>GameServerSigns.cs</c>);
/// each pair touches its own kind only — a pinboard (#4585) counts as a sign.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How far (blocks) <c>/reportposter</c> looks for the poster meant.</summary>
    internal const float PosterReportRange = 6f;

    /// <summary>A poster found for a report: the row, where its picture is (a world cell in front of it) and whether it
    /// hangs aboard a ship.</summary>
    private readonly record struct PosterHit(StoredPoster Poster, Vector3i At, bool OnShip);

    private void HandlePosterReport(PlayerSession session)
    {
        if (NearestPoster(session, PosterKinds.Picture) is not { } hit)
        {
            Send(session, new ServerMessage { Text = "@srv.poster.report_none" });
            return;
        }

        var p = session.State;
        var poster = hit.Poster;
        _log.Warn($"POSTER REPORT: '{p.Name}' ({p.PlayerId}) reported poster #{poster.Id} of '{poster.Scope}' hung by " +
                  $"'{poster.OwnerName}' ({poster.OwnerId}) at {hit.At.X},{hit.At.Y},{hit.At.Z}.");

        // A ship poster's id is only unique within its ship, and "/posterwipe #id" names the world's — so the review hint
        // of a ship poster names no id; its owner's name finds it.
        ForwardContentReport("poster", session, hit.OnShip ? 0 : poster.Id, poster.OwnerId, poster.OwnerName,
            _worlds.Active.LocationId, hit.At.X, hit.At.Y, hit.At.Z);
        Send(session, new ServerMessage { Text = "@srv.poster.report_sent" });
    }

    /// <summary>The poster (or sign) nearest to the player within <see cref="PosterReportRange"/>, measured to the centres
    /// of the cells in front of it — the world's own and those aboard the ships parked here.</summary>
    private PosterHit? NearestPoster(PlayerSession session, int kind)
    {
        var at = session.State.Position;
        var state = _worlds.Active.Posters;
        PosterHit? best = null;
        double bestSq = PosterReportRange * PosterReportRange;

        void Consider(StoredPoster poster, Vector3i front, bool onShip)
        {
            if (!IsOfModerationKind(poster, kind))
            {
                return;
            }

            double d = WrapDistSq(at, new Vector3f(front.X + 0.5f, front.Y + 0.5f, front.Z + 0.5f));
            if (d <= bestSq)
            {
                bestSq = d;
                best = new PosterHit(poster, front, onShip);
            }
        }

        foreach (var poster in state.World.ById.Values)
        {
            foreach (var (_, front) in PosterCellsOf(state.World, poster))
            {
                Consider(poster, front, onShip: false);
            }
        }

        foreach (var frame in state.Ships.Values.Where(f => f.Rec.Placed))
        {
            foreach (var poster in frame.Board.ById.Values)
            {
                foreach (var (_, front) in PosterCellsOf(frame.Board, poster))
                {
                    Consider(poster, ShipCellToWorld(frame.Rec, front), onShip: true);
                }
            }
        }

        return best;
    }

    /// <summary>Admin command <c>/posterwipe &lt;Player|#id|all&gt;</c>: takes down every poster of a player (by name, also
    /// one who is offline, or by player id), one world poster by its id, or all of them — in the current world and in the
    /// ships standing in it. Nothing is returned to anybody.</summary>
    private void AdminPosterWipe(PlayerSession session, string? arg) => WipeBoardKind(session, arg, PosterKinds.Picture);

    /// <summary>The wipe of one kind (<c>/posterwipe</c>, <c>/signwipe</c> #4249): its usage, "none" and "wiped" answers are
    /// <c>@srv.admin.usage_&lt;family&gt;wipe</c>, <c>…&lt;family&gt;_none</c> and <c>…&lt;family&gt;_wiped</c>.</summary>
    private void WipeBoardKind(PlayerSession session, string? arg, int kind)
    {
        string family = kind == PosterKinds.Sign ? "sign" : "poster";
        string target = (arg ?? string.Empty).Trim();
        if (target.Length == 0)
        {
            Reject(session, "admin", "@srv.admin.usage_" + family + "wipe");
            return;
        }

        var byTarget = PosterWipeMatch(target);
        Func<StoredPoster, bool, bool> match = (p, onShip) => IsOfModerationKind(p, kind) && byTarget(p, onShip);
        var world = _worlds.Active;
        int removed = 0;
        foreach (var poster in world.Posters.World.ById.Values.Where(p => match(p, false)).ToList())
        {
            DropWorldPoster(world, poster, spill: false);
            removed++;
        }

        foreach (var frame in world.Posters.Ships.Values.ToList())
        {
            foreach (var poster in frame.Board.ById.Values.Where(p => match(p, true)).ToList())
            {
                RemoveShipPoster(frame, poster);
                removed++;
            }
        }

        if (removed == 0)
        {
            Send(session, new ServerMessage { Text = "@srv.admin." + family + "_none:" + target });
            return;
        }

        Send(session, new ServerMessage { Text = "@srv.admin." + family + "_wiped:" + removed.ToString(CultureInfo.InvariantCulture) });
        CheatLog(session.State, $"wiped {removed} {family}(s) ({target}) in {world.LocationId}");
    }

    /// <summary>Whether a report or a wipe of <paramref name="kind"/> means this thing. "Pictures" are what a player supplied:
    /// posters and screens showing an own photo (#4337) — a screen on a channel and an item frame (#4338) carry no player
    /// content and are neither reported nor wiped as pictures. "Signs" are what players wrote: signs and pinboards (#4585).</summary>
    private static bool IsOfModerationKind(StoredPoster poster, int kind)
        => kind == PosterKinds.Picture
            ? PosterKinds.CarriesPlayerPicture(poster.Kind, poster.Text)
            : poster.Kind == kind || (kind == PosterKinds.Sign && poster.Kind == PosterKinds.Pinboard);

    /// <summary>What a wipe target matches: "all"; "#id" (a world poster — ship ids repeat from ship to ship); otherwise a
    /// player, by the name of someone online, the name the poster was hung under, or a player id.</summary>
    private Func<StoredPoster, bool, bool> PosterWipeMatch(string target)
    {
        if (target.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return (_, _) => true;
        }

        if (target.StartsWith('#') && int.TryParse(target.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
        {
            return (p, onShip) => !onShip && p.Id == id;
        }

        string ownerId = _sessions.Values.FirstOrDefault(s =>
                s.Joined && string.Equals(s.State.Name, target, StringComparison.OrdinalIgnoreCase))
            ?.State.PlayerId ?? target;
        return (p, _) => p.OwnerId == ownerId || string.Equals(p.OwnerName, target, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Test seam: the active world's own posters, by id.</summary>
    internal IReadOnlyList<StoredPoster> WorldPostersForTest() => _worlds.Active.Posters.World.ById.Values.OrderBy(p => p.Id).ToList();

    /// <summary>Test seam: runs a place intent for a player, skipping the network.</summary>
    internal void PlacePosterForTest(PlayerSession session, PlacePosterIntent intent)
    {
        Serve(session);
        HandlePlacePoster(session, intent);
    }

    /// <summary>Test seam: runs a take-down intent for a player, skipping the network.</summary>
    internal void RemovePosterForTest(PlayerSession session, RemovePosterIntent intent)
    {
        Serve(session);
        HandleRemovePoster(session, intent);
    }

    /// <summary>Test seam: what <c>ServerRules.PostersAllowed</c> says for this player.</summary>
    internal bool MayHangPostersForTest(PlayerSession session) => MayHangPosters(session);
}
