// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Named teleport targets for <c>/tp</c> — "take me to the village" instead of "take me to 812 / 71 / -1904".
///
/// <para>This is deliberately the <b>same-body</b> half of the problem. Cross-body jumping stays
/// <c>/goto</c>, which is fleet-admin only because it reaches into worlds other people own (issue #487).
/// Naming a destination on the body you are already standing on grants no reach the world admin did not
/// already have with <c>/tp X Y Z</c>, so this lives under the ordinary <c>CheatsAllowed</c> gate next to
/// the coordinate teleport it extends.</para>
///
/// <para>Targets are addressed by <b>kind + number</b> (<c>village</c>, <c>village2</c>, <c>pad3</c>), never
/// by name: settlement names are procedural, easy to mistype and sometimes duplicated, whereas the numbering
/// is stable for a world because it follows the order the structures were stamped in. <c>/tp</c> with no
/// argument prints the numbered list.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How far up a column the target search climbs looking for two clear blocks before giving up.
    /// Sized for the tallest stamped structure (settlement halls, monument arcades) plus headroom.</summary>
    private const int TeleportClearProbeHeight = 48;

    /// <summary>One resolvable destination on the current body. <paramref name="Number"/> is 1-based within
    /// its kind, so the wire form is <c>{Kind}{Number}</c>. A target with a <paramref name="StationId"/> is a giant wreck in
    /// space (#3655): the teleport boards it instead of moving the player to <paramref name="Position"/>. Such a wreck names
    /// the body leaving it puts the player into flight at (<paramref name="SpaceBodyId"/>, shown as
    /// <paramref name="SpaceBodyName"/>, #4442) — often not the body the list was asked on.</summary>
    internal readonly record struct TeleportTarget(string Kind, int Number, string Label, Vector3f Position, string? StationId = null,
        string? SpaceBodyId = null, string? SpaceBodyName = null);

    /// <summary>Target words in the order they are offered to the admin, worldgen first, player-built last.</summary>
    private static readonly string[] TeleportKinds =
    {
        "ship", "pad", "city", "village", "ruin", "railruin", "guardianstation", "vault", "ancient", "landmark", "civ", "giantwreck", "giant", "tower", "wreck", "factory", "camp", "lodge",
        "outpost", "monument", "treasure", "base", "beacon", "beam", "station",
    };

    /// <summary>Accepted spellings of a target word. Plurals and the map's own vocabulary are folded in so
    /// "what it is called on the map" and "what you type" never have to be looked up.</summary>
    private static string NormalizeTeleportKind(string word) => word switch
    {
        "ships" => "ship",
        "pads" or "landing" or "landingpad" => "pad",
        // #1923: "why can't I teleport to a city with /tp city?!" — cities, towns and the G.D.S. metropolis are their own
        // kind now, and the German words a kid types for both kinds resolve too.
        "cities" or "town" or "towns" or "stadt" or "städte" or "staedte" => "city",
        "settlement" or "settlements" or "villages" or "dorf" or "dörfer" or "doerfer" or "siedlung" or "siedlungen" => "village",
        "ruins" or "settlement_ruin" => "ruin",
        "railruins" or "rail_ruin" or "bahnhofsruine" => "railruin", // #2166: the abandoned monorail station
        // #4515: the Guardian train's two stations — asking for the train means the station it waits at
        "guardianstations" or "guardian_station" or "guardian-station" or "guardiantrain" or "wächterbahnhof" or "waechterbahnhof"
            or "wächter-bahnhof" or "waechter-bahnhof" or "wächterbahnhöfe" or "waechterbahnhoefe" or "wächterzug" or "waechterzug"
            => "guardianstation",
        "vaults" or "vault_ruin" => "vault",
        // #3392: the buried G.D.S. ruins and enclosed structures of #3333/#3334 ("Alte Städte")
        "ancients" or "ancientruin" or "ancient_ruin" or "altstadt" or "altstädte" or "altstaedte" => "ancient",
        "landmarks" or "bauwerk" or "bauwerke" or "wahrzeichen" => "landmark", // #3486: the giant authored buildings
        // #3654: the sites of the lost civilizations (the Grand Technicians under water, the Labyrinth Builders' mazes)
        "civs" or "civilization" or "civilizations" or "civilisation" or "civilisations" or "zivilisation" or "zivilisationen"
            or "volk" or "völker" or "voelker" or "grosstechniker" or "großtechniker" or "labyrinth" or "labyrinthe" or "maze"
            or "mazes" => "civ",
        // #3610: the giant ship wrecks on planets
        "giantwrecks" or "giant_wreck" or "giantship" or "riesenschiff" or "riesenwrack" or "riesenwracks" => "giantwreck",
        // #3676: the guardian giants of this body (lying, awake or defeated)
        "giants" or "guardiangiant" or "guardiangiants" or "guardian_giant" or "gigant" or "giganten" or "wächtergigant"
            or "waechtergigant" or "wächtergiganten" or "waechtergiganten" => "giant",
        // #3893: the ruins of the SPS guide towers of this body
        "towers" or "spstower" or "spstowers" or "sps_tower" or "guidetower" or "guidetowers" or "leitturm" or "leittürme"
            or "leittuerme" or "turm" or "türme" or "tuerme" => "tower",
        "wrecks" => "wreck",
        "factories" => "factory",
        "camps" or "bandit" or "bandits" or "banditcamp" => "camp",
        "lodges" or "hut" or "huts" or "hütte" or "huette" or "hütten" or "huetten" => "lodge", // #2646: the wilderness huts
        "outposts" or "pioneer" or "pioneers" or "pionier" or "pioniere" or "außenposten" or "aussenposten" => "outpost", // #2681
        "monuments" => "monument",
        "chest" or "chests" or "treasures" => "treasure",
        "bases" => "base",
        "beacons" => "beacon",
        "beams" => "beam",
        "stations" => "station",
        _ => word,
    };

    /// <summary>Everything on the player's current body that <c>/tp</c> can resolve, in listing order.</summary>
    private List<TeleportTarget> TeleportTargets(PlayerSession session)
    {
        var list = new List<TeleportTarget>();

        // The player's own parked ship. Per-player, not per-world: everyone has their own ship at their own
        // pad, so this resolves against the session rather than the world's structure lists.
        var landed = _worlds.Active.LandedFor(session.State.PlayerId);
        if (landed.Placed)
        {
            list.Add(new TeleportTarget("ship", 1, Localize(session.Locale, "srv.tp.your_ship"), landed.HealTank));
        }

        for (int i = 0; i < _landingPads.Count; i++)
        {
            var pad = _landingPads[i];
            // #1367: the real ground over the pad (a paved yard raises it), never the generated median alone —
            // "/tp pad 1" used to drop the admin into their own concrete and leave the rescue to dig them out.
            // A ship that stands there on its legs has its deck one block higher (#4797).
            var spot = new Vector3f(pad.CenterX + 0.5f, PadSurfaceY(pad.CenterX, pad.CenterZ) + 2f, pad.CenterZ + 0.5f);
            list.Add(new TeleportTarget("pad", i + 1, $"pad{i + 1}", LiftOutOfHullFloor(spot) ?? spot));
        }

        // Settlements split into three numbering series, because a city, a village and a ruin are different places
        // to an admin even though the generator treats them as one list with a tier and a flag (#1923).
        int cities = 0, villages = 0, ruins = 0;
        foreach (var s in _settlements)
        {
            string kind = SettlementTeleportKind(s.Ruined, s.Tier);
            int number = kind switch
            {
                "ruin" => ++ruins,
                "city" => ++cities,
                _ => ++villages,
            };
            // #4442: the name the map shows in the player's language (a metropolis's name key, "Ruins of …" translated).
            list.Add(new TeleportTarget(kind, number, Named(kind, number, SettlementNameFor(s, session.Locale)),
                InteriorSpot(s.Markers, s.Min, s.Max)));
        }

        for (int i = 0; i < _railRuins.Count; i++)
        {
            list.Add(new TeleportTarget("railruin", i + 1, $"railruin{i + 1}", RailRuinSpot(_railRuins[i]))); // #2166
        }

        AppendGuardianStationTargets(list, session); // #4515 (GameServerGuardianRail.cs)

        for (int i = 0; i < _vaultEntrances.Count; i++)
        {
            var e = _vaultEntrances[i];
            list.Add(new TeleportTarget("vault", i + 1, $"vault{i + 1}", SurfaceSpot(e.X, e.Z)));
        }

        // #3392: a buried ancient ruin — beside the top of its shaft (the hatch in the city street, or the vent tower),
        // never on top of the tower itself.
        var ancients = _worlds.Active.AncientRuins;
        for (int i = 0; i < ancients.Count; i++)
        {
            var e = ancients[i].Entrance;
            list.Add(new TeleportTarget("ancient", i + 1, $"ancient{i + 1}", SurfaceSpot(WorldConstants.WrapX(e.X + 2, _world.Circumference), e.Z)));
        }

        // #3486: a landmark — on the ground right in front of its footprint.
        for (int i = 0; i < _landmarks.Count; i++)
        {
            var (cx, _, _, _) = _landmarks[i].Rect;
            list.Add(new TeleportTarget("landmark", i + 1, $"landmark{i + 1}",
                SurfaceSpot(WorldConstants.WrapX(cx, _world.Circumference), _landmarks[i].Origin.Z - 3)));
        }

        AppendCivilizationTargets(list, session); // #3654 (GameServerAdminTeleportSites.cs)
        AppendGiantWreckTargets(list, session); // #3610, #3655: on this body, then in space of this system
        AppendGuardianGiantTargets(list, session); // #3676 (GameServerGuardianGiantsAdmin.cs)
        AppendSpsTowerTargets(list, session); // #3893 (GameServerSpsTowersAdmin.cs)
        if (_wreckStamped && !_wreckClaimed)
        {
            // No reveal check here, unlike the map POI: an admin looking for the wreck is doing support, not
            // playing the discovery content.
            var (wx, wz) = WreckPoiCenter();
            list.Add(new TeleportTarget("wreck", 1, Named("wreck", 1, WreckNameFor(_wreckName, session.Locale)),
                SurfaceSpot((int)MathF.Floor(wx), (int)MathF.Floor(wz))));
        }

        for (int i = 0; i < _factories.Count; i++)
        {
            // The production terminal is the reason to go there, and it is a standing spot by construction.
            list.Add(new TeleportTarget("factory", i + 1, Named("factory", i + 1, _factories[i].Name),
                _factories[i].TerminalPos));
        }

        for (int i = 0; i < _banditCamps.Count; i++)
        {
            var c = _banditCamps[i];
            list.Add(new TeleportTarget("camp", i + 1, $"camp{i + 1}", InteriorSpot(c.Markers, c.Min, c.Max)));
        }

        // #2646: the lodges (#2640), numbered NEAREST FIRST — "/tp lodge" is the closest hut, "/tp lodge 2" the next one (a
        // playtest helper: the huts are few, and "the one nearest me" is what a tester asks for). The target is the yard's
        // work anchor in front of the hut, a standing spot by construction.
        var here = session.State.Position;
        int lodgeNumber = 0;
        foreach (var l in _lodges.Where(l => l.Outpost is null).OrderBy(l => WrapDistSq(here, l.Center)))
        {
            lodgeNumber++;
            list.Add(new TeleportTarget("lodge", lodgeNumber, Named("lodge", lodgeNumber, l.ResidentName), l.YardSpot));
        }

        // #2681: the pioneer outposts, nearest first like the huts — the target is the work anchor in front of the door.
        int outpostNumber = 0;
        foreach (var l in _lodges.Where(l => l.Outpost is not null).OrderBy(l => WrapDistSq(here, l.Center)))
        {
            outpostNumber++;
            list.Add(new TeleportTarget("outpost", outpostNumber, Named("outpost", outpostNumber, l.ResidentName), l.YardSpot));
        }

        for (int i = 0; i < _monuments.Count; i++)
        {
            var m = _monuments[i];
            list.Add(new TeleportTarget("monument", i + 1, Named("monument", i + 1, m.Archetype),
                SurfaceSpot((int)MathF.Floor(m.Center.X), (int)MathF.Floor(m.Center.Z))));
        }

        int chests = 0;
        foreach (var cont in _containers)
        {
            if (cont.Id.StartsWith(ChestContainerIdPrefix, StringComparison.Ordinal))
            {
                chests++;
                list.Add(new TeleportTarget("treasure", chests, $"treasure{chests}",
                    new Vector3f(cont.Position.X + 0.5f, cont.Position.Y + 1f, cont.Position.Z + 0.5f)));
            }
        }

        // Player-built structures, restricted to this body — the cross-body form of this lookup is /goto.
        var byKind = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in AllBuilds().Where(b => b.Body == session.CurrentLocationId))
        {
            int number = byKind[b.Kind] = byKind.GetValueOrDefault(b.Kind) + 1;
            list.Add(new TeleportTarget(b.Kind, number, Named(b.Kind, number, b.Kind == "base" ? BaseNameFor(b.Name, b.Owner, session.Locale) : b.Name),
                new Vector3f(b.Cell.X + 0.5f, b.Cell.Y + 2f, b.Cell.Z + 0.5f)));
        }

        return list;
    }

    /// <summary>The <c>/tp</c> kind of a settlement (#1923): a ruin whatever it was, a city for the city, town and
    /// metropolis tiers — what a player calls a "Stadt" — and a village for hamlets and villages.</summary>
    private static string SettlementTeleportKind(bool ruined, string? tier)
        => ruined ? "ruin"
            : tier is "city" or "town" or WorldGeneration.CityGenerator.Tier ? "city"
            : "village";

    /// <summary>"village2" on its own, or "village2 'Kelmar'" when the thing has a name worth showing.</summary>
    private static string Named(string kind, int number, string name)
        => string.IsNullOrWhiteSpace(name) ? $"{kind}{number}" : $"{kind}{number} '{name}'";

    /// <summary>A standing spot inside a stamped structure: its first interaction marker (a vendor/NPC spawn
    /// is standable by construction) or, for a structure without markers, the clear column over its centre.</summary>
    private Vector3f InteriorSpot(List<(string Type, Vector3f Pos)> markers, Vector3i min, Vector3i max)
        => markers.Count > 0
            ? markers[0].Pos
            : SurfaceSpot((min.X + max.X) / 2, (min.Z + max.Z) / 2);

    /// <summary>A standing spot on the column at x/z. Climbs out of whatever is stamped over the terrain until
    /// it finds two clear blocks, so jumping to a settlement centre lands on the roof rather than inside a
    /// wall — <see cref="WorldGeneration.IWorldGenerator.SurfaceHeight"/> knows the terrain, not the buildings
    /// standing on it.</summary>
    private Vector3f SurfaceSpot(int x, int z)
    {
        int y = _generator.SurfaceHeight(_world.Planet, x, z) + 1;
        for (int i = 0; i < TeleportClearProbeHeight; i++, y++)
        {
            if (_world.GetBlock(new Vector3i(x, y, z)).IsAir && _world.GetBlock(new Vector3i(x, y + 1, z)).IsAir)
            {
                break;
            }
        }

        return new Vector3f(x + 0.5f, y, z + 0.5f);
    }

    /// <summary><c>/tp &lt;kind&gt;[n]</c> — the named half of the admin teleport. Empty argument lists what is
    /// resolvable here; anything else is a kind, optionally suffixed or followed by a 1-based number.</summary>
    private void AdminTeleportNamed(PlayerSession session, string? argument)
    {
        var p = session.State;

        // Every list below reads the world + ship cursors, so point them at this player. The network dispatch
        // has already done it; the test seam and any future non-socket caller have not.
        Serve(session);

        // A named target is a place on a planet surface; while flying a space instance there is nothing to resolve
        // against (and the snap channel would fight the flight scene) — except the giant wrecks of the system, which a
        // teleport boards (#3655).
        bool inSpace = InSpace(p.PlayerId);
        var targets = inSpace ? SpaceTeleportTargets(session) : TeleportTargets(session);
        string arg = (argument ?? string.Empty).Trim();
        if (arg.Length == 0 || arg.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            if (inSpace && targets.Count == 0)
            {
                Reject(session, "admin", "@srv.tp.no_surface_targets");
                return;
            }

            ListTeleportTargets(session, targets);
            return;
        }

        var (kind, number) = ParseTeleportTarget(arg);
        if (!TeleportKinds.Contains(kind))
        {
            Reject(session, "admin", "@srv.tp.unknown_kind:" + kind);
            return;
        }

        if (inSpace && kind != "giantwreck")
        {
            Reject(session, "admin", "@srv.tp.no_surface_targets");
            return;
        }

        int available = targets.Count(t => t.Kind == kind);
        if (available == 0)
        {
            Reject(session, "admin", TeleportKindMissing(session, kind, targets, inSpace));
            return;
        }

        if (number < 1 || number > available)
        {
            Reject(session, "admin", Localize(session.Locale, "srv.tp.out_of_range")
                .Replace("{count}", available.ToString())
                .Replace("{kind}", kind));
            return;
        }

        TeleportToTarget(session, targets.First(t => t.Kind == kind && t.Number == number));
    }

    /// <summary>Moves the admin to a resolved target: onto it on this body, or — a giant wreck in space (#3655) — aboard it,
    /// the way the travel menu boards a station (from a planet and from flight alike; the station path checks the rest).</summary>
    private void TeleportToTarget(PlayerSession session, TeleportTarget hit)
    {
        var p = session.State;
        if (hit.StationId is { } stationId)
        {
            string? cameFrom = TeleportBodyIdOf(session);
            TravelToStation(session, stationId, quickTravel: false);
            if (_boardedStation.TryGetValue(p.PlayerId, out var aboard) && aboard == stationId)
            {
                Send(session, new ServerMessage { Text = SpaceWreckArrivalText(session, hit, cameFrom) });
                CheatLog(p, $"teleported aboard {hit.Label}");
            }

            return;
        }

        SnapPlayerTo(session, hit.Position, "@srv.tp.to:" + hit.Label);
        UpdateAboard(session); // landing inside the ship must flip the aboard state now, not on the next move
        CheatLog(p, $"teleported to {hit.Label}");
    }

    /// <summary>Splits "village2", "village 2" and "village" into a kind and a 1-based number (default 1).</summary>
    private static (string Kind, int Number) ParseTeleportTarget(string argument)
    {
        var parts = argument.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string word = parts[0].ToLowerInvariant();
        int number = 0;

        // Trailing-digit form ("village2"). Split it off before the alias lookup so plurals still normalize.
        int cut = word.Length;
        while (cut > 0 && char.IsDigit(word[cut - 1]))
        {
            cut--;
        }

        if (cut > 0 && cut < word.Length)
        {
            int.TryParse(word.Substring(cut), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
            word = word.Substring(0, cut);
        }

        // Separate-token form ("village 2") — only consulted when the word carried no suffix.
        if (number == 0 && parts.Length >= 2)
        {
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }

        return (NormalizeTeleportKind(word), number <= 0 ? 1 : number);
    }

    /// <summary>Prints every resolvable target on this body with the exact word to type and its distance, so
    /// the numbering is discoverable instead of guessed at. The whole list, however long (#4034): the chat
    /// scrolls, and a list cut off after a few lines hid exactly the targets an admin was looking for.</summary>
    private void ListTeleportTargets(PlayerSession session, List<TeleportTarget> targets)
    {
        if (targets.Count == 0)
        {
            Send(session, new ServerMessage { Text = "@srv.tp.no_targets" });
            return;
        }

        // #4442: the list is the targets of ONE body, so its header names that body — an earlier list of another planet may
        // still stand in the chat.
        Send(session, new ServerMessage
        {
            Text = Localize(session.Locale, "srv.tp.list_header")
                .Replace("{body}", TeleportPlaceName(session))
                .Replace("{count}", targets.Count.ToString(CultureInfo.InvariantCulture)),
        });

        string inSpace = Localize(session.Locale, "srv.tp.in_space"), inSpaceAt = Localize(session.Locale, "srv.tp.in_space_at");
        foreach (string line in TeleportListLines(targets, session.State.Position, inSpace, inSpaceAt))
        {
            Send(session, new ServerMessage { Text = line });
        }
    }

    /// <summary>One chat line per target, in the given order, each with the word to type and its distance from
    /// <paramref name="here"/>; a giant wreck in space (#3655) has no distance on this body and says
    /// <paramref name="inSpaceAt"/> with the body leaving it puts the player at (#4442: <c>{body}</c>), or
    /// <paramref name="inSpace"/> when that body is unknown.</summary>
    internal static IEnumerable<string> TeleportListLines(IReadOnlyList<TeleportTarget> targets, Vector3f here, string inSpace,
        string? inSpaceAt = null)
    {
        foreach (var t in targets)
        {
            float dx = t.Position.X - here.X, dz = t.Position.Z - here.Z;
            string where = t.StationId is null
                ? FormattableString.Invariant($"{MathF.Sqrt((dx * dx) + (dz * dz)):0} m")
                : t.SpaceBodyName is { } body && inSpaceAt is not null ? inSpaceAt.Replace("{body}", body) : inSpace;
            yield return $"/tp {t.Kind}{t.Number} · {t.Label} · {where}";
        }
    }

    /// <summary>#4442: the name of the place <c>/tp</c> lists the targets of — the body the player stands on (a fixed body in
    /// their language), aboard a station or wreck that place's own name.</summary>
    private string TeleportPlaceName(PlayerSession session)
        => ResolveLocationBody(session.CurrentLocationId) is { } body
            ? StarMapBodyName(session, body)
            : LocationNamesFor(session.CurrentLocationId).Planet;

    /// <summary>#4442: the line of <see cref="LeaveStation"/> — "Undocked into space at {body}." with the body the player now
    /// flies at (a wreck in space often drifts at another planet than the one a <c>/tp</c> boarded it from); the plain line
    /// where the galaxy does not know that body.</summary>
    private string UndockedText(PlayerSession session, string bodyId)
        => _galaxy?.FindBody(bodyId) is { } body
            ? "@srv.station.undocked_at:" + StarMapBodyName(session, body)
            : "@srv.station.undocked";

    /// <summary>#4442: the body the player is at for "did this jump change the planet": aboard a station the body leaving it
    /// returns them to, else the body of their location (a player station's host).</summary>
    private string? TeleportBodyIdOf(PlayerSession session)
    {
        string playerId = session.State.PlayerId;
        return _boardedStation.ContainsKey(playerId) && _boardedReturn.TryGetValue(playerId, out var back)
            ? back.Loc
            : ResolveLocationHostBody(session.CurrentLocationId)?.Id;
    }

    /// <summary>#4442: the refusal when this place has no target of <paramref name="kind"/>. It names the place and the kinds
    /// it does have, with their counts and the words to type ("ruin (1), vault (2)"), and points to the whole list — so it
    /// never recommends a kind that is not there. With nothing at all to list it says just that.</summary>
    private string TeleportKindMissing(PlayerSession session, string kind, List<TeleportTarget> targets, bool inSpace)
    {
        if (targets.Count == 0)
        {
            return inSpace ? "@srv.tp.no_surface_targets" : "@srv.tp.no_targets";
        }

        string kinds = string.Join(", ", targets.GroupBy(t => t.Kind)
            .Select(g => FormattableString.Invariant($"{g.Key} ({g.Count()})")));
        return Localize(session.Locale, "srv.tp.none_here")
            .Replace("{kind}", kind)
            .Replace("{body}", TeleportPlaceName(session))
            .Replace("{kinds}", kinds);
    }

    /// <summary>#4442: the confirmation of a jump aboard a giant wreck in space — it names the body the wreck drifts at and,
    /// when that is not the body the player came from, says that leaving the wreck puts them into flight there.</summary>
    private string SpaceWreckArrivalText(PlayerSession session, TeleportTarget hit, string? cameFrom)
    {
        if (hit.SpaceBodyName is not { } body)
        {
            return "@srv.tp.to:" + hit.Label;
        }

        string text = Localize(session.Locale, "srv.tp.to_space").Replace("{name}", hit.Label).Replace("{body}", body);
        return string.Equals(cameFrom, hit.SpaceBodyId, StringComparison.Ordinal)
            ? text
            : text + " " + Localize(session.Locale, "srv.tp.leave_wreck_at").Replace("{body}", body);
    }

    /// <summary>Moves the served player to a position on the body they are already on. Every server-side
    /// teleport has to ride the <see cref="RespawnNotice"/> snap channel: a plain <c>PlayerStateUpdate</c>
    /// position is discarded by the client and then reverted by its own move stream (#414 M7/N17).</summary>
    private void SnapPlayerTo(PlayerSession session, Vector3f target, string reason)
    {
        OtherSideBeforeMove(session); // #3904: a teleport brings a player back from over there first
        EndAtmosphereFlight(session, FlightEnd.AdminMove, parkShip: true); // #4790: …and out of the air
        session.State.Position = target;
        Send(session, new RespawnNotice { X = target.X, Y = target.Y, Z = target.Z, Reason = reason });
        SendPlayerState(session);
    }

    /// <summary>Radius (blocks) at which <see cref="LandingSpotNear"/> puts an arriving player beside their
    /// target: close enough to read as "I'm here", far enough that the two capsules never overlap.</summary>
    private const float LandingBesideDistance = 1.75f;

    /// <summary>
    /// A standing spot <b>beside</b> another player, for every "teleport to player" (#1055). Copying the target's
    /// position 1:1 — what <c>/tpp</c> did — drops the arrival inside the target's capsule; both get shoved
    /// around or stick until one of them moves. Eight compass candidates at <see cref="LandingBesideDistance"/>
    /// are tried, starting in front of the target (the way they face, so the arrival is seen, not felt), each
    /// snapped to the ground column and required to have two clear blocks of standing room. Falls back to the
    /// raw target position only when nothing around them fits (a 1-wide corridor, a pillar top).
    /// </summary>
    private Vector3f LandingSpotNear(Vector3f target, float targetYaw)
    {
        int ty = (int)Math.Floor(target.Y);
        int tx = (int)Math.Floor(target.X), tz = (int)Math.Floor(target.Z);
        // Yaw is degrees around +Y (client convention: 0 = +Z forward, 90 = +X). Start with "in front of".
        double baseAngle = targetYaw * Math.PI / 180.0;
        for (int i = 0; i < 8; i++)
        {
            double a = baseAngle + i * (Math.PI / 4.0);
            float cx = target.X + (float)(Math.Sin(a) * LandingBesideDistance);
            float cz = target.Z + (float)(Math.Cos(a) * LandingBesideDistance);
            int bx = (int)Math.Floor(cx), bz = (int)Math.Floor(cz);
            if (bx == tx && bz == tz)
            {
                continue; // same cell as the target — that IS the overlap we're avoiding
            }

            // Ground-snap: from one block above the target's feet, walk down a couple of cells to a floor.
            for (int y = ty + 1; y >= ty - 2; y--)
            {
                if (IsBodyBlockingCell(bx, y - 1, bz) && !IsBodyBlockingCell(bx, y, bz) && !IsBodyBlockingCell(bx, y + 1, bz))
                {
                    return new Vector3f(bx + 0.5f, y, bz + 0.5f);
                }
            }
        }

        return target;
    }

    /// <summary>Test seam for <see cref="LandingSpotNear"/>.</summary>
    public Vector3f LandingSpotNearForTest(Vector3f target, float targetYaw = 0f) => LandingSpotNear(target, targetYaw);

    /// <summary>Test seam (#4442): the confirmation of a jump aboard a wreck in space with this label, drifting at this body,
    /// for a player who came from <paramref name="cameFrom"/>.</summary>
    internal string SpaceWreckArrivalTextForTest(string playerId, string label, string bodyId, string bodyName, string? cameFrom)
        => FindSessionByPlayerId(playerId) is { } s
            ? SpaceWreckArrivalText(s, new TeleportTarget("giantwreck", 1, label, default, "wreck", bodyId, bodyName), cameFrom)
            : string.Empty;

    /// <summary>Test seam: the kind and number <c>/tp</c> reads from a typed target word.</summary>
    public static (string Kind, int Number) ParseTeleportTargetForTest(string argument) => ParseTeleportTarget(argument);

    /// <summary>Test seam: the <c>/tp</c> kind a settlement of this tier is listed under.</summary>
    public static string SettlementTeleportKindForTest(bool ruined, string tier) => SettlementTeleportKind(ruined, tier);

    /// <summary>Test seam: the resolvable targets on the player's current body, as <c>/tp</c> would list them (a giant wreck in
    /// space carries its station id, #3655).</summary>
    public IReadOnlyList<(string Kind, int Number, string Label, Vector3f Position, string? StationId)> TeleportTargetsForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is not { } s)
        {
            return new List<(string, int, string, Vector3f, string?)>();
        }

        Serve(s);
        return TeleportTargets(s).Select(t => (t.Kind, t.Number, t.Label, t.Position, t.StationId)).ToList();
    }
}
