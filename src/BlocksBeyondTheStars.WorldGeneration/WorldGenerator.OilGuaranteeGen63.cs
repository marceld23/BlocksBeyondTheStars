// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 63 (#4685): every living world has oil (partial of <see cref="WorldGenerator"/>). The pockets are
/// rolled per cell with a chance of one in four, so a small world could roll none at all, although the scanner, the wiki and
/// the item texts say that living worlds have oil.
/// <para>From this generation a world whose rule allows oil and whose cells rolled no pocket gets exactly ONE more: its
/// radius, height, depth and seep come from a hash of the world by the same rule as every pocket, and its place is the first
/// of a fixed row of tries that lies under dry land, deep enough to be sealed, clear of the great caverns and away from the
/// landing pad the player starts at. The last resort lowers the pocket under the best place that was tried, so there is
/// always one.</para>
/// <para>The same answer serves the planet scanner on worlds of every generation (<see cref="HoldsOilPocket"/>): it asks
/// what the ground of that very world holds, not what its type allows. Found once per world from the natural ground at the
/// pockets' own columns — no chunk and no river is built for it.</para>
/// </summary>
public sealed partial class WorldGenerator
{
    private const long OilSubstituteSalt = 0x4685_01A5;
    private const int OilSubstituteTries = 256;

    /// <summary>The ground a river valley or a site grade may still take off the natural height above a pocket.</summary>
    private const int OilGroundReserve = 24;

    /// <summary>How far the added pocket stays from the first landing pad (planned at the origin, then moved to dry ground).</summary>
    private const int OilSubstitutePadDistance = 400;

    /// <summary>What a world's cells rolled, and the pocket that stands in when they rolled none.</summary>
    private sealed class OilFind
    {
        public bool Rolled;
        public bool HasSubstitute;
        public ulong Hash;
        public int X, Z, CentreY;
    }

    private static readonly WorldDataCache<OilFind> _oilFinds = new(64);
    private WorldSlot<OilFind>? _oilFindSlot;

    private OilFind OilFindFor(PlanetType planet, WonderProfile w)
    {
        var key = (_worldSeed, planet.Key, _circumference, _crateredWorld, _locationSalt, _continentsEnabled, _lavaCoreVolcanoes, WorldVariant);
        return _oilFindSlot is { } fast && fast.Key == key ? fast.Value : OilFindMiss(planet, w, key);
    }

    private OilFind OilFindMiss(PlanetType planet, WonderProfile w, (long, string, int, bool, long, bool, bool, int) key)
    {
        var find = _oilFinds.GetOrBuild(key, () => BuildOilFind(planet, w));
        _oilFindSlot = new WorldSlot<OilFind>(key, find);
        return find;
    }

    /// <summary>Whether this very world holds at least one pocket with oil in it - what the planet scanner tells. The world mode
    /// must be the body's own. False on a type without oil, and on a world of an older generation whose cells rolled none.</summary>
    public bool HoldsOilPocket(PlanetType planet)
    {
        if (!CarriesOilPockets(planet))
        {
            return false;
        }

        var w = WonderFor(planet);
        return w.OilGuarantee || OilFindFor(planet, w).Rolled;
    }

    /// <summary>Test seam: the added pocket's centre column, null on a world that rolled its own or has none.</summary>
    public (int X, int Z)? OilSubstituteForTest(PlanetType planet)
    {
        var w = WonderFor(planet);
        return w.OilGuarantee && OilFindFor(planet, w) is { HasSubstitute: true } find ? (find.X, find.Z) : null;
    }

    /// <summary>The pocket whose cell holds this column, with the column's offset from its centre: the added one within its
    /// reach, else the rolled one.</summary>
    private bool TryGetOilHotspot(PlanetType planet, WonderProfile w, int worldX, int worldZ,
        out ulong h, out double dx, out double dz, out int centreY)
    {
        if (w.OilGuarantee && OilFindFor(planet, w) is { HasSubstitute: true } find)
        {
            const double reach = OilMaxRadius + 4.0;
            OilSubstituteOffset(find, worldX, worldZ, out dx, out dz);
            if (System.Math.Abs(dx) <= reach && System.Math.Abs(dz) <= reach)
            {
                h = find.Hash;
                centreY = find.CentreY;
                return true;
            }
        }

        bool rolled = TryGetHotspot(w.Seed ^ OilHotspotSalt, OilCellSize, OilChance, OilMaxRadius + 4.0,
            worldX, worldZ, out h, out dx, out dz);
        centreY = OilPocketCentreY(planet, h);
        return rolled;
    }

    private void OilSubstituteOffset(OilFind find, int worldX, int worldZ, out double dx, out double dz)
    {
        int period = LatPeriod;
        dx = WorldConstants.WrapDeltaX((double)WorldConstants.WrapX(worldX, _circumference) - find.X, _circumference);
        dz = WrapLatDelta((double)worldZ - find.Z, period);
        while (System.Math.Abs(dz) > period / 2.0)
        {
            dz = WrapLatDelta(dz, period); // a caller may ask with a latitude several turns away
        }
    }

    /// <summary>Adds the added pocket to the oil echo's list when it lies within the radius.</summary>
    private void AddOilSubstituteNear(PlanetType planet, WonderProfile w, int worldX, int worldZ, int radius, List<OilPocketSite> found)
    {
        if (!w.OilGuarantee || OilFindFor(planet, w) is not { HasSubstitute: true } find)
        {
            return;
        }

        OilSubstituteOffset(find, worldX, worldZ, out double dx, out double dz);
        double distance = System.Math.Sqrt((dx * dx) + (dz * dz));
        if (distance > radius
            || !OilPocketColumn(w, find.Hash, 0.0, 0.0, find.CentreY, SurfaceHeight(planet, find.X, find.Z), out _, out _, out int lo, out int hi)
            || hi < lo)
        {
            return;
        }

        found.Add(new OilPocketSite { X = find.X, Z = find.Z, OilLo = lo, OilHi = hi, Distance = distance, Seeps = w.OilSeeps && IsSeepingPocket(find.Hash) });
    }

    // ---------------- finding it ----------------

    private OilFind BuildOilFind(PlanetType planet, WonderProfile w)
    {
        int reserve = w.OilGuarantee ? OilGroundReserve : 0; // the promise needs a pocket no valley can empty
        foreach (var (h, x, z) in RolledOilPockets(w))
        {
            if (OilLiesAt(planet, w, h, OilPocketCentreY(planet, h), x, z, NaturalSurfaceHeight(planet, x, z) - reserve))
            {
                return new OilFind { Rolled = true };
            }
        }

        return w.OilGuarantee ? PlaceOilSubstitute(planet, w) : new OilFind();
    }

    /// <summary>Every pocket the world's cells rolled: its hash and its centre column.</summary>
    private IEnumerable<(ulong Hash, int X, int Z)> RolledOilPockets(WonderProfile w)
    {
        int period = LatPeriod;
        int nx = System.Math.Max(1, (int)System.Math.Round(_circumference / OilCellSize));
        int nz = System.Math.Max(1, (int)System.Math.Round(period / OilCellSize));
        double cw = _circumference / (double)nx, ch = period / (double)nz;
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                int px = (int)(i * cw + cw / 2.0), pz = (int)(j * ch + ch / 2.0) - period / 2; // the cell's middle
                if (TryGetHotspot(w.Seed ^ OilHotspotSalt, OilCellSize, OilChance, OilMaxRadius + 4.0, px, pz,
                        out ulong h, out double dx, out double dz))
                {
                    yield return (h, WorldConstants.WrapX(px - (int)dx, _circumference), WorldConstants.WrapZ(pz - (int)dz, _circumference));
                }
            }
        }
    }

    /// <summary>Whether a pocket holds oil at its centre column under this ground, outside a great cavern (which is cut first).</summary>
    private bool OilLiesAt(PlanetType planet, WonderProfile w, ulong h, int centreY, int x, int z, int groundY)
    {
        if (!OilPocketColumn(w, h, 0.0, 0.0, centreY, groundY, out _, out _, out int lo, out int hi) || hi < lo)
        {
            return false;
        }

        return !TryGetCavernSpan(planet, x, z, out int cavLo, out int cavHi, out _) || lo < cavLo || hi > cavHi;
    }

    private OilFind PlaceOilSubstitute(PlanetType planet, WonderProfile w)
    {
        int period = LatPeriod;
        var (sea, _) = ResolveSeaFluid(planet);
        OilFind? driest = null, highest = null;
        int driestGround = 0, highestGround = 0;
        for (int i = 0; i < OilSubstituteTries; i++)
        {
            ulong place = Noise.Hash(w.Seed ^ OilSubstituteSalt, i, 1, 0);
            int x = (int)(place % (ulong)_circumference);
            int z = (int)((place >> 32) % (ulong)period) - period / 2;
            if (NearFirstPad(x, z))
            {
                continue;
            }

            ulong h = Noise.Hash(w.Seed ^ OilHotspotSalt ^ OilSubstituteSalt, i, 0, 0);
            int ground = NaturalSurfaceHeight(planet, x, z);
            var find = new OilFind { HasSubstitute = true, Hash = h, X = x, Z = z, CentreY = OilPocketCentreY(planet, h) };
            bool dry = ground > sea; // int.MinValue on a world without a sea
            bool sealedPocket = find.CentreY + (int)OilMaxHalfHeight + OilTopClearance <= ground - OilGroundReserve;
            bool clear = !OilTouchesHollow(planet, w, find, ground);
            if (dry && sealedPocket && clear)
            {
                return find;
            }

            if (clear && dry && (driest is null || ground > driestGround))
            {
                (driest, driestGround) = (find, ground);
            }

            if (highest is null || ground > highestGround)
            {
                (highest, highestGround) = (find, ground);
            }
        }

        // No try fitted as it was rolled (a world of deep valleys, or a sea without land): the best one, lowered under its ground.
        var last = driest ?? highest ?? new OilFind { HasSubstitute = true, Hash = (ulong)w.Seed, X = _circumference / 2 };
        int lastGround = NaturalSurfaceHeight(planet, last.X, last.Z);
        last.CentreY = System.Math.Min(last.CentreY, lastGround - OilGroundReserve - OilTopClearance - (int)OilMaxHalfHeight);
        return last;
    }

    private bool NearFirstPad(int x, int z)
    {
        double dx = WorldConstants.WrapDeltaX((double)x, _circumference);
        double reach = System.Math.Min(OilSubstitutePadDistance, LatPeriod / 4.0); // the smallest moon still has room
        return (dx * dx) + ((double)z * z) < reach * reach;
    }

    /// <summary>Whether a great cavern, a daylight hall or a volcano's crater lies at the pocket's middle or its four ends.</summary>
    private bool OilTouchesHollow(PlanetType planet, WonderProfile w, OilFind find, int ground)
    {
        const int reach = (int)OilMaxRadius;
        for (int i = 0; i < 5; i++)
        {
            int x = find.X + (i == 1 ? reach : i == 2 ? -reach : 0), z = find.Z + (i == 3 ? reach : i == 4 ? -reach : 0);
            if (TryGetCavernSpan(planet, x, z, out _, out _, out _) || TryGetVolcanoCrater(planet, x, z, out _)
                || (w.DaylightHalls && TryGetDaylightHallSpan(planet, w, x, z, ground, out _, out _, out _, out _)))
            {
                return true;
            }
        }

        return false;
    }
}
