// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Guardian line (#4505): on about every second new world with air (terrain generation 58+), one more generated line
/// — two Guardian stations (<see cref="GuardianStationGenerator"/>) far out in open country, a five-wide corridor between
/// them, drawn red on the clients. It is an intercity line under its own index (<see cref="GuardianTrainRules.LineIndex"/>,
/// pinned like any given route: the line record and its station records, the template naming the Guardian hall), so the
/// intercity builder stamps, protects, replays and runs it; only the decision and its train (the Guardian train,
/// GameServerGuardianTrain.cs) are its own. A world decides once: an older world never grows one, a world that rolled no
/// line (or found no room) records the skip. See docs/developer/GUARDIAN_TRAIN.md.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Station A's candidate rings around the landing pad, and the bearings tried per station.</summary>
    private static readonly int[] GuardianStationRings = { 160, 220, 300 };

    private const int GuardianStationBearings = 6;
    private const int GuardianPartnerTries = 4;

    /// <summary>The Guardian line of the active world: replayed from its record, or — on a world that never decided —
    /// decided now and pinned (a skip when it rolls none or nothing fits) — added to the world's lines. None when the world has none.</summary>
    private IEnumerable<string> GuardianRailPlan(PlanetType planet, List<IntercityPlan> lines, WorldLoadPace pace)
    {
        var rec = FindPlacementRecord(IntercityLineKind, GuardianTrainRules.LineIndex);
        if (rec is not null)
        {
            var replayed = rec.Placed ? ReplayIntercityLine(rec) : null;
            if (rec.Placed && replayed is null)
            {
                _log.Warn($"The Guardian line record of '{_world.LocationId}' could not be replayed — the line stays off this load.");
            }

            if (replayed is not null)
            {
                lines.Add(replayed);
            }

            yield break;
        }

        if (!_config.PlaceIntercityRail || !StructureKindDue(StructureTypeRules.GuardianRail))
        {
            yield break; // an older world never grows one; a server that switched the lines off decides nothing
        }

        var decided = new Outcome<IntercityPlan>();
        foreach (string cut in DecideGuardianRail(planet, lines, decided, pace))
        {
            yield return cut;
        }

        if (decided.Value is not { } plan)
        {
            RecordPlacementSkip(IntercityLineKind, GuardianTrainRules.LineIndex);
            SavePlacementRecords();
            yield break;
        }

        PinIntercityPlan(plan);
        SavePlacementRecords();
        lines.Add(plan);
    }

    /// <summary>The world's roll for its Guardian line (see <see cref="LaneRoll"/>).</summary>
    internal static double GuardianRailRoll(long worldSeed, string locationId) => LaneRoll(worldSeed, "guardianrail:" + locationId);

    /// <summary>The fresh decision: the kind's conditions, the chance on the line's own lane, then station A on rings round
    /// the pad and station B a few hundred blocks off it, until a route fits under the rolled limits and keeps clear of every
    /// structure and line. Nothing decided when there is none.</summary>
    private IEnumerable<string> DecideGuardianRail(PlanetType planet, IReadOnlyList<IntercityPlan> others, Outcome<IntercityPlan> decided, WorldLoadPace pace)
    {
        if (!StructureConditionsHold(StructureTypeRules.GuardianRail, planet) || planet.RestrictStructures)
        {
            yield break;
        }

        double roll = GuardianRailRoll(_meta.Seed, _world.LocationId);
        if (roll >= StructureChance(StructureTypeRules.GuardianRail, null))
        {
            yield break;
        }

        var keep = GuardianRailKeepClear(others);
        var limits = IntercityLimits.Rolled(_generator.TerrainGeneration);
        int padX = _landingPads.Count > 0 ? _landingPads[0].CenterX : 0, padZ = _landingPads.Count > 0 ? _landingPads[0].CenterZ : 0;
        double turn = roll * 2.0 * Math.PI; // each world starts its search on its own bearing
        foreach (int ring in GuardianStationRings)
        {
            for (int a = 0; a < GuardianStationBearings; a++)
            {
                double bearing = turn + (a * 2.0 * Math.PI / GuardianStationBearings);
                int ax = padX + (int)Math.Round(Math.Cos(bearing) * ring), az = padZ + (int)Math.Round(Math.Sin(bearing) * ring);
                foreach (string cut in TryGuardianPartner(ax, az, bearing, keep, limits, padX, padZ, decided, pace))
                {
                    yield return cut;
                }

                if (decided.Value is not null)
                {
                    yield break;
                }
            }
        }

        _log.Info($"Guardian line on '{_world.LocationId}': no room found.");
    }

    /// <summary>Station B for station A at (<paramref name="ax"/>, <paramref name="az"/>): outward from the pad first, then
    /// to either side, at the far and the near end of the distance band.</summary>
    private IEnumerable<string> TryGuardianPartner(int ax, int az, double outward, List<(int Cx, int Cz, int Hw, int Hl)> keep,
        IntercityLimits limits, int padX, int padZ, Outcome<IntercityPlan> decided, WorldLoadPace pace)
    {
        for (int b = 0; b < GuardianPartnerTries; b++)
        {
            double bearing = outward + (b switch { 1 => 0.7, 2 => -0.7, _ => 0.0 });
            float dist = b == 3 ? GuardianTrainRules.MinStationDistance : GuardianTrainRules.MaxStationDistance - 40f;
            int bx = ax + (int)Math.Round(Math.Cos(bearing) * dist), bz = az + (int)Math.Round(Math.Sin(bearing) * dist);
            if (!GuardianStationSpotClear(ax, az, keep, padX, padZ) || !GuardianStationSpotClear(bx, bz, keep, padX, padZ))
            {
                continue;
            }

            if (pace.Due)
            {
                yield return "planning the Guardian line";
            }

            var route = new IntercityGivenRoute(GuardianTrainRules.LineIndex) { Guardian = true };
            route.Stops.Add(new IntercityGivenStop(GuardianStationName(0), ax, az));
            route.Stops.Add(new IntercityGivenStop(GuardianStationName(1), bx, bz));
            if (PlanGivenIntercityRoute(route, limits, out string why) is { } plan && GuardianRouteClear(plan, keep))
            {
                decided.Value = plan;
                yield break;
            }

            _log.Info($"Guardian line on '{_world.LocationId}': ({ax},{az}) ↔ ({bx},{bz}) does not fit ({(why.Length > 0 ? why : "it crosses a structure")}).");
        }
    }

    /// <summary>The station records' names (the map shows the localized "Guardian Station" for both).</summary>
    private static string GuardianStationName(int stop) => "Guardian Station " + (stop == 0 ? "A" : "B");

    /// <summary>Whether a Guardian station centred here keeps clear of the pad and every reserved box.</summary>
    private bool GuardianStationSpotClear(int x, int z, List<(int Cx, int Cz, int Hw, int Hl)> keep, int padX, int padZ)
    {
        double dx = WorldConstants.WrapDeltaX((double)(x - padX), _world.Circumference), dz = z - padZ;
        int half = GuardianStationGenerator.Length / 2 + 2;
        return dx * dx + dz * dz >= GuardianTrainRules.PadClearance * GuardianTrainRules.PadClearance
               && !OverlapsFootprint(x, z, half, half, keep, 4);
    }

    /// <summary>Whether the planned line's stations and spans keep clear of every reserved box (sampled every 6 blocks).</summary>
    private bool GuardianRouteClear(IntercityPlan plan, List<(int Cx, int Cz, int Hw, int Hl)> keep)
    {
        foreach (var st in plan.Stops)
        {
            var (cx, cz, hw, hl) = st.Rect;
            if (OverlapsFootprint(cx, cz, hw, hl, keep, 4))
            {
                return false;
            }
        }

        int circ = _world.Circumference;
        for (int j = 0; j < plan.Pylons.Count - 1; j++)
        {
            var p = plan.Pylons[j];
            var q = plan.Pylons[j + 1];
            double dx = WorldConstants.WrapDeltaX((double)(q.X - p.X), circ), dz = q.Z - p.Z;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dz * dz) / 6.0));
            for (int s = 0; s <= steps; s++)
            {
                int x = (int)Math.Round(p.X + dx * s / steps), z = (int)Math.Round(p.Z + dz * s / steps);
                if (!plan.IsStationPylon(j) && OverlapsFootprint(x, z, 3, 3, keep, 2))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>What the Guardian line keeps clear of: what any line keeps clear of (the pads, the wreck site, the registered
    /// boxes), every settlement, and the other lines' stations and spans.</summary>
    private List<(int Cx, int Cz, int Hw, int Hl)> GuardianRailKeepClear(IReadOnlyList<IntercityPlan> others)
    {
        var keep = IntercityKeepClear();
        foreach (var s in _settlements)
        {
            keep.Add(((s.Min.X + s.Max.X) / 2, (s.Min.Z + s.Max.Z) / 2, (s.Max.X - s.Min.X) / 2 + 1, (s.Max.Z - s.Min.Z) / 2 + 1));
        }

        int circ = _world.Circumference;
        foreach (var plan in others)
        {
            keep.AddRange(plan.Stops.Select(st => st.Rect));
            for (int j = 0; j < plan.Pylons.Count - 1; j++)
            {
                var p = plan.Pylons[j];
                var q = plan.Pylons[j + 1];
                int dx = WorldConstants.WrapDeltaX(q.X - p.X, circ), dz = q.Z - p.Z;
                keep.Add((p.X + dx / 2, p.Z + dz / 2, Math.Abs(dx) / 2 + 3, Math.Abs(dz) / 2 + 3));
            }
        }

        return keep;
    }

    /// <summary>The <c>/tp guardianstation [n]</c> targets (#4515): the two stations of the active world's Guardian line, in
    /// line order — the train waits for its guards at the first —, named as on the map. The spot is on the platform at the
    /// hall's middle, across the track from the Archive Guardian's post, between the train and the post row: laid by the
    /// generator and protected, so it is always free to stand on, whatever the ground around the hall looks like.</summary>
    private void AppendGuardianStationTargets(List<TeleportTarget> list, PlayerSession session)
    {
        int n = 0;
        foreach (var st in Intercity.Stations.Where(s => s.Guardian))
        {
            n++;
            var (x, z) = GuardianStationGenerator.ToStructure(st.Heading, GuardianStationGenerator.StopU, GuardianStationGenerator.ArrivalV);
            var at = new Vector3f((float)WorldConstants.WrapX(st.Origin.X + x + 0.5, _world.Circumference), st.Origin.Y + 1f, st.Origin.Z + z + 0.5f);
            list.Add(new TeleportTarget("guardianstation", n, Named("guardianstation", n, Localize(session.Locale, "poi.guardian_station")), at));
        }
    }

    /// <summary>Test seam: the active world's Guardian line — its stations (origin, heading, footprint) and pylon count;
    /// null when the world has none.</summary>
    internal (List<(int X, int Z, int Heading, int W, int L)> Stations, int Pylons)? GuardianRailForTest
        => Intercity.Lines.FirstOrDefault(l => l.Plan.Guardian) is { } line
            ? (line.Stations.Select(s => (s.Origin.X, s.Origin.Z, s.Heading, s.W, s.L)).ToList(), line.Pylons.Count)
            : null;

    /// <summary>Test seam: the placement record of the Guardian line ("placed", "skip" or "none").</summary>
    internal string GuardianRailRecordForTest
        => FindPlacementRecord(IntercityLineKind, GuardianTrainRules.LineIndex) is { } r ? (r.Placed ? "placed" : "skip") : "none";
}
