// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4922: the rocks one client knows of a flight: what it was told of each (hull and place).</summary>
internal sealed class RocksTold
{
    private readonly Dictionary<string, (float Hull, Vector3f At)> _rocks = new(StringComparer.Ordinal);

    public string InstanceId { get; private set; } = string.Empty;

    /// <summary>A list that names every rock goes out: start over.</summary>
    public void Restart(string instanceId)
    {
        InstanceId = instanceId;
        _rocks.Clear();
    }

    /// <summary>True when the client does not know this rock as it is now; it is told with the message being made.</summary>
    public bool Tell(CombatEntity rock)
    {
        if (_rocks.TryGetValue(rock.Id, out var told) && told.Hull == rock.Hull && told.At.DistanceSquared(rock.Position) == 0f)
        {
            return false;
        }

        _rocks[rock.Id] = (rock.Hull, rock.Position);
        return true;
    }

    /// <summary>The rocks the client still has and the flight does not; they are forgotten with the message being made.</summary>
    public string[] TakeGone(HashSet<string> present)
    {
        var gone = _rocks.Keys.Where(id => !present.Contains(id)).ToArray();
        foreach (string id in gone)
        {
            _rocks.Remove(id);
        }

        return gone;
    }
}

/// <summary>
/// #4922 — how rocks travel. A flight's state goes out several times a second while something moves in it, and the rocks
/// never move: a client with <c>rocks1</c> gets them once and then only those that changed (<see cref="SpaceState.RocksKept"/>),
/// and a rock from a recipe as that recipe (<see cref="SpaceShipDesign.Rock"/>). Everything else gets what it always got.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The flight's contacts as one client gets them — #3902: a cruiser wreck's name in its language; #4436: the
    /// patrols as its truce sees them; #4922: an <paramref name="update"/> leaves out the rocks it knows.</summary>
    private (NetCombatEntity[] Entities, bool RocksKept, string[]? RocksGone) EntitiesOnWire(PlayerSession session, SpaceInstance instance, bool update)
    {
        var sent = instance.Entities;
        bool kept = false;
        string[]? gone = null;
        if (session.SupportsRocks)
        {
            var told = session.RocksTold;
            kept = update && told.InstanceId == instance.Id;
            if (!kept)
            {
                told.Restart(instance.Id);
            }

            var rocks = new HashSet<string>(StringComparer.Ordinal);
            sent = new List<CombatEntity>();
            foreach (var e in instance.Entities)
            {
                bool rock = e.Kind == CombatEntityKind.Asteroid && rocks.Add(e.Id);
                if (!rock || told.Tell(e))
                {
                    sent.Add(e);
                }
            }

            gone = kept ? told.TakeGone(rocks) : null;
            gone = gone is { Length: 0 } ? null : gone;
        }

        return (WithGuardianTruce(session, sent, WithCruiserWreckNames(session, sent.Select(ToNet).ToArray())), kept, gone);
    }

    /// <summary>A rock from a recipe as its recipe and the blocks gone from it, or null for every other body.</summary>
    private SpaceShipDesign? RockDesign(SpaceStructure s)
    {
        if (s.Rock?.Recipe is not { } recipe)
        {
            return null;
        }

        var design = DesignHeader(s, kindOverride: null, withDoors: false);
        SetRockDesignPosition(design, s);
        design.Serial = ++_designSerial;
        design.PartCount = 1;
        design.Block = RockShape.Palette.Select(k => RockBlock(k).Value).ToArray();
        design.Rock = recipe.ToString();
        design.RockGone = s.Cells.Count == s.Rock.FullCells ? string.Empty : RockShape.PackGone(RockShape.Build(recipe), c => s.Cells.ContainsKey(c));
        return design;
    }

    /// <summary>The flight view hangs a design on the middle of its cells, and a rock's cells stand around its position: an
    /// uneven or half-mined rock names the place of its middle, so its blocks are drawn where the server has them.</summary>
    private static void SetRockDesignPosition(SpaceShipDesign design, SpaceStructure s)
    {
        if (s.Kind != "asteroid" || s.Cells.Count == 0)
        {
            return;
        }

        var (min, max) = s.CellBox();
        design.PosX = s.Position.X + ((min.X + max.X) * 0.5f);
        design.PosY = s.Position.Y + ((min.Y + max.Y) * 0.5f);
        design.PosZ = s.Position.Z + ((min.Z + max.Z) * 0.5f);
    }
}
