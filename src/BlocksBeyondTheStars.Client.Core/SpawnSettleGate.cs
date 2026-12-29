// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>How a ground hit under a body the server snapped somewhere counts for the settle freeze
/// (<see cref="SpawnSettleGate.FloorHit"/>).</summary>
public enum SnapFloorHit
{
    /// <summary>The hit is the floor: any ground counts after a world spawn, and a hit right under the feet is the floor
    /// cell the server put them on.</summary>
    Counts,

    /// <summary>A step down after a snap onto a floor cell: it counts only once the chunk under the feet has streamed and
    /// says "air" there (#1449).</summary>
    NeedsFooting,

    /// <summary>Too far below a snap onto a floor cell: that is the wrong chunk answering, not the floor (#1276).</summary>
    TooDeep,
}

/// <summary>What the settle freeze does this frame (<see cref="SpawnSettleGate.Decide"/>).</summary>
public readonly struct SettleGateStep
{
    public SettleGateStep(bool showHint, bool release)
    {
        ShowHint = showHint;
        Release = release;
    }

    /// <summary>The HUD says "Stabilising…" — the freeze has lasted longer than a blink (#1462).</summary>
    public bool ShowHint { get; }

    /// <summary>The world is revealed and control is released this frame.</summary>
    public bool Release { get; }
}

/// <summary>What a flight over a planet does with the body this frame (<see cref="SpawnSettleGate.AirArrival"/>).</summary>
public readonly struct AirArrivalStep
{
    public AirArrivalStep(bool takeFlightPose, bool hold, bool leaveSnaps)
    {
        TakeFlightPose = takeFlightPose;
        Hold = hold;
        LeaveSnaps = leaveSnaps;
    }

    /// <summary>A new world met in the air: the body goes to the ship.</summary>
    public bool TakeFlightPose { get; }

    /// <summary>The settle freeze holds the body.</summary>
    public bool Hold { get; }

    /// <summary>The server's snaps wait until the flight is over.</summary>
    public bool LeaveSnaps { get; }
}

/// <summary>
/// The settle freeze after the server put the body somewhere (the first spawn, a respawn at the heal-tank, a beam, a
/// landing): the body is held frozen behind the veil — no gravity, no control, no movement sent — until the floor under
/// it has streamed in and the view has settled, then the world is revealed and control released. The Unity side asks
/// the physics and the chunk stream; the rules are here. Client presentation only: the server owns the position.
/// <list type="bullet">
/// <item>A world spawn may sit a little above the terrain, so any ground below counts. After a snap onto a floor cell it
/// has to be THAT floor: a hit within <see cref="SnapFloorOnIt"/> is the floor itself, a step down up to
/// <see cref="SnapFloorMaxDrop"/> only counts once the cell under the feet is known (#1449: otherwise it is terrain under a
/// slab whose chunk has not arrived, and releasing drops the player through the slab once it does), anything deeper is the
/// wrong chunk answering (#1276).</item>
/// <item>The view has settled when no chunk arrived for <see cref="ViewSettleQuietSeconds"/> and at most
/// <see cref="ViewSettleBacklog"/> wait to be meshed (#390): while the server streams, chunks keep arriving every tick, so
/// the gap only opens once the frozen spawn view is complete.</item>
/// <item>A snap onto a floor inside an already-revealed world has nothing to reveal: once the floor is confirmed, a quiet
/// window of <see cref="SnapQuietCapSeconds"/> is all it waits (#1462 — a browser client meshing two chunks a frame
/// rarely drains its backlog, and the player stood frozen in a fully drawn ship for the whole grace).</item>
/// <item>Release once there is ground and the view has settled (or the quick snap), or after
/// <see cref="SettleGraceSeconds"/> regardless, so the veil never lingers (#773: without ground the caller then hovers
/// instead of falling). Never while the death prompt waits for its confirmation, and its timer stands still meanwhile.</item>
/// </list>
/// </summary>
public static class SpawnSettleGate
{
    /// <summary>A ground hit this close under a snapped body is the floor cell the server put the feet on.</summary>
    public const float SnapFloorOnIt = 0.6f;

    /// <summary>How far below a snap onto a floor cell the ground may be and still count (the ray starts 0.5 m up: the
    /// pad itself plus a one-block step down).</summary>
    public const float SnapFloorMaxDrop = 1.6f;

    /// <summary>No new chunk for this long: the server finished the frozen spawn view (#390).</summary>
    public const float ViewSettleQuietSeconds = 0.6f;

    /// <summary>At most this many chunks may still wait for their mesh — about what the mesher starts in a frame.</summary>
    public const int ViewSettleBacklog = 6;

    /// <summary>Longest a same-world snap waits for the view-settle gate once its floor is confirmed (#1462).</summary>
    public const float SnapQuietCapSeconds = 1.0f;

    /// <summary>Settle freezes shorter than this pass unnoticed; longer ones show the HUD hint.</summary>
    public const float SettlingHintAfterSeconds = 0.4f;

    /// <summary>How long the freeze may hold the veil up before the world is revealed regardless.</summary>
    public const float SettleGraceSeconds = 8f;

    /// <summary>The settle timer after a frame of <paramref name="dt"/> seconds: it stands still while the death prompt
    /// waits for its confirmation, so the grace does not run out the instant the player confirms.</summary>
    public static float Advance(float timer, float dt, bool awaitingConfirm) => awaitingConfirm ? timer : timer + dt;

    /// <summary>How a ground hit <paramref name="hitDistance"/> metres below the ray start counts — after a snap onto a
    /// floor cell (<paramref name="snapOntoFloor"/>) or after a world spawn.</summary>
    public static SnapFloorHit FloorHit(bool snapOntoFloor, float hitDistance)
    {
        if (!snapOntoFloor || hitDistance <= SnapFloorOnIt)
        {
            return SnapFloorHit.Counts;
        }

        return hitDistance <= SnapFloorMaxDrop ? SnapFloorHit.NeedsFooting : SnapFloorHit.TooDeep;
    }

    /// <summary>The streamed view has finished arriving and meshing: no chunk for <see cref="ViewSettleQuietSeconds"/>
    /// and a backlog of at most <see cref="ViewSettleBacklog"/>.</summary>
    public static bool ViewSettled(float timeSinceLastChunk, int pendingMeshes)
        => timeSinceLastChunk >= ViewSettleQuietSeconds && pendingMeshes <= ViewSettleBacklog;

    /// <summary>#4793: in the air nobody is held. The body's place comes from the flight, and a snap of the server waits until the
    /// flight is over; from then on the freeze runs as after any other snap.</summary>
    /// <param name="airborne">The server says that the player flies over a planet.</param>
    /// <param name="spawned">The body has a place in this world.</param>
    /// <param name="settling">The freeze of a snap is running.</param>
    public static AirArrivalStep AirArrival(bool airborne, bool spawned, bool settling)
        => airborne ? new AirArrivalStep(!spawned, hold: false, leaveSnaps: true) : new AirArrivalStep(false, settling, leaveSnaps: false);

    /// <summary>The freeze's frame: whether the hint shows and whether the freeze lets go now.</summary>
    /// <param name="groundBelow">The floor under the body has counted (<see cref="FloorHit"/>).</param>
    /// <param name="viewSettled">The view has settled (<see cref="ViewSettled"/>).</param>
    /// <param name="snapOntoFloor">This freeze came from a server snap onto a floor cell (respawn, beam, landing).</param>
    /// <param name="worldReady">The world is already revealed (a snap within it).</param>
    /// <param name="awaitingConfirm">The death prompt waits for its confirmation.</param>
    /// <param name="settleTimer">How long the freeze has held so far (<see cref="Advance"/>, this frame included).</param>
    public static SettleGateStep Decide(bool groundBelow, bool viewSettled, bool snapOntoFloor, bool worldReady,
        bool awaitingConfirm, float settleTimer)
    {
        bool quickSnap = snapOntoFloor && worldReady && settleTimer > SnapQuietCapSeconds;
        bool hint = !awaitingConfirm && settleTimer > SettlingHintAfterSeconds;
        bool release = !awaitingConfirm && ((groundBelow && (viewSettled || quickSnap)) || settleTimer > SettleGraceSeconds);
        return new SettleGateStep(hint, release);
    }
}
