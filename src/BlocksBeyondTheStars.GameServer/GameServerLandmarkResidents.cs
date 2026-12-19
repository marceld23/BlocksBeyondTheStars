// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// INHABITED landmarks (#3499) — a landmark whose template is <c>protected</c> and not a ruin: one building in the open
/// country that somebody keeps, like a lodge (a burger restaurant with a keeper who sells food). From terrain generation 39
/// residents and protection are apart: every intact landmark staffs its posts, and its box is protected by the template's
/// <c>protection</c> through the footprint registry (GameServerStructureProtection.cs).
/// <list type="bullet">
/// <item><b>Protection.</b> Its box — down through the plinth — is read-only for everyone, through the one rule every
/// guard already asks (<see cref="IsSettlementBlock"/>: mining, bursts, the blaster, the pump, the drills, fire). A
/// block a player placed there stays theirs to take away again, like in a village (#2727).</item>
/// <item><b>Residents.</b> Re-spawned on every load from the markers, each at its post: a profession post
/// (<see cref="NpcProfessions"/>) is staffed by that profession; a <c>vendor</c> marker by a keeper whose settings
/// name the trade — <c>theme=burgers</c> (its counter in <c>data/market.json</c>), <c>inside=1</c> (it only
/// sells to a customer standing in its own closed room, the grocer's rule), <c>name=&lt;locale key&gt;</c> (its
/// nameplate); an <c>npc</c> marker by a plain resident. Either may also name a <c>look</c> and a <c>job</c> (#4446: the
/// DISTRU crews of Toxica-Maxima's power plants, <see cref="DressLandmarkResident"/>). They keep their post — a restaurant
/// has no beds.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How far a landmark's keeper strays from its post.</summary>
    private const float LandmarkKeeperLeash = 1.5f;

    /// <summary>The marker a G.D.S. guardian stands at — in the G.D.S. city and, from #3983, in a landmark.</summary>
    internal const string GuardPostMarker = "guard_post";

    /// <summary>Whether the cell lies in an inhabited landmark's protected box (the footprint, from the plinth's foot to
    /// the roof) — the rule of the worlds below terrain generation 39; from 39 a protected landmark's box is in the footprint
    /// registry (<see cref="IsProtectedStructureCell(Vector3i)"/>) and this rule holds none.</summary>
    private bool IsLandmarkBlock(Vector3i pos)
    {
        foreach (var lm in _landmarks)
        {
            if (!lm.Protected || !lm.LegacyRules)
            {
                continue;
            }

            int dx = WorldConstants.WrapDeltaX(pos.X - lm.Origin.X, _world.Circumference);
            if (dx >= 0 && dx < lm.Structure.Width && pos.Z >= lm.Origin.Z && pos.Z < lm.Max.Z
                && pos.Y >= lm.Origin.Y - LandmarkPlinthDepth && pos.Y < lm.Max.Y)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether somebody keeps the landmark (VEGA's "a house out here" line): below terrain generation 39 a protected
    /// one, from 39 an intact one with a post marker — a protected statue nobody lives in is no house.</summary>
    private static bool LandmarkIsKept(LandmarkInstance lm)
        => lm.LegacyRules
            ? lm.Protected
            : lm.Staffed && lm.Structure.Markers.Any(m => NpcProfessions.ByMarker(m.Type) is not null || m.Type is "vendor" or "npc");

    /// <summary>Test seam: <see cref="IsLandmarkBlock"/>.</summary>
    internal bool IsLandmarkBlockForTest(Vector3i pos) => IsLandmarkBlock(pos);

    /// <summary>Test seam: the residents of landmark <paramref name="key"/> — role, market theme, the room rule, nameplate.</summary>
    internal System.Collections.Generic.List<(string Role, string Theme, bool InsideOnly, string NameKey, Vector3f Post)> LandmarkResidentsForTest(string key)
        => _npcs.Where(n => n.LandmarkKey == key).Select(n => (n.Role, n.Theme, n.SellsOnlyInside, n.NameKey, n.Home)).ToList();

    /// <summary>Test seam (#4446): the residents of landmark <paramref name="key"/> as the marker settings dressed them — role,
    /// client look, job and nameplate.</summary>
    internal System.Collections.Generic.List<(string Role, string Look, string Job, string NameKey)> LandmarkResidentLooksForTest(string key)
        => _npcs.Where(n => n.LandmarkKey == key).Select(n => (n.Role, n.Look, n.Job, n.NameKey)).ToList();

    /// <summary>The residents of an inhabited landmark, one per post marker (idempotent per load). Below terrain generation 39
    /// only a protected landmark has any; from 39 every intact one with posts, whatever its protection
    /// (<see cref="LandmarkInstance.Staffed"/>).</summary>
    private void SpawnLandmarkResidents(LandmarkInstance lm)
    {
        if (!lm.Staffed || _npcs.Any(n => n.LandmarkKey == lm.Key))
        {
            return;
        }

        int index = 0;
        foreach (var marker in lm.Structure.Markers)
        {
            var profession = NpcProfessions.ByMarker(marker.Type);
            if (profession is null && marker.Type is not ("vendor" or "npc" or GuardPostMarker))
            {
                continue;
            }

            var cell = WorldConstants.CanonicalBlock(lm.Cell(marker.LocalPos), _world.Circumference);
            var post = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
            string person = "landmark:" + _world.LocationId + ":" + lm.Key + "#" + index.ToString(CultureInfo.InvariantCulture);
            var rng = new System.Random(unchecked((int)(_meta.Seed ^ WorldGenerator.StableHash("landmark-resident:" + person))));
            index++;

            var npc = MakeLandmarkResident(marker, profession, post, rng);
            npc.LandmarkKey = lm.Key;
            npc.PersonKey = person;
            npc.Work = post;
            npc.HasWork = true;
            npc.Leash = LandmarkKeeperLeash;
            _npcs.Add(npc);
        }

        if (index > 0)
        {
            BroadcastNpcs();
        }
    }

    /// <summary>The resident of one post marker: its profession, a G.D.S. guardian (#3983: the city's machines — the look, no
    /// routine, no bed; the G.D.S. tower of New York), a keeper whose settings name its trade, or a plain resident.</summary>
    private ServerNpc MakeLandmarkResident(SettlementMarker marker, NpcProfession? profession, Vector3f post, System.Random rng)
    {
        if (profession is not null)
        {
            var worker = MakeNpc(profession.Role, profession.Trades ? profession.Theme : "settlers", robotic: false, post, rng);
            ApplyProfession(worker, profession);
            return worker;
        }

        if (marker.Type == GuardPostMarker)
        {
            var guardian = MakeNpc("guardian", "settlers", robotic: true, post, rng);
            DressGuardian(guardian);
            guardian.RoutineEnabled = false;
            return guardian;
        }

        var settings = MarkerSettings.Parse(marker.Data);
        if (marker.Type != "vendor")
        {
            return DressLandmarkResident(MakeNpc("settler", "settlers", robotic: false, post, rng), settings);
        }

        string theme = settings.Get("theme", "settlers");
        var npc = MakeNpc("vendor", theme, robotic: false, post, rng);
        npc.Theme = theme;
        npc.SellsOnlyInside = settings.GetBool("inside");
        return DressLandmarkResident(npc, settings);
    }

    /// <summary>What the settings of an <c>npc</c> or <c>vendor</c> marker add to its resident: <c>name=</c> the locale key of
    /// its nameplate, and (#4446, the DISTRU crews) <c>look=</c> its client look (<c>NetNpc.Look</c>: the closed yellow suit of
    /// <c>distru_worker</c>) and <c>job=</c> the job its talk is matched by (<c>data/dialogs.json</c>). A marker without them
    /// leaves the resident as it was; the rng is not touched, so nothing else about the person moves.</summary>
    private static ServerNpc DressLandmarkResident(ServerNpc npc, MarkerSettings settings)
    {
        if (settings.Has("name"))
        {
            npc.NameKey = settings.Get("name");
        }

        if (settings.Has("look"))
        {
            npc.Look = settings.Get("look");
        }

        if (settings.Has("job"))
        {
            npc.Job = settings.Get("job");
        }

        return npc;
    }
}
