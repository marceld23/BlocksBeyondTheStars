// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Mission system (technical requirements / `anf_mission_editor.md`, no AI in this MVP):
/// system + player/admin-created missions, server-validated objectives (mine/collect/
/// deliver), a reward depot for player-created missions, accept/track/turn-in flow.
/// </summary>
public sealed partial class GameServer
{
    private const string DepotPlanet = "depot";
    private readonly Dictionary<string, MissionDefinition> _missionDefs = new();

    private void BuildMissions()
    {
        _missionDefs.Clear();
        foreach (var m in _content.Missions.Values)
        {
            _missionDefs[m.Id] = m; // system missions
        }

        foreach (var m in _repo.ListMissions())
        {
            _missionDefs[m.Id] = m; // player/admin-created, persisted
        }
    }

    private MissionDefinition? GetMissionDef(string id) => _missionDefs.TryGetValue(id, out var m) ? m : null;

    /// <summary>Called when a player mines a block, to advance any matching Mine objectives. <paramref name="given"/> is what
    /// the block itself gave, without the contents of a crate.</summary>
    private void OnBlockMined(PlayerSession session, string blockKey, IEnumerable<ItemAmount> given)
    {
        OnAchievementMine(session, blockKey, given); // "Baue 5 Eisen ab" and friends ride the same event

        foreach (var pr in session.State.Missions)
        {
            if (pr.Status != MissionStatus.Active)
            {
                continue;
            }

            var def = GetMissionDef(pr.MissionId);
            if (def is null)
            {
                continue;
            }

            for (int i = 0; i < def.Objectives.Count && i < pr.ObjectiveProgress.Count; i++)
            {
                var obj = def.Objectives[i];
                if (obj.Type == MissionObjectiveType.Mine && obj.Target == blockKey && pr.ObjectiveProgress[i] < obj.Required)
                {
                    pr.ObjectiveProgress[i]++;
                }
            }
        }
    }

    /// <summary>Called for every scan a player performs (#1205), to advance matching Scan objectives. The
    /// mirror of <see cref="OnBlockMined"/>: increment-only, capped at the requirement. <paramref name="firstTime"/>
    /// is the Codex-discovery flag — objectives with <see cref="MissionObjective.FirstOnly"/> ignore re-scans.</summary>
    private void OnMissionScan(PlayerSession session, string kind, string subjectKey, bool hostile, bool firstTime)
    {
        foreach (var pr in session.State.Missions)
        {
            if (pr.Status != MissionStatus.Active)
            {
                continue;
            }

            var def = GetMissionDef(pr.MissionId);
            if (def is null)
            {
                continue;
            }

            for (int i = 0; i < def.Objectives.Count && i < pr.ObjectiveProgress.Count; i++)
            {
                var obj = def.Objectives[i];
                if (obj.Type != MissionObjectiveType.Scan || pr.ObjectiveProgress[i] >= obj.Required)
                {
                    continue;
                }

                if (obj.FirstOnly && !firstTime)
                {
                    continue;
                }

                if (ScanTargets.Matches(obj.Target, kind, subjectKey, hostile))
                {
                    pr.ObjectiveProgress[i]++;
                }
            }
        }
    }

    /// <summary>Test hook: feed one scan readout into the Scan-objective hook without a scanner.</summary>
    public void SimulateScanForTest(PlayerSession session, string kind, string subjectKey, bool hostile, bool firstTime)
        => OnMissionScan(session, kind, subjectKey, hostile, firstTime);

    /// <summary>Test hook: register a mission definition (e.g. an authored Scan mission) at runtime.</summary>
    public void AddMissionDefForTest(MissionDefinition def) => _missionDefs[def.Id] = def;

    /// <summary>Test hook: post a one-objective player mission through the real create handler; true when it
    /// was accepted (the validation path rejects unknown targets and objective types).</summary>
    public bool CreatePlayerMissionForTest(string playerId, string title, string target, MissionObjectiveType type, int required, string rewardItem, int rewardCount)
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return false;
        }

        int before = _missionDefs.Values.Count(m => m.Source == MissionSource.Player);
        HandleCreateMission(session, new CreateMissionIntent
        {
            Title = title,
            Objectives = new[] { new NetMissionObjective { Type = type.ToString(), Target = target, Required = required } },
            Rewards = new[] { new NetReward { Item = rewardItem, Count = rewardCount } },
        });
        return _missionDefs.Values.Count(m => m.Source == MissionSource.Player) > before;
    }

    /// <summary>Called when a player lands on a body, to complete any matching Travel objective (item 31).</summary>
    private void OnPlayerTravelled(PlayerSession session, string bodyId, string bodyName)
    {
        foreach (var pr in session.State.Missions)
        {
            if (pr.Status != MissionStatus.Active)
            {
                continue;
            }

            var def = GetMissionDef(pr.MissionId);
            if (def is null)
            {
                continue;
            }

            for (int i = 0; i < def.Objectives.Count && i < pr.ObjectiveProgress.Count; i++)
            {
                var obj = def.Objectives[i];
                if (obj.Type == MissionObjectiveType.Travel
                    && (obj.Target == bodyId || string.Equals(obj.Target, bodyName, StringComparison.OrdinalIgnoreCase)
                        || (obj.Target == MissionChains.TravelOtherBody && bodyId != pr.AcceptedBodyId) // #1212: "any other body"
                        || (obj.Target == MissionChains.TravelUnlinkedSystem && ArrivedInUnlinkedSystem(bodyId, pr)))) // #1213
                {
                    pr.ObjectiveProgress[i] = obj.Required; // arriving completes a travel objective
                }
            }
        }
    }

    /// <summary>Test hook: simulate a player arriving at a celestial body, driving any Travel objectives.</summary>
    public void SimulateTravelForTest(PlayerSession session, string bodyId, string bodyName)
        => OnPlayerTravelled(session, bodyId, bodyName);

    /// <summary>Whether a placed block satisfies a Build objective's target (#1116): a plain block key, or
    /// one of the virtual groups "any" / "light" (blocks of category light — torches, lamps, strips; NOT a
    /// merely glowing forge) / "base" (the placement lies inside the placer's OWN base zone).</summary>
    internal static bool BuildObjectiveMatches(string target, BlocksBeyondTheStars.Shared.Definitions.BlockDefinition placed, bool inOwnBase) => target switch
    {
        "any" => true,
        "light" => placed.Category == "light",
        "base" => inOwnBase,
        _ => target == placed.Key,
    };

    /// <summary>Test hook: simulate a player placing a block, driving any Build objectives (#1116).</summary>
    public void SimulatePlaceForTest(PlayerSession session, string blockKey, Vector3i pos)
    {
        if (_content.GetBlock(blockKey) is { } def)
        {
            OnBlockPlaced(session, def, pos);
        }
    }

    /// <summary>Test hook: simulate a player mining a block — Mine objectives advance, Build objectives
    /// must NOT regress (#1116).</summary>
    public void SimulateMineForTest(PlayerSession session, string blockKey)
        => OnBlockMined(session, blockKey, _content.GetBlock(blockKey)?.Drops ?? new List<ItemAmount>());

    /// <summary>Test hook: a mission definition's first objective, or null for an unknown mission.</summary>
    public MissionObjective? FirstObjectiveForTest(string missionId) => GetMissionDef(missionId)?.Objectives.FirstOrDefault();

    /// <summary>Test seam (#2479): every objective of a mission (a board job's whole list), or none for an unknown id.</summary>
    internal IReadOnlyList<MissionObjective> ObjectivesForTest(string missionId)
        => GetMissionDef(missionId)?.Objectives ?? (IReadOnlyList<MissionObjective>)System.Array.Empty<MissionObjective>();

    private void HandleAcceptMission(PlayerSession session, string missionId, bool fromOfficer = false)
    {
        if (IsWishMission(missionId))
        {
            MissionFail(session, missionId, "@srv.wish.talk"); // #2601: a wish is asked in person — never from the tab
            return;
        }

        var def = GetMissionDef(missionId);
        if (def is null || !def.Active)
        {
            MissionFail(session, missionId, "@srv.mission.unknown");
            return;
        }

        if (IsSettlementMission(missionId) && !fromOfficer && !NearSettlementMissionBoard(session.State)) // #4501: or from the officer
        {
            MissionFail(session, missionId, "@srv.mission.board_settlement");
            return;
        }

        if (IsStationMission(missionId) && !NearSpaceStationMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.board_station");
            return;
        }

        if (IsBaseMission(missionId) && !NearBaseMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.board_base"); // #1865
            return;
        }

        if (IsShipBoardMission(missionId) && !NearShipMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.board_ship"); // #3087
            return;
        }

        if (session.State.Missions.Any(m => m.MissionId == missionId))
        {
            MissionFail(session, missionId, "@srv.mission.accepted");
            return;
        }

        if (PoliceMissionRefusal(session.State, missionId) is { } policeWhy)
        {
            MissionFail(session, missionId, policeWhy); // #4482: one wanted robber at a time
            return;
        }

        // #1212: a chain step is accepted only when the chain rule offers it (prerequisites turned in, the
        // chain's own place, the giver's stage, board surface) — the same rule that hid it from the list.
        // #3090: a board step or a stand-alone board job taken at a base or ship board is bound to that board.
        string place = PlaceKeyFor(session.State, def);
        if (IsChainMission(def)
            && !ChainStepAvailable(session.State, def, place, AtAnyMissionBoard(session.State), viaDialog: false, null, out var why))
        {
            MissionFail(session, missionId, why);
            return;
        }

        // #2491: a stand-alone board job (supply_cables) is taken at a mission board only — the existing board texts, so an
        // older client reads a sentence, not a key. A row already held stays (turned in anywhere, as before).
        if (IsStandAloneBoardJob(def) && !StandAloneBoardJobHere(def, place, AtAnyMissionBoard(session.State)))
        {
            MissionFail(session, missionId, def.OfferAt == MissionChains.OfferAtStation ? "@srv.mission.board_station" : "@srv.mission.board_settlement");
            return;
        }

        session.State.Missions.Add(NewMissionProgress(session.State, def, place));
        ChartMissionTargets(session, def); // #3997: a travel target in another system goes on a hidden star map

        // The board's quartermaster remembers that this player took a job from them (item 14) — #3087: the ship's board
        // has no quartermaster.
        if (IsBoardMissionId(missionId) && !IsShipBoardMission(missionId))
        {
            RecordMissionAccepted(session.State, missionId, def.GiverName);
            SendNpcStandings(session); // #1118: the quartermaster's nameplate stage may just have risen
        }

        if (IsChainMission(def) && !ChainStepTakenAtHomeBoard(session, def, place)) // #3090: a home board's giver
        {
            OnChainStepAccepted(session, def, ChainGiverKey(def, place), string.IsNullOrEmpty(def.GiverName) ? ChainGiverFallbackName(place) : def.GiverName); // #1212
        }

        OnBountyAccepted(session, def); // #730/#731: persist the def + reveal a camp bounty's camp on the map

        Send(session, MissionSucceeded(session, def, MissionOutcomes.Accepted));
        SendMissionList(session);
        if (MissionAcceptCountsAsTrade(def))
        {
            RaiseGameEvent(session, GameEventKeys.MissionBoardAccepted, missionId); // #2469: the tutorial's board-job lesson (B58: board and chain ids only)
        }

        RaiseGameEvent(session, GameEventKeys.MissionAccepted, missionId); // #2465: the mission bridge
    }

    /// <summary>Whether accepting this mission is a job the player picked (#2460, B58; since #2469 it raises
    /// <c>mission:board_accepted</c>, the tutorial's board-job lesson): a job from a mission board, a chain step or a
    /// stand-alone board job (#2491: supply_cables, taken at a board only) — the dealing with people the lesson is about.
    /// The starter job first_iron can be accepted anywhere from minute one, so accepting it must not tick the lesson off
    /// before the player ever met a trader; a story character's mission is not a job either.</summary>
    internal static bool MissionAcceptCountsAsTrade(MissionDefinition def)
        => IsBoardMissionId(def.Id) || IsChainMission(def) || IsStandAloneBoardJob(def);

    /// <summary>Turns a mission in (the Missions tab's button, or #2601 a villager's wish handed over by talking). Returns
    /// true when it was turned in; false after sending the refusal.</summary>
    private bool HandleTurnInMission(PlayerSession session, string missionId, bool fromOfficer = false)
    {
        var pr = session.State.Missions.FirstOrDefault(m => m.MissionId == missionId && m.Status != MissionStatus.TurnedIn);
        var def = GetMissionDef(missionId);
        if (pr is null || def is null)
        {
            MissionFail(session, missionId, "@srv.mission.not_active");
            return false;
        }

        // #4501: or at the officer. A world the player left with a jump may still be the active one: its boards bind nobody elsewhere.
        if (OwnWorldActive(session) && IsSettlementMission(missionId) && !fromOfficer && !NearSettlementMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.return_settlement");
            return false;
        }

        if (IsStationMission(missionId) && !NearSpaceStationMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.return_station");
            return false;
        }

        if (IsBaseMission(missionId) && !NearBaseMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.return_base"); // #1865
            return false;
        }

        if (IsShipBoardMission(missionId) && !NearShipMissionBoard(session.State))
        {
            MissionFail(session, missionId, "@srv.mission.return_ship"); // #3087
            return false;
        }

        if (IsChainMission(def) && !ChainTurnInAllowed(session.State, def, pr, out var chainWhy)) // #1212
        {
            MissionFail(session, missionId, chainWhy);
            return false;
        }

        // #2601: a villager's wish is handed over in person — at the tab only next to them (a talk is next to them).
        if (IsWishMission(missionId) && !_wishTurnInByTalk && !WishGiverNear(session, missionId, out string wishGiver))
        {
            MissionFail(session, missionId, WishReturnReason(session, missionId, wishGiver)); // #2713: names the village
            return false;
        }

        SyncCampBountyProgress(session); // a camp cleared while this player was away still counts (#730)

        var pool = new MaterialPool(_content, session.State, _ship);

        for (int i = 0; i < def.Objectives.Count; i++)
        {
            var obj = def.Objectives[i];
            int have = obj.Type switch
            {
                MissionObjectiveType.Collect or MissionObjectiveType.Deliver => pool.Count(ObjectiveAmount(def, obj)), // #2958: its group
                _ => i < pr.ObjectiveProgress.Count ? pr.ObjectiveProgress[i] : 0,
            };

            if (have < obj.Required)
            {
                MissionFail(session, missionId, "@srv.mission.incomplete");
                return false;
            }
        }

        // Room for the reward before anything is consumed or the mission is closed out. A turn-in that pays
        // into a full inventory used to destroy the reward AND the delivered items, with the mission gone.
        // Refusing leaves the mission claimable, so the player just makes room and hands it in again.
        // (Depot payouts are the poster's own staked items — checked the same way inside PayoutDepot.)
        if (def.Source != MissionSource.Player && !pool.CanFit(def.Rewards))
        {
            MissionFail(session, missionId, "@inventory_full");
            return false;
        }

        // Consume Deliver items.
        foreach (var obj in def.Objectives.Where(o => o.Type == MissionObjectiveType.Deliver))
        {
            pool.Remove(new[] { ObjectiveAmount(def, obj) });
        }

        // Pay the reward.
        if (def.Source == MissionSource.Player)
        {
            PayoutDepot(missionId, pool);
            RewardMissionPoster(def, session); // the poster gets a multiple of their stake back + a notice (item 31)
        }
        else
        {
            foreach (var reward in def.Rewards)
            {
                pool.Add(reward.Item, reward.Count);
            }

            if (def.KnowledgeReward > 0)
            {
                session.State.KnowledgePoints += def.KnowledgeReward; // #1205: SendInventory below carries it
            }
        }

        int creditsPaid = PayMissionCredits(session, def); // #4238 a player's stake, #4239 a board's or a bounty's credits

        // Finalize.
        if (def.Source == MissionSource.Player)
        {
            session.State.Missions.Remove(pr);
            _missionDefs.Remove(missionId);
            _repo.DeleteMission(missionId);
        }
        else if (IsWishMission(missionId))
        {
            session.State.Missions.Remove(pr); // #2601: fulfilled — the lane moves on (standing, next villager, markers)
            OnWishTurnedIn(session, def);
        }
        else if (def.Repeatable && !IsChainMission(def))
        {
            session.State.Missions.Remove(pr); // can be accepted again
        }
        else
        {
            pr.Status = MissionStatus.TurnedIn;
        }

        _repo.SavePlayer(session.State);
        var completed = MissionSucceeded(session, def, MissionOutcomes.Completed);
        completed.Credits = creditsPaid; // #4239: the "complete" toast names the credits
        completed.Thanks = WithStoryThanks(session, def, completed.Thanks); // #4910
        Send(session, completed);
        OnAchievementMissionCompleted(session); // "Helping Hand" / "Quartermaster's Friend" (#1102)
        WorkHandedIn(session, missionId); // #4875: before the bridge, whose next step would ask for research
        RaiseGameEvent(session, GameEventKeys.MissionTurnedIn, missionId); // #2465: the mission bridge
        string settlement = SettlementOfJob(session.State, def, pr);
        ReleaseStorySettlement(session, settlement); // #4909
        if (IsBoardMissionId(missionId) && !IsShipBoardMission(missionId)) // #3087: nobody at the ship's board to call
        {
            NpcRadioOnBoardTurnIn(session, missionId, def.GiverName); // #1119: "something new on my board"
        }

        // #2475 (E21): a teaching chain (the Crystal workshop) is not story progress — the chapter-lead bonus balances it.
        if (def.CountsForStory)
        {
            RecordStoryMilestone(session); // settlement helped (mission completed) → story milestone (P3)
        }

        if (def.CountsForStory || settlement.Length > 0) // #4907: a settlement's job of any kind has a fragment to tell of
        {
            TryThreadMission(session, def, settlement.Length > 0); // P7: a matching mission thread also yields a story fragment
        }

        if (IsChainMission(def))
        {
            OnChainStepTurnedIn(session, def, pr); // #1212: the giver calls about the next step a little later
        }

        SendInventory(session);
        SendMissionList(session);
        _log.Info($"Player '{session.State.Name}' turned in mission '{missionId}'.");
        return true;
    }

    /// <summary>P7 mission threading: if the completed mission matches one of the active story's threads, award
    /// its story fragment (deduped by key like any net-fragment find, so it lands at most once + advances the
    /// arc). Silently does nothing with no story / no matching thread. The player who turned the mission in gets
    /// the fragment the way every other source hands one over (#2460, B45): the reader opens with its archive text
    /// and the Story tab marks it new — before, the find was recorded silently. Only a NEW find opens the reader;
    /// the thread matches every settlement job, and a re-read on each turn-in would be noise.</summary>
    private void TryThreadMission(PlayerSession? session, BlocksBeyondTheStars.Shared.Missions.MissionDefinition def, bool fromSettlement = false)
    {
        if (_story is null || def is null)
        {
            return;
        }

        foreach (var thread in _story.MissionThreads)
        {
            if (string.IsNullOrEmpty(thread.FragmentKey) || !ThreadMatches(thread, def, fromSettlement))
            {
                continue;
            }

            bool newFind = !_storyState.FoundFragmentKeys.Contains(thread.FragmentKey);
            if (newFind && session is not null && _story.Fragments.FirstOrDefault(f => f.Key == thread.FragmentKey) is { } frag)
            {
                Send(session, new NetFragmentRevealed { Category = frag.Category, TextKey = frag.TextKey });
            }

            RaiseGameEvent(session, GameEventKeys.StoryFragment, thread.FragmentKey); // #2465 (null session: nothing; #2475: first)
            RecordStoryFragment(thread.FragmentKey); // deduped + advances the arc + broadcasts the meter
        }
    }

    /// <summary>Test hook: thread a completed mission by its type key (mirrors a turn-in).</summary>
    public void TryThreadMissionForTest(string nameKey)
        => TryThreadMission(null, new BlocksBeyondTheStars.Shared.Missions.MissionDefinition { Id = nameKey, NameKey = nameKey });

    /// <summary>Test hook: thread a mission as turned in by this player (mirrors a turn-in, reader included).</summary>
    public void TryThreadMissionForTest(string playerId, string nameKey)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            TryThreadMission(session, new BlocksBeyondTheStars.Shared.Missions.MissionDefinition { Id = nameKey, NameKey = nameKey });
        }
    }

    // Player mission titles/descriptions are broadcast verbatim to other players, so strip control
    // characters (CR/LF/ANSI) before truncating — same treatment as chat and labels (audit 2026-07-05).
    private static string Truncate(string? s, int max)
    {
        string clean = StripControlChars(s);
        return clean.Length <= max ? clean : clean.Substring(0, max);
    }

    private const int MaxPlayerMissions = 10;     // active player-created missions per creator
    private const int MaxMissionParts = 8;         // objectives / rewards a single mission may carry
    private const int MaxMissionTitleLength = 80;
    private const int MaxMissionDescriptionLength = 500;

    private void HandleCreateMission(PlayerSession session, CreateMissionIntent intent)
    {
        // Anti-spam caps: a client could otherwise mint unbounded persisted missions with megabyte strings and
        // huge objective/reward lists (store bloat + broadcast amplification in MissionList).
        int mine = 0;
        foreach (var d in _missionDefs.Values)
        {
            if (d.Source == MissionSource.Player && d.CreatorId == session.State.PlayerId && d.Active)
            {
                mine++;
            }
        }

        if (mine >= MaxPlayerMissions)
        {
            MissionFail(session, "", "@srv.mission.too_many:" + MaxPlayerMissions);
            return;
        }

        if (intent.Objectives.Length > MaxMissionParts || intent.Rewards.Length > MaxMissionParts)
        {
            MissionFail(session, "", "@srv.mission.too_many_parts:" + MaxMissionParts);
            return;
        }

        var objectives = new List<MissionObjective>();
        foreach (var o in intent.Objectives)
        {
            if (!Enum.TryParse<MissionObjectiveType>(o.Type, ignoreCase: true, out var type) ||
                type is not (MissionObjectiveType.Collect or MissionObjectiveType.Mine
                    or MissionObjectiveType.Deliver or MissionObjectiveType.Travel or MissionObjectiveType.Scan))
            {
                MissionFail(session, "", "@srv.mission.bad_objective:" + o.Type);
                return;
            }

            bool valid = type switch
            {
                MissionObjectiveType.Mine => _content.GetBlock(o.Target) is not null,
                MissionObjectiveType.Travel => !string.IsNullOrWhiteSpace(o.Target), // a body id/name
                MissionObjectiveType.Scan => ScanTargets.IsValid(o.Target, k => _content.GetBlock(k) is not null), // #1205
                _ => _content.GetItem(o.Target) is not null,
            };
            if (!valid || o.Required < 1)
            {
                MissionFail(session, "", "@srv.mission.bad_target:" + o.Target);
                return;
            }

            objectives.Add(new MissionObjective { Type = type, Target = o.Target, Required = o.Required });
        }

        if (objectives.Count == 0)
        {
            MissionFail(session, "", "@srv.mission.need_objective");
            return;
        }

        var rewards = new List<ItemAmount>();
        foreach (var r in intent.Rewards)
        {
            if (_content.GetItem(r.Item) is null || r.Count < 1)
            {
                MissionFail(session, "", "@srv.mission.bad_reward:" + r.Item);
                return;
            }

            rewards.Add(new ItemAmount(r.Item, r.Count));
        }

        // The creator must own and deposit the reward items.
        var pool = new MaterialPool(_content, session.State, _ship);
        if (!pool.Has(rewards))
        {
            MissionFail(session, "", "@srv.mission.no_rewards");
            return;
        }

        // #4238: a credit stake beside the items — capped per mission, refused (nothing taken) when the wallet or the day's
        // budget cannot carry it.
        int stake = ClampMissionStake(intent.Credits);
        if (MissionStakeRefusal(session.State, stake) is { } stakeRefusal)
        {
            MissionFail(session, "", stakeRefusal);
            return;
        }

        var id = "pm_" + Guid.NewGuid().ToString("N");
        var def = new MissionDefinition
        {
            Id = id,
            Source = MissionSource.Player,
            CreatorId = session.State.PlayerId,
            Title = Truncate(intent.Title, MaxMissionTitleLength),
            Description = Truncate(intent.Description, MaxMissionDescriptionLength),
            Objectives = objectives,
            Rewards = rewards,
            Active = true,
            Repeatable = false,
        };

        pool.Remove(rewards);
        _repo.SaveContainer(new StoredContainer
        {
            Id = "depot_" + id,
            Planet = DepotPlanet,
            Kind = "reward_depot",
            Position = Vector3i.Zero,
            Items = rewards.Select(r => new ItemStack(r.Item, r.Count)).ToList(),
        });
        TakeMissionStake(session.State, def, stake); // #4238: held with the mission — saved with it just below
        _repo.SaveMission(def);
        _missionDefs[id] = def;

        Send(session, MissionSucceeded(session, def, MissionOutcomes.Posted));
        SendInventory(session);
        SendMissionList(session);
        _log.Info($"Player '{session.State.Name}' created mission '{id}'.");
    }

    /// <summary>Stake-with-multiplier payout (item 31): when someone ELSE completes a player's posted mission,
    /// the poster gets a multiple of their staked reward back (created — a return on a fulfilled contract) plus
    /// an in-game notice. Self-completion earns no bonus, so you can't mint items off your own mission. The payout itself
    /// (<c>RewardMissionPoster</c>, #4238 with the staked credits) is in GameServerMissionCredits.cs.</summary>
    private const float MissionPosterReturn = 1.5f;

    private void PayoutDepot(string missionId, MaterialPool pool)
    {
        var depot = _repo.ListContainers(DepotPlanet).FirstOrDefault(c => c.Id == "depot_" + missionId);
        if (depot is null)
        {
            return;
        }

        foreach (var item in depot.Items)
        {
            pool.Add(item.Item, item.Count);
        }

        _repo.DeleteContainer(depot.Id);
    }

    // ---- Mission-giver boards: never run dry (item 13) ----
    // A giver offers an endless, deterministic sequence of procedural missions (slot 0,1,2,…). A player is
    // always shown the lowest BoardWindow slots they haven't taken yet, so the board never empties; the slots
    // are coined deterministically from (boardKey, slot) so they survive a reload without being persisted.
    // #2688/#2693: the rolls seed from the mixed hash with the world seed (BoardRng); ids a player took before that
    // keep the old rolls on their old ids (see GameServerSettlementKeys.cs).

    private const int BoardWindow = 3;

    // #427: mission templates already reported as referencing a missing item.
    private readonly HashSet<string> _warnedMissionTemplates = new(StringComparer.Ordinal);

    private static readonly (string Need, int Target, string Reward, int RewardN)[] GiverMissionTemplates =
    {
        ("iron_ore", 10, "iron_plate", 3),
        ("carbon", 8, "cable", 2),
        ("silicate", 8, "energy_cell_1", 1),
        ("copper_ore", 10, "cable", 3),
        ("crystal", 5, "titanium_plate", 2),
        ("titanium_ore", 6, "titanium_plate", 2),
        ("data_fragment", 3, "medpack", 1),
    };

    // Build missions (#1116): a builder's assignment beside the delivery jobs. Targets are either a block
    // key or one of three virtual groups the place hook understands: "any" (any block), "light" (category
    // "light" — torches/lamps, NOT a merely glowing forge), "base" (inside the player's OWN base zone).
    // Own deterministic slot sequence (id prefix "…b<slot>") so the existing gather rolls stay untouched —
    // re-seeding those would morph missions players already hold across the update.
    private static readonly (string Target, int Count, string Reward, int RewardN, string Key)[] BuildMissionTemplates =
    {
        ("any", 20, "medpack", 1, "shelter"),                // raise a shelter — 20 blocks, any kind
        ("light", 6, "energy_cell_1", 2, "light"),           // light the camp — 6 light blocks
        ("radio_beacon", 1, "titanium_plate", 2, "beacon"),  // raise a beacon the settlement can steer by
        ("base", 15, "glass", 8, "home"),                    // extend your own base — 15 blocks in its zone
    };

    // Scan (survey) missions (#1205): the explorer's assignment beside the deliveries and the build job. The
    // target is a ScanTargets expression; FirstOnly marks the "discover" flavour (new Codex entries only).
    // A template may carry a world condition (no runes mission on a world without monuments, no hostile-watch
    // without a hostile species) — evaluated once per coining, deterministic per world. Own slot stream
    // ("…s<slot>", rng "scanmission"), so the gather/build rolls players already hold stay untouched.
    private static readonly (string Target, int Count, bool FirstOnly, string Reward, int RewardN, int Knowledge, string Key)[] ScanMissionTemplates =
    {
        ("creature:any", 3, false, "medpack", 1, 3, "wildlife"),        // survey the wildlife — any three creature scans
        ("creature:hostile", 1, false, "energy_cell_1", 2, 4, "hostile"), // hostile watch — one scan of a hostile species
        ("monument:any", 1, false, "titanium_plate", 2, 4, "runes"),     // read the stones — scan a monument's runes
        ("flora:any", 2, true, "glass", 4, 3, "botany"),                 // botany — DISCOVER two plant species
    };

    private static readonly (string Target, int Count, bool FirstOnly, string Reward, int RewardN, int Knowledge, string Key)[] StationScanMissionTemplates =
    {
        ("asteroid", 3, false, "data_fragment", 2, 3, "asteroids"),      // asteroid survey — three ship-scanner readings
    };

    /// <summary>Whether a "scan a hostile creature" objective can be met here at all (#1303): the world's
    /// species roster must hold a hostile species AND the rules must actually put hostiles out there — with
    /// <c>PlanetEnemies Off</c> or outside Survival the hostile wildlife stands down, so a "hostile watch"
    /// order would be a promise the world cannot keep.</summary>
    private bool HostileScanFeasible => PlanetEnemiesActive && _speciesRoster.Any(sp => sp.Hostile && sp.Id != SreekmakraSpeciesId); // the shapeshifter hides

    /// <summary>Whether a scan template can be completed on this world at all (#1205) — a template that could
    /// never finish would be a broken promise on the board.</summary>
    private bool ScanTemplateAvailable(string key) => key switch
    {
        "hostile" => HostileScanFeasible,
        "runes" => _monuments.Count > 0,
        "botany" => _floraSpeciesByBlock.Count >= 2,
        _ => true,
    };

    /// <summary>Test/inspection: whether a scan board template would be offered on this world (#1205/#1303).</summary>
    public bool ScanTemplateAvailableForTest(string key) => ScanTemplateAvailable(key);

    /// <summary>Deterministically coins one SCAN board mission for a slot (#1205) — same stability contract as
    /// <see cref="BuildBoardMission"/>: rng stream "scanmission", the world-eligible templates only, settlement
    /// boards draw from the planet pool, station boards from the space pool.</summary>
    private MissionDefinition BuildBoardScanMission(string id, string boardKey, int slot, string giverName, bool station, bool legacy = false)
    {
        var rng = BoardRng(boardKey, "scanmission", slot, legacy);
        var pool = station ? StationScanMissionTemplates : ScanMissionTemplates;
        var eligible = new List<(string Target, int Count, bool FirstOnly, string Reward, int RewardN, int Knowledge, string Key)>();
        foreach (var t in pool)
        {
            if (ScanTemplateAvailable(t.Key) && _content.GetItem(t.Reward) is not null)
            {
                eligible.Add(t);
            }
        }

        if (eligible.Count == 0)
        {
            if (_warnedMissionTemplates.Add("scan:none:" + (station ? "station" : "settlement")))
            {
                _log.Warn("No scan mission template is completable here; falling back to the wildlife survey.");
            }

            eligible.Add(ScanMissionTemplates[0]);
        }

        var tpl = eligible[rng.Next(eligible.Count)];
        string scope = station ? "station" : "settlement";
        return new MissionDefinition
        {
            Id = id,
            Source = MissionSource.System,
            NameKey = $"mission.{scope}.scan_{tpl.Key}.title",
            DescriptionKey = $"mission.{scope}.scan_{tpl.Key}.desc",
            GiverName = giverName,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Scan, Target = tpl.Target, Required = tpl.Count, FirstOnly = tpl.FirstOnly } },
            Rewards = { new ItemAmount(tpl.Reward, tpl.RewardN) },
            KnowledgeReward = tpl.Knowledge,
            Active = true,
        };
    }

    /// <summary>Deterministically coins one BUILD board mission for a slot (#1116) — same stability contract
    /// as <see cref="BuildBoardMission"/>, separate rng stream ("buildmission") and template pool.</summary>
    private MissionDefinition BuildBoardBuildMission(string id, string boardKey, int slot, string giverName, bool legacy = false)
    {
        var rng = BoardRng(boardKey, "buildmission", slot, legacy);
        var tpl = BuildMissionTemplates[rng.Next(BuildMissionTemplates.Length)];
        if (_content.GetItem(tpl.Reward) is null)
        {
            if (_warnedMissionTemplates.Add("build:" + tpl.Key))
            {
                _log.Warn($"Build mission template '{tpl.Key}' rewards an unknown item '{tpl.Reward}'; falling back to template 0 ('{BuildMissionTemplates[0].Key}').");
            }

            tpl = BuildMissionTemplates[0];
        }

        int required = tpl.Count > 4 ? System.Math.Max(4, tpl.Count + rng.Next(-3, 5)) : tpl.Count;
        return new MissionDefinition
        {
            Id = id,
            Source = MissionSource.System,
            NameKey = $"mission.settlement.build_{tpl.Key}.title",
            DescriptionKey = $"mission.settlement.build_{tpl.Key}.desc",
            GiverName = giverName,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Build, Target = tpl.Target, Required = required } },
            Rewards = { new ItemAmount(tpl.Reward, tpl.RewardN) },
            Active = true,
        };
    }

    /// <summary>Called when a player places a block, to advance any matching Build objectives (#1116). The
    /// mirror of <see cref="OnBlockMined"/> — and deliberately increment-only: mining a block back out never
    /// regresses a build objective (a builder rearranging their work must not lose credit).</summary>
    private void OnBlockPlaced(PlayerSession session, BlocksBeyondTheStars.Shared.Definitions.BlockDefinition placed, Vector3i pos)
    {
        foreach (var pr in session.State.Missions)
        {
            if (pr.Status != MissionStatus.Active)
            {
                continue;
            }

            var def = GetMissionDef(pr.MissionId);
            if (def is null)
            {
                continue;
            }

            for (int i = 0; i < def.Objectives.Count && i < pr.ObjectiveProgress.Count; i++)
            {
                var obj = def.Objectives[i];
                if (obj.Type != MissionObjectiveType.Build || pr.ObjectiveProgress[i] >= obj.Required)
                {
                    continue;
                }

                if (BuildObjectiveMatches(obj.Target, placed, InOwnBaseZone(session.State.PlayerId, pos)))
                {
                    pr.ObjectiveProgress[i]++;
                }
            }
        }
    }

    /// <summary>A mission-giver's coined name, deterministic per board so it matches the quartermaster NPC. The classic
    /// coinage (bit-identical forever: it names people players know) — a settlement's giver goes through
    /// <see cref="SettlementGiverNameFor"/>, which keeps it below generation 26 and coins per place from it (#2698), and a
    /// station's through <see cref="StationGiverNameFor"/>, which keeps it below generation 27 and seeds it with the world
    /// from it (#2739).</summary>
    private static string CoinGiverName(string boardKey)
        => BlocksBeyondTheStars.WorldGeneration.NameGenerator.Person(new System.Random(unchecked((int)WorldGenerator.StableHash("giver:" + boardKey))));

    /// <summary>Deterministically coins one board mission for a slot (stable across reloads, no persistence).
    /// <paramref name="legacy"/>: the pre-#2688 roll, for an id a player took before the update.</summary>
    private MissionDefinition BuildBoardMission(string id, string boardKey, int slot, string giverName, bool legacy = false)
    {
        var rng = BoardRng(boardKey, "mission", slot, legacy);
        var tpl = GiverMissionTemplates[rng.Next(GiverMissionTemplates.Length)];
        // Fall back to the first template if a content item is missing — and say so (#427): the templates are
        // code, not validated content, so a renamed item would otherwise silently collapse every board onto
        // template 0. Warned once per template, not per coined mission.
        if (_content.GetItem(tpl.Need) is null || _content.GetItem(tpl.Reward) is null)
        {
            if (_warnedMissionTemplates.Add(tpl.Need + ">" + tpl.Reward))
            {
                _log.Warn($"Board mission template '{tpl.Need}' → '{tpl.Reward}' references an unknown item; falling back to template 0 ('{GiverMissionTemplates[0].Need}').");
            }

            tpl = GiverMissionTemplates[0];
        }

        int required = System.Math.Max(3, tpl.Target + rng.Next(-2, 4));
        int rewardN = System.Math.Max(1, tpl.RewardN + rng.Next(0, 2));
        return WithBoardStory(new MissionDefinition // #3180: who needs it, why, and the thank-you — per item and place
        {
            Id = id,
            Source = MissionSource.System,
            GiverName = giverName,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Deliver, Target = tpl.Need, Required = required } },
            Rewards = { new ItemAmount(tpl.Reward, rewardN) },
            Active = true,
        });
    }

    /// <summary>Which procedural pool a board slot stream draws from: the gather deliveries, the build job
    /// (#1116) or the scan survey (#1205, settlement or station flavour).</summary>
    private enum BoardSlotKind { Gather, Build, Scan, StationScan, ShipCargo }

    /// <summary>Tops a giver board up so the player always sees BoardWindow available missions: regenerates the
    /// defs for any board mission they currently hold (so it survives reload) and the next un-taken slots.
    /// Collects the ids this board currently offers into <paramref name="currentBoardIds"/>. A <paramref name="legacy"/>
    /// stream (#2688/#2693: ids from before the new rolls, <c>window: 0</c>) only re-coins what the player holds.</summary>
    private void EnsureBoardWindow(PlayerState player, string idPrefix, string boardKey, HashSet<string> idSet, string giverName, HashSet<string> currentBoardIds, BoardSlotKind kind = BoardSlotKind.Gather, int window = BoardWindow, bool legacy = false)
    {
        // NOTE (#1116/#1205): the gather parse below also sees build/scan ids ("…b3"/"…s0" fail int.TryParse and
        // are skipped), and vice versa — the sequences share a board but never each other's slots. The same holds for a
        // station/base board's new stream ("…m3", #2688) seen from its old one.
        MissionDefinition Coin(string id, int slot) => kind switch
        {
            BoardSlotKind.Build => BuildBoardBuildMission(id, boardKey, slot, giverName, legacy),
            BoardSlotKind.Scan => BuildBoardScanMission(id, boardKey, slot, giverName, station: false, legacy),
            BoardSlotKind.StationScan => BuildBoardScanMission(id, boardKey, slot, giverName, station: true, legacy),
            BoardSlotKind.ShipCargo => BuildBoardMission(id, boardKey, slot, giverName, legacy), // #3087: its id picks the ship's texts (#3180)
            _ => BuildBoardMission(id, boardKey, slot, giverName, legacy),
        };

        var taken = new HashSet<int>();
        foreach (var m in player.Missions)
        {
            if (!m.MissionId.StartsWith(idPrefix) || !int.TryParse(m.MissionId[idPrefix.Length..], out var s))
            {
                continue;
            }

            taken.Add(s);
            if (m.Status != MissionStatus.TurnedIn && !_missionDefs.ContainsKey(m.MissionId))
            {
                _missionDefs[m.MissionId] = Coin(m.MissionId, s); // turn-in-able after reload
            }

            idSet.Add(m.MissionId);
            currentBoardIds.Add(m.MissionId);
        }

        int offered = 0;
        for (int slot = 0; offered < window && slot <= taken.Count + window; slot++)
        {
            if (taken.Contains(slot))
            {
                continue;
            }

            string id = idPrefix + slot;
            if (!_missionDefs.ContainsKey(id))
            {
                _missionDefs[id] = Coin(id, slot);
            }

            idSet.Add(id);
            currentBoardIds.Add(id);
            offered++;
        }
    }

    /// <summary>Whether a settlement hands out jobs: inhabited, with a mission board (a ruin and a small hamlet have none).</summary>
    private static bool HasMissionBoard(SettlementInstance s)
        => !s.Ruined && !string.IsNullOrEmpty(s.Name) && s.Markers.Any(m => m.Type == "mission_board");

    /// <summary>Keeps the mission board(s) the player is standing at stocked — each inhabited settlement on the
    /// world has its own board, so only the one(s) in reach refill + offer their missions.</summary>
    private void EnsureSettlementWindow(PlayerState player, HashSet<string> currentBoardIds)
    {
        foreach (var s in _settlements)
        {
            if (!HasMissionBoard(s))
            {
                continue;
            }

            // Only the settlement the player is currently in refills + offers its board missions (so settlement
            // B's jobs don't show while you're standing in settlement A).
            if (!PlayerInSettlement(player, s))
            {
                continue;
            }

            // #2693: the board lives under the settlement's body-aware key, and its rolls are seeded per world (#2688);
            // what the player took under the old name-only key is still coined from the old rolls.
            string key = SettlementPlaceKey(s);
            string prefix = key + "_";
            string giver = SettlementGiverName(s);
            EnsureLegacyBoardStreams(player, LegacySettlementBoardPrefix(s.Name), s.Name, s.MissionIds, giver, currentBoardIds, station: false, withBuild: true);
            EnsureBoardWindow(player, prefix, key, s.MissionIds, giver, currentBoardIds);
            EnsureBoardWindow(player, prefix + "b", key, s.MissionIds, giver, currentBoardIds, BoardSlotKind.Build, window: 1); // #1116: one build job beside the deliveries
            EnsureBoardWindow(player, prefix + "s", key, s.MissionIds, giver, currentBoardIds, BoardSlotKind.Scan, window: 1);  // #1205: one survey job
            EnsureBigOrders(player, prefix, key, s.MissionIds, giver, currentBoardIds, station: false); // #1212: every 3 turn-ins a 2-step big order
            EnsureCampBounties(player, prefix, key, s, currentBoardIds); // #730: an uncleared camp puts a bounty on the board
            EnsurePoliceMission(player, key, s, currentBoardIds); // #4482: a police station puts a wanted robber on it
        }
    }

    /// <summary>Keeps the boarded station's mission board stocked for this player.</summary>
    private void EnsureStationWindow(PlayerState player, HashSet<string> currentBoardIds)
    {
        if (!_boardedStation.TryGetValue(player.PlayerId, out var stationId))
        {
            return;
        }

        // The station keeps its place key (a station id is unique already, #2693); its new jobs run on their own id stream
        // with world-seeded rolls (#2688), next to the old stream whose held jobs keep the old rolls.
        string prefix = StationBoardPrefix(stationId);
        string giver = StationGiverName(stationId); // #2739: world-seeded from generation 27
        EnsureLegacyBoardStreams(player, prefix, stationId, _stationMissionIds, giver, currentBoardIds, station: true, withBuild: false);
        string rolls = prefix + MixedRollsInfix;
        var (deliveries, surveys) = StationBoardWindows(stationId); // the lively places: a purpose shows more of its kind of job
        EnsureBoardWindow(player, rolls, stationId, _stationMissionIds, giver, currentBoardIds, window: deliveries);
        EnsureBoardWindow(player, rolls + "s", stationId, _stationMissionIds, giver, currentBoardIds, BoardSlotKind.StationScan, window: surveys); // #1205: asteroid survey
        EnsureBigOrders(player, rolls, stationId, _stationMissionIds, giver, currentBoardIds, station: true); // #1212
        EnsureStationBounty(prefix, stationId, currentBoardIds); // #731: pirate space puts a raider bounty on the board (one id per station)
    }

    /// <summary>A board (giver) mission id — settlement, station, base or (#3087) ship board — vs. a system/player mission.</summary>
    private static bool IsBoardMissionId(string id)
        => id.StartsWith("settle_") || id.StartsWith("station_") || IsBaseMission(id) || IsShipBoardMission(id);

    /// <summary>Seeds a giver board's first window (slots 0..BoardWindow-1) at stamp time, so the board offers
    /// missions even before any player has opened the list; the per-player window then slides as they take them.</summary>
    private void StockBoard(string idPrefix, string boardKey, HashSet<string> idSet, string giverName, bool withBuild = false)
    {
        for (int slot = 0; slot < BoardWindow; slot++)
        {
            string id = idPrefix + slot;
            if (!_missionDefs.ContainsKey(id))
            {
                _missionDefs[id] = BuildBoardMission(id, boardKey, slot, giverName);
            }

            idSet.Add(id);
        }

        if (withBuild)
        {
            string id = idPrefix + "b0"; // #1116: settlement boards open with one build job on offer
            if (!_missionDefs.ContainsKey(id))
            {
                _missionDefs[id] = BuildBoardBuildMission(id, boardKey, 0, giverName);
            }

            idSet.Add(id);
        }

        // #1205: every board opens with one survey job — settlements survey their planet, stations the belt.
        string scanId = idPrefix + "s0";
        if (!_missionDefs.ContainsKey(scanId))
        {
            _missionDefs[scanId] = BuildBoardScanMission(scanId, boardKey, 0, giverName, station: !withBuild);
        }

        idSet.Add(scanId);
    }

    private void SendMissionList(PlayerSession session)
    {
        var player = session.State;
        var pool = new MaterialPool(_content, player, _ship);

        // Refill the giver boards the player can reach so they never run dry (item 13); only the boards the
        // player is currently at offer their (board) missions — others (left behind) aren't shown.
        var currentBoardIds = new HashSet<string>();
        EnsureSettlementWindow(player, currentBoardIds);
        EnsureStationWindow(player, currentBoardIds);
        EnsureBaseWindow(player, currentBoardIds); // #1865: the mission board at home
        EnsureShipBoardWindow(player, currentBoardIds); // #3087: the mission board in the own ship
        SyncCampBountyProgress(session); // held camp bounties whose camp fell while away complete here (#730)

        var available = new List<NetMission>();
        foreach (var def in AvailableMissionsFor(player, currentBoardIds)) // board scoping + the chain rule (#1212)
        {
            if (IsBoardMissionId(def.Id))
            {
                RequestBoardMissionText(session, def); // L3: flavour text generates off-thread, refreshes when ready
            }

            available.Add(BuildNetMission(def, null, pool, session.Locale));
        }

        var active = new List<NetMission>();
        foreach (var pr in player.Missions.Where(m => m.Status is MissionStatus.Active or MissionStatus.Completed))
        {
            var def = GetMissionDef(pr.MissionId);
            if (def is not null)
            {
                active.Add(BuildNetMission(def, pr, pool, session.Locale, session));
            }
        }

        Send(session, new MissionList { Available = available.ToArray(), Active = active.ToArray() });

        // Opening a settlement/station mission board greets the nearby quartermaster (item 15); a no-op aboard
        // ship or anywhere no quartermaster is in reach.
        GreetBoardQuartermaster(session);
    }

    private NetMission BuildNetMission(MissionDefinition def, MissionProgress? pr, MaterialPool pool, string locale, PlayerSession? session = null)
    {
        var objectives = new NetMissionObjective[def.Objectives.Count];
        for (int i = 0; i < def.Objectives.Count; i++)
        {
            var obj = def.Objectives[i];
            int progress = obj.Type switch
            {
                MissionObjectiveType.Collect or MissionObjectiveType.Deliver => System.Math.Min(obj.Required, pool.Count(ObjectiveAmount(def, obj))),
                _ => pr is not null && i < pr.ObjectiveProgress.Count ? pr.ObjectiveProgress[i] : 0,
            };

            objectives[i] = new NetMissionObjective
            {
                Type = obj.Type.ToString(),
                Target = obj.Target,
                Required = obj.Required,
                Progress = progress,
            };
        }

        bool isPlayer = def.Source == MissionSource.Player;

        // L3: a generated flavour text (in the player's locale) overrides the static board keys; #3180: so does a delivery's
        // authored story, sent as display text with its giver filled in.
        var llmText = BoardPostingText(def, locale);

        // #2601: a villager's wish reads "A wish from Tomas" and their own words (free text, never a board key).
        bool wish = IsWishMission(def.Id) && session is not null;
        var (placeName, placeMarker) = wish ? WishPlaceOf(session!.State, def.Id) : (string.Empty, string.Empty); // #2714

        return new NetMission
        {
            Id = def.Id,
            Source = def.Source.ToString(),
            // System/admin missions carry localization keys; player missions and L3 texts carry free text.
            Title = wish ? WishTitle(locale, def) : llmText?.Title ?? (isPlayer ? def.Title : def.NameKey),
            Description = wish ? WishDescription(session!, def) : llmText?.Description ?? (isPlayer ? def.Description : def.DescriptionKey),
            FreeText = isPlayer || llmText is not null || wish,
            Status = pr?.Status.ToString() ?? "Available",
            Objectives = objectives,
            Rewards = def.Rewards.Select(r => new NetReward { Item = r.Item, Count = r.Count }).ToArray(),
            KnowledgeReward = def.KnowledgeReward,
            CreditReward = MissionCreditReward(def), // #4238 a player's stake, #4239 a board's or a bounty's credits
            ChainStep = def.Step,
            ChainLength = IsChainMission(def) ? ChainLength(def.ChainId) : 0, // #1212: "Part 2 of 4"
            GiverName = def.GiverName,
            PlaceName = placeName,          // #2714: the giver's village …
            PlaceMarkerId = placeMarker,    // … and its map marker (distance + "Navigate" on its body)
        };
    }

    /// <summary>Number of steps in a chain = the highest step among its registered definitions (#1212).</summary>
    private int ChainLength(string chainId)
    {
        int max = 0;
        foreach (var d in _missionDefs.Values)
        {
            if (d.ChainId == chainId && d.Step > max)
            {
                max = d.Step;
            }
        }

        return max;
    }

    private void MissionFail(PlayerSession session, string missionId, string reason)
        => Send(session, new MissionResult { Success = false, MissionId = missionId, Reason = reason });

    /// <summary>A success result for the client's toast (#2462, B24): what happened — accepted, turned in, posted —
    /// and the mission's title by the same rule as the mission list (a locale key, or display text for player
    /// missions and generated board texts). The toast used to read "Mission '&lt;raw id&gt;' complete!" in English for
    /// all three, the accept included.</summary>
    private MissionResult MissionSucceeded(PlayerSession session, MissionDefinition def, string outcome)
    {
        bool isPlayer = def.Source == MissionSource.Player;
        var llmText = BoardPostingText(def, session.Locale); // L3 text or (#3180) the authored story
        bool wish = IsWishMission(def.Id); // #2601: "A wish from Tomas"
        return new MissionResult
        {
            Success = true,
            MissionId = def.Id,
            Outcome = outcome,
            Title = wish ? WishTitle(session.Locale, def) : llmText?.Title ?? (isPlayer ? def.Title : def.NameKey),
            FreeText = isPlayer || llmText is not null || wish,
            Thanks = outcome == MissionOutcomes.Completed ? MissionThanksText(def, session.Locale) : string.Empty, // #3180
        };
    }

    /// <summary>#4910: the hand-in's toast says when the job moved the story on, in the player's language.</summary>
    private string WithStoryThanks(PlayerSession session, MissionDefinition def, string thanks)
        => !def.CountsForStory || !StoryCounts || !StoryTrackStarted(session) || _storyState.GuardianDefeated ? thanks
            : (thanks + " " + Localize(session.Locale, "srv.mission.counts_for_story")).TrimStart();

    /// <summary>The board (giver) mission ids currently available to a player — runs the giver window so it
    /// reflects the never-run-dry refill (test/inspection).</summary>
    public IReadOnlyList<string> AvailableBoardMissions(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return System.Array.Empty<string>();
        }

        var ids = new HashSet<string>();
        EnsureSettlementWindow(session.State, ids);
        EnsureStationWindow(session.State, ids);
        return ids.Where(id => session.State.Missions.All(m => m.MissionId != id)).ToList();
    }

    /// <summary>The mission-giver name coined for a mission (test/inspection); empty for non-board missions.</summary>
    public string MissionGiverName(string missionId) => GetMissionDef(missionId)?.GiverName ?? string.Empty;

    /// <summary>Accepts a mission for a player (used by local play / tests).</summary>
    public void AcceptMission(string playerId, string missionId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleAcceptMission(session, missionId);
        }
    }

    /// <summary>Turns in a mission for a player (used by local play / tests).</summary>
    public void TurnInMission(string playerId, string missionId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleTurnInMission(session, missionId);
        }
    }
}
