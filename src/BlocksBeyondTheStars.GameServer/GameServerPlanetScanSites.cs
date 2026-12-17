// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Guardian scanner (ship scanner tier 4, #4437): what stands on a planet somebody has visited. The structures a body
/// stamped were pinned at its first load (<see cref="WorldMetadata.Placements"/>, <see cref="WorldMetadata.StructureCounts"/>),
/// so the scan counts them from the save without loading the world — one row per kind that stands in the open, the kinds the
/// player is meant to find left out (<see cref="StructureScanRules"/>, <c>data/scan_structures.json</c>). A body nobody has
/// been on has nothing pinned yet: the report says so. The landing chooser of such a ship marks the body's settlements and
/// cities by name (information only). Below tier 4 nothing here changes the report or the pad list.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Adds the structure block to a tier-4 report; a lower tier leaves the report as it was.</summary>
    private void AddPlanetSites(PlanetScanResult result, int tier)
    {
        if (tier < StructureScanRules.Tier)
        {
            return;
        }

        result.SitesKnown = true;
        result.SitesVisited = StructureScanRules.Visited(_meta, result.BodyId);
        result.Sites = !result.SitesVisited
            ? System.Array.Empty<NetPlanetSite>()
            : _content.StructureScan.Count(_meta.Placements, result.BodyId)
                .Select(c => new NetPlanetSite { Kind = c.Kind, Count = c.Count })
                .ToArray();
    }

    /// <summary>The settlements and cities the landing chooser marks on <paramref name="body"/> for this pilot: only with the
    /// Guardian scanner aboard, only for a body of the pilot's own star system that somebody has visited — else none.</summary>
    private NetLandingSite[] LandingSitesFor(PlayerSession session, CelestialBody body)
    {
        if (ShipScanner(ShipOf(session)).Tier < StructureScanRules.Tier
            || ResolveLocationHostBody(CurrentBodyLocation(session)) is not { } here
            || here.SystemId != body.SystemId
            || !StructureScanRules.Visited(_meta, body.Id))
        {
            return System.Array.Empty<NetLandingSite>();
        }

        var rules = _content.StructureScan;
        var sites = new List<NetLandingSite>();
        foreach (var rec in _meta.Placements)
        {
            if (rec.LocationId != body.Id || rules.ShownKind(rec) is not { } kind || !rules.OnLandingMap(kind))
            {
                continue;
            }

            var (x, z) = SiteMiddle(rec, kind);
            sites.Add(new NetLandingSite { Kind = kind, Name = rec.Name, X = x, Z = z });
        }

        return sites.ToArray();
    }

    /// <summary>Where a site's marker goes: a city's plaza (a metropolis) or the middle of its grid, else the middle of a
    /// recorded footprint, else the record's origin (a settlement's corner — a few blocks off on the chooser's scale).</summary>
    private static (int X, int Z) SiteMiddle(StructurePlacementRecord rec, string kind)
    {
        if (kind == StructureScanRules.CityKind)
        {
            if (CityLayoutSpec.TryParse(rec.KitLayout, out var layout) && layout.Metro)
            {
                var (px, pz) = layout.PlazaCentre;
                return (rec.X + px, rec.Z + pz);
            }

            int half = (CityLayoutSpec.TryParse(rec.KitLayout, out var grid) ? grid : CityLayoutSpec.Default).Footprint / 2;
            return (rec.X + half, rec.Z + half);
        }

        return rec.Width > 0 && rec.Length > 0 ? (rec.X + (rec.Width / 2), rec.Z + (rec.Length / 2)) : (rec.X, rec.Z);
    }
}
