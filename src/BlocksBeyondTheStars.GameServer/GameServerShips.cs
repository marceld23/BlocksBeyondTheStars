// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Ship types/designs and a player's fleet (data-driven `data/ships.json`): the player can
/// craft new ship types, owns multiple ships, and switches which one is **active** (the active
/// ship is the one flown and stamped into the world). Server-authoritative.
///
/// The whole fleet is persisted (#848): each ship has its own save row and the player record carries the
/// fleet index plus the active ship id, so a crafted ship or a claimed wreck survives a reload. See
/// <c>GameServer.RestoreFleet</c>/<c>SaveFleet</c>.
/// </summary>
public sealed partial class GameServer
{
    private readonly Dictionary<string, ShipState> _noFleet = new();

    /// <summary>The served player's owned ships (the ship cursor's fleet); empty placeholder if none.</summary>
    private Dictionary<string, ShipState> _ships => CurrentOrFirst()?.Ships ?? _noFleet;

    /// <summary>The served player's active ship id.</summary>
    private string _activeShipId
    {
        get => CurrentOrFirst()?.ActiveShipId ?? string.Empty;
        set { var s = CurrentOrFirst(); if (s != null) s.ActiveShipId = value; }
    }

    public IReadOnlyDictionary<string, ShipState> OwnedShips => _ships;
    public string ActiveShipId => _activeShipId;

    private ShipState BuildShipFromDefinition(ShipDefinition def)
    {
        var ship = new ShipState
        {
            ShipType = def.Key,
            DisplayName = def.DisplayName ?? string.Empty, // #3520: a user ship keeps its name should its file go away
            CurrentLocationId = _meta.DefaultPlanetType,
            Hull = def.BaseHull,
            Shield = 0f,
        };

        foreach (var moduleKey in def.StartModules)
        {
            if (_content.GetShipModule(moduleKey) is not null)
            {
                ship.Modules.Add(moduleKey);
            }
        }

        ResizeCargo(ship);
        return ship;
    }

    /// <summary>
    /// #3192: a fleet id no ship of <paramref name="fleet"/> holds yet — <paramref name="stem"/> plus a number, counted up
    /// from the fleet size until the id is free. The size alone repeats once the fleet shrinks (a keel site dismantled to
    /// its last block leaves the fleet), and the next crafted ship, claimed wreck or creative grant then overwrote a ship
    /// of the same id — cargo hold, modules and save row included. Every path that founds a fleet ship takes its id here.
    /// </summary>
    internal static string UniqueShipId(IReadOnlyDictionary<string, ShipState> fleet, string stem)
    {
        int n = fleet.Count;
        while (fleet.ContainsKey(stem + n))
        {
            n++;
        }

        return stem + n;
    }

    /// <summary>Adds a ship to the owned fleet without material cost (used by repaired wreck claims).</summary>
    private string AddOwnedShipFromDefinition(ShipDefinition def, string idPrefix)
    {
        string safePrefix = string.IsNullOrWhiteSpace(idPrefix) ? def.Key : idPrefix;
        string id = UniqueShipId(_ships, $"{safePrefix}_{def.Key}_"); // #3192: never over an existing ship
        _ships[id] = BuildShipFromDefinition(def);
        if (CurrentOrFirst() is { } owner)
        {
            PersistFleet(owner); // a ship that was paid for is saved now, not on the next autosave (#848)
        }

        BroadcastOwnedShips();
        return id;
    }

    private const string ShipBlueprintLocked = "Blueprint not unlocked.";
    private const string ShipMaterialsMissing = "Missing materials.";

    /// <summary>Crafts a new ship of the given type (validates blueprint + materials). Returns success + message.</summary>
    public (bool Ok, string Message) CraftShip(string playerId, string shipType)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return (false, "No such player.");
        }

        Serve(session); // operate on this player's own fleet/ship

        var def = _content.GetShip(shipType);
        if (def is null)
        {
            return (false, "Unknown ship type.");
        }

        if (UserShipCraftRefusal(shipType) is { } refused)
        {
            return (false, refused); // #3520: a user ship only with its craft use AND the server's permission
        }

        if (string.IsNullOrEmpty(def.RequiredBlueprint) && _content.UserShipByKey(shipType) is null)
        {
            return (false, ShipBlueprintLocked); // #3606: a shipped hull without a blueprint (the starter) is never for sale
        }

        var p = session.State;
        if (!string.IsNullOrEmpty(def.RequiredBlueprint) && !p.UnlockedBlueprints.Contains(def.RequiredBlueprint!))
        {
            return (false, ShipBlueprintLocked);
        }

        bool free = !Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild;
        var pool = new MaterialPool(_content, p, _ship);
        if (!free)
        {
            if (!pool.Has(def.CraftCost))
            {
                return (false, ShipMaterialsMissing);
            }

            pool.Remove(def.CraftCost);
        }

        string id = AddOwnedShipFromDefinition(def, shipType);

        SendInventory(session);
        Send(session, new ServerMessage
        {
            Text = Localize(session.Locale, "srv.misc.ship_crafted")
                .Replace("{name}", def.DisplayName ?? LocalizedName(session.Locale, def.NameKey, shipType)),
        });
        RaiseGameEvent(session, GameEventKeys.ShipCrafted, shipType); // #4878
        return (true, id);
    }

    /// <summary>Switches the active ship to one the player owns and applies the new design IMMEDIATELY wherever
    /// the player is — re-stamping the hull on a planet and rebuilding the flight-view voxel ship in space — so
    /// the change shows at once, not only after the next launch/landing.</summary>
    public bool SwitchShip(string shipId)
    {
        if (!_ships.TryGetValue(shipId, out var ship))
        {
            return false;
        }

        if (ship.IsCustom && !ship.Commissioned)
        {
            return false; // still a construction site — commission it at its helm first (#950)
        }

        if (_current is { } switchingHost && shipId != _activeShipId)
        {
            SendShipGuestHome(switchingHost, "@srv.visit.host_moving"); // #2723: another hull replaces this one — a docked visitor goes home first
        }

        _activeShipId = shipId;
        RecomputeShipCombatStats(); // _ship now resolves to the newly active ship
        SyncSwitchedShipLocation(ship);
        if (_current is { Joined: true })
        {
            // The HUD hull/shield rows only ever read this message — without it they kept showing the
            // ship just left (a hauler's 170/140 while standing in the starter, #1260).
            SendShipCombatStatus(_current);
        }

        if (_shipPlaced)
        {
            // Landed: replace the parked ship object with the new design on the same pad — the placement
            // broadcast swaps the object on every client at once (no world re-stream needed).
            PlaceLandedShip();
            if (_current is { Joined: true })
            {
                SendShipStations(_current);
                SendDoors(_current);
                ReseatAfterShipSwitch(_current);
            }
        }

        // In space (piloting or EVA): rebuild the ship's voxel structure for the new design + re-send it so the
        // flight view renders the new ship at once. The old structure is replaced under the same id.
        if (_current != null && _playerInstance.TryGetValue(_current.State.PlayerId, out var iid)
            && _spaceInstances.TryGetValue(iid, out var inst))
        {
            var rebuilt = BuildShipStructure(_current.State.PlayerId);
            inst.Structures[rebuilt.Id] = rebuilt;
            foreach (var pid in inst.Players)
            {
                if (FindSessionByPlayerId(pid) is { } s)
                {
                    // Only the owner gets it as their OWN hull ("ship") — for everyone else it feeds
                    // the remote avatar; sending "ship" replaced THEIR own hull with ours (#954).
                    SendShipDesign(s, rebuilt, pid == _current.State.PlayerId ? null : "ship_remote");
                }
            }
        }

        if (CurrentOrFirst() is { } owner)
        {
            PersistFleet(owner); // remember which ship they fly, so a reload hands back the same one (#848)
        }

        BroadcastOwnedShips();
        if (!_shipPlaced && _current is { Joined: true } flying)
        {
            SendInventory(flying); // #4870: in flight nobody is reseated, and the client kept showing the old ship's hold
        }

        return true;
    }

    /// <summary>
    /// The switched-in hull is placed wherever the pilot IS — on this pad, or floating in this orbit — so its
    /// remembered body must say so (#1584). Only the ACTIVE ship's location was ever updated (landing,
    /// hyperjump, respawn), so a ship last flown elsewhere kept "believing" it was parked there: the next
    /// launch keyed the flight instance by that stale body (Lyxette found the home system's Port Nou, escape pod
    /// and asteroid ring in orbit over a planet three systems away), and a death re-homed the clone to it.
    /// </summary>
    private void SyncSwitchedShipLocation(ShipState ship)
    {
        if (_current is null)
        {
            return;
        }

        if (_playerInstance.TryGetValue(_current.State.PlayerId, out var flightId) && _spaceInstances.ContainsKey(flightId))
        {
            // In space: the orbit's anchor body. A legacy instance key (planet-type placeholder) is no body — the
            // pilot's own body is the next best truth.
            string anchor = flightId.StartsWith("space:", StringComparison.Ordinal) ? flightId.Substring("space:".Length) : flightId;
            ship.CurrentLocationId = _galaxy?.FindBody(anchor) is not null ? anchor : _current.CurrentLocationId;
        }
        else if (_inShipInterior.TryGetValue(_current.State.PlayerId, out var walkabout)
                 && !string.IsNullOrEmpty(walkabout.ReturnLoc))
        {
            // Inside the hull the player's "location" is the interior void world (#1945): remembering THAT as
            // the ship's home would send a later recovery into a world with no ground. The body the interior
            // was entered from is the ship's real parking spot.
            ship.CurrentLocationId = walkabout.ReturnLoc;
        }
        else if (!string.IsNullOrEmpty(_current.CurrentLocationId))
        {
            ship.CurrentLocationId = _current.CurrentLocationId; // landed / on foot: this body
        }
    }

    /// <summary>
    /// A landed switch re-anchors the NEW hull at the pad centre, so its walls sit elsewhere than the old
    /// ship's (starter 5×7 vs hauler 7×9): a player standing aboard — or anywhere inside the new, usually
    /// larger, footprint — was left exactly where they stood and could end up wedged in a hull cell, with
    /// nothing on either side to push them out (#1247). Snap them to the new ship's heal-tank the way
    /// landing and respawn do, over the RespawnNotice channel (a plain state update is discarded by the
    /// client, #414 N17). And re-send the inventory either way: the cargo hold in it is the ACTIVE ship's,
    /// but it is normally only refreshed when the aboard flag flips — after a switch the client kept
    /// showing the old ship's hold until the player walked out and back in.
    /// </summary>
    private void ReseatAfterShipSwitch(PlayerSession session)
    {
        var p = session.State;
        if (p.AboardShip || LandedBoundsContain(CurLanded, p.Position))
        {
            p.Position = _healTank;
            p.RespawnPoint = _healTank;
            p.AboardShip = true;
            session.AwaitingSpawnAdopt = true; // #865: ignore pre-snap position reports until the client snaps
            Send(session, new RespawnNotice { X = _healTank.X, Y = _healTank.Y, Z = _healTank.Z, Reason = "@srv.ship.switched" });
        }

        SendInventory(session);
        SendPlayerState(session);
    }

    private void SendOwnedShips(PlayerSession session)
        => Send(session, BuildOwnedShips());

    private void BroadcastOwnedShips()
    {
        if (_current is { Joined: true })
        {
            Send(_current, BuildOwnedShips()); // a fleet is per-player — only its owner needs it
        }
    }

    private OwnedShips BuildOwnedShips()
    {
        var list = new List<NetOwnedShip>();
        foreach (var kv in _ships)
        {
            var entry = new NetOwnedShip { Id = kv.Key, Type = kv.Value.ShipType, Active = kv.Key == _activeShipId, Modules = kv.Value.Modules.ToArray() };

            // A self-built ship can't be resolved from data/ships.json client-side: its geometry-derived
            // flight stats (and the under-construction flag) ride along in the fleet message (#949).
            if (kv.Value.IsCustom)
            {
                var (_, speed, handling) = CustomShipStatsFor(kv.Value);
                entry.FlightSpeed = speed;
                entry.Handling = handling;
                entry.Commissioned = kv.Value.Commissioned;
            }
            else
            {
                FillUserShipFleetEntry(entry, kv.Value); // #3520: a user ship's name + flight values, the same way
            }

            list.Add(entry);
        }

        return new OwnedShips { Ships = list.ToArray() };
    }

    private void HandleCraftShip(PlayerSession session, CraftShipIntent intent)
    {
        var (ok, message) = CraftShip(session.State.PlayerId, intent.ShipType);
        if (!ok)
        {
            // #4878: a refusal without a word leaves a player at "build your ship"; CraftShip's own texts stay for its callers.
            Reject(session, "craft_ship", message switch
            {
                ShipBlueprintLocked => "@srv.craft.blueprint_locked",
                ShipMaterialsMissing => "@srv.craft.missing_materials",
                _ => message,
            });
        }
    }

    private void HandleSwitchShip(PlayerSession session, SwitchShipIntent intent)
    {
        if (!SwitchShip(intent.ShipId))
        {
            bool underConstruction = _ships.TryGetValue(intent.ShipId, out var ship)
                && ship.IsCustom && !ship.Commissioned;
            Reject(session, "switch_ship", underConstruction ? "@srv.ship.not_commissioned" : "@srv.misc.not_your_ship");
            return;
        }

        RaiseGameEvent(session, GameEventKeys.ShipSwitched, intent.ShipId); // #2480: the shipwright course's fleet lesson
    }
}
