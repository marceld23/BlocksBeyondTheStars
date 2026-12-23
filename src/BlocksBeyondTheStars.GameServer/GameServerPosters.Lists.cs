// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Posters on the wire (#4141): a frame's full list goes out in pages (<see cref="PosterList"/>, a poster is up to 24 576
/// pixel characters and the browser's JSON path has no compression), queued per client and sent one page per tick, like
/// the world textures. A frame is the world (empty tag) or a parked ship (its structure id). Single changes travel as
/// <see cref="PosterAdded"/> / <see cref="PosterRemoved"/> — except to a client that still has pages of that frame
/// waiting: its first page resets the frame, so it gets the whole list again instead and loses nothing.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Splits a frame's posters into pages of at most <see cref="PosterPageChars"/> characters of pixels and text (a single
    /// poster always fits one page). Always at least one page; the first carries <c>Reset</c>, the last <c>Final</c>.</summary>
    internal static List<PosterList> BuildPosterPages(string frame, IReadOnlyList<NetPoster> posters)
    {
        var pages = new List<PosterList>();
        var current = new List<NetPoster>();
        int chars = 0;
        foreach (var poster in posters)
        {
            int size = poster.Pixels.Length + poster.Palette.Length + poster.Text.Length; // #4585: a full pinboard is some 1500 characters
            if (current.Count > 0 && chars + size > PosterPageChars)
            {
                pages.Add(new PosterList { Frame = frame, Posters = current.ToArray() });
                current = new List<NetPoster>();
                chars = 0;
            }

            current.Add(poster);
            chars += size;
        }

        pages.Add(new PosterList { Frame = frame, Posters = current.ToArray() });
        pages[0].Reset = true;
        pages[pages.Count - 1].Final = true;
        return pages;
    }

    private static List<PosterList> PosterPagesOf(string frame, GameServer.PosterBoard board)
        => BuildPosterPages(frame, board.ById.Values.OrderBy(p => p.Id).Select(ToNetPoster).ToList());

    /// <summary>Queues a frame's pages for a client, replacing pages of that frame still waiting.</summary>
    private static void QueuePosterPages(PlayerSession session, string frame, List<PosterList> pages)
    {
        session.Throttles.PosterPages.RemoveAll(p => p.Frame == frame);
        session.Throttles.PosterPages.AddRange(pages);
    }

    /// <summary>The active world's own posters for a client that arrived (join, travel, any world reset). Pages of ships
    /// that are not parked on this world are dropped — they belong to the world the client left.</summary>
    private void QueueWorldPosters(PlayerSession session)
    {
        var state = _worlds.Active.Posters;
        session.Throttles.PosterPages.RemoveAll(p => p.Frame.Length > 0 && !state.Ships.Values.Any(f => f.StructureId == p.Frame));
        QueuePosterPages(session, string.Empty, PosterPagesOf(string.Empty, state.World));
    }

    /// <summary>Tick (per world): each client of this world gets its next waiting page.</summary>
    private void StreamPosters()
    {
        string location = _world.LocationId;
        foreach (var session in _sessions.Values)
        {
            var pending = session.Throttles.PosterPages;
            if (pending.Count > 0 && session.Joined && session.CurrentLocationId == location)
            {
                var page = pending[0];
                pending.RemoveAt(0);
                Send(session, page);
            }
        }
    }

    /// <summary>Sends one poster change of a frame to every client on <paramref name="world"/> (which need not be the active
    /// one — support loss runs inside any resident world's block write). A client with pages of that frame still waiting
    /// gets the full list again instead.</summary>
    private void SendPosterDelta(LoadedWorld world, string frame, GameServer.PosterBoard board, object message)
    {
        List<PosterList>? pages = null;
        foreach (var session in _sessions.Values)
        {
            if (!session.Joined || session.CurrentLocationId != world.LocationId)
            {
                continue;
            }

            if (session.Throttles.PosterPages.Exists(p => p.Frame == frame))
            {
                pages ??= PosterPagesOf(frame, board);
                QueuePosterPages(session, frame, pages);
            }
            else
            {
                Send(session, message);
            }
        }
    }

    /// <summary>Test seam: every page of the active world's own poster list, as a client would get it.</summary>
    internal List<PosterList> WorldPosterPagesForTest() => PosterPagesOf(string.Empty, _worlds.Active.Posters.World);
}
