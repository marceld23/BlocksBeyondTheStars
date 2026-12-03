// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The world side of the random mini events (#4152): the NPCs an incident brings and the talk with them, the voxel objects it
/// stands on the ground (through the landed-ship object path — never blocks, so nothing of it is saved), the search for a
/// dry, level spot, its space entities and containers, and the generic cleanup that takes all of it away.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The owner-id prefix of an incident's world object in <c>LandedShips</c> (<c>npc:incident:&lt;id&gt;:&lt;name&gt;</c>).
    /// The <c>npc:</c> start is the landed NPC trader's precedent: never a player's ship, never saved.</summary>
    internal const string IncidentObjectPrefix = "npc:incident:";

    /// <summary>The dialogue consequence family of an incident's dialog answers (<c>incident:&lt;id&gt;:&lt;choice&gt;</c>).</summary>
    internal const string IncidentConsequence = "incident";

    /// <summary>The key of the synthetic dialogue an incident opens with <see cref="IncidentDialog"/>.</summary>
    internal const string IncidentDialogKey = "_incident";

    /// <summary>The most a footprint's ground may rise across it to count as level.</summary>
    private const int IncidentSpotMaxSpread = 2;

    /// <summary>A footprint keeps this far from a landing pad's edge.</summary>
    private const float IncidentPadClearance = 6f;

    /// <summary>Whether a <c>LandedShips</c> owner id is an incident's world object.</summary>
    internal static bool IsIncidentObjectKey(string? key) => key is not null && key.StartsWith(IncidentObjectPrefix, StringComparison.Ordinal);

    /// <summary>The player whose incident dialog answer is being applied (null otherwise) — <see cref="IncidentDialogReply"/>
    /// only works then, and their panel is closed by the closing line, not by the cleanup.</summary>
    private PlayerSession? _incidentDialogSession;

    private bool _incidentDialogAnswer => _incidentDialogSession is not null;

    // ---------------------------------------------------------------------------------------------
    // NPCs.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Adds an NPC that belongs to the incident on its (active) world: a stranger with a guest memory key, so it is
    /// never remembered by anyone or saved, with no daily routine. <paramref name="look"/> is the client look key
    /// (<see cref="IncidentWire.TumbliLook"/> for a Tumbli, "" for the plain avatar). The generic cleanup removes it.</summary>
    internal ServerNpc? IncidentNpc(Incident inc, string role, string theme, Vector3f at, string name = "", string look = "", bool robotic = false)
    {
        if (inc.Ended || inc.Place == IncidentPlaceKind.Flight || !IncidentWorldActive(inc))
        {
            return null;
        }

        var npc = MakeNpc(role, theme, robotic, at, inc.Rng);
        if (!string.IsNullOrEmpty(name))
        {
            npc.Name = name;
        }

        npc.Look = look ?? string.Empty;
        npc.GuestKey = GuestKeyPrefix + "incident:" + inc.Id + ":" + npc.Name; // never saved, never a villager's memory
        npc.RoutineEnabled = false;
        npc.Leash = 1.5f;
        _npcs.Add(npc);
        inc.Npcs.Add(npc);
        BroadcastNpcs();
        return npc;
    }

    /// <summary>Takes one of the incident's NPCs away now (the generic cleanup takes the rest).</summary>
    internal void RemoveIncidentNpc(Incident inc, ServerNpc npc)
    {
        if (!inc.Npcs.Remove(npc))
        {
            return;
        }

        if (_worlds.Find(inc.LocationId) is { } world && world.Npcs.Remove(npc))
        {
            world.NpcListDirty = true;
        }
    }

    /// <summary>E on an NPC (from <c>HandleTalkToNpc</c>, before the wish and the dialogues): an NPC of an open incident goes to
    /// that incident's Talk handler. True when the handler took the talk.</summary>
    private bool TryIncidentTalk(PlayerSession s, ServerNpc npc)
    {
        if (_incidents.Count == 0)
        {
            return false;
        }

        foreach (var inc in _incidents.ToArray())
        {
            if (!inc.Ended && inc.Npcs.Contains(npc) && HandlerOf(inc)?.Talk is { } talk && AtIncidentPlace(s, inc))
            {
                bool handled = false;
                RunIncident(inc, "Talk", () => handled = talk(inc, s, npc));
                return handled;
            }
        }

        return false;
    }

    /// <summary>
    /// Opens a conversation with one of the incident's NPCs: <paramref name="text"/> (resolved text — see
    /// <see cref="IncidentText"/>) and up to four answers (label key, choice word). An answer comes back as the incident's
    /// <see cref="IncidentHandler.Choice"/>; while it runs the handler may set the NPC's closing line with
    /// <see cref="IncidentDialogReply"/>. Without answers it is a plain line that closes the panel.
    /// </summary>
    internal void IncidentDialog(PlayerSession s, ServerNpc npc, Incident inc, string text, params (string LabelKey, string Choice)[] answers)
    {
        if (answers.Length == 0)
        {
            Send(s, new NpcDialogState { NpcId = npc.Id, Name = npc.Name, Text = text, End = true });
            return;
        }

        var node = new DialogNode { PromptKey = string.Empty };
        foreach (var (label, choice) in answers)
        {
            node.Choices.Add(new DialogChoice
            {
                TextKey = label,
                ResponseKey = string.Empty,
                Consequence = IncidentConsequence + ":" + inc.Id + ":" + choice,
            });
        }

        var dialog = new DialogDefinition { Key = IncidentDialogKey, Role = IncidentDialogKey, Nodes = { node } };
        StartNpcConversation(s, npc, dialog);
        Send(s, new NpcDialogState
        {
            NpcId = npc.Id,
            Name = npc.Name,
            Text = text,
            Choices = answers.Select(a => Localize(s.Locale, a.LabelKey)).ToArray(),
            End = false,
        });
    }

    /// <summary>The <c>incident:&lt;id&gt;:&lt;choice&gt;</c> consequence of a dialog answer (<c>ApplyDialogConsequence</c>).</summary>
    private void ApplyIncidentConsequence(PlayerSession s, string incidentId, string choice)
    {
        if (FindIncident(incidentId) is not { } inc || !AtIncidentPlace(s, inc) || HandlerOf(inc)?.Choice is not { } handle)
        {
            return;
        }

        _incidentDialogSession = s;
        try
        {
            RunIncident(inc, "Choice", () => handle(inc, s, choice));
        }
        finally
        {
            _incidentDialogSession = null;
        }
    }

    /// <summary>The NPC's closing line for the answer being applied (resolved text). Does nothing outside a dialog answer — a
    /// Choice handler may be reached by a VEGA button too.</summary>
    internal void IncidentDialogReply(string text)
    {
        if (_incidentDialogAnswer)
        {
            _dialogResponseOverride = text ?? string.Empty;
        }
    }

    /// <summary>Whether the Choice handler runs for a dialog answer right now (else for a VEGA button).</summary>
    internal bool IncidentAnsweringDialog => _incidentDialogAnswer;

    // ---------------------------------------------------------------------------------------------
    // Voxel objects on the ground.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Stands a voxel object (a crate, a pod, a kite …) on the incident's (active) world: <paramref name="cells"/> are local
    /// cells (x, y, z ≥ 0) with an existing block key and a tint (0 = none); <paramref name="origin"/> is the world cell of
    /// local (0, 0, 0). It goes out like a parked ship (a <c>LandedShipState</c>), reaches a player who arrives later with the
    /// world's parked objects, is never saved and never a player's ship. A second object of the same name replaces the first.
    /// False when nothing could be built (no world, an unknown block, no cells).
    /// </summary>
    internal bool PlaceIncidentObject(Incident inc, string name, Vector3i origin, IReadOnlyList<(Vector3i Cell, string BlockKey, int Tint)> cells)
    {
        if (inc.Ended || inc.Place == IncidentPlaceKind.Flight || !IncidentWorldActive(inc) || cells.Count == 0)
        {
            return false;
        }

        string owner = IncidentObjectPrefix + inc.Id + ":" + name;
        var s = new SpaceStructure { Id = "incident:" + inc.Id + ":" + name, Kind = "ship", OwnerId = owner };
        foreach (var (cell, key, tint) in cells)
        {
            if (cell.X < 0 || cell.Y < 0 || cell.Z < 0 || _content.GetBlock(key) is not { } def)
            {
                return false;
            }

            s.Set(cell, def.NumericId, def.Tintable ? tint : 0, 0, 0);
            s.Width = Math.Max(s.Width, cell.X + 1);
            s.Height = Math.Max(s.Height, cell.Y + 1);
            s.Length = Math.Max(s.Length, cell.Z + 1);
        }

        RemoveIncidentObject(inc, name);
        var rec = _worlds.Active.LandedFor(owner);
        rec.Structure = s;
        rec.Origin = origin;
        rec.Stations.Clear();
        rec.Doors.Clear();
        rec.HealTank = new Vector3f(origin.X + 0.5f, origin.Y, origin.Z + 0.5f);
        rec.Placed = true;
        inc.ObjectOwners.Add(owner);
        BroadcastToWorld(LandedShipMessage(owner, rec, removed: false));
        return true;
    }

    /// <summary>Takes an incident's object away (from its world, with the removal sent to the players there).</summary>
    internal void RemoveIncidentObject(Incident inc, string name) => RemoveIncidentObjectByOwner(inc, IncidentObjectPrefix + inc.Id + ":" + name);

    private void RemoveIncidentObjectByOwner(Incident inc, string owner)
    {
        inc.ObjectOwners.Remove(owner);
        string? worldId = inc.Place == IncidentPlaceKind.Flight ? null : inc.LocationId;
        if (worldId is null || _worlds.Find(worldId) is not { } world || !world.LandedShips.Remove(owner, out var rec) || !rec.Placed)
        {
            return;
        }

        rec.Placed = false;
        if (string.Equals(_worlds.Active?.LocationId, worldId, StringComparison.Ordinal))
        {
            BroadcastToWorld(new LandedShipState { PlayerId = owner, StructureId = rec.Structure.Id, Removed = true });
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Ground spots.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// A dry, fairly level spot on the active (planet) world for a <paramref name="width"/> × <paramref name="length"/> footprint,
    /// between <paramref name="minDist"/> and <paramref name="maxDist"/> blocks from <paramref name="near"/>: no water, no base
    /// zone, no settlement, away from the landing pads and from every standing hull or object, the real ground (player edits
    /// included) where the generator says it is. Out: the footprint's −X/−Z corner on the feet height of its centre.
    /// </summary>
    internal bool TryFindIncidentSpot(Vector3f near, int minDist, int maxDist, int width, int length, Random rng, out Vector3i origin)
    {
        origin = default;
        if (_world.Planet is null || _world.Planet.Void || GasSeaTopY() != int.MinValue || width < 1 || length < 1)
        {
            return false;
        }

        int bestSpread = int.MaxValue;
        double turn = rng.NextDouble() * Math.PI * 2.0;
        for (int r = Math.Max(0, minDist); r <= Math.Max(minDist, maxDist); r += 4)
        {
            for (int k = 0; k < 12; k++)
            {
                double a = turn + k * Math.PI / 6.0;
                int cx = (int)Math.Floor(near.X + Math.Cos(a) * r);
                int cz = (int)Math.Floor(near.Z + Math.Sin(a) * r);
                int spread = IncidentFootprintSpread(cx, cz, width, length, out int feet);
                if (spread >= 0 && spread < bestSpread)
                {
                    bestSpread = spread;
                    origin = new Vector3i(cx - width / 2, feet, cz - length / 2);
                }
            }

            if (bestSpread <= 1)
            {
                break;
            }
        }

        return bestSpread <= IncidentSpotMaxSpread;
    }

    /// <summary>How much the ground rises across the footprint centred at (cx, cz), or -1 when any probe is wet, in a base zone
    /// or a settlement, built over or dug out, near a landing pad, or under a standing hull. Out: the centre's feet height.</summary>
    private int IncidentFootprintSpread(int cx, int cz, int width, int length, out int centreFeet)
    {
        var planet = _world.Planet;
        int circ = _world.Circumference;
        centreFeet = 0;
        int ox = cx - width / 2, oz = cz - length / 2;
        if (LandedFootprintTaken(ox - 1, oz - 1, width + 2, length + 2, string.Empty) || NearLandingPad(cx, cz, Math.Max(width, length) / 2f))
        {
            return -1;
        }

        int min = int.MaxValue, max = int.MinValue;
        foreach (var (dx, dz) in FootprintProbes(width, length))
        {
            int x = WorldConstants.WrapX(ox + dx, circ);
            int z = WorldConstants.WrapZ(oz + dz, circ);
            int h = _generator.SurfaceHeight(planet, x, z);
            if (_generator.TryGetWaterSurface(planet, x, z, out int top, out _) && top >= h + 1)
            {
                return -1;
            }

            int feet = HunterGroundFeet(x, z);
            var cell = new Vector3i(x, feet, z);
            if (Math.Abs(feet - (h + 1)) > IncidentSpotMaxSpread || InAnyBaseZone(cell) || IsSettlementBlock(cell))
            {
                return -1;
            }

            min = Math.Min(min, feet);
            max = Math.Max(max, feet);
        }

        centreFeet = HunterGroundFeet(WorldConstants.WrapX(cx, circ), WorldConstants.WrapZ(cz, circ));
        return max - min;
    }

    private static IEnumerable<(int Dx, int Dz)> FootprintProbes(int width, int length)
    {
        int w = width - 1, l = length - 1;
        yield return (0, 0);
        yield return (w, 0);
        yield return (0, l);
        yield return (w, l);
        yield return (w / 2, l / 2);
        yield return (w / 2, 0);
        yield return (w / 2, l);
        yield return (0, l / 2);
        yield return (w, l / 2);
    }

    private bool NearLandingPad(int cx, int cz, float halfSize)
    {
        int circ = _world.Circumference;
        float keep = LandingPadRadius + IncidentPadClearance + halfSize;
        foreach (var pad in _landingPads)
        {
            float dx = (float)WorldConstants.WrapDeltaX(pad.CenterX - cx, circ);
            float dz = (float)WorldConstants.WrapDeltaZ(pad.CenterZ - cz, circ);
            if (dx * dx + dz * dz < keep * keep)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A single standable cell on the active (planet) world between <paramref name="minDist"/> and
    /// <paramref name="maxDist"/> blocks from <paramref name="near"/> — dry ground, room for a body (two free cells), not inside
    /// a standing hull or object. Out: the feet position (cell centre).</summary>
    internal bool TryIncidentStandSpot(Vector3f near, int minDist, int maxDist, Random rng, out Vector3f feet)
    {
        feet = default;
        if (_world.Planet is null || _world.Planet.Void)
        {
            return false;
        }

        var planet = _world.Planet;
        int circ = _world.Circumference;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            double a = rng.NextDouble() * Math.PI * 2.0;
            double r = minDist + rng.NextDouble() * Math.Max(0, maxDist - minDist);
            int x = WorldConstants.WrapX((int)Math.Floor(near.X + Math.Cos(a) * r), circ);
            int z = WorldConstants.WrapZ((int)Math.Floor(near.Z + Math.Sin(a) * r), circ);
            int h = _generator.SurfaceHeight(planet, x, z);
            if (_generator.TryGetWaterSurface(planet, x, z, out int top, out _) && top >= h + 1)
            {
                continue;
            }

            int y = HunterGroundFeet(x, z);
            if (IsFluid(_world.GetBlock(new Vector3i(x, y - 1, z)).Value)
                || IsCollidingBlock(_world.GetBlock(new Vector3i(x, y, z)), fluidsPass: false, foliagePasses: true)
                || IsCollidingBlock(_world.GetBlock(new Vector3i(x, y + 1, z)), fluidsPass: false, foliagePasses: true))
            {
                continue;
            }

            var spot = new Vector3f(x + 0.5f, y, z + 0.5f);
            if (!EntityBlockedByShip(spot))
            {
                feet = spot;
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------------------------------------
    // Space entities and containers.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The flight instance of a flight incident (null for another place, or when the flight is gone).</summary>
    internal SpaceInstance? IncidentInstance(Incident inc)
        => inc.Place == IncidentPlaceKind.Flight && _spaceInstances.TryGetValue(inc.LocationId, out var instance) ? instance : null;

    /// <summary>Adds a space entity to the incident's flight (the generic cleanup removes it) and sends the flight's state.</summary>
    internal bool AddIncidentSpaceEntity(Incident inc, CombatEntity entity)
    {
        if (inc.Ended || IncidentInstance(inc) is not { } instance)
        {
            return false;
        }

        instance.Entities.Add(entity);
        inc.SpaceEntityIds.Add(entity.Id);
        BroadcastSpaceState(instance);
        return true;
    }

    /// <summary>Takes one of the incident's space entities away now.</summary>
    internal void RemoveIncidentSpaceEntity(Incident inc, string entityId)
    {
        inc.SpaceEntityIds.Remove(entityId);
        if (IncidentInstance(inc) is { } instance && instance.Entities.RemoveAll(e => e.Id == entityId) > 0)
        {
            BroadcastSpaceState(instance);
        }
    }

    /// <summary>Lists a world container (by id) as the incident's — the cleanup deletes its record.</summary>
    internal void TrackIncidentContainer(Incident inc, string containerId)
    {
        if (!inc.ContainerIds.Contains(containerId))
        {
            inc.ContainerIds.Add(containerId);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The generic cleanup.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Takes away everything the incident brought: its NPCs (and any talk with them), its world objects, its space
    /// entities, its container records, the client effects, the minigame offers and a calm-flight hold. Runs with the
    /// incident's world active when it is loaded; what lived on an unloaded world is gone with it.</summary>
    private void CleanupIncident(Incident inc)
    {
        var world = inc.Place == IncidentPlaceKind.Flight ? null : _worlds.Find(inc.LocationId);
        foreach (var npc in inc.Npcs)
        {
            EndTalksWith(npc);
            if (world is not null && world.Npcs.Remove(npc))
            {
                world.NpcListDirty = true;
            }
        }

        inc.Npcs.Clear();
        foreach (string owner in inc.ObjectOwners.ToList())
        {
            RemoveIncidentObjectByOwner(inc, owner);
        }

        foreach (string id in inc.SpaceEntityIds.ToList())
        {
            RemoveIncidentSpaceEntity(inc, id);
        }

        foreach (string id in inc.ContainerIds)
        {
            world?.Containers.RemoveAll(c => c.Id == id);
            _repo.DeleteContainer(id);
        }

        inc.ContainerIds.Clear();
        SwitchOffAllIncidentEffects(inc);
        inc.MinigameOffers.Clear();
        ReleaseIncidentFlight(inc);
    }

    /// <summary>Ends every player's conversation with this NPC (its panel closes).</summary>
    private void EndTalksWith(ServerNpc npc)
    {
        foreach (var s in _sessions.Values)
        {
            if (s.Npc.Conversation is { } c && ReferenceEquals(c.Npc, npc))
            {
                EndNpcConversation(s, tellClient: !ReferenceEquals(s, _incidentDialogSession)); // the answerer's closing line ends theirs
            }
        }
    }
}
