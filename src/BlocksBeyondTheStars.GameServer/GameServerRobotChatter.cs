// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The talking robot (#3394-#3396, Justus' idea "Talking robo!"): the friendly hunter robot (#3295) speaks in VEGA's panel
/// under its own name. Its lines are locale keys (<see cref="RobotChatter"/>): it is sorry for what the old network did to
/// the SPS, misses its brothers, asks the player things, and sometimes VEGA asks it something and it answers.
/// <list type="bullet">
/// <item><b>Talk (E)</b> — <see cref="TalkToCompanionIntent"/>: only the sender's own robot, switched on, on this world and
/// within reach, answers; with a short cooldown. Spoken as a story line (kind 2), so the hints mute never swallows an
/// answer the player asked for.</item>
/// <item><b>By itself</b> — every 10-20 minutes (the first 5-10 minutes after a join) while it follows its owner on foot
/// close by and neither of them is in a fight: an advisor line (kind 1), muted with VEGA's hints.</item>
/// </list>
/// The pools play without repeats until every entry was heard; the progress is persisted in the player's counters. Its own
/// story comes first (<see cref="RobotStoryLines"/>, #4854).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Seconds between two answers of the robot to E.</summary>
    internal const double RobotTalkCooldownSeconds = 4.0;

    /// <summary>The server's slack over the client's talk reach (<see cref="InteractionReach.CompanionTalk"/>): the robot and
    /// the player moved a little since the positions the server last heard.</summary>
    private const float RobotTalkReachSlack = 1f;

    /// <summary>The robot speaks by itself only this close to its owner.</summary>
    internal const float RobotAmbientRange = 16f;

    /// <summary>The robot speaks by itself only when neither it nor its owner was in a fight for this long.</summary>
    internal const double RobotAmbientQuietSeconds = 30.0;

    /// <summary>E at the own robot: a client with the dialogue panel (#3405, <c>robottalk1</c>) opens a conversation; an older
    /// one hears its next line (or VEGA asks and it answers). Anything that is not the sender's own robot beside them is
    /// ignored silently — another player's robot just shows its nameplate.</summary>
    private void HandleTalkToCompanion(PlayerSession session, TalkToCompanionIntent intent)
    {
        if (_uptime < session.Vega.RobotTalkReadyAt)
        {
            return;
        }

        string companionId = intent.CompanionId ?? string.Empty;
        if (TalkableRobot(session, companionId) is not { } tc)
        {
            // #4503 (Justus: "you can't talk to it"): a refusal used to leave no trace at all — the log says why, and since
            // #4581 the player is told as well.
            var (reason, notice) = RobotTalkRefusal(session, companionId);
            _log.Info($"[robot-talk] '{session.State.Name}' pressed E at the robot ('{companionId}'): no answer — {reason}.");
            if (notice.Length > 0)
            {
                session.Vega.RobotTalkReadyAt = _uptime + RobotDialogCooldownSeconds; // holding E does not fill the screen
                Reject(session, "companion", notice);
            }

            return;
        }

        if (session.SupportsRobotTalk)
        {
            session.Vega.RobotTalkReadyAt = _uptime + RobotDialogCooldownSeconds;
            OpenRobotConversation(session, tc);
            _log.Info($"[robot-talk] '{session.State.Name}' talks to the robot '{CompanionDisplayName(tc)}': the dialogue panel opens.");
            return;
        }

        session.Vega.RobotTalkReadyAt = _uptime + RobotTalkCooldownSeconds;
        SpeakRobotChatter(session, tc, kind: 2);
        _log.Info($"[robot-talk] '{session.State.Name}' talks to the robot '{CompanionDisplayName(tc)}': one line in VEGA's panel (no robottalk1).");
    }

    /// <summary>Test seam (#4503): the log's reason why E at the robot would get no answer now.</summary>
    internal string RobotTalkRefusalForTest(string playerId)
        => FindSessionByPlayerId(playerId) is { } s ? RobotTalkRefusal(s, string.Empty).Reason : string.Empty;

    /// <summary>#4503/#4581: why <see cref="TalkableRobot"/> found no robot to answer — the reason for the log, and the line the
    /// player reads. The line is empty when the sender has no such robot: another player's robot just shows its nameplate.</summary>
    private (string Reason, string Notice) RobotTalkRefusal(PlayerSession session, string companionId)
    {
        var p = session.State;
        var mine = p.TamedCreatures.FirstOrDefault(t => t.Kind == TamedCreature.RobotKind && (companionId.Length == 0 || t.Id == companionId));
        string Say(string key) => mine is null ? string.Empty : RobotCompanion.Line(key) + ":" + CompanionDisplayName(mine);
        if (session.CurrentLocationId != _world.LocationId || OffGround(p.PlayerId) || p.Health <= 0f)
        {
            return ($"the player is not on foot on this world (at '{session.CurrentLocationId}', world '{_world.LocationId}', health {p.Health.ToString("0", System.Globalization.CultureInfo.InvariantCulture)})", Say("talk_not_now"));
        }

        var robots = p.TamedCreatures.Where(t => t.Kind == TamedCreature.RobotKind).ToList();
        if (robots.Count == 0)
        {
            return ("the player has no robot", string.Empty);
        }

        if (mine is null)
        {
            return ($"no robot has that id (the player's: {string.Join(", ", robots.Select(t => t.Id))})", string.Empty);
        }

        if (mine.KnockedOut)
        {
            return ("the robot is knocked out", Say("knocked_out"));
        }

        if (LiveRobotOf(p.PlayerId, mine) is not { } robot)
        {
            return ($"the robot has no body on this world (following: {mine.Following})", Say("talk_not_now"));
        }

        return ("the robot stands " + System.Math.Sqrt(WrapDistSq(robot.Position, p.Position)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " blocks away", Say("talk_too_far"));
    }

    /// <summary>The sender's robot record when its live body stands on the sender's world within talk reach (an empty id names
    /// the sender's robot); null otherwise.</summary>
    private TamedCreature? TalkableRobot(PlayerSession session, string companionId)
    {
        var p = session.State;
        if (session.CurrentLocationId != _world.LocationId || OffGround(p.PlayerId) || p.Health <= 0f)
        {
            return null;
        }

        var tc = p.TamedCreatures.FirstOrDefault(t => t.Kind == TamedCreature.RobotKind && !t.KnockedOut
            && (companionId.Length == 0 || t.Id == companionId));
        if (tc is null || LiveRobotOf(p.PlayerId, tc) is not { } robot)
        {
            return null;
        }

        float reach = InteractionReach.CompanionTalk + RobotTalkReachSlack;
        return WrapDistSq(robot.Position, p.Position) <= reach * reach ? tc : null;
    }

    /// <summary>The live body of a player's robot on the active world, or null.</summary>
    private CombatEntity? LiveRobotOf(string playerId, TamedCreature tc)
        => _creatures.FirstOrDefault(c => IsRobotEntity(c) && c.CompanionId == tc.Id && c.OwnerId == playerId);

    /// <summary>The robot's next turn: an own line, or — about one talk in three — VEGA's question followed by its answer (in
    /// that order; the panel keeps the order). Both carry the robot's name as {0}; the robot's line names it as the speaker.
    /// The pool's progress goes to the player's counters. While a line of the robot's own story is due, that comes first
    /// (#4854).</summary>
    private void SpeakRobotChatter(PlayerSession session, TamedCreature tc, byte kind)
    {
        var counters = session.State.AchievementCounters;
        counters.TryGetValue(RobotChatter.LinesHeardCounter, out int lines);
        counters.TryGetValue(RobotChatter.ExchangesHeardCounter, out int exchanges);
        bool knowsImprint = KnowsOwnImprint(session);
        string name = CompanionDisplayName(tc);
        if (RobotStoryLines.NextOpening(counters, knowsImprint) == 0 && RobotChatter.IsExchange(session.State.PlayerId, lines + exchanges))
        {
            int n = RobotChatter.NextExchange(session.State.PlayerId, exchanges);
            SendVegaLine(session, RobotChatter.QuestionKey(n), kind, name); // VEGA's own line: no speaker
            SendRobotLine(session, RobotChatter.AnswerKey(n), kind, name);
            counters[RobotChatter.ExchangesHeardCounter] = exchanges + 1;
        }
        else
        {
            int n = RobotStoryLines.Take(session.State.PlayerId, counters, asked: false, knowsImprint);
            SendRobotLine(session, RobotChatter.LineKey(n), kind, name);
            counters[RobotChatter.LinesHeardCounter] = lines + 1;
        }
    }

    /// <summary>Whether the robot may say whose imprint this player was grown from (#4854): VEGA has told them what they are
    /// ("What You Are", B9), this world's story is won, or they play in Creative. VEGA's own scene comes first: while it still
    /// waits in the player's queue with her line, she has not told them yet.</summary>
    private bool KnowsOwnImprint(PlayerSession session)
    {
        if (InSandbox(session) || _storyState.GuardianDefeated)
        {
            return true;
        }

        if (!session.State.Milestones.Contains(StoryPackKeys.Beat(StoryRegistry.DefaultStoryId, SleeperCloneBeat)))
        {
            return false;
        }

        string line = _story?.Beats.FirstOrDefault(b => b.Index == SleeperCloneBeat)?.TextKey ?? string.Empty;
        return !session.Story.CutsceneQueue.Any(q => q.HeldLines.Any(l => l.LineKey == line));
    }

    /// <summary>A line the robot speaks: VEGA's panel shows its name (and its light blue) instead of "VEGA".</summary>
    private void SendRobotLine(PlayerSession session, string lineKey, byte kind, string name)
        => SendVegaWithObjective(session, new ShipAiLine
        {
            LineKey = lineKey,
            LineArg = name,
            Kind = kind,
            Speaker = RobotChatter.SpeakerId,
            SpeakerName = name,
        });

    // ---------------- By itself (#3396) ----------------

    /// <summary>The 1 Hz pass of one player (<c>TickShipAi</c>): arms the first ambient line after the join, and once it is due
    /// the robot speaks at the next good moment (<see cref="AmbientRobot"/>) — then the next gap is rolled. Muted with VEGA's
    /// hints: a muted player hears nothing, and the line waits.</summary>
    private void TickRobotChatterFor(PlayerSession session)
    {
        TickRobotConversation(session); // #3405: an open talk ends when the player walks away, or keeps the robot still
        var vega = session.Vega;
        string playerId = session.State.PlayerId;
        if (double.IsNaN(vega.RobotAmbientDueAt))
        {
            vega.RobotAmbientDueAt = _uptime + RobotChatter.FirstAmbientDelay(playerId);
            return;
        }

        // #3405: never by itself while the two are talking — the panel is open
        if (_uptime < vega.RobotAmbientDueAt || vega.VegaHintsMuted || vega.RobotTalk is not null || AmbientRobot(session) is not { } tc)
        {
            return;
        }

        vega.RobotAmbientDueAt = _uptime + RobotChatter.AmbientInterval(playerId, vega.RobotAmbientSpoken);
        vega.RobotAmbientSpoken++;
        SpeakRobotChatter(session, tc, kind: 1);
    }

    /// <summary>The player's robot when this is a moment for it to speak by itself: the owner on foot on this world (not
    /// aboard, in space, on a station, in a ship interior or dead), the robot following within
    /// <see cref="RobotAmbientRange"/>, and neither in a fight for <see cref="RobotAmbientQuietSeconds"/>.</summary>
    private TamedCreature? AmbientRobot(PlayerSession session)
    {
        var p = session.State;
        if (p.AboardShip || p.InEva || p.Health <= 0f || session.Respawn.ChoicePending || session.CurrentLocationId != _world.LocationId
            || OffGround(p.PlayerId) || InStation(p.PlayerId) || ShipInteriorContains(p.Position)
            || GateClock - session.LastCombatAt < RobotAmbientQuietSeconds)
        {
            return null;
        }

        var tc = p.TamedCreatures.FirstOrDefault(t => t.Kind == TamedCreature.RobotKind && !t.KnockedOut && t.Following);
        if (tc is null || LiveRobotOf(p.PlayerId, tc) is not { } robot || _uptime - robot.RobotLastFightAt < RobotAmbientQuietSeconds)
        {
            return null;
        }

        return WrapDistSq(robot.Position, p.Position) <= RobotAmbientRange * RobotAmbientRange ? tc : null;
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam: runs the robot's ambient pass for a player right now (the 1 Hz gate of <c>TickShipAi</c> aside).</summary>
    public void TickRobotChatterForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            TickRobotChatterFor(session);
        }
    }
}
