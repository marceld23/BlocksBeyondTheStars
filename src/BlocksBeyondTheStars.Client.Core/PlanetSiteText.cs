// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Guardian scanner's structure block of a planet scan (#4437), worded once for the overview card and the Map tab
    /// report: one line per kind that stands in the open, in the server's order — "3 settlements", "1 factory" (the
    /// <c>ui.overview.sites.&lt;kind&gt;_one</c> / <c>_many</c> pair, the game's singular/plural pattern). A body nobody has
    /// been on says so; a visited body with nothing in the open says that. Below tier 4 (and from an older server) there is no
    /// block at all.
    /// </summary>
    public static class PlanetSiteText
    {
        /// <summary>The block's lines (empty when the report carries no structure block).</summary>
        public static List<string> Lines(PlanetScanResult? r, Func<string, string> localize)
        {
            var lines = new List<string>();
            if (r == null || !r.SitesKnown)
            {
                return lines;
            }

            if (!r.SitesVisited)
            {
                lines.Add(localize("ui.overview.sites_unvisited"));
                return lines;
            }

            var sites = r.Sites ?? Array.Empty<NetPlanetSite>();
            if (sites.Length == 0)
            {
                lines.Add(localize("ui.overview.sites_none"));
            }

            foreach (var site in sites)
            {
                lines.Add(Line(site, localize));
            }

            return lines;
        }

        /// <summary>"3 settlements" — the singular key for one, the plural key with <c>{n}</c> otherwise. A kind without a
        /// text (a newer server's) reads "kind: n".</summary>
        public static string Line(NetPlanetSite site, Func<string, string> localize)
        {
            string n = site.Count.ToString(CultureInfo.InvariantCulture);
            string key = "ui.overview.sites." + site.Kind + (site.Count == 1 ? "_one" : "_many");
            string text = localize(key);
            return string.IsNullOrEmpty(text) || text == key ? site.Kind + ": " + n : text.Replace("{n}", n);
        }
    }
}
