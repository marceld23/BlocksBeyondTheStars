// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Scanning &amp; research (World systems / progression). The handheld scanner identifies a creature,
/// flora or material and reports a <b>threat assessment</b>; the ship scanner reveals an asteroid's
/// resources. Scanning something <b>for the first time</b> grants <b>knowledge points</b>
/// (<see cref="Shared.State.PlayerState.KnowledgePoints"/>) — a research currency blueprints also
/// require. Server-authoritative over the first-scan ledger, the knowledge balance and any hidden
/// info (asteroid contents).
/// </summary>
public sealed partial class GameServer
{
    private const int KnowledgeCreatureHostile = 5;
    private const int KnowledgeCreature = 3;
    private const int KnowledgeBlock = 1;
    private const int KnowledgeAsteroid = 4;
    private const int KnowledgeMonument = 8; // the richest find: a whole culture's writing, not one material
    private const int KnowledgeMicroFauna = 2; // small per find, but 57 kinds add up across worlds (#757, #4148, #4149, #4271)

    /// <summary>Block keys whose inscriptions the scanner can read. Scanning one AT a monument identifies the
    /// relic (worth <see cref="KnowledgeMonument"/>); scanning one the player mined and carried home is just
    /// an ordinary material scan.</summary>
    private static readonly string[] RuneBlocks = { "rune_stone" };

    /// <summary>The block a fossil monument (#2341) is made of: scanning it AT the fossil identifies the find.</summary>
    private const string FossilBlock = "bone";

    /// <summary>Handheld scan of a creature species ("creature") or a block/flora/material ("block").
    /// <paramref name="entityId"/> is the aimed creature when the client sends it (#1926).</summary>
    public ScanResult ScanSubject(string playerId, string subjectType, string subjectKey, string? entityId = null, Vector3i? cell = null)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return Rejected(null, subjectKey, "ui.scan.no_scanner", "No scanner.");
        }

        if (subjectType == "creature" && subjectKey == RobotSpeciesId)
        {
            return Rejected(session, subjectKey, "ui.scan.robot", "A friendly robot, not an animal."); // #3295: nothing to learn
        }

        if (subjectType == "creature" && subjectKey == ReindeerSpeciesId)
        {
            return Rejected(session, subjectKey, "ui.scan.reindeer", "Rudolpho, your alien reindeer friend."); // #3322: one of a kind
        }

        _scanCell = cell; // #3007: the aimed block's cell, read by Award for the once-per-cell scan event

        var readout = new ScanReadout { Kind = subjectType, SubjectKey = subjectKey, Display = subjectKey };
        int value;
        // First-scan ledger key. Defaults to the species/block key; trees override it to a shared key so the
        // trunk and the leaves count as one discovery.
        string ledgerKey = $"{subjectType}:{subjectKey}";

        if (subjectType == "creature" && _speciesById.TryGetValue(subjectKey, out var sp))
        {
            session.State.ScannedCreatureSites.Add(_world.LocationId + ":" + sp.Id); // #2097: every scan, per world
            // The voice descriptor (#907) makes a species' call a readable trait like its colour or gait,
            // instead of something the player can only recognise subconsciously.
            var voice = Shared.Definitions.CreatureVoices.Derive(
                sp.VoiceSeed, Shared.Definitions.VoiceTraits.From(sp));
            readout.TraitKeys = new[]
            {
                "ui.scan.habitat." + sp.Habitat.ToString().ToLowerInvariant(),
                "ui.scan.motion." + Shared.Definitions.CreatureMotion.Key(Shared.Definitions.CreatureMotion.ClassOf(sp)), // #1333
                "ui.scan.activity." + sp.Activity.ToString().ToLowerInvariant(),
                "ui.scan.temperament." + sp.Temperament.ToString().ToLowerInvariant(),
                Shared.Definitions.CreatureVoices.DescriptorKey(voice),
            };
            if (sp.BodyPlan == Shared.Definitions.CreatureBodyPlan.Arachnid)
            {
                // #2009: the plan is a trait of its own — and an ambusher's habit is the one thing a scan must warn about,
                // because "territorial" alone promises it only bites back.
                readout.TraitKeys = readout.TraitKeys
                    .Concat(new[] { "ui.scan.body.arachnid" })
                    .Concat(Shared.Definitions.ArachnidRules.Lurks(sp) ? new[] { "ui.scan.body.ambush" } : System.Array.Empty<string>())
                    .ToArray();
            }

            if (sp.BodyPlan == Shared.Definitions.CreatureBodyPlan.Biped)
            {
                readout.TraitKeys = readout.TraitKeys.Concat(new[] { "ui.scan.body.biped" }).ToArray(); // #2081
            }

            if (Shared.Definitions.HoundRules.IsScaleHound(sp))
            {
                readout.TraitKeys = readout.TraitKeys.Concat(new[] { "ui.scan.body.hound" }).ToArray(); // #3326: how hard it bites
            }

            readout.TraitKeys = readout.TraitKeys.Concat(SchoolClubScanTraits(sp)).ToArray(); // #4123–#4127: the new bodies' habits

            if (SoundersScanTrait(sp) is { } soundersTrait)
            {
                readout.TraitKeys = readout.TraitKeys.Concat(new[] { soundersTrait }).ToArray(); // #3359/#3366: what a player can do with it
            }

            if (Shared.Definitions.HerdRules.BegsForFood(sp))
            {
                // #2018: the one habit a player can act on — hold food and the herd comes; the scan says so.
                readout.TraitKeys = readout.TraitKeys.Concat(new[] { "ui.scan.behaviour.begs" }).ToArray();
            }

            if (!string.IsNullOrEmpty(sp.FavouriteFood))
            {
                // #2082: what it loves — "ui.scan.favourite|<item key>"; the client names the item in its own language. A beggar
                // that loves something can be won over with it, so the scan says that too.
                readout.TraitKeys = readout.TraitKeys.Concat(new[] { "ui.scan.favourite|" + sp.FavouriteFood }).ToArray();
                if (Shared.Definitions.HerdRules.TamesByFeeding(sp))
                {
                    readout.TraitKeys = readout.TraitKeys.Concat(new[] { "ui.scan.behaviour.feed_tame" }).ToArray();
                }
            }

            readout.ThreatKey = sp.Hostile ? "ui.scan.threat.hostile"
                : sp.Temperament == Shared.Definitions.CreatureTemperament.Territorial ? "ui.scan.threat.provokable"
                : "ui.scan.threat.safe";
            if (_world.Planet is { ContaminatedFauna: true } && !sp.Id.StartsWith("au_", System.StringComparison.Ordinal))
            {
                // #2069 (Toxica-Maxima): the roster is contaminated — the scan says so first, and names the threat by its cause.
                readout.ThreatKey = "ui.scan.threat.contaminated";
                readout.TraitKeys = new[] { "ui.scan.contaminated" }.Concat(readout.TraitKeys).ToArray();
            }

            readout.LegacyInfo = $"{sp.Habitat} · {sp.Activity} · {sp.Temperament}";
            readout.LegacyThreat = sp.Hostile ? "Hostile" : sp.Temperament == Shared.Definitions.CreatureTemperament.Territorial ? "Provokable" : "Safe";
            value = sp.Hostile ? KnowledgeCreatureHostile : KnowledgeCreature;
            readout.Display = SpeciesDisplayName(sp, session.Locale) is { Length: > 0 } shown ? shown : subjectKey; // the coined name, or (#3973) the species name in the player's language
            bool disguise = string.IsNullOrEmpty(entityId)
                ? SreekmakraAnomalyFor(session, subjectKey)          // an older client: the nearest of that kind is it
                : SreekmakraDisguisedAs(entityId, subjectKey);       // #1926: exactly the creature under the crosshair
            if (disguise && _speciesById.TryGetValue(SreekmakraSpeciesId, out var trueForm))
            {
                // 2026-09 (Valuma): the disguise fools the eye, not the scanner — which reads its true name (#1926) and
                // counts it as the discovery of the shapeshifter, not of the animal it imitates.
                readout.ThreatKey = "ui.scan.threat.anomaly";
                readout.TraitKeys = new[] { "ui.scan.disguise" }.Concat(readout.TraitKeys).ToArray();
                readout.Display = string.IsNullOrEmpty(trueForm.Name) ? SreekmakraSpeciesId : trueForm.Name;
                readout.SubjectKey = SreekmakraSpeciesId;
                ledgerKey = "creature:" + SreekmakraSpeciesId;
                value = KnowledgeCreatureHostile;
            }
        }
        else if (subjectType == "block" && TextMonumentForScan(session, cell) is { } tablet)
        {
            // #3312: a stone text tablet of KuBa-W reads as the monument it is — a readout, the knowledge of a relic and a
            // Codex discovery per body and tablet. Any of its blocks (slab, letter, step) points the scanner at it.
            readout.Kind = "monument";
            readout.SubjectKey = "monument_" + tablet.Key;
            readout.Display = readout.SubjectKey; // the client localizes it via ui.scan.subject.*
            readout.InfoKey = "ui.scan.monument." + tablet.Key;
            readout.ThreatKey = "ui.scan.threat.inert";
            readout.LegacyInfo = "A stone tablet of the school club.";
            readout.LegacyThreat = "Inert";
            value = KnowledgeMonument;
            ledgerKey = $"monument:{_world.LocationId}:{tablet.Key}";
        }
        else if ((subjectType == "block" ? GuardianGiantForScan(session, cell)
                     : subjectType == GuardianGiantScanKind ? AwakeGuardianGiantForScan(session) : null) is { } guardianGiant)
        {
            // #3685: any block of a lying or fallen guardian giant — or the awake giant itself — reads as the giant: a relic's
            // knowledge and a Codex discovery once per giant, and VEGA remembers the builders (GameServerGuardianGiantStory.cs).
            ledgerKey = FillGuardianGiantReadout(readout, guardianGiant, session.Locale);
            value = KnowledgeMonument;
        }
        else if (subjectType == "block" && SpsTowerForScan(session, cell) is { } guideTower)
        {
            // #3893: any block of a guide tower's ruin reads as the tower — the knowledge of a relic and a Codex discovery once
            // per body and ruin (GameServerSpsTowersWorld.cs).
            (readout.Kind, readout.SubjectKey, readout.Display, readout.InfoKey, ledgerKey) = SpsTowerScan(guideTower, session.Locale);
            readout.ThreatKey = "ui.scan.threat.inert";
            readout.LegacyInfo = "The ruin of a guide tower of the Scout and Pioneer Service.";
            readout.LegacyThreat = "Inert";
            value = KnowledgeMonument;
        }
        else if (subjectType == "block" && GiantWreckForScan(session, cell) is { } wreck)
        {
            // #3611: any block of a giant ship wreck reads as the wreck — the knowledge of a relic and a Codex discovery once
            // per body and ship (GameServerGiantWrecksWorld.cs).
            (readout.Kind, readout.SubjectKey, readout.Display, readout.InfoKey, ledgerKey) = GiantWreckScan(wreck, session.Locale);
            readout.ThreatKey = "ui.scan.threat.inert";
            value = KnowledgeMonument;
        }
        else if (subjectType == "block" && CivilizationSiteForScan(session, cell) is { } civSite)
        {
            // #3642: any block of a lost civilization's site reads as the site — the ledger is the civilization's discovery
            // (a relic's knowledge once, named after the people; GameServerCivilizationsWorld.cs).
            (readout.Kind, readout.SubjectKey, readout.Display, readout.InfoKey, ledgerKey, readout.LedgerName) = CivilizationScan(civSite, session.Locale);
            readout.ThreatKey = "ui.scan.threat.inert";
            readout.LegacyInfo = "The ruins of a lost civilization.";
            readout.LegacyThreat = "Inert";
            value = KnowledgeMonument;
        }
        else if (subjectType == "block" && LandmarkForScan(session, cell) is { } landmark)
        {
            // #3496: any block of a landmark points the scanner at the landmark — a readout, the knowledge of a relic and a
            // Codex discovery once per body and landmark.
            readout.Kind = "landmark";
            readout.SubjectKey = "landmark_" + landmark.Key;
            readout.Display = LandmarkName(landmark, session.Locale);
            readout.InfoKey = landmark.Layout.Ruined ? "ui.scan.landmark.ruin" : "ui.scan.landmark.intact";
            readout.ThreatKey = "ui.scan.threat.inert";
            readout.LegacyInfo = landmark.Layout.Ruined ? "The ruin of a giant building." : "A giant building.";
            readout.LegacyThreat = "Inert";
            value = KnowledgeMonument;
            ledgerKey = $"landmark:{_world.LocationId}:{landmark.Key}";
        }
        else if (subjectType == "block" && (System.Array.IndexOf(RuneBlocks, subjectKey) >= 0 || subjectKey == FossilBlock)
                 && MonumentForScan(session) is { } monument
                 && (subjectKey != FossilBlock || WorldGeneration.MonumentGenerator.IsFossil(monument.Archetype)))
        {
            // The runes ARE the discovery — the block is just how the player points the scanner at it. The
            // ledger is per body AND per archetype, so the next planet's relics are worth finding too. #2341: the
            // bones of a fossil are read the same way (palaeontology pays like archaeology); a bone pile elsewhere
            // is only a material.
            readout.Kind = "monument";
            readout.SubjectKey = "monument_" + monument.Archetype;
            readout.Display = readout.SubjectKey; // the client localizes it via ui.scan.subject.*
            readout.InfoKey = "ui.scan.monument." + monument.Archetype;
            readout.ThreatKey = "ui.scan.threat.inert";
            readout.LegacyInfo = "Ancient inscriptions — origin unknown.";
            readout.LegacyThreat = "Inert";
            value = KnowledgeMonument;
            ledgerKey = $"monument:{_world.LocationId}:{monument.Archetype}";
        }
        else if (subjectType == "block" && _content.GetBlock(subjectKey) is { } block)
        {
            readout.Drops = block.Drops.Select(d => new NetTradeItem { Item = d.Item, Count = d.Count }).ToArray();
            readout.LegacyInfo = string.Join(", ", block.Drops.Select(d => $"{d.Item}×{d.Count}"));
            bool hasDrops = readout.Drops.Length > 0;

            // Trees and flora read as a named species with an edible/toxic classification; other blocks
            // report yield. Trunk + leaves share the world's one tree species AND a single ledger key, so
            // scanning either part counts as one discovery.
            if (TreeSpeciesForBlock(subjectKey) is { } tree)
            {
                readout.Kind = "tree";
                readout.InfoKey = hasDrops ? string.Empty : "ui.scan.foliage";
                readout.ThreatKey = tree.Toxic ? "ui.scan.threat.toxic" : "ui.scan.threat.edible";
                readout.LegacyInfo = hasDrops ? $"Yields: {readout.LegacyInfo}" : "Foliage of the tree.";
                readout.LegacyThreat = tree.Toxic ? "Toxic" : "Edible";
                readout.Display = string.IsNullOrEmpty(tree.Name) ? subjectKey : tree.Name;
                ledgerKey = $"tree:{tree.Id}";
            }
            else if (Shared.Definitions.FifiPlant.IsPart(subjectKey))
            {
                // #2085: Sophie's Fifi plant is authored — no coined name, never toxic, the same on every world. Every part
                // reads as the edible "Fifi plant" (the client localizes ui.scan.subject.fifi_plant), and the trunk, the
                // leaves, the blossoms and the berries count as ONE discovery, like a tree's trunk and leaves.
                readout.Kind = "flora";
                readout.InfoKey = hasDrops ? string.Empty : "ui.scan.flora_harvest";
                readout.ThreatKey = "ui.scan.threat.edible";
                readout.LegacyInfo = hasDrops ? $"Yields: {readout.LegacyInfo}" : "Harvestable flora.";
                readout.LegacyThreat = "Edible";
                readout.Display = Shared.Definitions.FifiPlant.ScanSubject;
                ledgerKey = Shared.Definitions.FifiPlant.LedgerKey;
            }
            else if (FloraSpeciesForBlock(subjectKey) is { } flora)
            {
                // #3084: a festival's pumpkin always drops the plain fruit, so the scanner calls it edible too — even on a world
                // whose wild pumpkins are toxic.
                bool toxic = flora.Toxic && !(_scanCell is { } aimed && IsFestivalDeposit(aimed));
                readout.Kind = "flora";
                readout.InfoKey = hasDrops ? string.Empty : "ui.scan.flora_harvest";
                bool mineral = GrowthForms.IsMineral(subjectKey); // a crystal group is a stone among the plants: no food, no poison
                readout.ThreatKey = mineral ? "ui.scan.threat.inert" : toxic ? "ui.scan.threat.toxic" : "ui.scan.threat.edible";
                readout.LegacyInfo = hasDrops ? $"Yields: {readout.LegacyInfo}" : "Harvestable flora.";
                readout.LegacyThreat = mineral ? "Inert" : toxic ? "Toxic" : "Edible";
                readout.Display = string.IsNullOrEmpty(flora.Name) ? subjectKey : flora.Name;
            }
            else if (Shared.Definitions.FloraCatalog.IsCultivated(subjectKey) || Shared.Definitions.FloraCatalog.IsAuthored(subjectKey))
            {
                // A farmed crop (#627/#1204) sits in no world roster — no coined name, never toxic — but it is
                // still a plant: read it as edible flora under its own block name (the client localizes the key).
                // So does an authored plant outside the Fifi plant (#2853: the lantern tree's always-edible fruit).
                readout.Kind = "flora";
                readout.InfoKey = hasDrops ? string.Empty : "ui.scan.flora_harvest";
                readout.ThreatKey = "ui.scan.threat.edible";
                readout.LegacyInfo = hasDrops ? $"Yields: {readout.LegacyInfo}" : "Harvestable flora.";
                readout.LegacyThreat = "Edible";
            }
            else
            {
                readout.InfoKey = hasDrops ? string.Empty : "ui.scan.no_yield";
                readout.LegacyInfo = hasDrops ? $"Yields: {readout.LegacyInfo}" : "No yield.";
            }

            value = KnowledgeBlock;
        }
        else if (subjectType == "microfauna" && Shared.Content.MicroFaunaCatalog.IsKnown(subjectKey))
        {
            // Micro-fauna live purely client-side (#757) — the server can't verify a critter was at the
            // crosshair, only that the kind exists. That is exactly the trust level creature scans already
            // run at (no position check either), and the knowledge value is deliberately small.
            readout.ThreatKey = "ui.scan.threat.safe";
            readout.InfoKey = "ui.scan.microfauna";
            readout.LegacyInfo = "Ambient micro-fauna.";
            readout.LegacyThreat = "Safe";
            value = KnowledgeMicroFauna;
            // Display stays the raw kind key — the client localizes it via ui.scan.subject.<key>.
        }
        else
        {
            return Rejected(session, subjectKey, "ui.scan.unknown", "Unknown subject.");
        }

        // Ledger key tracks the first scan (per species/block, or shared per tree); the readout shows `Display`.
        var awarded = Award(session, ledgerKey, readout, value);
        DiscoverCivilizationOfScannedBlock(session, subjectType, subjectKey); // #3642: a lost people's block names them in the Codex
        if (readout.Kind == GuardianGiantScanKind)
        {
            OnGuardianGiantScanned(session); // #3685: after the scan's events — a mission's memory card is queued first
        }

        return awarded;
    }

    /// <summary>The monument the scanning player is standing at, or null. The scan intent carries no position
    /// (#524) — but the player's position is server-authoritative, so the relic is resolved from where they
    /// actually are. Only valid while the player's own world is the active one; a scan from elsewhere falls
    /// back to the ordinary block readout rather than crediting the wrong body's relic.</summary>
    private MonumentInstance? MonumentForScan(PlayerSession session)
        => _monuments.Count > 0 && session.CurrentLocationId == _worlds.Active.LocationId
            ? MonumentNear(session.State.Position)
            : null;

    /// <summary>The structured readout the client localizes, plus the legacy English strings kept for one
    /// release so an old client still shows something (#484).</summary>
    private sealed class ScanReadout
    {
        public string Kind = string.Empty;
        public string SubjectKey = string.Empty;
        public string Display = string.Empty;

        /// <summary>#3642: the name the ledger records when it is not <see cref="Display"/> (a civilization site reads as the site,
        /// its discovery is named after the people); empty = <see cref="Display"/>.</summary>
        public string LedgerName = string.Empty;
        public string ThreatKey = string.Empty;
        public string InfoKey = string.Empty;
        public string[] TraitKeys = System.Array.Empty<string>();
        public NetTradeItem[] Drops = System.Array.Empty<NetTradeItem>();
        public string LegacyInfo = string.Empty;
        public string LegacyThreat = "—";
    }

    /// <summary>A scan that produced nothing to award (no session / unscannable subject). The result is
    /// still SENT when a session exists: a silently dropped scan leaves the client's readout pinned on the
    /// previous subject, which reads as "the scanner is stuck" (#1005).</summary>
    private ScanResult Rejected(PlayerSession? session, string subjectKey, string infoKey, string legacyInfo)
    {
        var result = new ScanResult { Subject = subjectKey, SubjectKey = subjectKey, InfoKey = infoKey, Info = legacyInfo, Threat = "—" };
        if (session is not null)
        {
            Send(session, result);
        }

        return result;
    }

    /// <summary>Ship scan of a space asteroid — reveals whether it holds resources (server knows the loot).
    /// Anomalies (#1129) and derelict wrecks (#1664) are scannable too; a wreck's scan is also what flying
    /// up to it triggers (see <see cref="CheckSpaceWreckApproach"/>).</summary>
    public ScanResult ScanSpaceEntity(string playerId, string entityId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return Rejected(null, entityId, "ui.scan.no_scanner", "No scanner.");
        }

        if (!_playerInstance.TryGetValue(playerId, out var instanceId)
            || !_spaceInstances.TryGetValue(instanceId, out var instance)
            || instance.Entities.FirstOrDefault(e => e.Id == entityId) is not { } target
            || !IsScannableSpaceObject(target.Kind))
        {
            return Rejected(session, entityId, "ui.scan.not_scannable", "Not a scannable object.");
        }

        // #2238: the ship scanner reaches as far as its tier, and a held trigger can't fire scans every frame.
        Serve(session);
        var scanner = ShipScanner(ShipOf(session));
        if (ScanDistanceSq(target, PilotPositionIn(instance, playerId)) > scanner.Range * scanner.Range) // #3614: a giant wreck to its hull
        {
            return Rejected(session, entityId, "ui.scan.out_of_range", "Out of scanner range.");
        }

        if (!TakeShipScanTurn(playerId, entityId))
        {
            return Rejected(session, entityId, "ui.scan.recharging", "The scanner is recharging.");
        }

        if (target.Kind == CombatEntityKind.Wreck)
        {
            return ScanSpaceWreck(session, target); // #1664: the manifest readout + derelict lore + "visited"
        }

        if (target.Kind == CombatEntityKind.DebrisField)
        {
            return ScanDebrisField(session, target); // #2353: the flight recorder — theme, scrap, a lore text, "visited"
        }

        if (target.Kind == CombatEntityKind.Wormhole)
        {
            return ScanWormhole(session, target); // #2242: the scanner reads where it leads
        }

        // An anomaly (#1129): the scan is the whole encounter — knowledge for every NEW anomaly (#2238; it used to be
        // once per player overall, so every anomaly after the first was worth nothing), and the archive opens one of
        // its lore texts (deduped per player inside the reveal).
        if (target.Kind == CombatEntityKind.Anomaly)
        {
            var anomalyReadout = new ScanReadout
            {
                Kind = "anomaly",
                SubjectKey = "anomaly",
                Display = "anomaly", // #2588: the client localizes it via ui.scan.subject.anomaly (was the name "???")
                InfoKey = "ui.scan.anomaly",
                LegacyInfo = "Readings defy the catalogue — logged for the archive.",
            };
            var anomalyResult = Award(session, AnomalyScanKey(target.Id), anomalyReadout, KnowledgeAnomaly);
            TryRevealLoreText(session, "anomaly");
            BroadcastSpaceState(instance); // the scanner's own state: the anomaly calms for this pilot (ScannedIds)
            return anomalyResult;
        }

        if (ScanNewSpaceObject(session, target) is { } objectResult)
        {
            return objectResult; // #2238: pods, stations, machines, raiders
        }

        // Asteroids break down to mineral drops; report the resource types they ultimately yield.
        // Count 0 = "type only, no quantity" — the client then omits the "×n" suffix.
        var loot = target.Loot.Count > 0 ? target.Loot : MakeAsteroid(0, target.Position).Loot;
        var kinds = loot.Select(l => l.Item).Distinct().ToArray();
        var readout = new ScanReadout
        {
            Kind = "asteroid",
            SubjectKey = "asteroid",
            Display = "asteroid",
            Drops = kinds.Select(k => new NetTradeItem { Item = k, Count = 0 }).ToArray(),
            InfoKey = kinds.Length > 0 ? string.Empty : "ui.scan.barren",
            LegacyInfo = kinds.Length > 0 ? "Resources: " + string.Join(", ", kinds) : "Barren — no resources.",
        };

        return Award(session, "asteroid", readout, KnowledgeAsteroid);
    }

    private ScanResult Award(PlayerSession session, string ledgerKey, ScanReadout readout, int value)
    {
        var p = session.State;
        bool firstTime = p.Scanned.Add(ledgerKey); // HashSet.Add returns false if already present
        int gained = firstTime ? (int)System.Math.Round(value * ScanMultiplier(p)) : 0;
        if (gained > 0)
        {
            p.KnowledgePoints += gained;
        }

        // Scan missions (#1205): every scan — first or repeat — reaches the objective hook; the objective
        // decides whether only discoveries count (FirstOnly). Fed from the readout, so no scan path knows missions.
        OnMissionScan(session, readout.Kind, readout.SubjectKey, readout.ThreatKey == "ui.scan.threat.hostile", firstTime);

        // #2203: a living thing carries a substance — unknown until the bio lab has analysed its species.
        uint substanceSeed = readout.Kind == "creature" && _speciesById.TryGetValue(readout.SubjectKey, out var scannedSpecies)
            ? BioSeedOfCreature(scannedSpecies)
            : readout.Kind is "flora" or "tree" ? BioSeedOfPlantBlock(readout.SubjectKey) : 0;
        if (substanceSeed != 0)
        {
            readout.TraitKeys = readout.TraitKeys.Concat(new[] { SubstanceTrait(p, substanceSeed) }).ToArray();
        }

        var result = new ScanResult
        {
            Subject = readout.Display,
            SubjectKey = readout.SubjectKey,
            Kind = readout.Kind,
            ThreatKey = readout.ThreatKey,
            TraitKeys = readout.TraitKeys,
            Drops = readout.Drops,
            InfoKey = readout.InfoKey,
            Info = readout.LegacyInfo,     // legacy English, for an old client only
            Threat = readout.LegacyThreat, // ditto
            FirstTime = firstTime,
            KnowledgeGained = gained,
            KnowledgeTotal = p.KnowledgePoints,
        };
        Send(session, result);
        if (firstTime)
        {
            // Remember the display name NOW: creature/tree/flora species are per-world, so this coined name
            // is unresolvable once the player leaves this planet (#484).
            string ledgerName = readout.LedgerName.Length > 0 ? readout.LedgerName : readout.Display;
            p.ScannedNames[ledgerKey] = ledgerName;

            // …and WHERE it was found (#1843): body + system by name, for the Codex line. Only the first
            // scan writes it — a re-scan elsewhere is not a discovery. Null when the galaxy cannot place the
            // player (a ship interior): the entry then simply has no site.
            var site = SiteFor(session);
            if (site is not null)
            {
                p.ScannedWhere[ledgerKey] = site;
            }

            // Append the new entry to the client's Codex discovery list.
            Send(session, DiscoveryDelta(session, ledgerKey, ledgerName, site));

            OnAchievementScan(session, readout.Kind); // "Scholar" / "Archaeologist" and friends (#1102)
            RaiseGameEvent(session, GameEventKeys.ScanAny, readout.Kind); // #2465: a discovery (first-time scan)
            if (readout.Kind == "monument")
            {
                RecordStoryMilestone("monument:" + _world.LocationId, session); // first rune read on this world (#1105)
                TryRevealLoreText(session, "monument"); // the runes' inscription opens in the reader (#1111)
            }
        }

        RaiseGameEvent(session, GameEventKeys.ScanPerformed, readout.Kind); // #2465: every scan, first or repeat
        RaiseScanBlockOnce(session, readout); // #3007: a block or plant, once per cell — "scan ten conifers" counts ten trees
        return result;
    }

    /// <summary>The cell of the scan being handled (#3007), set by <see cref="ScanSubject"/> for the duration of one call.</summary>
    private Vector3i? _scanCell;

    /// <summary>The last hand scan per connection (uptime seconds): a scan click is throttled to two a second, so a held
    /// button cannot farm the scan events (#3007).</summary>
    private readonly Dictionary<int, double> _lastHandScanAt = new();

    private const double HandScanCooldownSeconds = 0.5;

    /// <summary>#3007: raises <c>scan:block</c> with the block key for a block, plant, crop or tree scan whose cell the client
    /// named, once per cell per player (a bounded, persisted set — the oldest cells are forgotten first). #3020: only for a
    /// loaded cell within reach that really holds the named block — the counted events never take the client's word.
    /// #3023: a tree also raises <c>scan:tree</c> once per tree.</summary>
    private void RaiseScanBlockOnce(PlayerSession session, ScanReadout readout)
    {
        if (_scanCell is not { } cell || readout.Kind is not ("block" or "flora" or "tree" or "crops") || string.IsNullOrEmpty(readout.SubjectKey)
            || _content.GetBlock(readout.SubjectKey) is not { } def || _world.GetBlockIfLoaded(cell).Value != def.NumericId.Value
            || !WithinReach(session.State, cell))
        {
            return;
        }

        if (readout.Kind == "tree")
        {
            RaiseScanTreeOnce(session, cell, readout.SubjectKey);
        }

        long packed = ((long)cell.X << 42) ^ ((long)(cell.Y & 0xFFFFF) << 21) ^ (long)(cell.Z & 0x1FFFFF);
        var cells = session.State.ScannedCells;
        if (cells.Contains(packed))
        {
            return;
        }

        cells.Add(packed);
        if (cells.Count > PlayerState.ScannedCellsCap)
        {
            cells.RemoveRange(0, cells.Count - PlayerState.ScannedCellsCap);
        }

        RaiseGameEvent(session, GameEventKeys.ScanBlock, readout.SubjectKey);
    }

    /// <summary>Sends the player's whole first-scan ledger — the Codex "Discoveries" snapshot on join.</summary>
    private void SendDiscoveryLog(PlayerSession session)
    {
        var p = session.State;
        var entries = p.Scanned.ToArray();
        var names = new string[entries.Length];
        var bodyIds = new string[entries.Length];
        var bodyNames = new string[entries.Length];
        var systemIds = new string[entries.Length];
        var systemNames = new string[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            // Pre-#484 entries have no recorded name — send empty and let the client show the raw key.
            names[i] = p.ScannedNames.TryGetValue(entries[i], out var n) ? LedgerNameFor(session, entries[i], n) : string.Empty;

            // Pre-#1843 entries (and unplaceable scans) have no site — all four empty, no location line.
            var site = p.ScannedWhere.TryGetValue(entries[i], out var s) ? s : null;
            bodyIds[i] = site?.BodyId ?? string.Empty;
            bodyNames[i] = SiteNameFor(session, site);
            systemIds[i] = site?.SystemId ?? string.Empty;
            systemNames[i] = site?.SystemName ?? string.Empty;
        }

        Send(session, new DiscoveryLog
        {
            Entries = entries,
            Names = names,
            BodyIds = bodyIds,
            BodyNames = bodyNames,
            SystemIds = systemIds,
            SystemNames = systemNames,
            Full = true,
        });
        SendEnemyLog(session); // #2971: the Codex's other per-player chapter rides along with the join snapshot
    }

    /// <summary>A one-entry ledger delta (#1843): the key, its display name and — when known — where it was
    /// found. Shared by the scan path and the first-landing "Places" entry.</summary>
    private DiscoveryLog DiscoveryDelta(PlayerSession receiver, string ledgerKey, string name, ScanSite? site) => new()
    {
        Entries = new[] { ledgerKey },
        Names = new[] { LedgerNameFor(receiver, ledgerKey, name) },
        BodyIds = new[] { site?.BodyId ?? string.Empty },
        BodyNames = new[] { SiteNameFor(receiver, site) },
        SystemIds = new[] { site?.SystemId ?? string.Empty },
        SystemNames = new[] { site?.SystemName ?? string.Empty },
        Full = false,
    };

    /// <summary>Where this player is scanning right now (#1843): the body they stand on (a boarded station's
    /// <c>station:</c> world resolves to the station body), or — in flight — the body the space instance is
    /// anchored to. Null when the galaxy does not carry the location (a ship interior, the synthesised local
    /// fallback station), in which case the discovery is recorded without a site.</summary>
    private ScanSite? SiteFor(PlayerSession session)
    {
        string? locationId = session.CurrentLocationId;
        if (_playerInstance.TryGetValue(session.State.PlayerId, out var instanceId))
        {
            // A flight instance is keyed "space:<body>" (see EnterSpace) — the body the ship launched from
            // or arrived at is the one the asteroid/anomaly/wreck belongs to.
            locationId = instanceId.StartsWith("space:", System.StringComparison.Ordinal)
                ? instanceId.Substring("space:".Length)
                : instanceId;
        }

        var body = ResolveLocationBody(locationId);
        return body is null ? null : SiteForBody(body, ResolveLocationHostBody(locationId)?.SystemId);
    }

    /// <summary>The site record for a galaxy body: its own name plus its star system's. A player station's
    /// system is its HOST body's (mirrors <c>LocationNamesFor</c>); callers that know the host pass its
    /// system id, everyone else gets the body's own.</summary>
    private ScanSite SiteForBody(CelestialBody body, string? systemId = null)
    {
        string sysId = string.IsNullOrEmpty(systemId) ? body.SystemId : systemId;
        var sys = _galaxy?.Systems.FirstOrDefault(s => s.Id == sysId);
        return new ScanSite
        {
            BodyId = body.Id,
            BodyName = body.Name,
            SystemId = sysId,
            SystemName = sys?.Name ?? string.Empty,
        };
    }

    /// <summary>Join backfill (#1843): entries scanned before the game recorded WHERE carry no site. For the
    /// keys that embed a body id — <c>place:&lt;body&gt;</c> and <c>monument:&lt;body&gt;:&lt;archetype&gt;</c> —
    /// the site is derivable from the galaxy, so fill it in once, silently, BEFORE the full snapshot goes out.
    /// Everything else (a creature scanned on a planet the save never named) stays without a site and shows
    /// no location line.</summary>
    private void BackfillScanSites(PlayerSession session)
    {
        var p = session.State;
        foreach (var key in p.Scanned)
        {
            if (p.ScannedWhere.ContainsKey(key))
            {
                continue;
            }

            string? bodyId = null;
            if (key.StartsWith(PlaceLedgerPrefix, System.StringComparison.Ordinal))
            {
                bodyId = key.Substring(PlaceLedgerPrefix.Length);
            }
            else if (key.StartsWith("monument:", System.StringComparison.Ordinal))
            {
                string rest = key.Substring("monument:".Length);
                int colon = rest.IndexOf(':');
                bodyId = colon > 0 ? rest.Substring(0, colon) : rest;
            }

            if (bodyId is not null && ResolveLocationBody(bodyId) is { } body)
            {
                p.ScannedWhere[key] = SiteForBody(body);
            }
        }
    }

    private void HandleScan(PlayerSession session, ScanIntent intent)
    {
        // #3007: two hand scans a second at most — a held button must not farm the scan events.
        if (_lastHandScanAt.TryGetValue(session.ConnectionId, out double last) && _uptime - last < HandScanCooldownSeconds)
        {
            return;
        }

        _lastHandScanAt[session.ConnectionId] = _uptime;
        ScanSubject(session.State.PlayerId, intent.SubjectType, intent.SubjectKey, intent.EntityId,
            intent.HasCell ? new Vector3i(intent.CellX, intent.CellY, intent.CellZ) : null);
    }

    private void HandleScanEntity(PlayerSession session, ScanEntityIntent intent)
        => ScanSpaceEntity(session.State.PlayerId, intent.EntityId);
}
