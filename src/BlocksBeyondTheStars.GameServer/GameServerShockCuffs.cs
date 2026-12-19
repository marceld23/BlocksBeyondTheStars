// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The state of a robber the shock cuffs and the police missions need (#4481/#4482). Server-only, never
/// persisted.</summary>
public sealed partial class CombatEntity
{
    /// <summary>#4481: server uptime until which this robber lies knocked down by the shock cuffs (0 or past = standing).
    /// On the wire as <c>NetCombatEntity.Pose</c> = <c>GuardianPose.KnockedDown</c>.</summary>
    public double KnockedDownUntil { get; set; }

    /// <summary>#4482: the police mission this robber is the wanted robber of (empty for every other robber).</summary>
    public string WantedMissionId { get; set; } = string.Empty;

    /// <summary>#4482: the player who holds that police mission — the robber is theirs: he is placed for them, leaves
    /// with them, and his arrest completes their mission (whoever cuffs him).</summary>
    public string WantedHolderId { get; set; } = string.Empty;

    /// <summary>A robber on foot — the Codex's <c>bandit</c> and <c>bandit_gunner</c> (not a raider ship).</summary>
    public bool IsRobberOnFoot => Kind is CombatEntityKind.Bandit or CombatEntityKind.BanditGunner;
}

/// <summary>
/// The shock cuffs (#4481, Justus: "shock handcuffs with which you can tie up humanoid enemies … and shock them; then he
/// falls over and gets up again after 2 seconds"). A hit with a tool whose <see cref="ToolProperties.Arrest"/> is set on a
/// robber on foot does no damage: the first one knocks him down — he lies on the ground for
/// <see cref="ArrestRules.KnockDownSeconds"/>, neither walking nor fighting (the daze gates of #2278 hold him: the knock-down
/// sets his <c>StaggerUntil</c> too), then gets up again; a hit while he lies arrests him. An arrested robber is cuffed and
/// led away (the <c>arrest</c> world effect, then the usual <see cref="PlanetEnemyDefeated"/>): he drops nothing, a pending
/// hold-up of his resolves, and he counts like a beaten robber for every bandit objective (a camp's clearing, the homestead
/// bounty, <c>defeat:any</c>) — plus <c>arrest:any</c> and, for the wanted robber of a police mission, that mission
/// (<c>GameServerPoliceMissions.cs</c>). Animals and machines take the cuffs' ordinary hit and its small daze.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The world effect of an arrest (<see cref="WorldFx.Kind"/>).</summary>
    internal const string ArrestFxKind = "arrest";

    /// <summary>True while <paramref name="e"/> lies knocked down by the shock cuffs.</summary>
    private bool IsKnockedDown(CombatEntity e) => _uptime < e.KnockedDownUntil;

    /// <summary>The wire's <see cref="NetCombatEntity.Pose"/>: a knocked-down robber's, else the Guardian variant's.</summary>
    private byte PoseOnWire(CombatEntity e)
        => e.IsRobberOnFoot && IsKnockedDown(e) ? GuardianPose.KnockedDown : GuardianPoseOf(e);

    /// <summary>A landed hit of the shock cuffs on a robber on foot (the attack's checks, cooldown and energy are done):
    /// knocks him down or, while he lies, arrests him. False for any other tool or target — the ordinary hit follows.</summary>
    private bool TryCuffsHit(PlayerSession session, CombatEntity target, ToolProperties tool)
    {
        if (!tool.Arrest || !target.IsRobberOnFoot || !_bandits.Contains(target))
        {
            return false;
        }

        NoteCombat(session); // #2286: a scuffle all the same — "Back to my ship" waits it out
        if (IsKnockedDown(target))
        {
            ArrestRobber(session, target);
        }
        else
        {
            KnockDownRobber(session, target);
        }

        return true;
    }

    /// <summary>The first cuffs hit: he falls over. Like any blow it answers a hold-up of his (refused) and turns him on the
    /// player — once he is up again.</summary>
    private void KnockDownRobber(PlayerSession session, CombatEntity robber)
    {
        OnBanditAttacked(session, robber);
        robber.KnockedDownUntil = _uptime + ArrestRules.KnockDownSeconds;
        robber.StaggerUntil = System.Math.Max(robber.StaggerUntil, robber.KnockedDownUntil); // no walk, no shot while he lies
        robber.StaggerImmuneUntil = System.Math.Max(robber.StaggerImmuneUntil, robber.KnockedDownUntil + KnockbackRules.StaggerImmuneSeconds);
        Send(session, new ServerMessage { Text = "@srv.police.knocked_down" });
        BroadcastPlanetEnemies();
    }

    /// <summary>The cuffs hit on a robber who lies: he is arrested and led away (see the type summary).</summary>
    private void ArrestRobber(PlayerSession session, CombatEntity robber)
    {
        string name = RobberDisplayName(robber, session.Locale);
        _bandits.Remove(robber);
        _enemyWander.Remove(robber.Id);
        ForgetWadePlan(robber.Id);
        BroadcastToWorld(new WorldFx { Kind = ArrestFxKind, X = robber.Position.X, Y = robber.Position.Y + 0.4f, Z = robber.Position.Z, Strength = 1f });
        BroadcastToWorld(new PlanetEnemyDefeated { Id = robber.Id });

        // The wanted robber of a police mission first: it clears his mission id, so the bookkeeping below does not read
        // the arrest as a getaway.
        bool wanted = robber.WantedMissionId.Length > 0;
        bool holderTold = wanted && OnWantedRobberArrested(robber, session);
        OnBanditKilled(robber, session); // the hold-up closes, a camp clears (#2599: the arrest is the deed)
        OnMissionDefeat(session, DefeatTargetBandit); // #730: bounty objectives count the catch
        OnScoutDefeated(session, robber); // #1224: a caught base scout credits the homestead bounty
        OnAchievementDefeat(session);
        RaiseGameEvent(session, GameEventKeys.DefeatAny, GameEventKeys.DefeatBandit);
        RaiseGameEvent(session, GameEventKeys.ArrestAny, wanted ? GameEventKeys.ArrestWanted : GameEventKeys.DefeatBandit);
        if (!holderTold)
        {
            Send(session, new ServerMessage { Text = "@srv.police.arrested:" + name });
        }

        BroadcastPlanetEnemies();
    }

    /// <summary>How a robber is named to a player: the wanted robber by his nickname in their language, every other by
    /// the name he was born with.</summary>
    private string RobberDisplayName(CombatEntity robber, string locale)
        => PoliceMissionIds.TryParse(robber.WantedMissionId, out var parsed)
            ? Localize(locale, ArrestRules.NicknameKey(parsed.Nickname))
            : robber.Name;

    // ---------------- Test hooks ----------------

    /// <summary>Test seam (#4481): whether the robber with this id lies knocked down right now.</summary>
    public bool IsKnockedDownForTest(string entityId)
        => _bandits.Find(e => e.Id == entityId) is { } robber && IsKnockedDown(robber);

    /// <summary>Test seam (#4481): the <see cref="NetCombatEntity.Pose"/> the clients get for this robber or machine.</summary>
    public byte WirePoseForTest(string entityId)
        => (_bandits.Find(e => e.Id == entityId) ?? _planetEnemies.Find(e => e.Id == entityId)) is { } e ? PoseOnWire(e) : (byte)0;
}
