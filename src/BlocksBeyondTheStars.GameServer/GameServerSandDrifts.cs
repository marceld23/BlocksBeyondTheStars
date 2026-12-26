// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Weather;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4677: a sandstorm leaves drifts of sand. They come and go through the weather snow's own pass (<c>GameServerWeatherEvents</c>:
/// interval, budget, limit per world, settling radius, clear zone around players, save table); this part holds what is special
/// about sand:
/// <list type="bullet">
/// <item><b>What:</b> the world's own loose surface block (sand, red sand …). A world without one gets no drifts.</item>
/// <item><b>When:</b> while a sandstorm blows at a player's own position; after it the wind takes the cells again, one by
/// one, within a few minutes of play.</item>
/// <item><b>Where:</b> on open, natural ground only — sand, rock or soil — in small tongues along the wind, mostly in the lee of something
/// (<see cref="SandDriftShape"/>). Never where a player built or dug, in a base, a settlement or another structure, on a landing
/// pad, by a door, or beside anybody.</item>
/// <item><b>A cell a player touched is out:</b> a drift dug away gives its sand once and never comes back there; a dyed or
/// painted one belongs to the player and stays.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>No drift lies this close (blocks, sideways) to a cell a player ever changed.</summary>
    private const int SandClearOfEdits = 2;

    /// <summary>The sand drifts of the active world.</summary>
    private WeatherDepositKind SandDeposits()
        => new(DriftBlockOf(_worlds.Active.PlanetType), _worlds.Active.SandDrifts, Sand: true);

    /// <summary>The block a planet type's sandstorms pile up: its surface block if that is loose ground, else 0 (no drifts).
    /// Snow is loose too, but it has its own pass.</summary>
    private ushort DriftBlockOf(string planetType)
        => _content.GetPlanet(planetType) is { SurfaceBlock: { Length: > 0 } key } && key != "snow"
           && _content.GetBlock(key) is { Granular: true } block ? block.NumericId.Value : (ushort)0;

    /// <summary>Whether a sandstorm blows at the player's own position (a neighbouring biome may lie in the sun).</summary>
    private bool SandstormAt(PlayerSession session)
    {
        if (_planetWeatherMode != "dynamic" || session.OtherSide)
        {
            return false;
        }

        var at = session.State.Position;
        var (state, intensity) = BiomeWeatherAt(at);
        return intensity >= DepositMinIntensity
            && WeatherProjection.IsSandstorm(state, _content.GetPlanet(_worlds.Active.PlanetType),
                PrecipitationFor(state, CurrentTemperature(state, _dayFraction, at)));
    }

    private bool SandstormAtAnyPlayer()
    {
        foreach (var session in JoinedInActiveWorld())
        {
            if (!session.State.InEva && !session.State.AboardShip && SandstormAt(session))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a drift may rest on this block: the world's own sand, or any other ground that is still as the generator
    /// made it (a road or a floor of the same stone is not) — plain, and no drift itself.</summary>
    private bool IsDriftGround(WeatherDepositKind kind, Vector3i cell, BlockId here)
        => (here.Value == kind.Block || (IsBareGround(_content.BlockById(here)) && _world.IsNaturalIfLoaded(cell)))
           && _world.GetShapeIfLoaded(cell) == 0
           && !kind.Cells.ContainsKey(WorldConstants.CanonicalBlock(cell, _world.Circumference));

    /// <summary>Whether a block is one the generator makes open ground of: the rocks, soils and sands with a biome palette
    /// (<see cref="BlockDefinition.BiomePalette"/>). Sand does not stay on snow and ice.</summary>
    private static bool IsBareGround(BlockDefinition? block)
        => block is { Solid: true, Liquid: false, Category: "terrain", BiomePalette: { Length: > 0 } palette } && palette != "frost";

    /// <summary>Lays the tongue the probed cell belongs to, at most <paramref name="budget"/> cells, and returns how many it
    /// laid. Behind an obstacle it starts right at the obstacle; on open ground it starts at the cell. It ends at the first step
    /// up or down and at the first cell that must stay free.</summary>
    private int LaySandTongue(WeatherDepositKind kind, Vector3i probed, int budget)
    {
        float wind = _sim.WindDirection;
        var (start, length) = TongueAt(kind, probed, wind);
        int placed = 0, index = -1;
        foreach (var (dx, dz) in SandDriftShape.Tongue(wind, length))
        {
            index++;
            if (placed >= budget)
            {
                break;
            }

            var wanted = WorldConstants.CanonicalBlock(new Vector3i(start.X + dx, start.Y, start.Z + dz), _world.Circumference);
            if (kind.Cells.ContainsKey(wanted))
            {
                continue; // laid by an earlier pass
            }

            if (!TryFindDepositSurface(kind, wanted.X, wanted.Y, wanted.Z, out var cell) || cell != wanted || !SandMayLieAt(cell))
            {
                break;
            }

            DepositAt(kind, cell, SandDriftShape.LifeSeconds(index, length, _weatherDepositRng.NextDouble()));
            placed++;
        }

        return placed;
    }

    /// <summary>The start and the length of the tongue a cell belongs to under this wind; length 0 = nothing lies here.</summary>
    private (Vector3i Start, int Length) TongueAt(WeatherDepositKind kind, Vector3i cell, float wind)
    {
        for (int k = 1; k <= SandDriftShape.LeeReach; k++)
        {
            var (ux, uz) = SandDriftShape.Along(wind, k);
            var upwind = WorldConstants.CanonicalBlock(new Vector3i(cell.X - ux, cell.Y, cell.Z - uz), _world.Circumference);
            if (kind.Cells.ContainsKey(upwind))
            {
                return (cell, 0); // a drift is no shelter for the next one, or a long storm would join them all up
            }

            var there = _world.GetBlockIfLoaded(upwind);
            if (there.IsAir)
            {
                continue;
            }

            if (IsFluid(there.Value) || IsLiquid(there))
            {
                return (cell, 0);
            }

            var (bx, bz) = SandDriftShape.Along(wind, k - 1);
            var start = WorldConstants.CanonicalBlock(new Vector3i(cell.X - bx, cell.Y, cell.Z - bz), _world.Circumference);
            return (start, SandDriftShape.LeeLength(start.X, start.Z));
        }

        return (cell, SandDriftShape.FreeLength(cell.X, cell.Z));
    }

    /// <summary>The places blown sand keeps clear of beyond those of the snow: everything a player changed and its surroundings, bases,
    /// settlements and every other structure, landing pads, doors, and the cells beside people, animals and vehicles.</summary>
    private bool SandMayLieAt(Vector3i cell)
        => !InAnyBaseZone(cell) && !NpcCellStrictlyProtected(cell) && !IsProtectedStructureCell(cell) && !IsOnLandingPad(cell)
           && Footprints.Covering(cell.X, cell.Z, static kind => kind is StructureTypeRules.Underground or StructureTypeRules.WreckSite) is null
           && !FestivalCellNearBody(cell) && !VehicleBeside(cell) && !DoorBeside(cell) && !PlayerEditsAround(cell, SandClearOfEdits);

    private bool VehicleBeside(Vector3i cell)
    {
        foreach (var s in _speeders)
        {
            if (Beside(cell, new Vector3f(s.Rec.X, s.Rec.Y, s.Rec.Z), reach: 3))
            {
                return true;
            }
        }

        return false;
    }

    private bool DoorBeside(Vector3i cell)
    {
        foreach (var d in _doors)
        {
            if (Beside(cell, d.Pos, reach: 2 + (int)d.Width))
            {
                return true;
            }
        }

        return false;
    }

    private bool Beside(Vector3i cell, Vector3f thing, int reach)
    {
        var at = thing.ToBlock();
        return Math.Abs(cell.Y - at.Y) <= 3
            && Math.Abs(WorldConstants.WrapDeltaX(cell.X - at.X, _world.Circumference)) <= reach
            && Math.Abs(WorldConstants.WrapDeltaZ(cell.Z - at.Z, _world.Circumference)) <= reach;
    }

    /// <summary>One pass of the wind after the storm: every drift ages, and those whose time is up go, unless something holds
    /// them (<see cref="SandDriftHeld"/>).</summary>
    private void CarrySandAway(WeatherDepositKind kind, bool force = false)
    {
        if (kind.Cells.Count > 0)
        {
            ClearDeposits(kind, ages: static _ => true, force, held: SandDriftHeld);
        }
    }

    /// <summary>Whether a drift must wait because something needs it: a block, a torch, a player or a vehicle on it, a torch,
    /// a lantern or a vine fixed to its side, a poster or a sign on it. Loads nothing: where a chunk around the drift is not
    /// loaded, anything a player changed right beside it holds it.</summary>
    private bool SandDriftHeld(Vector3i cell)
    {
        var above = new Vector3i(cell.X, cell.Y + 1, cell.Z);
        if (VehicleBeside(above) || DriftCarriesPlayer(above) || PosterHangsOn(cell))
        {
            return true;
        }

        return DriftSurroundingsLoaded(cell)
            ? !_world.GetBlockIfLoaded(above).IsAir || HoldsMountedLight(cell) || VineHangsOnlyOn(cell)
            : PlayerEditsAround(cell, 1);
    }

    /// <summary>Whether the drift's own cell, the one above it and the four beside it can all be read.</summary>
    private bool DriftSurroundingsLoaded(Vector3i cell)
    {
        bool Loaded(Vector3i at) => _world.IsChunkLoaded(WorldConstants.WorldToChunk(WorldConstants.CanonicalBlock(at, _world.Circumference)));
        return Loaded(cell) && Loaded(new Vector3i(cell.X, cell.Y + 1, cell.Z)) && Array.TrueForAll(FloraHorizontalDirs, side => Loaded(cell + side));
    }

    /// <summary>Whether a vine beside the drift has no other hold. One that also hangs on the rock behind it does not keep the
    /// drift (<see cref="HoldsSidePlant"/> says yes to both), or a drift beside a wild vine would stay for good.</summary>
    private bool VineHangsOnlyOn(Vector3i cell)
    {
        bool Holds(Vector3i at)
            => WorldConstants.CanonicalBlock(at, _world.Circumference) is var n && n != cell
               && PropShapes.HoldsLight(_world.Definition(_world.GetBlockIfLoaded(n)));

        foreach (var side in FloraHorizontalDirs)
        {
            var vine = WorldConstants.CanonicalBlock(cell + side, _world.Circumference);
            if (ClingsToSide(_world.GetBlockIfLoaded(vine).Value) && !Array.Exists(FloraHorizontalDirs, d => Holds(vine + d)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a poster, a sign or an item frame hangs or stands on this block. One it merely covers does not count.</summary>
    private bool PosterHangsOn(Vector3i cell)
    {
        var board = _worlds.Active.Posters.World;
        return board.ByCell.TryGetValue(cell, out var ids)
            && ids.Exists(id => board.ById.TryGetValue(id, out var poster) && PosterCellsOf(board, poster).Exists(c => c.Backing == cell));
    }

    /// <summary>Whether a player stands in the cell (canonical, so also across the world's seam).</summary>
    private bool DriftCarriesPlayer(Vector3i cell)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            if (WorldConstants.CanonicalBlock(s.State.Position.ToBlock(), _world.Circumference) == cell)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>BlockSet hook: a drift's cell that holds anything but its sand is no drift any more (dug, built over, stamped),
    /// and neither is one a player changed in place — a dyed or painted drift is theirs and stays.</summary>
    private void OnSandDriftCellSet(LoadedWorld world, Vector3i cell, bool byPlayer)
    {
        if (world.SandDrifts.Count == 0 || !world.SandDrifts.ContainsKey(cell)
            || (!byPlayer && world.World.GetBlockIfLoaded(cell).Value == DriftBlockOf(world.PlanetType)))
        {
            return;
        }

        world.SandDrifts.Remove(cell);
        _repo.DeleteWeatherDeposit(world.LocationId, cell);
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam: lays one tracked drift cell exactly as a sandstorm would.</summary>
    internal void DepositSandForTest(Vector3i cell, double seconds) => DepositAt(SandDeposits(), cell, seconds);

    /// <summary>Test seam: whether blown sand may lie in this column, and where.</summary>
    internal bool SandSurfaceForTest(int x, int fromY, int z, out Vector3i cell)
        => TryFindDepositSurface(SandDeposits(), x, fromY, z, out cell) && SandMayLieAt(cell);

    /// <summary>Test seam: one snow-and-sand pass as the tick runs it, by the weather there is.</summary>
    internal void WeatherDepositPassForTest() => TickWeatherDeposits();

    /// <summary>Test seam: makes room in the ledger of drifts down to <paramref name="keep"/> cells, as at the limit.</summary>
    internal void MakeRoomForSandForTest(int keep) => MakeRoomForDeposits(SandDeposits(), keep);

    /// <summary>Test seam: the drift cells of the active world with the calm seconds each has left.</summary>
    internal IReadOnlyDictionary<Vector3i, double> SandDriftsForTest => _worlds.Active.SandDrifts;
}
