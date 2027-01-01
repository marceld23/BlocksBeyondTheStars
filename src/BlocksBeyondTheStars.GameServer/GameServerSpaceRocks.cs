// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4921: what a space rock remembers of the whole rock it once was — its hull and its blocks wear down together.</summary>
internal sealed class RockBody
{
    public RockBody(int radius, int cells)
    {
        Radius = radius;
        FullCells = cells;
        FullHull = AsteroidRocks.Hull(radius, cells);
    }

    public int Radius { get; }

    /// <summary>The blocks of the whole rock.</summary>
    public int FullCells { get; }

    /// <summary>The hull of the whole rock (<see cref="AsteroidRocks.Hull"/>).</summary>
    public int FullHull { get; }

    /// <summary>How the rock is built (<see cref="RockShape"/>), or null for the small rocks near a launch (their ball pattern).
    /// A rock from a recipe holds its loot in its blocks: shooting it brings the ores of the blocks the shots take out.</summary>
    public RockRecipe? Recipe { get; init; }

    /// <summary>The ores shot out of the rock since it last paid.</summary>
    public Dictionary<string, int> Unpaid { get; } = new(StringComparer.Ordinal);

    public int PartsPaid { get; set; }

    /// <summary>The block the accepted shot lands on; null for a shot that finds its way by itself (the missile).</summary>
    public Vector3i? Aim { get; set; }

    /// <summary>#4922: the field this rock belongs to ("" = none) and its number there.</summary>
    public string FieldKey { get; init; } = string.Empty;

    public int FieldIndex { get; init; } = -1;

    /// <summary>#4922: takes up a rock that was mined before.</summary>
    public void Restore(int cellsLeft, Dictionary<string, int>? owed)
    {
        PartsPaid = PartsDue(HullOf(cellsLeft));
        foreach (var (item, count) in owed ?? new Dictionary<string, int>())
        {
            Unpaid[item] = count;
        }
    }

    /// <summary>How many of its parts a rock with this hull has to have paid.</summary>
    public int PartsDue(float hull)
        => hull <= 0f ? AsteroidRocks.Parts(Radius) : (int)((1f - (hull / FullHull)) * AsteroidRocks.Parts(Radius));

    /// <summary>The hull of what is left of the rock.</summary>
    public float HullOf(int cells) => cells <= 0 ? 0f : Math.Max(1f, FullHull * (float)cells / Math.Max(1, FullCells));

    /// <summary>The blocks a rock with this hull has left — none only when the hull is gone.</summary>
    public int CellsAt(float hull)
        => hull <= 0f ? 0 : Math.Max(1, (int)Math.Round(FullCells * (double)Math.Min(hull, FullHull) / FullHull));
}

public sealed partial class SpaceStructure
{
    /// <summary>#4921: set for a space rock (<c>asteroid</c>).</summary>
    internal RockBody? Rock { get; set; }
}

public sealed partial class CombatEntity
{
    /// <summary>#4921: how far the body of a rock reaches from <see cref="Position"/>; 0 for everything that is no rock.</summary>
    public float BodyRadius { get; set; }
}

/// <summary>
/// #4921 — mining a rock in space: a shot is measured to the rock's surface, bites a crater where it lands
/// (<see cref="RockAim"/>) and takes the share of blocks that its damage is of the hull. A rock bigger than
/// <see cref="AsteroidRocks.BigRadius"/> pays the ores of those blocks in four parts, at the crater; a smaller one still
/// bursts into its loot at the end. What a rock pays counts for missions and achievements like mined blocks, by laser and by
/// hand. Wrecks and debris are not rocks: they keep wearing down from the outside (<c>CarveAsteroidToHull</c>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The ship module stat that replaces <c>weapon_damage</c> against a rock (the asteroid breaker).</summary>
    private const string RockDamageStat = "weapon_rock_damage";

    /// <summary>A rock's grid seen from the flight space: cell <c>k</c> is drawn around <c>Position + k</c>.</summary>
    private static Vector3f ToRockGrid(Vector3f rockPosition, Vector3f at)
        => new(at.X - rockPosition.X + 0.5f, at.Y - rockPosition.Y + 0.5f, at.Z - rockPosition.Z + 0.5f);

    private static readonly Vector3f RockGridCentre = new(0.5f, 0.5f, 0.5f);

    /// <summary>The distance a weapon has to reach: to the surface of a rock, to the middle of everything else.</summary>
    private static float ShotDistanceSquared(SpaceInstance instance, CombatEntity target, Vector3f shipPos)
    {
        if (target.Kind == CombatEntityKind.Asteroid && instance.Structures.TryGetValue(target.Id, out var s))
        {
            var from = ToRockGrid(target.Position, shipPos);
            if (RockAim.TryHit(s.Cells, RockGridCentre, from, Vector3f.Zero, out _, out var point))
            {
                return point.DistanceSquared(from);
            }
        }

        return target.Position.DistanceSquared(shipPos);
    }

    /// <summary>What one shot of the weapon does to this target.</summary>
    private static float ShotDamage(WeaponSpec weapon, CombatEntity target)
        => target.Kind == CombatEntityKind.Asteroid ? weapon.RockDamage : weapon.Damage;

    /// <summary>Remembers where the accepted shot lands on a rock: the crater goes there.</summary>
    private static void NoteRockAim(SpaceInstance instance, CombatEntity target, WeaponSpec weapon, Vector3f shipPos, Vector3f dir)
    {
        if (weapon.FlightSpeed <= 0f && instance.Structures.TryGetValue(target.Id, out var s) && s.Rock is { } rock)
        {
            rock.Aim = RockAim.TryHit(s.Cells, RockGridCentre, ToRockGrid(target.Position, shipPos), dir, out var cell, out _) ? cell : null;
        }
    }

    /// <summary>The block of a recipe's key; plain stone for a key this content does not have.</summary>
    private BlockId RockBlock(string key)
        => _content.GetBlock(key)?.NumericId ?? _content.GetBlock(RockShape.StoneBlock)?.NumericId ?? BlockId.Air;

    /// <summary>The blocks of a rock from its recipe, as a body of the flight space.</summary>
    private SpaceStructure MakeRockStructure(string id, Vector3f at, RockRecipe recipe)
    {
        var s = new SpaceStructure { Id = id, Kind = "asteroid", OwnerId = string.Empty, Position = at };
        foreach (var (cell, block) in RockShape.Build(recipe))
        {
            s.Set(cell, RockBlock(block));
        }

        s.Width = s.Height = s.Length = (recipe.Radius * 2) + 1;
        return s;
    }

    /// <summary>Gives a new rock its hull and ties it to its blocks.</summary>
    private static void FitRock(CombatEntity entity, SpaceStructure s, RockBody rock)
    {
        s.Rock = rock;
        entity.BodyRadius = rock.Radius + 0.5f;
        entity.HullMax = rock.FullHull;
        entity.Hull = s.Cells.Count == rock.FullCells ? rock.FullHull : rock.HullOf(s.Cells.Count);
    }

    /// <summary>A shot hit the rock and its hull is down already: the blocks follow at the crater, and the rock pays what is
    /// due. The ship cursor must be on <paramref name="session"/>'s ship.</summary>
    private void CarveRock(SpaceInstance instance, PlayerSession? session, CombatEntity entity, SpaceStructure s, RockBody rock)
    {
        var aim = rock.Aim ?? AimWithoutNose(instance, session, entity, s);
        rock.Aim = null;
        var gone = RockAim.Crater(s.Cells, aim, s.Cells.Count - rock.CellsAt(entity.Hull));
        foreach (var cell in gone)
        {
            if (rock.Recipe is not null)
            {
                NoteRockOre(rock, _content.BlockById(s.Get(cell)));
            }

            s.Set(cell, BlockId.Air);
        }

        SendRockCellsGone(instance, s, gone);
        PayRock(instance, session, entity, s, rock, aim);
        _asteroidFieldSystem.Mined(instance, s, gone); // #4922
    }

    private static void NoteRockOre(RockBody rock, BlockDefinition? block)
    {
        if (block is null || block.Key == RockShape.StoneBlock)
        {
            return; // the laser burns plain stone away
        }

        foreach (var drop in block.Drops)
        {
            rock.Unpaid[drop.Item] = rock.Unpaid.GetValueOrDefault(drop.Item) + drop.Count;
        }
    }

    /// <summary>The block a shot without a nose line hits: the one between the shooter's ship and the rock's middle.</summary>
    private Vector3i AimWithoutNose(SpaceInstance instance, PlayerSession? session, CombatEntity entity, SpaceStructure s)
    {
        var from = session is not null ? PilotPositionIn(instance, session.State.PlayerId) : instance.ShipPosition;
        return RockAim.TryHit(s.Cells, RockGridCentre, ToRockGrid(entity.Position, from), Vector3f.Zero, out var cell, out _) ? cell : default;
    }

    /// <summary>Pays the ores a rock has given since it last paid, once the next quarter of its hull is gone (a small rock:
    /// the whole hull). They appear at the crater.</summary>
    private void PayRock(SpaceInstance instance, PlayerSession? session, CombatEntity entity, SpaceStructure s, RockBody rock, Vector3i aim)
    {
        int due = rock.PartsDue(entity.Hull);
        if (due <= rock.PartsPaid)
        {
            return;
        }

        rock.PartsPaid = due;
        PayRockOres(instance, session, rock, new Vector3f(s.Position.X + aim.X, s.Position.Y + aim.Y, s.Position.Z + aim.Z));
    }

    /// <summary>Pays everything a rock still owes at <paramref name="at"/> and counts it as mined.</summary>
    private void PayRockOres(SpaceInstance instance, PlayerSession? session, RockBody rock, Vector3f at)
    {
        if (rock.Unpaid.Count == 0)
        {
            return;
        }

        var loot = new List<ItemAmount>();
        foreach (var (item, count) in rock.Unpaid)
        {
            loot.Add(new ItemAmount(item, count));
        }

        rock.Unpaid.Clear();
        PayEntityLoot(instance, new CombatEntity { Id = string.Empty, Kind = CombatEntityKind.Asteroid, Position = at, Loot = loot }, session);
        CreditSpaceMining(session, loot);
    }

    /// <summary>Ore from a rock in space counts like the same blocks mined on a planet: missions, achievements, story steps.</summary>
    private void CreditSpaceMining(PlayerSession? session, IReadOnlyList<ItemAmount> ores)
    {
        if (session is null || session.Spectating)
        {
            return;
        }

        foreach (var ore in ores)
        {
            if (_content.GetBlock(ore.Item) is null)
            {
                continue;
            }

            var one = new[] { new ItemAmount(ore.Item, 1) };
            for (int i = 0; i < ore.Count; i++)
            {
                OnBlockMined(session, ore.Item, one);
            }

            RaiseGameEvent(session, GameEventKeys.MineAny, ore.Item, ore.Count);
        }
    }

    /// <summary>The blocks one shot took out of a rock, as one message — a client from before #4921 gets one per block.</summary>
    private void SendRockCellsGone(SpaceInstance instance, SpaceStructure s, List<Vector3i> gone)
    {
        if (gone.Count == 0)
        {
            return;
        }

        StructureBlockChanged? all = null;
        foreach (var playerId in instance.Players)
        {
            if (FindSessionByPlayerId(playerId) is not { } pilot)
            {
                continue;
            }

            if (pilot.SupportsRocks)
            {
                Send(pilot, all ??= RockCellsGone(s.Id, gone));
                continue;
            }

            foreach (var c in gone)
            {
                Send(pilot, new StructureBlockChanged { StructureId = s.Id, X = c.X, Y = c.Y, Z = c.Z, Block = BlockId.AirValue });
            }
        }
    }

    private static StructureBlockChanged RockCellsGone(string id, List<Vector3i> gone)
    {
        int more = gone.Count - 1;
        var m = new StructureBlockChanged
        {
            StructureId = id,
            X = gone[0].X,
            Y = gone[0].Y,
            Z = gone[0].Z,
            Block = BlockId.AirValue,
            MoreX = new int[more],
            MoreY = new int[more],
            MoreZ = new int[more],
        };
        for (int i = 0; i < more; i++)
        {
            m.MoreX[i] = gone[i + 1].X;
            m.MoreY[i] = gone[i + 1].Y;
            m.MoreZ[i] = gone[i + 1].Z;
        }

        return m;
    }

    /// <summary>A suit mined one block of a rock (#685: its drops are banked already): it counts as mined, and the hull a
    /// ship has to shoot down goes with the block.</summary>
    private void OnRockHandMined(SpaceInstance instance, PlayerSession session, SpaceStructure s, Vector3i cell, BlockDefinition? block)
    {
        if (s.Kind != "asteroid" || session.Spectating)
        {
            return;
        }

        if (block is not null)
        {
            OnBlockMined(session, block.Key, block.Drops);
            RaiseGameEvent(session, GameEventKeys.MineAny, block.Key);
        }

        if (s.Cells.Count == 0 && s.Rock is { } rock)
        {
            PayRockOres(instance, session, rock, s.Position); // what a ship had shot loose before
        }

        _asteroidFieldSystem.Mined(instance, s, new List<Vector3i> { cell }); // #4922
    }

    /// <summary>After a block left a carved body by hand: its entity's hull follows the blocks that are left.</summary>
    private static void FitHullToCells(CombatEntity entity, SpaceStructure s)
    {
        if (s.Rock is { } rock)
        {
            entity.Hull = rock.HullOf(s.Cells.Count); // of the whole rock's hull, so a big rock stays as quick to shoot as its size says
            return;
        }

        entity.Hull = entity.HullMax = s.Cells.Count; // keep the shoot-path hull in step with mined blocks
    }
}
