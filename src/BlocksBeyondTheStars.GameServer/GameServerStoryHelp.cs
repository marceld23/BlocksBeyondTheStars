// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA's story help knows about one player (#4727). RAM only, per session; all times are server uptime
/// except <see cref="ActiveSeconds"/>.</summary>
internal sealed class StoryHelpState
{
    /// <summary>Seconds the player really played since the story last moved — an unmoved player's clock stands still.</summary>
    public double ActiveSeconds { get; set; }

    /// <summary>The story score <see cref="ActiveSeconds"/> counts from.</summary>
    public int Score { get; set; } = -1;

    /// <summary>The next step was named this session.</summary>
    public bool NextStepSaid { get; set; }

    /// <summary>Nothing concrete was found: no new look before this.</summary>
    public double RetryAt { get; set; }

    public Vector3f Position { get; set; }

    public float Yaw { get; set; }

    public float Pitch { get; set; }

    public double MovedAt { get; set; } = double.NegativeInfinity;

    public string Place { get; set; } = string.Empty;

    public bool Flying { get; set; }

    /// <summary>Since when the player is where they are — a landing or a launch starts it again.</summary>
    public double PlaceSince { get; set; } = double.NegativeInfinity;

    public float Health { get; set; }

    public float Hull { get; set; }

    public double HurtAt { get; set; } = double.NegativeInfinity;

    /// <summary>When VEGA last said something to the player.</summary>
    public double LineAt { get; set; } = double.NegativeInfinity;

    /// <summary>The Journal shows that the story waits (#4832).</summary>
    public bool WaitShown { get; set; }

    /// <summary>The count of the basic training's step at the last look (#4832); null before the first one. The time without
    /// progress is saved (<see cref="Shared.State.PlayerState.TrainingIdleSeconds"/>).</summary>
    public int? TrainingCount { get; set; }
}

/// <summary>
/// VEGA helps when the story stands still (#4727).
/// <list type="bullet">
/// <item><b>The training and the story.</b> A player who follows the story (it is pinned in their Journal) gets its missions
/// and the opportunity tips although the basic training is open (<see cref="TrainingHoldsStory"/>). The training's help
/// clocks wait meanwhile, and a mission's wait while the training has the player back.</item>
/// <item><b>A lead only a jump can reach</b> (<see cref="ResolvedStoryLead.NeedsJump"/>): VEGA says so once per lead and save,
/// the Journal row says it for as long as it holds.</item>
/// <item><b>The next step</b>: after <see cref="NextStepAfterSeconds"/> of play without progress VEGA names one thing that can be
/// done where the player is, once per session (<see cref="SayNextStep"/>).</item>
/// </list>
/// Both lines wait for a quiet moment (<see cref="StoryHelpMaySpeak"/>). The state is <see cref="StoryHelpState"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Seconds of the player's own play without story progress before VEGA names the next step.</summary>
    internal const double NextStepAfterSeconds = 600.0;

    /// <summary>A player who neither moved nor looked around for this long is away: the clock stands still.</summary>
    internal const double StoryHelpAwaySeconds = 60.0;

    /// <summary>VEGA only speaks to a player who moved or looked around this recently.</summary>
    internal const double StoryHelpPresentSeconds = 15.0;

    /// <summary>Quiet seconds after a landing or a launch, a loss of health and VEGA's last line.</summary>
    internal const double StoryHelpQuietSeconds = 30.0;

    /// <summary>Quiet seconds after the player's own story moved.</summary>
    internal const double StoryHelpProgressQuietSeconds = 60.0;

    /// <summary>Nothing concrete to name: seconds until the next look.</summary>
    internal const double NextStepRetrySeconds = 30.0;

    internal const string LeadNeedsJumpLine = StoryNarratorLines.LeadNeedsJump;
    internal const string NextStepLine = StoryNarratorLines.NextStep;
    internal const string ShipJobKey = "vega.hint.story_ship_job";
    private const string FragmentSignalTip = "fragment_signal";

    // ---------------------------------------------------------------------------------------------
    // The training and the story.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The player's story runs and they pinned it in the Journal.</summary>
    private bool FollowsStory(PlayerSession s)
        => _story is not null && StoryTrackStarted(s)
           && string.Equals(s.State.TrackedStoryId, _story.Id, StringComparison.OrdinalIgnoreCase);

    /// <summary>#4844: the player pinned a story in the Journal that has something to do right now — the world's own, or a side
    /// story of theirs. A pinned story that waits or is over does not silence the training.</summary>
    private bool FollowsAnyStory(PlayerSession s)
        => (FollowsStory(s) && StoryWaitingFor() is null && StoryObjectiveFor(s).Key.Length > 0)
           || (s.State.TrackedStoryId.Length > 0 && TryGetPlayerPack(s.State.TrackedStoryId, out var pack) && !pack.IsTutorial
               && PackObjectiveOf(s, pack) is not null);

    /// <summary>#4844: one voice at a time. While the basic training runs, or a course has the objective line (or would have it,
    /// if a pinned world story did not show there what it waits for), a side story gives no hint, no marker and no skip offer;
    /// it speaks again when that is through or the player follows a story.</summary>
    private bool TrainingHoldsSideStory(PlayerSession s, CompiledPack pack)
        => !pack.IsTutorial && !pack.IsStoryMissions && !FollowsAnyStory(s)
           && (TutorialPackRunning(s) || CourseHasTheChip(s) || (FollowsStory(s) && CourseHasAStep(s)));

    /// <summary>The step on the objective line is one of a tutorial's courses. A course that waits for something has no step
    /// there and holds nobody back.</summary>
    private bool CourseHasTheChip(PlayerSession s)
        => LiveVegaChip(s) is { Source: ObjectiveSources.Tutorial, StepId.Length: > 0 };

    private bool CourseHasAStep(PlayerSession s)
        => PlayerPacks.Any(p => p.IsTutorial && ChipStepOf(s, p, optional: true) is not null);

    /// <summary>Whether the pack's steps give no help now: the training and its courses while a story is followed, a side story
    /// while one of them speaks. #4871: on the guided path the project speaks unless the player follows another story, and the
    /// basic training is quiet while an order, a mission or a project runs — unless the player pinned it.</summary>
    private bool PackHelpWaits(PlayerSession s, CompiledPack pack, CompiledStep step)
    {
        if (OnPathStory(s))
        {
            if (IsRunningQuest(s, step.Chapter))
            {
                return FollowsAnyStory(s) && !string.Equals(s.State.TrackedStoryId, pack.Id, StringComparison.OrdinalIgnoreCase);
            }

            if (pack.IsTutorial && !step.Chapter.Optional && (MissionChipStep(s) is not null || RunningQuest(s) is not null)
                && !string.Equals(s.State.TrackedStoryId, pack.Id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return pack.IsTutorial ? FollowsAnyStory(s) : TrainingHoldsSideStory(s, pack);
    }

    /// <summary>The open basic training keeps the story's tasks back — not from a player who follows the story, nor on the guided
    /// path, whose story starts beside it.</summary>
    private bool TrainingHoldsStory(PlayerSession s) => TutorialPackRunning(s) && !StoryRunsBesideTraining(s);

    /// <summary>The player gets the story's tasks, and the tips that go with them, although the training is open.</summary>
    private bool StoryRunsBesideTraining(PlayerSession s) => FollowsStory(s) || OnPathStory(s);

    /// <summary>One second in which a step's help waits: its clock stands still instead of running out unheard.</summary>
    private static void HoldStepHelp(PlayerSession s, CompiledStep step)
    {
        if (s.Story.StepEscalation.TryGetValue(step.ProgressKey, out var esc))
        {
            esc.Since += 1.0;
            esc.HintAgainAt += 1.0;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The pass.
    // ---------------------------------------------------------------------------------------------

    /// <summary>1 Hz per player (the end of <see cref="TickStoryPass"/>): a few comparisons, and a look around only when a line is
    /// due. Reads the player's own world by id, so any active cursor is fine.</summary>
    private void TickStoryHelp(PlayerSession s)
    {
        if (_story is null || !s.SupportsPacks || !StoryTrackStarted(s) || _storyState.GuardianDefeated || TrainingHoldsStory(s))
        {
            return;
        }

        var help = s.Story.Help;
        ObserveForStoryHelp(s, help);
        int score = StoryProgressNow();
        if (score != help.Score)
        {
            help.Score = score;
            help.ActiveSeconds = 0.0;
        }

        if (_uptime - help.MovedAt < StoryHelpAwaySeconds)
        {
            help.ActiveSeconds += 1.0;
        }

        var cache = LeadsFor(s);
        bool nextStepDue = !help.NextStepSaid && help.ActiveSeconds >= NextStepAfterSeconds && _uptime >= help.RetryAt && !MissionStillHelps(s);
        if ((cache.UntoldJumpLead is null && !nextStepDue) || !StoryHelpMaySpeak(s, help))
        {
            return;
        }

        if (cache.UntoldJumpLead is { } far)
        {
            TellLeadNeedsJump(s, cache, far);
        }
        else if (SayNextStep(s))
        {
            help.NextStepSaid = true;
        }
        else
        {
            help.RetryAt = _uptime + NextStepRetrySeconds;
            return;
        }

        s.Vega.VegaTipReadyAt = Math.Max(s.Vega.VegaTipReadyAt, _uptime + VegaTipGap); // the tips keep their distance
    }

    /// <summary>Where the player is and looks: on foot their own place, at the helm the ship's.</summary>
    private (Vector3f At, float Yaw, bool Flying) PoseForHelp(PlayerSession s)
    {
        var p = s.State;
        if (!_playerInstance.TryGetValue(p.PlayerId, out var id) || !_spaceInstances.TryGetValue(id, out var flight))
        {
            return (p.Position, p.Yaw, false);
        }

        return (PilotPositionIn(flight, p.PlayerId), flight.PlayerPoses.TryGetValue(p.PlayerId, out var pose) ? pose.Yaw : p.Yaw, true);
    }

    /// <summary>Notes where the player is, whether they moved or looked around, and whether something hurt them or their
    /// ship.</summary>
    private void ObserveForStoryHelp(PlayerSession s, StoryHelpState help)
    {
        var p = s.State;
        var (at, yaw, flying) = PoseForHelp(s);
        if (!at.Equals(help.Position) || yaw != help.Yaw || p.Pitch != help.Pitch)
        {
            help.Position = at;
            help.Yaw = yaw;
            help.Pitch = p.Pitch;
            help.MovedAt = _uptime;
        }

        string place = s.CurrentLocationId ?? string.Empty;
        if (flying != help.Flying || !string.Equals(place, help.Place, StringComparison.Ordinal))
        {
            help.Flying = flying;
            help.Place = place;
            help.PlaceSince = _uptime;
        }

        float hull = ShipOf(s).Hull;
        if (p.Health < help.Health || hull < help.Hull)
        {
            help.HurtAt = _uptime;
        }

        help.Health = p.Health;
        help.Hull = hull;
    }

    /// <summary>The player's own story moved: the clock starts again.</summary>
    private static void NoteStoryHelpProgress(PlayerSession s) => s.Story.Help.ActiveSeconds = 0.0;

    /// <summary>A quiet moment for a line about the story: the hints are on, the player is there and playing, nothing hurt them,
    /// no fight, scene, landing or journey, and VEGA has not just spoken.</summary>
    private bool StoryHelpMaySpeak(PlayerSession s, StoryHelpState help)
        => !s.Vega.VegaHintsMuted && !s.Liveness.WantsPause
           && _uptime >= s.Vega.VegaTipReadyAt
           && _uptime - help.MovedAt < StoryHelpPresentSeconds
           && _uptime - help.PlaceSince >= StoryHelpQuietSeconds
           && _uptime - help.HurtAt >= StoryHelpQuietSeconds
           && _uptime - help.LineAt >= StoryHelpQuietSeconds
           && _uptime - s.Incidents.LastStoryProgressAt >= StoryHelpProgressQuietSeconds
           && IncidentPersonRefusal(s) is null && IncidentDangerRefusal(s) is null
           && StagedMomentRefusal(s) is null && IncidentFlightRefusal(s) is null;

    /// <summary>A story mission on the chip still has help lines of its own ahead: the next step waits until that step stood
    /// open as long as the story may stand still.</summary>
    private bool MissionStillHelps(PlayerSession s)
        => MissionChipStep(s) is { } step
           && (!s.Story.StepEscalation.TryGetValue(step.ProgressKey, out var esc)
               || s.Story.StoryPackPlaySeconds - esc.Since < NextStepAfterSeconds);

    // ---------------------------------------------------------------------------------------------
    // A lead only a jump can reach.
    // ---------------------------------------------------------------------------------------------

    private string LeadJumpToldKey(ResolvedStoryLead lead) => StoryPackKeys.Lead(_story!.Id, lead.ChapterId, lead.Number) + ":jump";

    /// <summary>The first open lead only a jump can reach that VEGA has not told this player about, or null.</summary>
    private ResolvedStoryLead? NextUntoldJumpLead(PlayerSession s, StoryLeadCache cache)
        => cache.Leads.Find(l => l.NeedsJump && !l.Done && !s.State.Milestones.Contains(LeadJumpToldKey(l)));

    private void TellLeadNeedsJump(PlayerSession s, StoryLeadCache cache, ResolvedStoryLead lead)
    {
        s.State.Milestones.Add(LeadJumpToldKey(lead));
        cache.UntoldJumpLead = NextUntoldJumpLead(s, cache);
        _repo.SavePlayer(s.State);
        SendVegaLine(s, LeadNeedsJumpLine, 1, StoryObjectiveText(s, lead.ObjKey, lead.ChipArg));
    }

    // ---------------------------------------------------------------------------------------------
    // The next step.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Names one thing the player can do for the story where they are: the nearest net fragment, a settlement's job, a
    /// job from their own ship's board, a monument that still counts, else the chapter's current lead. False when there is nothing
    /// concrete. With the finale open only the finale counts. While the story waits for a better drill, that comes first
    /// (#4832).</summary>
    private bool SayNextStep(PlayerSession s)
    {
        if (StoryWaitingFor() is { } wait)
        {
            SendVegaLine(s, NextStepLine, 1, Localize(s.Locale, wait.ChipKey));
            return true;
        }

        if (!FinaleOpen && !InSpace(s.State.PlayerId) && _worlds.Find(s.CurrentLocationId ?? string.Empty) is { } world
            && SayStepOnThisWorld(s, world))
        {
            return true;
        }

        if (LeadsFor(s).Current is not { } lead || lead.Kind is StoryLeadTypes.Explore or StoryLeadTypes.Machines or StoryLeadTypes.Relay)
        {
            return false;
        }

        SendVegaLine(s, NextStepLine, 1, StoryObjectiveText(s, lead.ObjKey, lead.ChipArg));
        return true;
    }

    private bool SayStepOnThisWorld(PlayerSession s, LoadedWorld world)
    {
        var at = s.State.Position;
        int circ = world.World.Circumference;
        if (NearestUnreadFragment(world, at) is { } fragment)
        {
            SendVegaLine(s, "vega.hint." + FragmentSignalTip, 1, WayTo(s, at, fragment.Pos, circ));
            s.Vega.VegaTipCooldownUntil[FragmentSignalTip] = _uptime + VegaTips[FragmentSignalTip].Cooldown; // the tip says the same
            s.Vega.VegaTipMentioned.Add("frag:" + fragment.Key);
            return true;
        }

        string? step = StorySettlementFor(s, world) is { Spot: { } settlement } goal
                ? StoryObjectiveText(s, NextGoalRules.SettlementKey, goal.Place.Name) + " (" + WayTo(s, at, settlement, circ) + ")"
            : ReferenceEquals(world, _worlds.Active) && OwnShipBoardWithin(s.State, -1f) ? Localize(s.Locale, ShipJobKey)
            : MonumentStillCounts(s, world) && UnreadMonument(s, world) is { } monument ? StepWithWay("monument", monument.Center)
            : null;
        if (step is null)
        {
            return false;
        }

        SendVegaLine(s, NextStepLine, 1, step);
        return true;

        string StepWithWay(string lead, Vector3f to) => Localize(s.Locale, StoryLeads.ObjPrefix + lead) + " (" + WayTo(s, at, to, circ) + ")";
    }

    /// <summary>Whether reading a monument here moves the story: only the first runes read on a world score, whoever read them;
    /// after that a monument counts only for a player whose chapter still asks for one.</summary>
    private bool MonumentStillCounts(PlayerSession s, LoadedWorld world)
        => !_storyState.MilestoneKeys.Contains("monument:" + world.LocationId)
           || LeadsFor(s).Leads.Exists(l => l is { Kind: StoryLeadTypes.Monument, Done: false });

    /// <summary>A story objective as a sentence in the player's language, its place filled in.</summary>
    private string StoryObjectiveText(PlayerSession s, string key, string arg)
        => Localize(s.Locale, key).Replace("{0}", arg, StringComparison.Ordinal);

    /// <summary>"420 m northeast" from one spot to another, rounded to ten metres.</summary>
    private string WayTo(PlayerSession s, Vector3f from, Vector3f to, int circumference)
    {
        double dx = WorldConstants.WrapDeltaX((double)(to.X - from.X), circumference);
        double dz = WorldConstants.WrapDeltaZ((double)(to.Z - from.Z), circumference);
        int metres = Math.Max(10, (int)(Math.Round(Math.Sqrt((dx * dx) + (dz * dz)) / 10.0) * 10));
        return metres.ToString(CultureInfo.InvariantCulture) + " m " + Localize(s.Locale, DirectionKey(dx, dz));
    }

    private ServerNetFragment? NearestUnreadFragment(LoadedWorld world, Vector3f at)
    {
        ServerNetFragment? nearest = null;
        double bestSq = double.MaxValue;
        foreach (var f in world.NetFragments)
        {
            double d = WorldConstants.WrapDistanceSquared(at, f.Pos, world.World.Circumference);
            if (d < bestSq && FragmentUnread(f))
            {
                bestSq = d;
                nearest = f;
            }
        }

        return nearest;
    }

    // ---------------------------------------------------------------------------------------------
    // Test seams.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Test seam: <see cref="OpportunityTipsOpen"/>.</summary>
    internal bool OpportunityTipsOpenForTest(PlayerSession s) => OpportunityTipsOpen(s);

    /// <summary>Test seam: one second of the story help for one player.</summary>
    internal void TickStoryHelpForTest(PlayerSession s) => TickStoryHelp(s);

    /// <summary>Test seam: the player played this long without story progress — short of a real wait.</summary>
    internal void SetStoryHelpClockForTest(PlayerSession s, double activeSeconds)
    {
        s.Story.Help.Score = StoryProgressNow();
        s.Story.Help.ActiveSeconds = activeSeconds;
    }
}
