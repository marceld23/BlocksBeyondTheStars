// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Blast Cube (#4096–#4099): a cheap single-use blast block. The use key on a placed cube arms its detonator
/// (<see cref="UseBlastCube"/>); after the block's <see cref="BlastProperties.FuseSeconds"/> it goes off
/// (<see cref="DetonateBlastCube"/>): the cube is gone, a sphere of cells around it is carved with the terrain blaster's
/// protection chain (<see cref="BlastCellCore"/>), an even share of the removed cells yields its drop into one pile, and
/// hostile creatures, machines and bandits nearby are shoved and dazed — never hurt.
/// <para><b>The chain (#4097).</b> A cube inside a crater — the cube's or the terrain blaster's — is not destroyed: it
/// arms itself with its short <see cref="BlastProperties.ChainSeconds"/> and keeps the actor of the blast that caught it.
/// At most <see cref="BlastCubeRules.MaxBlastsPerSecond"/> cubes go off per second in one world (a token bucket); the rest
/// wait, so a field of cubes rumbles off one after another instead of flooding every client with block messages.</para>
/// <para><b>What never sets it off.</b> Fire, torches and lava: the cube is not flammable and nothing in the fire code
/// knows it. A thrown cube lands as an item like every thrown block.</para>
/// <para><b>Defusing.</b> Mining an armed cube forgets its countdown (<see cref="ForgetBlockRegistrations"/>) and hands it
/// back like any mined block. Any other way the cell stops holding the cube ends the countdown too: when it runs out, a cell
/// that no longer holds a cube is simply forgotten.</para>
/// <para>The countdowns are transient (never saved): after a restart a placed cube is an unarmed cube again.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>One cube counting down: the cell, the seconds left and whose blast it is (the base protection's actor —
    /// captured when armed, so a player who left in the meantime still owns the crater).</summary>
    internal sealed class ArmedBlastCube
    {
        public Vector3i Cell { get; init; }
        public double SecondsLeft { get; set; }
        public string ActorId { get; init; } = string.Empty;
        public bool ActorIsAdmin { get; init; }
    }

    private Dictionary<Vector3i, ArmedBlastCube> _armedBlastCubes => _worlds.Active.ArmedBlastCubes;
    private readonly List<ArmedBlastCube> _blastDue = new(); // reused per tick: the cubes whose countdown ran out

    /// <summary>The use key on a Blast Cube: arms its detonator. Refused for a guest aboard a friend's ship, in a station or a
    /// ship's interior, and where the cube itself stands on protected ground (a ship's hull, a settlement, someone else's
    /// base …) — the blast could not clear its own cell there. A cube already counting down ignores the key.</summary>
    private void UseBlastCube(PlayerSession session, Vector3i cell)
    {
        var p = session.State;
        if (IsVisitingShip(p.PlayerId))
        {
            Reject(session, "use", "@srv.visit.look_only");
            return;
        }

        if (_content.GetBlock(BlastCubeRules.BlockKey)?.Blast is not { } blast)
        {
            return;
        }

        if (InStation(p.PlayerId) || InShipInterior(p.PlayerId) || BlastProtected(cell, p.PlayerId, p.IsAdmin))
        {
            Reject(session, "use", "@srv.blast_cube.not_here");
            return;
        }

        if (!_armedBlastCubes.ContainsKey(cell))
        {
            ArmBlastCube(cell, p.PlayerId, p.IsAdmin, blast.FuseSeconds);
        }
    }

    /// <summary>Starts (or, for a chain hit on a cube already counting down, shortens) a cube's countdown and tells the
    /// world's clients to blink and beep at it.</summary>
    private void ArmBlastCube(Vector3i cell, string actorId, bool actorIsAdmin, double seconds)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        if (_armedBlastCubes.TryGetValue(cell, out var armed))
        {
            if (seconds >= armed.SecondsLeft)
            {
                return;
            }

            armed.SecondsLeft = seconds;
        }
        else
        {
            _armedBlastCubes[cell] = new ArmedBlastCube { Cell = cell, SecondsLeft = seconds, ActorId = actorId, ActorIsAdmin = actorIsAdmin };
        }

        BroadcastToWorld(new WorldFx
        {
            Kind = BlastCubeRules.ArmFx,
            X = cell.X + 0.5f,
            Y = cell.Y + 0.5f,
            Z = cell.Z + 0.5f,
            Strength = (float)seconds,
        });
    }

    /// <summary>A mined (or otherwise removed) cube stops counting down — the defuse.</summary>
    private void DisarmBlastCube(Vector3i cell)
        => _armedBlastCubes.Remove(WorldConstants.CanonicalBlock(cell, _world.Circumference));

    /// <summary>The countdowns of the active world: due cubes go off, the most overdue first, as long as the world's chain
    /// bucket holds a token (<see cref="BlastCubeRules.MaxBlastsPerSecond"/> per second). Nothing to do — and no allocation
    /// — while no cube counts down.</summary>
    private void TickBlastCubes(double dt)
    {
        var w = _worlds.Active;
        var armed = w.ArmedBlastCubes;
        if (armed.Count == 0)
        {
            w.BlastTokens = BlastCubeRules.MaxBlastsPerSecond;
            return;
        }

        w.BlastTokens = System.Math.Min(BlastCubeRules.MaxBlastsPerSecond, w.BlastTokens + (dt * BlastCubeRules.MaxBlastsPerSecond));
        _blastDue.Clear();
        foreach (var cube in armed.Values)
        {
            cube.SecondsLeft -= dt;
            if (cube.SecondsLeft <= 0)
            {
                _blastDue.Add(cube);
            }
        }

        _blastDue.Sort((a, b) => a.SecondsLeft.CompareTo(b.SecondsLeft));
        foreach (var cube in _blastDue)
        {
            if (w.BlastTokens < 1)
            {
                break; // the chain cap: the rest go off on the next ticks
            }

            w.BlastTokens -= 1;
            DetonateBlastCube(cube);
        }
    }

    /// <summary>One cube goes off: its cell is cleared, the crater carved, the yield piled up and the hostile shoved. A
    /// cell that no longer holds a cube (mined, swept away, overwritten) is only forgotten.</summary>
    private void DetonateBlastCube(ArmedBlastCube cube)
    {
        var cell = cube.Cell;
        _armedBlastCubes.Remove(cell);
        var id = _world.GetBlock(cell);
        if (id.IsAir || _world.Definition(id) is not { Blast: { } blast } def || def.Key != BlastCubeRules.BlockKey)
        {
            return;
        }

        var centre = new Vector3f(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);
        EmitVibration(centre, VibrationSource.Blaster, cube.ActorId); // #2001: heard far through the sand, like the blaster
        ClearBlastCubeCell(cell);
        var loot = CarveBlastCrater(cell, blast, cube.ActorId, cube.ActorIsAdmin, out string rubble);
        SpillToGround(cell, loot); // #4098: one pile in the crater
        ShoveHostilesFromBlast(centre, blast);
        BroadcastToWorld(new WorldFx
        {
            Kind = BlastCubeRules.BlastFx,
            X = centre.X,
            Y = centre.Y,
            Z = centre.Z,
            Strength = blast.Radius,
            Item = rubble, // #4100: the client throws the rubble in this block's colours and tile
        });
    }

    /// <summary>The cube's own cell becomes air — the cube is used up — and what leaned on it reacts like after a mined block.</summary>
    private void ClearBlastCubeCell(Vector3i cell)
    {
        _world.SetBlock(cell, BlockId.Air);
        _miningProgress.Remove(cell);
        BroadcastToWorld(new BlockChanged { X = cell.X, Y = cell.Y, Z = cell.Z, Block = BlockId.AirValue });
        if (HasFluidNeighbor(cell))
        {
            OnFluidRemoved(cell); // a cube set off under water lets the water in
        }

        OnSupportRemoved(cell);
    }

    /// <summary>Carves the sphere around <paramref name="cell"/> (the centre is already clear) and returns the yield: every
    /// <see cref="BlastProperties.LootShare"/>-th removed cell's drops, in removal order (#4098). Liquids, plants and
    /// containers add nothing to the share — a crate spills its own contents (<see cref="BlastCellCore"/>), a plant is blown
    /// away. <paramref name="rubble"/> is the block most of the crater was made of (empty when nothing was removed).</summary>
    private List<ItemAmount> CarveBlastCrater(Vector3i cell, BlastProperties blast, string actorId, bool actorIsAdmin, out string rubble)
    {
        var loot = new List<ItemAmount>();
        var made = new Dictionary<string, int>(System.StringComparer.Ordinal);
        int r = blast.Radius, removed = 0;
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if ((dx | dy | dz) == 0 || (dx * dx) + (dy * dy) + (dz * dz) > r * r)
                    {
                        continue; // the centre is the cube itself; carve a sphere, not a cube
                    }

                    var p = WorldConstants.CanonicalBlock(new Vector3i(cell.X + dx, cell.Y + dy, cell.Z + dz), _world.Circumference);
                    ushort before = _world.GetBlock(p).Value;
                    if (BlastCellCore(actorId, actorIsAdmin, p, blast.MaxToolTier) is not { } gone)
                    {
                        continue;
                    }

                    made[gone.Key] = made.TryGetValue(gone.Key, out int n) ? n + 1 : 1;
                    if (IsFluid(before) || gone.Liquid || IsFlora(before) || IsContainerBlock(gone.Key))
                    {
                        continue;
                    }

                    if (BlastCubeRules.TakesLoot(removed++, blast.LootShare))
                    {
                        AddBlastLoot(loot, gone.Drops);
                    }
                }

        rubble = string.Empty;
        int most = 0;
        foreach (var kv in made)
        {
            if (kv.Value > most || (kv.Value == most && string.CompareOrdinal(kv.Key, rubble) < 0))
            {
                (rubble, most) = (kv.Key, kv.Value);
            }
        }

        return loot;
    }

    /// <summary>Adds a block's plain drops to the crater's yield, one entry per item.</summary>
    private static void AddBlastLoot(List<ItemAmount> loot, List<ItemAmount> drops)
    {
        foreach (var drop in drops)
        {
            int at = loot.FindIndex(l => l.Item == drop.Item);
            if (at < 0)
            {
                loot.Add(new ItemAmount(drop.Item, drop.Count));
            }
            else
            {
                loot[at] = new ItemAmount(drop.Item, loot[at].Count + drop.Count);
            }
        }
    }

    /// <summary>#4099: the shockwave — hostile creatures, planet machines and bandits within the shove radius are pushed away
    /// from the cube and dazed. The shock gloves' sweeps move each kind by its own rules, so nothing ends up inside a block,
    /// off a cliff or in water. Never: players (no message pushes them), companions and pets, the Qualis, giants and guardian
    /// giants, calm or peaceful animals. It never hurts anyone.</summary>
    private void ShoveHostilesFromBlast(Vector3f centre, BlastProperties blast)
    {
        if (blast.ShoveRadius <= 0f || (blast.Shove <= 0f && blast.DazeSeconds <= 0f))
        {
            return;
        }

        double r2 = (double)blast.ShoveRadius * blast.ShoveRadius;
        bool creatures = false, machines = false;
        foreach (var c in _creatures)
        {
            creatures |= WrapDistSq(centre, c.Position) <= r2 && HostileCreature(c) && ShoveFromBlast(c, isCreature: true, centre, blast);
        }

        foreach (var list in new[] { _planetEnemies, _bandits })
        {
            foreach (var e in list)
            {
                machines |= WrapDistSq(centre, e.Position) <= r2 && e.Hostile && !e.IsCompanion && !e.IsGiant
                    && e.Kind != CombatEntityKind.GuardianGiant && ShoveFromBlast(e, isCreature: false, centre, blast);
            }
        }

        if (creatures)
        {
            BroadcastCreatures();
        }

        if (machines)
        {
            BroadcastPlanetEnemies();
        }
    }

    /// <summary>A wild animal that would attack — the Resonance Blaster's rule: a hostile species (aggressive or a pack
    /// hunter) or one that is angered right now; never a companion, a Quali, a giant or a calmed animal.</summary>
    private bool HostileCreature(CombatEntity c)
        => !c.IsCompanion && !c.IsGiant && !ProtectedFromPlayers(c) && !IsCalmed(c)
           && _speciesById.TryGetValue(c.SpeciesId, out var sp) && (sp.Hostile || c.ProvokeTimer > 0);

    /// <summary>One target's shove and daze. True when it moved or was dazed.</summary>
    private bool ShoveFromBlast(CombatEntity target, bool isCreature, Vector3f centre, BlastProperties blast)
    {
        bool changed = false;
        float distance = blast.Shove * MassFactor(target, isCreature);
        if (distance > 0f && PushDirection(centre, target.Position, default, out float dirX, out float dirZ))
        {
            changed = isCreature ? KnockCreature(target, dirX, dirZ, distance)
                : target.IsBandit ? KnockBandit(target, dirX, dirZ, distance)
                : KnockMachine(target, dirX, dirZ, distance);
        }

        if (blast.DazeSeconds > 0f && KnockbackRules.CanStagger(_uptime, target.StaggerImmuneUntil))
        {
            target.StaggerUntil = _uptime + blast.DazeSeconds;
            target.StaggerImmuneUntil = target.StaggerUntil + KnockbackRules.StaggerImmuneSeconds;
            changed = true;
        }

        return changed;
    }

    // ---------------- Test hooks ----------------

    /// <summary>Test seam: the cubes counting down in the active world.</summary>
    public int ArmedBlastCubeCountForTest => _worlds.Active.ArmedBlastCubes.Count;

    /// <summary>Test seam: whether the cube at <paramref name="cell"/> counts down.</summary>
    public bool IsBlastCubeArmedForTest(Vector3i cell)
        => _worlds.Active.ArmedBlastCubes.ContainsKey(WorldConstants.CanonicalBlock(cell, _world.Circumference));

    /// <summary>Test seam: arms the cube at <paramref name="cell"/> with its full countdown, past the use key's reach check.</summary>
    public void ArmBlastCubeForTest(Vector3i cell, string actorId)
        => ArmBlastCube(cell, actorId, actorIsAdmin: false, _content.GetBlock(BlastCubeRules.BlockKey)!.Blast!.FuseSeconds);

    /// <summary>Test seam: the cube at <paramref name="cell"/> goes off right now (no countdown, no chain cap).</summary>
    public void DetonateBlastCubeForTest(Vector3i cell, string actorId)
        => DetonateBlastCube(new ArmedBlastCube { Cell = WorldConstants.CanonicalBlock(cell, _world.Circumference), ActorId = actorId });
}
