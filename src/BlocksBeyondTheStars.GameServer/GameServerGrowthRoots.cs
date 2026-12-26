// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What holds a growth form (generation 62, <see cref="GrowthForms"/>; partial of <see cref="GameServer"/>).
/// <para>
/// The <b>ledge vine</b> holds on to the block BESIDE it: whatever is solid on one of its four sides (<see
/// cref="PropShapes.HoldsLight"/>, the rule of a wall torch). It falls when the last such block goes and never with the vine above or
/// below it, so a curtain can be thinned out cell by cell.
/// </para>
/// <para>
/// A growth form is a big, showy plant, so it is decoration as well: it may stand (or hang) on any solid block, not only on the
/// ground it grows on. Whether it comes back there is the other question, and that one keeps the catalog's hosts
/// (<see cref="IsValidFloraHost"/>); VEGA says so once.
/// </para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>VEGA's once-only line about a growth form on ground it will not grow back on.</summary>
    private const string PlantStaysPickedHint = "plant_stays_picked";

    private string PlantKey(ushort floraId) => _content.BlockById(new BlockId(floraId))?.Key ?? string.Empty;

    /// <summary>Whether a plant roots in the block beside it (<see cref="FloraCatalog.Clings"/>).</summary>
    private bool ClingsToSide(ushort floraId) => floraId != 0 && FloraCatalog.Clings(PlantKey(floraId));

    /// <summary>Whether a plant is a growth form that hangs, under a crown or before a wall.</summary>
    private bool IsHangingGrowth(ushort floraId) => floraId != 0 && GrowthForms.Hangs(PlantKey(floraId));

    private bool HoldsPlant(int x, int y, int z)
        => PropShapes.HoldsLight(_world.Definition(_world.GetBlock(WorldConstants.CanonicalBlock(new Vector3i(x, y, z), _world.Circumference))));

    /// <summary>Whether one of the four blocks beside a cell is solid enough to hold a vine.</summary>
    private bool HeldBesides(Vector3i cell)
        => HoldsPlant(cell.X + 1, cell.Y, cell.Z) || HoldsPlant(cell.X - 1, cell.Y, cell.Z)
            || HoldsPlant(cell.X, cell.Y, cell.Z + 1) || HoldsPlant(cell.X, cell.Y, cell.Z - 1);

    /// <summary>Whether a plant may be planted in a cell: where it grows — and a growth form wherever something solid holds it.</summary>
    private bool FloraMayStand(ushort floraId, Vector3i cell)
    {
        if (IsValidFloraHost(floraId, cell))
        {
            return true;
        }

        string key = PlantKey(floraId);
        return GrowthForms.IsGrowthForm(key) && !FloraCatalog.Clings(key)
            && HoldsPlant(cell.X, GrowthForms.Hangs(key) ? cell.Y + 1 : cell.Y - 1, cell.Z);
    }

    /// <summary>The refusal for a plant that nothing holds: each kind says where it wants to be put.</summary>
    private static string NothingHoldsPlant(string key)
        => !GrowthForms.Hangs(key) ? "@srv.place.plant_ground" : FloraCatalog.Clings(key) ? "@srv.place.plant_wall" : "@srv.place.plant_hang";

    /// <summary>A growth form was planted where it will not grow back once it is picked: a hint, never a refusal.</summary>
    private void SayPlantStaysPicked(PlayerSession session, ushort floraId, Vector3i cell)
    {
        if (GrowthForms.IsGrowthForm(PlantKey(floraId)) && !IsValidFloraHost(floraId, cell))
        {
            ShipAiHintOnce(session, PlantStaysPickedHint);
        }
    }

    /// <summary>Whether a picked plant's cell is free for it to come back: air — or, for a plant that grows in water, the water it
    /// left behind (#4707) or that ran in after it was broken off (<see cref="FloraCatalog.RegrowsInWater"/>).</summary>
    private bool FloraMayRegrowInto(Vector3i cell, ushort floraId, out bool intoWater)
    {
        var there = _world.GetBlock(cell);
        intoWater = !there.IsAir && there.Value == _waterId && FloraCatalog.RegrowsInWater(PlantKey(floraId),
            waterAbove: _world.GetBlock(new Vector3i(cell.X, cell.Y + 1, cell.Z)).Value == _waterId);
        return there.IsAir || intoWater;
    }

    /// <summary>The block beside <paramref name="cell"/> is gone: a vine there that nothing else holds falls, and one that waits to
    /// grow back does not come any more.</summary>
    private void PopWallPlant(Vector3i cell)
    {
        if (!WithinBuildHeight(cell.Y) || InShipInterior(cell))
        {
            return; // a parked ship's furnishing is never disturbed (the granular rule)
        }

        var id = _world.GetBlock(cell);
        if (id.IsAir)
        {
            if (_floraRegrow.TryGetValue(cell, out var regrow) && ClingsToSide(regrow.FloraId) && !HeldBesides(cell))
            {
                ForgetFloraRegrow(cell);
            }
        }
        else if (IsFlora(id.Value) && ClingsToSide(id.Value) && !HeldBesides(cell))
        {
            PopProp(cell, id, PlantDrops(cell, id));
        }
    }

    /// <summary>Whether a vine beside <paramref name="cell"/> would lose a hold when the cell is opened — for the miners, who leave
    /// such a cell alone. Loaded chunks only (never loads one).</summary>
    private bool HoldsSidePlant(Vector3i cell)
    {
        foreach (var side in FloraHorizontalDirs)
        {
            if (ClingsToSide(_world.GetBlockIfLoaded(WorldConstants.CanonicalBlock(cell + side, _world.Circumference)).Value))
            {
                return true;
            }
        }

        return false;
    }
}
