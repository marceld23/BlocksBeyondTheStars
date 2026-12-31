// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the next goal is chosen from (#4839). Every fact is something this player can do in this world, by the same rules the
/// deed itself goes by: what the server would refuse is not in here. No world scan: only lists the server holds anyway.
/// </summary>
public sealed partial class GameServer
{
    private static readonly HashSet<string> NoBoardHere = new();

    private NextGoalFacts NextGoalFactsOf(PlayerSession s)
    {
        var facts = new NextGoalFacts();
        WithWorld(s.CurrentLocationId, () => ReadGoalFacts(s, facts));
        return facts;
    }

    private void ReadGoalFacts(PlayerSession s, NextGoalFacts facts)
    {
        var p = s.State;
        bool costs = Rules.CraftingCostsMaterialsFor(p.ModeOverride);
        bool onWorld = !InSpace(p.PlayerId) && OwnWorldActive(s);
        facts.Relaxed = !costs || _storyState.GuardianDefeated;
        facts.TrainingWaits = TutorialPackRunning(s) && !OnFoot(s);
        ReadHeldMissions(s, facts, onWorld);
        if (!facts.Relaxed)
        {
            facts.Offer = OfferedAnywhere(s, onWorld);
            ReadVillage(s, facts, onWorld);
        }

        if (costs)
        {
            if (_guidedPathSystem.ViewOf(s) is { } view)
            {
                ReadPathGoals(s, view, facts); // #4871
            }
            else
            {
                facts.Blueprint = UsefulBlueprint(s);
                ReadCraft(s, facts);
            }
        }

        ReadPlacesToFlyTo(s, facts);
        facts.MayFoundBase = !_bases.Any(b => b.OwnerId == p.PlayerId);
    }

    // ---------------- Missions ----------------

    private void ReadHeldMissions(PlayerSession s, NextGoalFacts facts, bool onWorld)
    {
        var ship = ShipOf(s);
        var here = new MaterialPool(_content, s.State, ship);
        var carried = MaterialPool.WithoutHold(_content, s.State);
        var withHold = MaterialPool.WithParkedHold(_content, s.State, ship);
        foreach (var held in s.State.Missions)
        {
            if (held.Status is not (MissionStatus.Active or MissionStatus.Completed) || GetMissionDef(held.MissionId) is not { } def)
            {
                continue;
            }

            // A board or a person away from the ship takes only what the player has on them, the board in the ship also what is in
            // the hold, and the Missions tab the hold only while they are aboard.
            var place = HandInPlaceOf(s, def, held, onWorld);
            var pool = place.InShip ? s.State.AboardShip ? here : withHold : place.At.Length > 0 ? carried : here;
            int open = OpenObjectiveOf(def, held, pool, withHold, out int have, out bool inHold);
            if (open < 0)
            {
                facts.Missions.Add(new GoalMission(def.Id, MissionTitleFor(s, def), true, HandInAt: place.At, HandInHere: place.Here,
                    Spot: place.Spot, SpotName: place.Village));
            }
            else if (inHold || MissionPossible(s, def, onWorld))
            {
                var objective = def.Objectives[open];
                facts.Missions.Add(new GoalMission(def.Id, MissionTitleFor(s, def), false, objective.Type,
                    ObjectiveTextFor(s.Locale, objective), have, objective.Required, HandInHere: place.Here, InHold: inHold));
            }
        }
    }

    /// <summary>The first objective that is not done, or -1 when only the hand-in is missing. Goods the ship's hold has
    /// (<paramref name="withHold"/>) are fetched last: <paramref name="inHold"/>.</summary>
    private int OpenObjectiveOf(MissionDefinition def, MissionProgress held, MaterialPool pool, MaterialPool withHold, out int have, out bool inHold)
    {
        int fetch = -1;
        int carried = 0;
        inHold = false;
        for (int i = 0; i < def.Objectives.Count; i++)
        {
            var o = def.Objectives[i];
            bool goods = o.Type is MissionObjectiveType.Collect or MissionObjectiveType.Deliver;
            have = goods ? pool.Count(ObjectiveAmount(def, o)) : i < held.ObjectiveProgress.Count ? held.ObjectiveProgress[i] : 0;
            if (have >= o.Required)
            {
                continue;
            }

            if (!goods || withHold.Count(ObjectiveAmount(def, o)) < o.Required)
            {
                return i;
            }

            if (fetch < 0)
            {
                (fetch, carried) = (i, have);
            }
        }

        have = carried;
        inHold = fetch >= 0;
        return fetch;
    }

    /// <summary>Whether the open part of a mission can be done from here: what it asks for exists on this world and by these
    /// rules, and the player has the tool for it.</summary>
    private bool MissionPossible(PlayerSession s, MissionDefinition def, bool onWorld)
    {
        foreach (var o in def.Objectives)
        {
            bool possible = o.Type switch
            {
                MissionObjectiveType.Defeat => FightPossible(s, def, o.Target, onWorld),
                MissionObjectiveType.Scan => onWorld || o.Target is not ("creature:hostile" or "monument:any"),
                MissionObjectiveType.Mine => CanBreak(s, o.Target),
                _ => true,
            };
            if (!possible)
            {
                return false;
            }
        }

        return ChainStepFeasible(def);
    }

    /// <summary>Whether the enemy of a mission can be met from here. A camp bounty counts only for its own camp (a chain's "clear
    /// a camp" for any), a wanted robber hides near the town that looks for them, and scouts come to the player's own base.</summary>
    private bool FightPossible(PlayerSession s, MissionDefinition def, string target, bool onWorld) => target switch
    {
        DefeatTargetCamp => onWorld && (!TryCampBountyKey(def.Id, out var key) || _banditCamps.Any(c => c.Key == key && !c.Cleared)),
        ArrestRules.WantedTarget => onWorld && PoliceMissionIds.TryParse(def.Id, out var wanted) && PoliceSettlement(wanted.Place) is not null,
        DefeatTargetScout => onWorld && OwnsBaseHere(s),
        DefeatTargetShip => BanditShipsAllowed,
        DefeatTargetBandit => BanditsActive,
        _ => true,
    };

    private bool OwnsBaseHere(PlayerSession s) => _bases.Any(b => b.OwnerId == s.State.PlayerId && b.Planet == _world.LocationId);

    /// <summary>Whether the player carries (or has aboard) a tool that breaks the block.</summary>
    private bool CanBreak(PlayerSession s, string blockKey)
        => _content.GetBlock(blockKey) is not { } block || !Rules.CraftingCostsMaterialsFor(s.State.ModeOverride)
           || ToolCanMine(new ToolProperties { Kind = ToolKind.None, Tier = 0 }, block)
           || OwnsGear(s, item => item.Tool is { } tool && ToolCanMine(tool, block));

    /// <summary>The title as the Missions tab shows it.</summary>
    private string MissionTitleFor(PlayerSession s, MissionDefinition def)
        => IsWishMission(def.Id) ? WishTitle(s.Locale, def)
            : BoardPostingText(def, s.Locale)?.Title ?? (def.Source == MissionSource.Player ? def.Title : Localize(s.Locale, def.NameKey));

    /// <summary>What an objective is about, in the words of the Missions tab: the thing alone where the goal's own text has the
    /// verb, "Scan · any creature" for the rest.</summary>
    private string ObjectiveTextFor(string locale, MissionObjective o)
    {
        string block = LocalizedName(locale, _content.GetBlock(o.Target)?.NameKey, o.Target);
        switch (o.Type)
        {
            case MissionObjectiveType.Mine:
                return block;
            case MissionObjectiveType.Collect or MissionObjectiveType.Deliver:
                return LocalizedName(locale, _content.GetItem(o.Target)?.NameKey, o.Target);
        }

        string what = o.Type switch
        {
            MissionObjectiveType.Build => LocalizedOr(locale, "ui.missions.buildtarget_" + o.Target, block),
            MissionObjectiveType.Travel => LocalizedOr(locale, "ui.missions.traveltarget_" + o.Target, GalaxyBodyName(o.Target)),
            MissionObjectiveType.Scan => LocalizedOr(locale, "ui.missions.scantarget." + o.Target.Replace(':', '_'), ScannedBlockName(locale, o.Target)),
            MissionObjectiveType.Defeat => LocalizedOr(locale, "ui.missions.defeattarget." + o.Target, string.Empty),
            MissionObjectiveType.Circuit => LocalizedOr(locale, "ui.missions.circuittarget." + o.Target, Localize(locale, "ui.missions.circuittarget.any")),
            MissionObjectiveType.Contribute => LocalizedName(locale, _content.GetItem(o.Target)?.NameKey, o.Target),
            _ => string.Empty,
        };
        string verb = Localize(locale, "ui.missions.objtype_" + o.Type.ToString().ToLowerInvariant());
        return what.Length > 0 ? verb + " · " + what : verb;
    }

    private string ScannedBlockName(string locale, string target)
    {
        string key = target.StartsWith("block:", StringComparison.Ordinal) ? target["block:".Length..] : string.Empty;
        return _content.GetBlock(key) is { } block ? LocalizedName(locale, block.NameKey, key) : string.Empty;
    }

    private static Vector3f SettlementMiddle(SettlementInstance town)
        => new((town.Min.X + town.Max.X) * 0.5f, town.GroundY + 1, (town.Min.Z + town.Max.Z) * 0.5f);

    /// <summary>A mission of the game's own the Missions tab offers wherever the player is: VEGA's next one, the starter job.</summary>
    private GoalThing? OfferedAnywhere(PlayerSession s, bool onWorld)
    {
        foreach (var def in AvailableMissionsFor(s.State, NoBoardHere))
        {
            if (def.Source == MissionSource.System && !TakenAtBoard(def) && MissionPossible(s, def, onWorld)
                && !_guidedPathSystem.HoldsMission(s, def.Id))
            {
                return new GoalThing(def.Id, MissionTitleFor(s, def));
            }
        }

        return null;
    }

    /// <summary>The nearest village with a mission board the player does not know yet, else the nearest one; and the board of
    /// the station the player is on.</summary>
    private void ReadVillage(PlayerSession s, NextGoalFacts facts, bool onWorld)
    {
        facts.StationBoard = StationWithBoard(s) is not null;
        if (!onWorld)
        {
            return;
        }

        double nearest = double.MaxValue;
        foreach (var town in _settlements)
        {
            if (!HasMissionBoard(town))
            {
                continue;
            }

            // Standing in it counts as new: the goal stays until they leave or take a mission.
            bool isNew = PlayerInSettlement(s.State, town) || !KnowsVillage(s.State, SettlementPlaceKey(town));
            double away = WrapDistSq(s.State.Position, SettlementMiddle(town));
            if (facts.Village is { } best && (best.New != isNew ? best.New : away >= nearest))
            {
                continue;
            }

            nearest = away;
            facts.Village = new GoalVillage(SettlementPlaceKey(town), SettlementNameFor(town, s.Locale), SettlementMiddle(town), isNew);
        }
    }

    /// <summary>The milestone of a village the player was in (<see cref="SettlementPlaceKey"/> behind it).</summary>
    private const string VillageSeenPrefix = "village:";

    /// <summary>Whether the player was ever in the village. Seeing it from afar is not enough. A save from before the milestone
    /// tells it by the people met there and the missions taken.</summary>
    private static bool KnowsVillage(PlayerState p, string placeKey)
        => p.Milestones.Contains(VillageSeenPrefix + placeKey)
           || p.NpcMemory.Keys.Any(k => PlaceOfNpcKey(k) == placeKey)
           || p.Missions.Any(m => m.MissionId.StartsWith(placeKey + "_", StringComparison.Ordinal));

    /// <summary>1 Hz, whatever the line shows: the villages the player walks into.</summary>
    private void NoteVillageEntered(PlayerSession s)
    {
        if (!OwnWorldActive(s) || !OnFoot(s) || s.OtherSide)
        {
            return;
        }

        foreach (var town in _settlements)
        {
            if (PlayerInSettlement(s.State, town))
            {
                s.State.Milestones.Add(VillageSeenPrefix + SettlementPlaceKey(town));
            }
        }
    }

    // ---------------- Better gear ----------------

    /// <summary>What a thing is better at than everything the player owns: 0 drilling, 1 fighting (only where there is somebody
    /// to fight), 2 protection; null for nothing.</summary>
    private int? BetterAt(PlayerSession s, ItemDefinition item)
    {
        if (item.Tool is { Kind: ToolKind.Drill } drill)
        {
            return OwnsGear(s, own => IsDrillAsGood(own, drill)) ? null : 0;
        }

        if (GearRules.DamagePerSecond(item.Tool) is > 0f and var damage)
        {
            return (StoryMachinesActive || BanditsActive) && damage > Math.Max(BestWeaponDamage(s), GearRules.StarterDamagePerSecond(_content)) ? 1 : null;
        }

        float worth = NextGoalRules.SuitWorth(item);
        bool AsGood(ItemDefinition own) => own.EquipSlot == item.EquipSlot && NextGoalRules.SuitWorth(own) >= worth;
        return worth > 0f && !OwnsGear(s, AsGood) && !GearRules.Holds(_content, s.State.Equipment, AsGood) ? 2 : null;
    }

    /// <summary>A blueprint the player can research now that brings a better drill, weapon or suit, or the way to other stars.</summary>
    private GoalThing? UsefulBlueprint(PlayerSession s)
    {
        var p = s.State;
        var pool = MaterialPool.WithParkedHold(_content, p, ShipOf(s)); // researched at the cockpit: the hold counts
        string? jump = HasJumpGenerator(s) ? null : _content.GetShipModule("jump_generator")?.RequiredBlueprint;
        BlueprintDefinition? best = null;
        int bestRank = int.MaxValue;
        foreach (var bp in _content.Blueprints.Values)
        {
            if (p.UnlockedBlueprints.Contains(bp.Key) || bp.KnowledgeCost > p.KnowledgePoints || BlueprintHiddenFor(s, bp)
                || bp.Prerequisites.Any(pr => !p.UnlockedBlueprints.Contains(pr)) || !pool.Has(bp.UnlockCost))
            {
                continue;
            }

            int rank = bp.Key == jump ? 3 : GearRules.BuiltWith(_content, bp.Key).Min(item => BetterAt(s, item)) ?? int.MaxValue;
            if (rank < bestRank)
            {
                best = bp;
                bestRank = rank;
            }
        }

        return best is null ? null : new GoalThing(best.Key, LocalizedName(s.Locale, best.NameKey, best.Key));
    }

    /// <summary>A better drill, weapon or suit the player has the plan, the materials and the place for.</summary>
    private void ReadCraft(PlayerSession s, NextGoalFacts facts)
    {
        var p = s.State;
        var here = new MaterialPool(_content, p, ShipOf(s));
        var aboard = MaterialPool.WithParkedHold(_content, p, ShipOf(s));
        int bestRank = int.MaxValue;
        foreach (var recipe in _content.Recipes.Values)
        {
            if (recipe.Outputs.Count == 0 || recipe.Inputs.Count == 0 || recipe.Station is CraftingStation.Market or CraftingStation.Factory
                || (!string.IsNullOrEmpty(recipe.RequiredBlueprint) && !p.UnlockedBlueprints.Contains(recipe.RequiredBlueprint))
                || _content.GetItem(recipe.Outputs[0].Item) is not { } item || BetterAt(s, item) is not { } rank || rank >= bestRank
                || PlaceToMake(s, recipe, here, aboard) is not { } place)
            {
                continue;
            }

            bestRank = rank;
            facts.Craft = new GoalThing(recipe.Key, LocalizedName(s.Locale, item.NameKey, item.Key));
            facts.CraftAt = place.Name;
        }
    }

    /// <summary>Where the player can make this now, with the materials that can be used there; null when nowhere.</summary>
    private (string Name, bool Aboard)? PlaceToMake(PlayerSession s, RecipeDefinition recipe, MaterialPool here, MaterialPool aboard)
        => (aboard.Has(recipe.Inputs) || here.Has(recipe.Inputs)) // before the look around for a bench
           && CraftPlaceOf(s, recipe) is { } place && (place.Aboard ? aboard : here).Has(recipe.Inputs) ? place : null;

    /// <summary>Where the player can use a station: in the hand (no name), in their own ship, or at the block they stand at. Null
    /// when they have none. A goal the line already shows stays when they walk away from the block.</summary>
    private (string Name, bool Aboard)? CraftPlaceOf(PlayerSession s, RecipeDefinition recipe)
    {
        var station = recipe.Station;
        if (station == CraftingStation.Hand)
        {
            return (string.Empty, false);
        }

        if (StationModuleFor(station) is { } module && ShipOf(s).HasModule(module))
        {
            string name = LocalizedName(s.Locale, _content.GetShipModule(module)?.NameKey, module);
            return (Localize(s.Locale, NextGoalRules.Prefix + "place.in_ship").Replace("{0}", name), true);
        }

        bool shown = s.Story.NextGoal.Goal?.Id == NextGoalRules.CraftId(recipe.Key) && s.Story.NextGoal.Place == s.CurrentLocationId
                     && !InSpace(s.State.PlayerId);
        return StationBlockFor(station) is { } block && (shown || StationAvailable(s.State, ShipOf(s), station))
            ? (LocalizedName(s.Locale, _content.GetBlock(block)?.NameKey, block), false)
            : null;
    }

    // ---------------- Places to fly to ----------------

    /// <summary>The nearest world of this star system the player never landed on; when there is none, the nearest star system
    /// they were never in and can reach — or the jump generator that takes them there, first its blueprint. A pilot in
    /// space or in the air has not landed on the world below yet.</summary>
    private void ReadPlacesToFlyTo(PlayerSession s, NextGoalFacts facts)
    {
        var from = ResolveLocationHostBody(s.CurrentLocationId);
        var home = _galaxy?.Systems.Find(x => x.Id == from?.SystemId);
        if (!Rules.FreeSpaceFlight || from is null || home is null || !s.Ships.ContainsKey(s.ActiveShipId))
        {
            return;
        }

        bool flies = OffGround(s);
        var world = IsGuardianSystemLocation(from.Id) ? null : home.Bodies
            .Where(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField && !string.IsNullOrEmpty(b.PlanetType)
                        && (flies || b.Id != s.CurrentLocationId) && !s.State.LandedBodies.Contains(b.Id))
            .OrderBy(b => b.Kind == CelestialKind.AsteroidField) // a ground to stand on first
            .ThenBy(b => Apart(b.SystemX - from.SystemX, b.SystemZ - from.SystemZ)).FirstOrDefault();
        if (world is not null)
        {
            facts.World = new GoalThing(world.Id, StarMapBodyName(s, world));
            return;
        }

        bool jumps = HasJumpGenerator(s);
        var system = _galaxy!.Systems
            .Where(x => x.Id != home.Id && x.Id != GuardianFinaleSystemId && !s.State.KnownSystems.Contains(x.Id) && !SystemHiddenFor(s, x.Id)
                        && (jumps || HasJumpLane(home.Id, x.Id)))
            .OrderBy(x => Apart(x.MapX - home.MapX, x.MapY - home.MapY)).FirstOrDefault();
        if (system is not null)
        {
            facts.System = new GoalThing(system.Id, StarMapSystemName(s, system));
        }

        if (JumpComesLater(s))
        {
            return; // #4871: on the guided path the generator has its place
        }

        facts.NeedsJumpGenerator = !jumps;
        facts.JumpBlueprint = jumps ? null : FirstMissingBlueprint(s, _content.GetShipModule("jump_generator")?.RequiredBlueprint);

        static double Apart(float x, float y) => ((double)x * x) + ((double)y * y);
    }

    /// <summary>What to research first on the way to a blueprint: the first one of its chain the player lacks, or null.</summary>
    private GoalThing? FirstMissingBlueprint(PlayerSession s, string? key)
    {
        if (string.IsNullOrEmpty(key) || s.State.UnlockedBlueprints.Contains(key) || !_content.Blueprints.TryGetValue(key, out var bp))
        {
            return null;
        }

        foreach (string before in bp.Prerequisites)
        {
            if (FirstMissingBlueprint(s, before) is { } first)
            {
                return first;
            }
        }

        return BlueprintHiddenFor(s, bp) ? null : new GoalThing(bp.Key, LocalizedName(s.Locale, bp.NameKey, bp.Key));
    }
}
