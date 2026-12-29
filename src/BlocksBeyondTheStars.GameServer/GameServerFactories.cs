// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Procedurally stamped <b>factories</b> — rare industrial halls with animated machines and a production
/// terminal. Each factory offers only a seeded <b>roster</b> (a subset of the factory recipes), so one
/// factory might make a single thing while another makes several — never everything. Factory recipes turn
/// cheaper, less-rare raw into the same output as the base recipe, but more of it (see <c>recipes.json</c>).
///
/// Factories are <b>protected</b> (read-only) until claimed with an access code (see the claiming feature).
/// Like settlements they re-derive deterministically from the seed each session, so the per-world list is
/// rebuilt on load; re-stamping their (protected) blocks is idempotent. The roster is pinned in the factory's
/// placement record at first stamp (#1299), so a later, larger factory recipe set only reaches NEW factories.
/// </summary>
public sealed partial class GameServer
{
    private const float FactoryTerminalReach = 4f;

    private List<FactoryInstance> _factories => _worlds.Active.Factories;

    /// <summary>Number of factories stamped on this world (test seam).</summary>
    public int FactoryCount => _factories.Count;

    /// <summary>Per-factory id + bounds + terminal + roster + claim state (test seam).</summary>
    public IReadOnlyList<(int Id, Vector3f Terminal, Vector3i Min, Vector3i Max, IReadOnlyList<string> Roster, int MachineCount, bool Claimable, string OwnerId)> FactoriesForTest
        => _factories.Select(f => (f.Id, f.TerminalPos, f.Min, f.Max, (IReadOnlyList<string>)f.Roster, f.Machines.Count, f.Claimable, f.OwnerId)).ToList();

    /// <summary>Test seam (#2481): registers a claimable factory on the active world whose production terminal stands at
    /// <paramref name="terminal"/> and makes <paramref name="roster"/> — no hall is stamped (crafting and claiming read the
    /// terminal's reach, the roster and the claim, nothing else). Returns its id.</summary>
    internal int AddFactoryForTest(Vector3f terminal, params string[] roster)
    {
        var cell = terminal.ToBlock();
        var inst = new FactoryInstance
        {
            Id = _worlds.Active.NextFactoryId++,
            Min = new Vector3i(cell.X - 2, cell.Y - 1, cell.Z - 2),
            Max = new Vector3i(cell.X + 2, cell.Y + 3, cell.Z + 2),
            Name = "Test Works",
            TerminalPos = terminal,
            Key = $"{_world.LocationId}|factory|{cell.X}|{cell.Y}|{cell.Z}",
            Claimable = true,
        };
        inst.Roster.AddRange(roster);
        _factories.Add(inst);
        return inst.Id;
    }

    /// <summary>Whether a factory cell is protected against the given actor (test seam for claim/owner/ally rights).</summary>
    public bool FactoryProtectedForTest(Vector3i pos, string actorId, bool isAdmin = false) => IsFactoryProtected(pos, actorId, isAdmin);

    /// <summary>#2070: inside a stamped factory hall and under its roof, the old industrial life support still holds — the hall
    /// breathes on every world, unclaimed or not (the city's shelter and the SPS lab's vacuum are the precedents: a footprint
    /// box plus a roof check, not a pocket fill, so the open doorway is forgiven).</summary>
    private bool InFactoryAir(Vector3f pos)
    {
        if (_factories.Count == 0)
        {
            return false;
        }

        int px = (int)System.Math.Floor(pos.X), py = (int)System.Math.Floor(pos.Y), pz = (int)System.Math.Floor(pos.Z);
        foreach (var f in _factories)
        {
            int dx = WorldConstants.WrapDeltaX(px - f.Min.X, _world.Circumference);
            if (dx >= 0 && dx <= f.Max.X - f.Min.X && pz >= f.Min.Z && pz <= f.Max.Z
                && py >= f.Min.Y && py <= f.Max.Y && RoofedAt(pos))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Test seam (#2070).</summary>
    public bool InFactoryAirForTest(Vector3f pos) => InFactoryAir(pos);

    private IEnumerable<string> StampFactories(WorldLoadPace pace)
    {
        _factories.Clear();

        var planet = _world.Planet;
        if (!StructureConditionsHold(StructureTypeRules.Factory, planet)) // #3517: not airless, as shipped
        {
            yield break; // factories belong to once-industrialised worlds, not bare airless rocks
        }

        double factor = _meta.Description.Settlements.StructureFactor();
        if (factor <= 0)
        {
            yield break;
        }

        // #2067: recipes marked factoryPool:false (Toxica-Maxima's ore washes) never enter the seeded roll — only a type that
        // lists them in factoryRecipes offers them; they stay KNOWN, so a pinned roster that names them survives ResolveFactoryRoster.
        var factoryRecipes = _content.Recipes.Values
            .Where(x => x.Station == CraftingStation.Factory && x.FactoryPool)
            .Select(x => x.Key)
            .OrderBy(k => k, System.StringComparer.Ordinal)
            .ToList();
        if (factoryRecipes.Count == 0)
        {
            yield break;
        }

        bool gen15 = _meta.Description.TerrainGeneration >= Shared.World.WorldDescription.ToxicaMaximaGeneration;
        var typedRoster = gen15 ? planet.FactoryRecipes.Where(_content.Recipes.ContainsKey).Distinct().ToList() : new List<string>();
        var knownRecipes = factoryRecipes.Concat(typedRoster).Distinct().ToList();

        long fSeed = _meta.Seed ^ WorldGenerator.StableHash("factory:" + _world.LocationId); // per body (#478)
        var rng = new System.Random(unchecked((int)(fSeed ^ (fSeed >> 32))));

        // Rare: most worlds get none. #1761: a type may bias its roll (the scrap planet: 2.5); 1.0 is the identical draw.
        double u = rng.NextDouble();
        double r = u * System.Math.Max(0.0, planet.FactoriesBias);
        int count;
        bool typedCount = gen15 && planet.FactoryCount.Count == 2;
        if (typedCount)
        {
            // #2070: an industrial type names its band (Toxica-Maxima 6–10) — the same first draw, so the classic lanes keep
            // their seeds; the world option still scales it, never past the band's top.
            int min = planet.FactoryCount[0], max = planet.FactoryCount[1];
            count = min + (int)System.Math.Floor(u * (max - min + 1));
            count = System.Math.Clamp((int)System.Math.Round(count * System.Math.Clamp(factor, 0.0, 2.0)), 0, max);
        }
        else
        {
            var rules = StructureType(StructureTypeRules.Factory); // #3517: thresholds [0.70, 0.92] and cap 2 as shipped
            count = rules.CountBelow(r);
            count = System.Math.Min(rules.Cap, (int)System.Math.Round(count * System.Math.Clamp(factor, 0.0, 2.0)));
        }

        count = PinnedCount("factory", count); // #3513: drawn above as always, pinned at the first run
        if (count <= 0)
        {
            yield break;
        }

        var surface = planet.Biomes.Count > 0 ? planet.Biomes[0].SurfaceBlock : planet.SurfaceBlock;

        // Reserve pads, the wreck zone and every settlement so factories land clear of them.
        var reserved = new List<(int Cx, int Cz, int Hw, int Hl)>();
        foreach (var pad in _landingPads)
        {
            reserved.Add((pad.CenterX, pad.CenterZ, LandingPadRadius + 2, LandingPadRadius + 2));
        }

        int pad0X = _landingPads.Count > 0 ? _landingPads[0].CenterX : 0;
        int pad0Z = _landingPads.Count > 0 ? _landingPads[0].CenterZ : 0;
        reserved.Add((pad0X - 56, pad0Z + 56, 14, 14)); // wreck zone
        foreach (var s in _settlements)
        {
            reserved.Add(((s.Min.X + s.Max.X) / 2, (s.Min.Z + s.Max.Z) / 2,
                (s.Max.X - s.Min.X) / 2 + 1, (s.Max.Z - s.Min.Z) / 2 + 1));
        }

        AppendIntercityReservations(reserved); // #2125: the intercity line's stations and route
        AppendRailRuinReservations(reserved); // #2166: the abandoned monorail station
        AppendLodgeReservations(reserved); // #2640: the wilderness huts
        reserved = KeepClearFor(StructureTypeRules.Factory, reserved); // #3514: generation 38 keeps clear through the registry

        var placed = new List<(PlacedSettlement P, List<string> Roster)>();
        var usedNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var s in _settlements)
        {
            usedNames.Add(s.Name);
        }

        for (int i = 0; i < count; i++)
        {
            if (pace.Due)
            {
                yield return "planning a factory";
            }

            long instSeed = fSeed ^ unchecked((long)(i + 1) * (long)0x9E3779B97F4A7C15);
            var ir = new System.Random(unchecked((int)(instSeed ^ (instSeed >> 32))));

            // The roster: a seeded subset of the factory recipes — between one and a handful, never all.
            // This is only the roll for a factory that has no pinned roster yet; the RNG draws stay so the
            // structure / placement / name lanes below keep their seeds (see ResolveFactoryRoster, #1299).
            int rosterSize = 1 + ir.Next(0, System.Math.Min(4, factoryRecipes.Count));
            var roster = factoryRecipes.OrderBy(_ => ir.Next()).Take(rosterSize).ToList();
            if (typedRoster.Count > 0)
            {
                roster = typedRoster.ToList(); // #2067: a type may fix every hall's roster (the draws above still ran)
            }

            // #586: pinned record → legacy re-derive → guaranteed search (fresh worlds). Factories re-derive
            // every load, so the record is what keeps them attached to their stamped halls (and their claims,
            // whose keys embed the origin) when the search algorithm evolves.
            var rec = FindPlacementRecord("factory", i);
            if (rec is not null && !rec.Placed)
            {
                continue;
            }

            // #1299: a pinned roster wins over this load's roll (the recipe set may have grown since); a record
            // from before roster pinning freezes the current roll once. The machine count follows the roster.
            roster = ResolveFactoryRoster(rec, roster, knownRecipes);
            var structure = FactoryGenerator.Generate(instSeed, roster.Count, _content, _generator.TerrainGeneration);

            Vector3i origin;
            int groundY;
            string seat;
            string name;
            if (rec is not null)
            {
                origin = new Vector3i(rec.X, rec.GroundY, rec.Z);
                groundY = rec.GroundY;
                seat = rec.Seat;
                name = rec.Name;
                usedNames.Add(name);
            }
            else if (!_worlds.Active.VirginAtLoad)
            {
                if (!TryPlaceSettlement(structure, ir, reserved, wantIsland: false, out origin, out groundY, out _))
                {
                    RecordPlacementSkip("factory", i);
                    continue;
                }

                seat = "legacy";
                name = UniqueName(FactoryName(ir), usedNames);
                RecordPlacement("factory", i, origin, groundY, onIsland: false, seat, name);
            }
            else
            {
                // #2070: on an industrial type the FIRST hall stands in sight of the pad (the near ring, ≤ 80 blocks).
                var find = new SeatSearch(structure, RngFor(instSeed, "search"), reserved, SeatPolicyOf(StructureTypeRules.Factory, SeatPolicy.Factory))
                {
                    NearDistance = typedCount && i == 0 ? 80 : 0,
                    SiteKind = StructureTypeRules.Factory,
                };
                foreach (string cut in SeekSeat(find, pace))
                {
                    yield return cut;
                }

                if (!find.Found)
                {
                    RecordPlacementSkip("factory", i);
                    continue;
                }

                (origin, groundY, _, seat) = find;

                name = UniqueName(FactoryName(RngFor(instSeed, "name")), usedNames);
                RecordPlacement("factory", i, origin, groundY, onIsland: false, seat, name);
                ReserveSiteGround(StructureTypeRules.Factory, structure.Width, structure.Length, origin, groundY, seat); // #3569
            }

            PinFactoryRoster(FindPlacementRecord("factory", i), roster);

            placed.Add((new PlacedSettlement
            {
                Structure = structure,
                Origin = origin,
                GroundY = groundY,
                Tier = "factory",
                Ruined = false,
                OnIsland = false,
                Name = name,
                Rng = ir,
                Seat = seat,
            }, roster));
            reserved.Add((origin.X + structure.Width / 2, origin.Z + structure.Length / 2,
                structure.Width / 2 + 1, structure.Length / 2 + 1));
        }

        SavePlacementRecords();
        ReportStamp("factory", count, placed.Count);
        if (placed.Count == 0)
        {
            yield break;
        }

        // #1990: a factory hall's voxels go into the world once — a later load leaves what the players made of it.
        var fresh = placed.FindAll(e => !StructureBlocksStamped(e.Item1));
        if (fresh.Count > 0)
        {
            foreach (string cut in InTransactions(fresh.SelectMany(e => StampSettlementBlocks(e.P, surface, pace))))
            {
                yield return cut;
            }

            foreach (var (p, _) in fresh)
            {
                MarkStructureBlocksStamped(p);
            }
        }

        foreach (var (p, roster) in placed)
        {
            var inst = new FactoryInstance
            {
                Id = _worlds.Active.NextFactoryId++,
                Min = p.Origin,
                Max = new Vector3i(p.Origin.X + p.Structure.Width - 1, p.GroundY + p.Structure.Height - 1, p.Origin.Z + p.Structure.Length - 1),
                Name = p.Name,
                Key = $"{_world.LocationId}|factory|{p.Origin.X}|{p.Origin.Y}|{p.Origin.Z}",
                Claimable = true, // factories are rare; the access code is the scarce gate
            };
            inst.Roster.AddRange(roster);

            // Re-apply any persisted claim over this factory (the structure re-derives each session; the claim persists).
            var claim = _meta.Claims.Find(c => c.Key == inst.Key);
            if (claim is not null)
            {
                inst.OwnerId = claim.OwnerId;
                inst.Name = string.IsNullOrEmpty(claim.Name) ? inst.Name : claim.Name;
            }

            foreach (var m in p.Structure.Markers)
            {
                var pos = new Vector3f(p.Origin.X + m.LocalPos.X + 0.5f, p.GroundY + m.LocalPos.Y + 0.5f, p.Origin.Z + m.LocalPos.Z + 0.5f);
                if (m.Type == "factory_terminal")
                {
                    inst.TerminalPos = pos;
                }
                else if (m.Type.StartsWith("machine:", System.StringComparison.Ordinal))
                {
                    inst.Machines.Add((m.Type.Substring("machine:".Length), pos));
                }
                else if (m.Type == "loot")
                {
                    SpawnStructureLoot("factory", "loot", pos, p.Rng);
                }
            }

            _factories.Add(inst);
            RegisterFootprintBox(StructureTypeRules.Factory, inst.Min, inst.Max); // #3514
        }

        _log.Info($"Stamped {_factories.Count} factory(ies) on '{_world.LocationId}'.");
    }

    /// <summary>The roster a factory instance offers (#1299): the pinned one from its placement record when
    /// present (minus recipe keys that no longer exist), otherwise this load's seeded roll. A pinned roster
    /// whose every key vanished falls back to the roll as well — a factory with nothing to make is scenery.</summary>
    private static List<string> ResolveFactoryRoster(StructurePlacementRecord? rec, List<string> rolled,
        List<string> factoryRecipes)
    {
        if (rec?.Roster is null || rec.Roster.Count == 0)
        {
            return rolled;
        }

        var kept = rec.Roster.Where(factoryRecipes.Contains).Distinct().ToList();
        return kept.Count > 0 ? kept : rolled;
    }

    /// <summary>Freezes a factory's roster into its placement record the first time it is stamped with one —
    /// new factories at stamp time, factories from before #1299 on their first load after it. Never overwrites
    /// an existing pin (claimed factories are player property; what they make must not drift).</summary>
    private void PinFactoryRoster(StructurePlacementRecord? rec, List<string> roster)
    {
        if (rec is null || rec.Roster is { Count: > 0 })
        {
            return;
        }

        rec.Roster = roster.ToList();
        _placementRecordsDirty = true;
    }

    /// <summary>True when a cell lies inside any stamped factory's footprint — used by the mine/place guards to
    /// keep factories read-only until they are claimed.</summary>
    public bool IsFactoryBlock(Vector3i pos)
    {
        int circ = _world.Circumference;
        foreach (var f in _factories)
        {
            if (pos.Y < f.Min.Y || pos.Y > f.Max.Y)
            {
                continue;
            }

            int dx = System.Math.Abs(WorldConstants.WrapDeltaX(pos.X - (f.Min.X + f.Max.X) / 2, circ));
            int dz = System.Math.Abs(pos.Z - (f.Min.Z + f.Max.Z) / 2);
            if (dx <= (f.Max.X - f.Min.X) / 2 && dz <= (f.Max.Z - f.Min.Z) / 2)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a cell is a protected (non-editable) factory block for this actor. Admins always edit.
    /// A claimed factory defers to its owner/ally access (see the claiming feature); an unclaimed factory is
    /// read-only for everyone.</summary>
    private bool IsFactoryProtected(Vector3i pos, string actorId, bool actorIsAdmin)
    {
        if (actorIsAdmin || !IsFactoryBlock(pos))
        {
            return false;
        }

        // A claim over this factory grants its owner + allies full edit rights; otherwise it stays read-only.
        // (Claiming is layered on in the access-code feature; until then every factory block is protected.)
        return !FactoryClaimGrantsEdit(pos, actorId);
    }

    /// <summary>Whether a claim over the factory containing this cell grants the actor edit rights (owner or an
    /// ally). Unclaimed factories grant no one — they stay read-only.</summary>
    private bool FactoryClaimGrantsEdit(Vector3i pos, string actorId)
    {
        var f = FactoryAt(pos);
        if (f is null || string.IsNullOrEmpty(f.OwnerId))
        {
            return false;
        }

        return f.OwnerId == actorId || AreAllied(f.OwnerId, actorId);
    }

    /// <summary>The factory whose footprint contains a cell (or null).</summary>
    private FactoryInstance? FactoryAt(Vector3i pos)
    {
        int circ = _world.Circumference;
        foreach (var f in _factories)
        {
            if (pos.Y < f.Min.Y || pos.Y > f.Max.Y)
            {
                continue;
            }

            int dx = System.Math.Abs(WorldConstants.WrapDeltaX(pos.X - (f.Min.X + f.Max.X) / 2, circ));
            int dz = System.Math.Abs(pos.Z - (f.Min.Z + f.Max.Z) / 2);
            if (dx <= (f.Max.X - f.Min.X) / 2 && dz <= (f.Max.Z - f.Min.Z) / 2)
            {
                return f;
            }
        }

        return null;
    }

    /// <summary>Claims the factory the player is standing at by spending one access (SPS) code: it becomes the
    /// player's base — they and their allies can rebuild it freely. One code claims one structure.</summary>
    public void ClaimFactory(string playerId, int factoryId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        var f = _factories.FirstOrDefault(x => x.Id == factoryId);
        if (f is null || !f.Claimable)
        {
            Reject(session, "claim", "@srv.factory.not_claimable");
            return;
        }

        if (!string.IsNullOrEmpty(f.OwnerId))
        {
            Reject(session, "claim", "@srv.factory.claimed");
            return;
        }

        if (WrapDistSq(session.State.Position, f.TerminalPos) > (FactoryTerminalReach + 1.5f) * (FactoryTerminalReach + 1.5f))
        {
            Reject(session, "claim", "@srv.factory.at_terminal");
            return;
        }

        if (session.State.Inventory.CountOf("access_code") < 1)
        {
            Reject(session, "claim", "@srv.factory.need_code");
            return;
        }

        session.State.Inventory.Remove("access_code", 1);
        f.OwnerId = playerId;
        _meta.Claims.RemoveAll(c => c.Key == f.Key);
        _meta.Claims.Add(new StructureClaim { Key = f.Key, OwnerId = playerId, Name = f.Name });
        _repo.SaveMetadata(_meta);

        SendInventory(session);
        BroadcastFactories();
        Send(session, new ServerMessage { Text = "@srv.factory.claim_done:" + f.Name });
        RaiseGameEvent(session, GameEventKeys.FactoryClaimed, f.Name); // #2481: the factory course's claim
    }

    private void HandleClaimStructure(PlayerSession session, ClaimStructureIntent intent)
        => ClaimFactory(session.State.PlayerId, intent.FactoryId);

    private void BroadcastFactories()
        => BroadcastToWorld(new FactoryList { Factories = _factories.Select(ToNetFactory).ToArray() });

    /// <summary>The factory whose production terminal the player is standing at (within reach), or null.</summary>
    private FactoryInstance? FactoryTerminalNear(PlayerState player)
    {
        FactoryInstance? best = null;
        double bestSq = (double)FactoryTerminalReach * FactoryTerminalReach;
        foreach (var f in _factories)
        {
            double d = WrapDistSq(player.Position, f.TerminalPos);
            if (d <= bestSq)
            {
                bestSq = d;
                best = f;
            }
        }

        return best;
    }

    private static NetMachine ToNetMachine((string Archetype, Vector3f Pos) m)
        => new() { Archetype = m.Archetype, X = m.Pos.X, Y = m.Pos.Y, Z = m.Pos.Z };

    private static NetFactory ToNetFactory(FactoryInstance f) => new()
    {
        Id = f.Id,
        Name = f.Name,
        TerminalX = f.TerminalPos.X,
        TerminalY = f.TerminalPos.Y,
        TerminalZ = f.TerminalPos.Z,
        Roster = f.Roster.ToArray(),
        Active = true, // ambient-running (machines animate continuously); per-craft speed-up is a later polish
        Claimable = f.Claimable,
        OwnerId = f.OwnerId,
        Machines = f.Machines.Select(ToNetMachine).ToArray(),
    };

    /// <summary>Sends this world's factories to a session (on world entry) so the client renders the machines
    /// and can open the roster-filtered production UI at a terminal.</summary>
    private void SendFactories(PlayerSession session)
        => Send(session, new FactoryList { Factories = _factories.Select(ToNetFactory).ToArray() });

    /// <summary>A short, flavourful factory name (uniqued by the caller).</summary>
    private static string FactoryName(System.Random rng)
    {
        string[] kinds = { "Foundry", "Fabricator", "Assembly Plant", "Forgeworks", "Refinery Works", "Manufactory" };
        return kinds[rng.Next(kinds.Length)];
    }
}
