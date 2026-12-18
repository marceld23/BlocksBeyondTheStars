// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The <c>/tp</c> targets of the lost civilizations' sites (#3654) and of the giant wrecks (#3655): a civilization site of the
/// current body — on land or under water on the seabed —, the giant wrecks on the current body named after their ship, and
/// the giant wrecks in space of the player's current system, which a teleport BOARDS directly (the station travel path).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>#3654: every civilization site of the current body, in stamp order, named in the player's language — the
    /// target stands in front of the footprint (like a landmark's). #3702: a site under water is the exception — its natural
    /// surroundings can be a sandbank at the surface beside a sunken ruin, so the target lies in the ruin on its floor
    /// (<see cref="SunkenStandSpot"/>), in front of the footprint only when the ruin has no such floor.</summary>
    private void AppendCivilizationTargets(List<TeleportTarget> list, PlayerSession session)
    {
        for (int i = 0; i < _civSites.Count; i++)
        {
            var site = _civSites[i];
            var (cx, _, _, _) = site.Rect;
            var spot = (site.WaterTop is not null ? SunkenStandSpot(site) : null)
                       ?? StandSpot(WorldConstants.WrapX(cx, _world.Circumference), site.Origin.Z - 3);
            list.Add(new TeleportTarget("civ", i + 1, Named("civ", i + 1, LandmarkName(site, session.Locale)), spot));
        }
    }

    /// <summary>#3702: how far under a sunken site's ground the search for its floor starts (the bowl around the Grand
    /// Technicians' eye lies up to five blocks deep) and how far over it a floor may lie.</summary>
    private const int SunkenStandBelow = 8;
    private const int SunkenStandAbove = 3;

    /// <summary>#3702: a spot on a sunken site's floor in the open water: from the footprint's centre outward along −Z (the
    /// side the land target faces), the first column with a solid floor under two cells of WATER — never an air pocket or the
    /// red fluid in a tank — between <see cref="SunkenStandBelow"/> under the site's ground and <see cref="SunkenStandAbove"/>
    /// over it, and nothing above it up to the sea's surface (open to the sea: not a channel under a building — the giant
    /// dwelling has one under its eye). For the giant dwelling that is the bowl beside the eye and its tank. Null when no
    /// column qualifies.</summary>
    private Vector3f? SunkenStandSpot(LandmarkInstance site)
    {
        var water = _content.GetBlock("water")?.NumericId;
        if (water is not { } w)
        {
            return null;
        }

        var (cx, cz, _, hl) = site.Rect;
        int x = WorldConstants.WrapX(cx, _world.Circumference), surface = site.WaterTop ?? site.Max.Y;
        bool Water(int y, int z) => _world.GetBlock(new Vector3i(x, y, z)).Value == w.Value;
        for (int dz = 0; dz <= hl; dz++)
        {
            int z = cz - dz;
            for (int y = site.GroundY - SunkenStandBelow; y <= site.GroundY + SunkenStandAbove; y++)
            {
                if (IsBodyBlockingCell(x, y - 1, z) && Water(y, z) && Water(y + 1, z) && OpenAbove(x, y + 2, z, surface))
                {
                    return new Vector3f(x + 0.5f, y, z + 0.5f);
                }
            }
        }

        return null;
    }

    /// <summary>#3702: whether no cell from <paramref name="fromY"/> up to <paramref name="toY"/> blocks a body.</summary>
    private bool OpenAbove(int x, int fromY, int z, int toY)
    {
        for (int y = fromY; y <= toY; y++)
        {
            if (IsBodyBlockingCell(x, y, z))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>#3655: the giant wrecks on the current body (named after their ship) and then those in space of the player's
    /// current system — a space wreck carries its station id, so the teleport boards it instead of moving the player on this
    /// body.</summary>
    private void AppendGiantWreckTargets(List<TeleportTarget> list, PlayerSession session)
    {
        int n = 0;
        for (int i = 0; i < _giantWrecks.Count; i++)
        {
            var (cx, _, _, _) = _giantWrecks[i].Rect;
            n++;
            list.Add(new TeleportTarget("giantwreck", n, Named("giantwreck", n, LandmarkName(_giantWrecks[i], session.Locale)),
                SurfaceSpot(WorldConstants.WrapX(cx, _world.Circumference), _giantWrecks[i].Origin.Z - 3)));
        }

        AppendSpaceGiantWreckTargets(list, session, n);
    }

    /// <summary>The giant wrecks in space of the player's current system, numbered on after <paramref name="n"/>: labelled
    /// "wreck name · ship" (the wreck's own name, not a planet's), each with the body leaving it puts the player into flight at
    /// (#4442). One that had to stay away is left out; listing builds none (that happens on the way aboard, where
    /// <see cref="TravelToStation"/> checks it).</summary>
    private void AppendSpaceGiantWreckTargets(List<TeleportTarget> list, PlayerSession session, int n)
    {
        string? system = SystemOf(session)?.Id;
        if (system is null)
        {
            return;
        }

        foreach (var site in _giantDerelicts.Values.Where(s => s.SystemId == system).OrderBy(s => s.Index))
        {
            if (site.Retired)
            {
                continue;
            }

            n++;
            string label = site.Body.Name + " · " + TemplateDisplayName(site.Template, session.Locale);
            string bodyId = StationReturnLocation(site.Id, site.Body).Loc; // where LeaveStation sets the player down
            string bodyName = _galaxy?.FindBody(bodyId) is { } body ? StarMapBodyName(session, body) : LocationNamesFor(bodyId).Planet;
            list.Add(new TeleportTarget("giantwreck", n, Named("giantwreck", n, label), default, site.Id, bodyId, bodyName));
        }
    }

    /// <summary>The targets <c>/tp</c> offers while the player is flying: only the giant wrecks in space of the system.</summary>
    private List<TeleportTarget> SpaceTeleportTargets(PlayerSession session)
    {
        var list = new List<TeleportTarget>();
        AppendSpaceGiantWreckTargets(list, session, 0);
        return list;
    }

    /// <summary>A standing spot over column (x, z): from the generated ground up to the first two cells a body fits in — a
    /// liquid counts as passable, so under water this is the seabed, on land the ground (#3654).</summary>
    private Vector3f StandSpot(int x, int z)
    {
        int y = _generator.SurfaceHeight(_world.Planet, x, z) + 1;
        for (int i = 0; i < TeleportClearProbeHeight; i++, y++)
        {
            if (!IsBodyBlockingCell(x, y, z) && !IsBodyBlockingCell(x, y + 1, z))
            {
                break;
            }
        }

        return new Vector3f(x + 0.5f, y, z + 0.5f);
    }
}
