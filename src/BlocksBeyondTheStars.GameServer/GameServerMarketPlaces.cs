// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Which counter a market intent addresses, and whether it serves the player (#4231, #4233). A counter is named the way the
/// trade screen is bound: a vendor NPC (<c>VendorId</c>), a trade machine (<c>MachineTheme</c>), or neither — the ship's
/// own console. The rules of WHO may trade WHERE are the barter's (<c>HandleCraft</c>), unchanged:
/// <list type="bullet">
/// <item><b>A vendor</b> must stand within <see cref="MarketStock.VendorReach"/> (<see cref="VendorsInReach"/>); a shop-only
/// keeper (the grocer, a landmark keeper that sells inside) only serves a customer in its closed room.</item>
/// <item><b>An innkeeper</b> (#4591) is no vendor: within the same reach, it serves the tavern's counter while it stands
/// behind it (GameServerTavernCounter.cs).</item>
/// <item><b>The woken technician</b> (#4927) is no vendor either: within the same reach it shows its plans to a player it has
/// told its name (GameServerAquarisTalk.cs).</item>
/// <item><b>A trade machine</b> of the theme must stand in the machine box around a player off the ship
/// (<see cref="TradeMachineCellNear"/>).</item>
/// <item><b>The console</b> trades exactly where the old themeless barter did (<see cref="MarketAvailable"/>): aboard, or
/// beside any vendor or trading post.</item>
/// </list>
/// The place key and purse kind of each counter are documented on <see cref="MarketLedger"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The visit stamp of a visiting trader's record — minted on the first look at its counter, so each visit (a new
    /// record) gets a key of its own. Weak: a record that leaves takes its stamp along.</summary>
    private readonly ConditionalWeakTable<object, string> _marketVisits = new();

    /// <summary>Numbers the visit stamps minted in this run (two in the same second of playtime differ).</summary>
    private long _marketVisitSerial;

    /// <summary>A counter at a location, as one player addresses it.</summary>
    private sealed class MarketPlace
    {
        /// <summary>The counter's trade theme (<see cref="MarketStock.MixedTheme"/> for the travelling merchant,
        /// <see cref="MarketCounters.ConsoleTheme"/> for the ship's console).</summary>
        public string Theme = string.Empty;

        /// <summary>The ledger's place key.</summary>
        public string Key = string.Empty;

        /// <summary>The purse kind (<see cref="MarketPurses"/>).</summary>
        public string Kind = MarketPurses.Village;

        /// <summary>The person behind the counter, or null (a machine, the console).</summary>
        public ServerNpc? Vendor;

        /// <summary>A trade machine.</summary>
        public bool Machine;

        /// <summary>A visiting trader pilot (a blueprint comes per visit, not per day).</summary>
        public bool Visitor;
    }

    /// <summary>The counter the player addresses, or null with the refusal the old barter would have given
    /// (<c>@need_station:market</c>, <c>@srv.craft.wrong_vendor</c>, <c>@srv.craft.shop_only</c>).</summary>
    private MarketPlace? ResolveMarketPlace(PlayerSession session, int vendorId, string? machineTheme, out string refusal)
    {
        var p = session.State;
        refusal = string.Empty;
        if (vendorId != 0)
        {
            var vendor = VendorsInReach(p).FirstOrDefault(n => n.Id == vendorId);
            if (vendor is null && InnkeeperInReach(p, vendorId) is { } innkeeper)
            {
                return TavernPlace(innkeeper, out refusal); // #4591 (GameServerTavernCounter.cs)
            }

            if (vendor is null && AquarisPlace(session, vendorId) is { } plans)
            {
                return plans; // #4927 (GameServerAquarisTalk.cs)
            }

            if (vendor is null)
            {
                refusal = NoCounterRefusal(p);
                return null;
            }

            if ((NpcProfessions.ByJob(vendor.Job) is { ShopOnly: true } || vendor.SellsOnlyInside) && !InSameClosedRoom(p.Position, vendor.Pos))
            {
                refusal = "@srv.craft.shop_only";
                return null;
            }

            return VendorPlace(session, vendor);
        }

        if (!string.IsNullOrEmpty(machineTheme))
        {
            if (p.AboardShip || TradeMachineCellNear(p, machineTheme!) is not { } machine)
            {
                refusal = NoCounterRefusal(p);
                return null;
            }

            return new MarketPlace
            {
                Theme = machine.Theme,
                Key = "machine|" + _world.LocationId + "|" + Cell(machine.Cell.X, machine.Cell.Y, machine.Cell.Z),
                Kind = MarketPurses.Machine,
                Machine = true,
            };
        }

        if (!MarketAvailable(p))
        {
            refusal = NoCounterRefusal(p);
            return null;
        }

        return new MarketPlace { Theme = MarketCounters.ConsoleTheme, Key = "console|" + p.PlayerId, Kind = MarketPurses.Console };
    }

    /// <summary>The refusal for a counter that is not there: the barter's "wrong vendor" where some trader is in reach, its
    /// "no trading post here" everywhere else.</summary>
    private string NoCounterRefusal(PlayerState p)
        => MarketAvailable(p) && !p.AboardShip ? "@srv.craft.wrong_vendor" : "@need_station:" + CraftingStation.Market.ToString().ToLowerInvariant();

    /// <summary>The place a vendor NPC trades at — its key and purse kind (see <see cref="MarketLedger"/>).</summary>
    private MarketPlace VendorPlace(PlayerSession session, ServerNpc npc)
    {
        string theme = npc.Theme;
        var place = new MarketPlace { Theme = theme, Vendor = npc };
        if (_landedTraders.TryGetValue(_world.LocationId, out var landed) && landed.PilotNpcId == npc.Id)
        {
            return Visit(place, MarketVisitKey(landed, "landed|" + landed.BodyId + "|" + landed.Id));
        }

        _boardedStation.TryGetValue(session.State.PlayerId, out var stationId);
        if (npc.VisitingPilot && stationId is not null && _visitingTraders.TryGetValue(stationId, out var docked))
        {
            return Visit(place, MarketVisitKey(docked, "docked|" + stationId + "|" + docked.TraderId));
        }

        if (npc.Job == GuestJobPrefix + "merchant" && _baseGuests.FirstOrDefault(g => g.NpcId == npc.Id) is { } guest
            && _bases.FirstOrDefault(b => b.Id == guest.BaseId) is { } guestBase)
        {
            return Keyed(place, "base|" + BaseBoardKey(guestBase) + "|guest", MarketPurses.Merchant);
        }

        if (npc.BaseId != 0 && _bases.FirstOrDefault(b => b.Id == npc.BaseId) is { } home)
        {
            return Keyed(place, "base|" + BaseBoardKey(home) + "|" + theme, MarketPurses.Base);
        }

        if (stationId is not null)
        {
            string kind = StationPurposeOf(stationId) == StationPurposes.Trade ? MarketPurses.TradeStation : MarketPurses.Station;
            return Keyed(place, "station|" + StationLocationKey(stationId) + "|" + theme, kind);
        }

        return GroundVendorPlace(place, npc);
    }

    /// <summary>The place of a vendor on a planet's ground that is neither a visitor, a base's nor a station's.</summary>
    private MarketPlace GroundVendorPlace(MarketPlace place, ServerNpc npc)
    {
        string theme = place.Theme; // the vendor's own, or the tavern's (#4591)
        string world = _world.LocationId;
        if (npc.LodgeKey.Length > 0)
        {
            return Keyed(place, "lodge|" + world + "|" + npc.LodgeKey + "|" + theme, MarketPurses.Lodge);
        }

        if (IsWandererNpc(npc))
        {
            return Keyed(place, "wander|" + npc.PersonKey + "|" + theme, MarketPurses.Lodge);
        }

        if (npc.Settlement.Length > 0 && _settlements.FirstOrDefault(s => s.Name == npc.Settlement) is { } settlement)
        {
            return Keyed(place, "settle|" + SettlementPlaceKey(settlement) + "|" + theme, SettlementPurseKind(settlement.Tier));
        }

        if (npc.LandmarkKey.Length > 0)
        {
            return Keyed(place, "landmark|" + world + "|" + npc.LandmarkKey + "|" + theme, MarketPurses.Village);
        }

        string who = npc.PersonKey.Length > 0 ? npc.PersonKey : npc.Settlement + ":" + npc.Name;
        return MarketStock.IsMixed(theme)
            ? Keyed(place, "merchant|" + world + "|" + who, MarketPurses.Merchant)
            : Keyed(place, "npc|" + world + "|" + who + "|" + theme, MarketPurses.Village);
    }

    /// <summary>A settlement's purse kind by its size: hamlet, village, town, city (a metropolis is a city); village when
    /// the size is unknown.</summary>
    internal static string SettlementPurseKind(string? tier) => tier switch
    {
        "hamlet" => MarketPurses.Hamlet,
        "town" => MarketPurses.Town,
        "city" or CityGenerator.Tier => MarketPurses.City,
        "lodge" => MarketPurses.Lodge,
        _ => MarketPurses.Village,
    };

    private static MarketPlace Keyed(MarketPlace place, string key, string kind)
    {
        place.Key = key;
        place.Kind = kind;
        return place;
    }

    private static MarketPlace Visit(MarketPlace place, string key)
    {
        place.Visitor = true;
        return Keyed(place, key, MarketPurses.Visitor);
    }

    /// <summary>The place key of one visit of a trader: the record's stamp, minted the first time anybody looks at it from
    /// the world's playtime (saved, so a later visit after a restart never meets an old key) and this run's serial.</summary>
    private string MarketVisitKey(object visit, string what)
        => _marketVisits.GetValue(visit, _ => "visit|" + what + "|"
            + _meta.CumulativePlaytimeSeconds.ToString(CultureInfo.InvariantCulture) + "."
            + (++_marketVisitSerial).ToString(CultureInfo.InvariantCulture));

    private static string Cell(int x, int y, int z)
        => x.ToString(CultureInfo.InvariantCulture) + "|" + y.ToString(CultureInfo.InvariantCulture) + "|" + z.ToString(CultureInfo.InvariantCulture);

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4231): puts a vendor of <paramref name="theme"/> of the village <paramref name="settlement"/>
    /// at <paramref name="pos"/> (it stays there), optionally with a profession <paramref name="job"/>. Returns its id.</summary>
    internal int AddMarketVendorForTest(Shared.Geometry.Vector3f pos, string theme, string settlement = "Testville", string job = "")
    {
        var npc = MakeNpc("vendor", theme, robotic: false, pos, new Random(_nextNpcId));
        npc.Settlement = settlement;
        npc.Leash = 0f;
        if (job.Length > 0)
        {
            npc.Job = job;
        }

        _npcs.Add(npc);
        return npc.Id;
    }

    /// <summary>Test seam (#4230): the place key and purse kind of the counter a player addresses, or the refusal.</summary>
    internal (string Key, string Kind, string Theme, string Refusal) MarketPlaceForTest(string playerId, int vendorId, string machineTheme = "")
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return (string.Empty, string.Empty, string.Empty, "(no player)");
        }

        Serve(session);
        var place = ResolveMarketPlace(session, vendorId, machineTheme, out string refusal);
        return place is null ? (string.Empty, string.Empty, string.Empty, refusal) : (place.Key, place.Kind, place.Theme, string.Empty);
    }
}
