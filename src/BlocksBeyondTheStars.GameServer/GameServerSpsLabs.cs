// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Abandoned SPS research stations (2026-09, Titas): 3–6 rusted compounds per world of a type that allows
/// <c>sps_labs</c>. Placed and stamped like bandit camps (placement records, voxels once, instances re-derived every
/// load); their salvage and the lore terminal are one-time containers. Inside a roofed module there is no air and it is
/// −90 °C; the planet machines gather around them.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The temperature inside a roofed lab module.</summary>
    internal const float SpsLabInsideC = -90f;

    /// <summary>A planet machine spawning for a player this close to a lab appears at the lab instead.</summary>
    private const float SpsLabGuardRange = 96f;

    private List<SpsLabInstance> _spsLabs => _worlds.Active.SpsLabs;

    /// <summary>Whether the active world's type stamps SPS labs (generation 8): the <c>spslab</c> kind's switch, generation and
    /// conditions in <c>data/structure_types.json</c> (#3517) — as shipped, only a type that names <c>sps_labs</c>.</summary>
    private bool SpsLabWorld()
        => _world.Planet is { } planet && StructureType(StructureTypeRules.SpsLab) is { Enabled: true } rules
            && StructureConditionsHold(StructureTypeRules.SpsLab, planet)
            && _generator.TerrainGeneration >= rules.MinGeneration;

    private IEnumerable<string> StampSpsLabs(WorldLoadPace pace)
    {
        if (!SpsLabWorld())
        {
            yield break;
        }

        var planet = _world.Planet;
        long lSeed = _meta.Seed ^ WorldGenerator.StableHash("spslab:" + _world.LocationId);
        var rng = new System.Random(unchecked((int)(lSeed ^ (lSeed >> 32))));
        var rules = StructureType(StructureTypeRules.SpsLab); // #3517: 3..6 as shipped
        int count = PinnedCount("spslab", rules.MinCount + rng.Next(rules.Cap - rules.MinCount + 1)); // #3513: drawn as always, pinned at the first run
        var surface = planet.Biomes.Count > 0 ? planet.Biomes[0].SurfaceBlock : planet.SurfaceBlock;

        var reserved = new List<(int Cx, int Cz, int Hw, int Hl)>();
        foreach (var pad in _landingPads)
        {
            reserved.Add((pad.CenterX, pad.CenterZ, LandingPadRadius + 2, LandingPadRadius + 2));
        }

        int pad0X = _landingPads.Count > 0 ? _landingPads[0].CenterX : 0;
        int pad0Z = _landingPads.Count > 0 ? _landingPads[0].CenterZ : 0;
        reserved.Add((pad0X - 56, pad0Z + 56, 14, 14)); // the wreck zone (see GameServerWrecks.StampWreck)
        reserved = KeepClearFor(StructureTypeRules.SpsLab, reserved); // #3514: generation 38 keeps clear through the registry

        bool blocksAlreadyStamped = FeatureStamped("spslabs");
        var placed = new List<PlacedSettlement>();
        for (int i = 0; i < count; i++)
        {
            if (pace.Due)
            {
                yield return "planning a station";
            }

            long instSeed = lSeed ^ unchecked((long)(i + 1) * (long)0x9E3779B97F4A7C15);
            var ir = new System.Random(unchecked((int)(instSeed ^ (instSeed >> 32))));
            var structure = SpsLabGenerator.Generate(instSeed, surface, _content, _generator.TerrainGeneration); // #3516: intact + weak ruin pass from 38

            Vector3i origin;
            int groundY;
            bool onIsland;
            string seat;
            var rec = FindPlacementRecord("spslab", i);
            if (rec is not null)
            {
                if (!rec.Placed)
                {
                    continue;
                }

                origin = new Vector3i(rec.X, rec.GroundY, rec.Z);
                groundY = rec.GroundY;
                onIsland = rec.OnIsland;
                seat = rec.Seat;
            }
            else
            {
                var find = new SeatSearch(structure, RngFor(instSeed, "search"), reserved, SeatPolicyOf(StructureTypeRules.SpsLab, SeatPolicy.Camp))
                {
                    AvoidPlayerEdits = !_worlds.Active.VirginAtLoad,
                    SeatOk = (o, style) => SpsLabSeatOpen(structure, o, style),
                    SiteKind = StructureTypeRules.SpsLab,
                    AllowedSeats = SeatStyles.Flat | SeatStyles.Slope | SeatStyles.Shelf, // dry ground only (#4307)
                };
                foreach (string cut in SeekSeat(find, pace))
                {
                    yield return cut;
                }

                if (!find.Found)
                {
                    RecordPlacementSkip("spslab", i); // #2696: no dry site under the open sky — the world has one lab fewer
                    continue;
                }

                (origin, groundY, onIsland, seat) = find;
                RecordPlacement("spslab", i, origin, groundY, onIsland, seat, "sps_lab_" + i);
                ReserveSiteGround(StructureTypeRules.SpsLab, structure.Width, structure.Length, origin, groundY, seat); // #3569
            }

            placed.Add(new PlacedSettlement
            {
                Structure = structure,
                Origin = origin,
                GroundY = groundY,
                Tier = SpsLabGenerator.Tier,
                Ruined = true,
                OnIsland = onIsland,
                Name = "sps_lab_" + i,
                Rng = ir,
                Seat = seat,
            });
            reserved.Add((origin.X + structure.Width / 2, origin.Z + structure.Length / 2,
                structure.Width / 2 + 1, structure.Length / 2 + 1));
        }

        SavePlacementRecords();
        ReportStamp("spslab", count, placed.Count);
        if (placed.Count == 0)
        {
            yield break;
        }

        if (!blocksAlreadyStamped)
        {
            foreach (string cut in InTransactions(placed.SelectMany(p => StampSettlementBlocks(p, surface, pace))))
            {
                yield return cut;
            }

            MarkFeatureStamped("spslabs");
        }

        foreach (var p in placed)
        {
            var lab = new SpsLabInstance
            {
                Min = new Vector3i(p.Origin.X, p.GroundY, p.Origin.Z),
                Max = new Vector3i(p.Origin.X + p.Structure.Width - 1, p.GroundY + p.Structure.Height, p.Origin.Z + p.Structure.Length - 1),
                Center = new Vector3f(p.Origin.X + p.Structure.Width / 2f, p.GroundY + 1, p.Origin.Z + p.Structure.Length / 2f),
            };
            foreach (var m in p.Structure.Markers)
            {
                var pos = new Vector3f(p.Origin.X + m.LocalPos.X + 0.5f, p.GroundY + m.LocalPos.Y + 0.5f, p.Origin.Z + m.LocalPos.Z + 0.5f);
                if (m.Type is "sps_cache" or "data_terminal")
                {
                    SpawnStructureLoot("sps_lab", m.Type, pos, p.Rng);
                }
            }

            _spsLabs.Add(lab);
            RegisterFootprintBox(StructureTypeRules.SpsLab, lab.Min, lab.Max); // #3514
        }

        _log.Info($"SPS labs on '{_world.LocationId}': {placed.Count} placed.");
    }

    /// <summary>
    /// #2696: whether a classified seat keeps the lab's open ground under the open sky. A frozen sea's thick ice reads as
    /// land to the classic wet gate (it carries a landing ship), so the search used to seat labs on the seabed under
    /// Titas' ice: the ship pad then lay under ice and water, counted as roofed (<see cref="InSpsLab"/>: no air, −90 °C),
    /// and the compound was hard to reach. A seat passes only when
    /// <list type="bullet">
    /// <item>it is a ground seat (flat, slope or shelf — never stilts, lava or an island) whose floor stands at or above
    /// the sea's surface (the ice top on a frozen sea), so no sea water is left over it;</item>
    /// <item>no standard footprint sample and no open column (<see cref="SpsLabGenerator.OpenColumns"/>: both pads, the
    /// doorways) holds water, ice or lava;</item>
    /// <item>no band (an arch, a crown) hangs over an open column, and the natural ground of every open column lies within
    /// the rows the stamper carves (<see cref="SettlementClearHeight"/>), so no terrain is left over a pad.</item>
    /// </list>
    /// Only the search asks it: a pinned placement record keeps its lab wherever it stands.
    /// </summary>
    private bool SpsLabSeatOpen(SettlementStructure s, Vector3i origin, string seat)
    {
        if (seat is not ("flat" or "slope" or "shelf"))
        {
            return false;
        }

        var planet = _world.Planet;
        int gy = origin.Y;
        if (gy < _generator.SeaLevel(planet)) // int.MinValue on a dry world
        {
            return false;
        }

        // The cheap water test over the footprint first: on a mostly frozen Titas most candidates are sea, and they fall
        // out here before the carve height is worked out (the result is the same in any order).
        foreach (var (x, z) in FootprintSamples(origin.X, origin.Z, s.Width, s.Length))
        {
            if (!DryColumn(x, z))
            {
                return false;
            }
        }

        int carveTop = gy + SettlementClearHeight(s, origin, gy, seat == "shelf") - 1;
        foreach (var (lx, lz) in SpsLabGenerator.OpenColumns)
        {
            int x = origin.X + lx, z = origin.Z + lz;
            if (!DryColumn(x, z) || _generator.SurfaceHeight(planet, x, z) > carveTop || _generator.ColumnHasBandAbove(planet, x, z))
            {
                return false;
            }
        }

        return true;

        // No water body (liquid or frozen, sea, pond or river) and no lava on this column.
        bool DryColumn(int x, int z)
            => !_generator.IsSurfaceLava(planet, x, z) && _generator.SurfaceIceThickness(planet, x, z) == 0
               && !_generator.TryGetWaterSurface(planet, x, z, out _, out _);
    }

    /// <summary>True inside a lab's footprint under a roof — no air, −90 °C.</summary>
    private bool InSpsLab(Vector3f pos)
    {
        if (_spsLabs.Count == 0)
        {
            return false;
        }

        int px = (int)System.Math.Floor(pos.X), py = (int)System.Math.Floor(pos.Y), pz = (int)System.Math.Floor(pos.Z);
        foreach (var lab in _spsLabs)
        {
            int dx = WorldConstants.WrapDeltaX(px - lab.Min.X, _world.Circumference);
            if (dx >= 0 && dx <= lab.Max.X - lab.Min.X && pz >= lab.Min.Z && pz <= lab.Max.Z
                && py >= lab.Min.Y && py <= lab.Max.Y && RoofedAt(pos))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The centre of the lab nearest to a position within <paramref name="range"/>, or null.</summary>
    private Vector3f? NearestSpsLab(Vector3f pos, float range)
    {
        Vector3f? best = null;
        float bestSq = range * range;
        foreach (var lab in _spsLabs)
        {
            float dx = (float)WorldConstants.WrapDeltaX(lab.Center.X - pos.X, _world.Circumference);
            float dz = lab.Center.Z - pos.Z;
            float sq = dx * dx + dz * dz;
            if (sq <= bestSq)
            {
                bestSq = sq;
                best = lab.Center;
            }
        }

        return best;
    }

    // ---------------- Test hooks ----------------

    /// <summary>Test/util: the SPS labs derived for the active world (their box and centre).</summary>
    public IReadOnlyList<(Vector3i Min, Vector3i Max, Vector3f Center)> SpsLabsForTest()
        => _spsLabs.Select(l => (l.Min, l.Max, l.Center)).ToList();

    /// <summary>Test/util: the planet-machine cap for a number of surface players on the active world.</summary>
    public int PlanetEnemyCapForTest(int targets) => PlanetEnemyCap(targets);

    /// <summary>Test/util: whether a position counts as inside a lab module.</summary>
    public bool InSpsLabForTest(Vector3f pos) => InSpsLab(pos);
}
