// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the crew's toast needs to know of one player (#4909). RAM only.</summary>
internal sealed class StoryCrewState
{
    /// <summary>Server uptime of the player's last deed the story listens to. A deed is raised before its points are counted, in
    /// the same step of the server.</summary>
    public double DeedAt { get; set; } = double.NegativeInfinity;

    /// <summary>Server uptime of the last toast: one deed may cross two chapters and still speaks once.</summary>
    public double ToldAt { get; set; } = double.NegativeInfinity;
}

/// <summary>
/// A crew shares the story, so one player's deed can open the next chapter for everybody — and close the running mission of the
/// others. That used to happen without a word (#2476), and their goal line seemed to jump. Since #4909 the others get one short
/// toast that says who moved the story on. Whoever did it sees the chapter's own scene and needs none; alone there is none.
/// The server writes the text in the reader's language, so an installed client shows it too.
/// </summary>
public sealed partial class GameServer
{
    private const string CrewMovedOnText = "srv.story.crew_moved_on";
    private const string CrewMovedOnUnnamedText = "srv.story.crew_moved_on_unnamed";

    private static void NoteStoryDeed(PlayerSession actor, double now) => actor.Story.Crew.DeedAt = now;

    /// <summary>Everybody whose story runs, with the chapter they are in — before the arc may move.</summary>
    private List<(PlayerSession Session, int Chapter)> StoryCrewChapters()
        => StoryListeners().Where(StoryTrackStarted).Select(s => (s, TrackChapterIndex(s))).ToList();

    /// <summary>Tells everybody whose chapter changed, except the one who did it.</summary>
    private void TellCrewMovedOn(List<(PlayerSession Session, int Chapter)> before)
    {
        if (before.Count < 2)
        {
            return;
        }

        var mover = before.Select(static b => b.Session).FirstOrDefault(s => s.Story.Crew.DeedAt == _uptime);
        foreach (var (session, chapter) in before)
        {
            if (session == mover || TrackChapterIndex(session) == chapter || session.Story.Crew.ToldAt == _uptime)
            {
                continue;
            }

            session.Story.Crew.ToldAt = _uptime;
            Send(session, new ServerMessage
            {
                Text = mover is null
                    ? Localize(session.Locale, CrewMovedOnUnnamedText)
                    : Localize(session.Locale, CrewMovedOnText).Replace("{name}", mover.State.Name),
            });
        }
    }
}
