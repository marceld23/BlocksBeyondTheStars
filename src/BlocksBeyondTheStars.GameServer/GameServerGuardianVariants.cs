// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Guardian robots' variants (#4373, #4374, after Justus' drawings): a plain robot carries the Guardian sword OR the
/// Guardian laser, never both; a rare one at the giant ship wrecks flies with a jetpack. Only what differs from the plain
/// machine is here — which one is built, how a shooter keeps its distance, how the jetpack carries its robot — the hunt, the
/// damage, the loot and the kill stay the machines' own (<c>GameServerEnemies</c>). The core's guard and the training robots
/// have their own systems (<see cref="CoreGuardSystem"/>, <see cref="TrainingGuardianSystem"/>). No state: what a robot needs
/// to remember is on its <see cref="CombatEntity"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The share of plain robots that carry the laser instead of the sword.</summary>
    internal const double GuardianLaserShare = 1.0 / 3.0;

    /// <summary>The share of machine spawns beside a giant ship wreck on a planet that are a jetpack robot (one at a time).</summary>
    internal const double JetpackShareAtWreck = 0.15;

    /// <summary>The share of a giant derelict's bay releases that are a jetpack robot (one at a time).</summary>
    internal const double JetpackShareAboard = 0.25;

    /// <summary>How close (blocks from its box) a player must be to a giant wreck for a jetpack robot to turn up.</summary>
    private const int JetpackWreckRange = 24;

    /// <summary>A robot that shoots stops this far from its target …</summary>
    private const float ShooterStandoff = 6f;

    /// <summary>… and steps back when the target comes closer than this.</summary>
    private const float ShooterBackOff = 3.5f;

    /// <summary>Blocks over the ground a jetpack robot hunts at, and how fast it climbs and sinks (blocks per second).</summary>
    internal const float JetpackHover = 2f;

    private const float JetpackClimbSpeed = 4f;

    /// <summary>What a flying jetpack robot clears in one go — the scan-drone's rule: a wall of four holds it.</summary>
    private const int JetpackStepUp = 3;

    /// <summary>#4375: a guard fights whoever comes this close to its post (flat distance / height) and nobody farther off.</summary>
    private const float GuardPostReach = 14f;

    private const float GuardPostHeight = 7f;

    /// <summary>A guard this close to its post stands on it.</summary>
    private const float GuardPostSlack = 0.6f;

    /// <summary>A plain walking robot with its weapon — the laser for a stable third of them (by the robot's id), else the
    /// sword.</summary>
    private CombatEntity NewGuardianRobot(Vector3f at)
    {
        var robot = NewEnemy(EnemyCatalog.GuardianRobot, EnemyTiers.Normal, CombatEntityKind.Creature, at);
        if (!CarriesGuardianLaser(robot.Id))
        {
            return robot;
        }

        var shooter = NewEnemy(EnemyCatalog.GuardianLaser, EnemyTiers.Normal, CombatEntityKind.Creature, at);
        shooter.Id = robot.Id; // the id that rolled the weapon stays the robot's
        return shooter;
    }

    /// <summary>Whether the plain robot with that id carries the laser.</summary>
    internal static bool CarriesGuardianLaser(string id) => StableHashing.Unit("guardian-weapon:" + id) < GuardianLaserShare;

    /// <summary>The rare robot with the jetpack (#4374).</summary>
    private CombatEntity NewJetpackGuardian(Vector3f at)
        => NewEnemy(EnemyCatalog.GuardianJetpack, EnemyTiers.Normal, CombatEntityKind.Creature, at);

    /// <summary>#4374: whether the next machine near <paramref name="player"/> is a jetpack robot: only beside a giant ship
    /// wreck, only while none is about, and then for a stable share of the spawns.</summary>
    private bool JetpackTurnAtGiantWreck(Vector3f player)
        => NearGiantWreck(player) && !JetpackGuardianAbout()
           && StableHashing.Unit($"jetpack-guardian:{_world.LocationId}:{_worlds.Active.EnemySpawnOrdinal}", _meta.Seed) < JetpackShareAtWreck;

    /// <summary>#4374: whether release number <paramref name="released"/> of a station wreck's bay is a jetpack robot — aboard
    /// the giant ones only.</summary>
    private bool JetpackTurnAtGiantDerelict(string stationId, int released)
        => _giantDerelicts.ContainsKey(stationId) && !JetpackGuardianAbout()
           && StableHashing.Unit($"jetpack-guardian:{stationId}:{released}", _meta.Seed) < JetpackShareAboard;

    private bool JetpackGuardianAbout()
    {
        foreach (var e in _planetEnemies)
        {
            if (e.EnemyKey == EnemyCatalog.GuardianJetpack)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a point lies in a giant wreck's box or within <see cref="JetpackWreckRange"/> of it (seen from above).</summary>
    private bool NearGiantWreck(Vector3f at)
    {
        foreach (var w in _giantWrecks)
        {
            var (cx, cz, hw, hl) = w.Rect;
            if (System.Math.Abs(WorldConstants.WrapDeltaX(at.X - cx, _world.Circumference)) <= hw + JetpackWreckRange
                && System.Math.Abs(at.Z - cz) <= hl + JetpackWreckRange)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The machines that take no slot of the world's machine cap: an awake guardian giant (#3676) and the core's guard
    /// (#4375) — they are there on top of the ordinary robots.</summary>
    private int MachinesOutsideTheCap()
    {
        int n = GuardianGiantsInEnemyList();
        foreach (var e in _planetEnemies)
        {
            n += e.Post is null ? 0 : 1;
        }

        return n;
    }

    /// <summary>The point a circling machine heads for: on a ring round its target that swings in and out, a little ahead of
    /// where the machine is now — the scan-drone's dance, and a flying jetpack robot's.</summary>
    private Vector3f StrafeRingPoint(CombatEntity enemy, Vector3f player, double dt)
    {
        float bearing = (float)System.Math.Atan2(enemy.Position.Z - player.Z, enemy.Position.X - player.X);
        bearing += DroneOrbitSpeed * (float)dt; // advance around the ring → it circles
        bool cramped = _world.Planet.Void;      // #2635: a derelict's rooms are a few blocks wide — a tight ring
        float ring = (cramped ? GuardianDroneStandoff : DroneStandoff) + (cramped ? GuardianDroneStrafe : DroneStrafe) *
            (float)System.Math.Sin(_uptime * 0.7 + DroneBobPhase(enemy.Id));
        return new Vector3f(player.X + (float)System.Math.Cos(bearing) * ring, player.Y,
                            player.Z + (float)System.Math.Sin(bearing) * ring);
    }

    /// <summary>Where a walking hunter heads: straight at its target — or, for one that shoots (#4373), only until it stands
    /// <see cref="ShooterStandoff"/> away with a clear line, and a few steps back when the target closes in. False when it
    /// holds its ground.</summary>
    private bool TryShooterGoal(CombatEntity enemy, Vector3f player, out Vector3f? goal)
    {
        goal = player;
        if (enemy.AttackRange <= MeleeRules.MeleeReach)
        {
            return true; // the sword (and, #4449, the legionary's spear): robots stalk straight in — eased + heavy via the controller
        }

        float dx = enemy.Position.X - player.X, dz = enemy.Position.Z - player.Z;
        float dist = (float)System.Math.Sqrt((dx * dx) + (dz * dz));
        if (dist > ShooterStandoff || !HasLineOfSight(enemy.Position, player))
        {
            return true;
        }

        if (dist >= ShooterBackOff || dist < 0.01f)
        {
            return false;
        }

        goal = new Vector3f(player.X + (dx / dist * ShooterStandoff), enemy.Position.Y, player.Z + (dz / dist * ShooterStandoff));
        return true;
    }

    /// <summary>#4374: a jetpack robot rises while it hunts and the space above it is free, and sinks back to its feet when it
    /// does not. Returns true when its height changed.</summary>
    private bool StepJetpackLift(CombatEntity enemy, bool hunting, int x, int z, int ground, double dt)
    {
        if (enemy.EnemyKey != EnemyCatalog.GuardianJetpack)
        {
            return false;
        }

        float want = hunting && DroneBodyClear(x, z, ground, (int)JetpackHover + 1) ? JetpackHover : 0f;
        float step = JetpackClimbSpeed * (float)dt;
        float lift = want > enemy.Lift ? System.Math.Min(want, enemy.Lift + step) : System.Math.Max(want, enemy.Lift - step);
        if (lift == enemy.Lift)
        {
            return false;
        }

        enemy.Position = new Vector3f(enemy.Position.X, enemy.Position.Y + lift - enemy.Lift, enemy.Position.Z);
        enemy.Lift = lift;
        return true;
    }

    /// <summary>The jetpack's height over the next column: a step up eats into it and a step down adds to it, so the robot
    /// flies level over a wall instead of hopping with the ground; under a low roof it comes down to its feet.</summary>
    private float JetpackLiftAt(CombatEntity enemy, int x, int z, int fromGround, int toGround)
    {
        if (enemy.Lift <= 0f)
        {
            return 0f;
        }

        float lift = System.Math.Max(0f, enemy.Lift - (toGround - fromGround));
        return DroneBodyClear(x, z, toGround, (int)System.Math.Ceiling(lift) + 1) ? lift : 0f;
    }

    /// <summary>Blocks a walker steps up in one go — a robot in the air clears what a scan-drone clears.</summary>
    private static int MachineStepUpOf(CombatEntity enemy) => enemy.Lift >= JetpackHover * 0.75f ? JetpackStepUp : MachineStepUp;

    /// <summary>#4375: whether a player is none of a posted guard's business (too far from its post). Always false for a
    /// machine without a post.</summary>
    private bool BeyondGuardPost(CombatEntity enemy, Vector3f player)
        => enemy.Post is { } post
           && (System.Math.Abs(player.Y - post.Y) > GuardPostHeight
               || WrapDistSq(new Vector3f(player.X, 0f, player.Z), new Vector3f(post.X, 0f, post.Z)) > GuardPostReach * GuardPostReach);

    /// <summary>The wire's <see cref="NetCombatEntity.Variant"/>: the robot's key when its kind alone does not name it.</summary>
    private static string GuardianVariantOf(CombatEntity e) => e.EnemyKey switch
    {
        EnemyCatalog.GuardianLaser or EnemyCatalog.GuardianJetpack or EnemyCatalog.CoreGuard or EnemyCatalog.TrainingGuardian => e.EnemyKey,
        EnemyCatalog.ArchiveGuard => e.EnemyKey, // #4448: the hunter's kind on the wire, so the key tells the client
        // #4449: a commander has its drone's kind, the legionary the hunter's — the key tells the client the look and the name
        EnemyCatalog.SpaceDroneCommander or EnemyCatalog.ScanDroneCommander or EnemyCatalog.Legionary => e.EnemyKey,
        GuardianTrainRules.CannonVariant or GuardianTrainRules.HeadVariant => e.EnemyKey, // #4507: the Guardian train's parts
        _ => string.Empty,
    };

    /// <summary>The wire's <see cref="NetCombatEntity.Pose"/>.</summary>
    private static byte GuardianPoseOf(CombatEntity e)
        => e.DownUntil > 0 ? GuardianPose.PoweredDown
            : e.TrainingUntil > 0 ? GuardianPose.Training
            : e.Lift > 0.2f ? GuardianPose.Flying
            : GuardianPose.Normal;

    // ---------------- Test seams ----------------

    /// <summary>Test seam: one Guardian machine of the given key with the data's stats at <paramref name="at"/>, returned.</summary>
    internal CombatEntity SpawnGuardianForTest(string enemyKey, Vector3f at)
    {
        var machine = NewEnemy(enemyKey, EnemyTiers.Normal, CombatEntityKind.Creature, at);
        _planetEnemies.Add(machine);
        return machine;
    }

    /// <summary>Test seam: takes a machine out of the active world, as a defeat does.</summary>
    internal void RemoveMachineForTest(CombatEntity machine) => _planetEnemies.Remove(machine);

    /// <summary>Test seam: a plain robot as the spawner builds it (its id decides its weapon).</summary>
    internal CombatEntity NewGuardianRobotForTest(Vector3f at) => NewGuardianRobot(at);

    /// <summary>Test seam: whether a machine spawning near the point may be a jetpack robot at all (a giant wreck is close).</summary>
    internal bool NearGiantWreckForTest(Vector3f at) => NearGiantWreck(at);

    /// <summary>Test seam: what a machine looks like on the wire.</summary>
    internal NetCombatEntity ToNetForTest(CombatEntity e) => ToNet(e);
}

/// <summary>#4373–#4376: what the Guardian variants remember (runtime only, never persisted).</summary>
public sealed partial class CombatEntity
{
    /// <summary>How far this hostile's attack reaches on the ground (<c>EnemyTier.AttackRange</c>); 0 = its kind's own reach.</summary>
    public float AttackRange { get; set; }

    /// <summary>#4374: blocks between a jetpack robot's feet and the ground under it.</summary>
    public float Lift { get; set; }

    /// <summary>#4375: the spot a guard keeps; null for every machine that roams.</summary>
    public Vector3f? Post { get; set; }

    /// <summary>#4376: server uptime until which a training robot shoots back; 0 = it stands idle.</summary>
    public double TrainingUntil { get; set; }

    /// <summary>#4376: server uptime at which a beaten training robot starts up again; 0 = it is up.</summary>
    public double DownUntil { get; set; }
}
