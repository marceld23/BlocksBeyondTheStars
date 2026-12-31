// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="LandingSpotSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019); implemented
/// explicitly by <c>GameServer</c> in <c>GameServerLandingSpots.cs</c>. Everything is about the active world.</summary>
internal interface ILandingSpotHost : IServerHost
{
    /// <summary>A reader of the real blocks for one question; with <paramref name="load"/> it brings in what is missing.</summary>
    ILandingGroundReader ReadGround(LandingCell[] kinds, bool load);

    /// <summary>The size of the ship this player flies, built from its design and the player's edits.</summary>
    LandingShip MeasureShip(PlayerSession session);

    /// <summary>The generated ground of a column, islands included; null over a sea. A guess: nothing built or grown is in it.</summary>
    int? GuessGround(int x, int z);

    StructureFootprints Footprints { get; }

    /// <summary>Whether a box comes closer than <paramref name="margin"/> to a city.</summary>
    bool NearCity(LandingBox box, int margin);

    /// <summary>The landing pads of every kind.</summary>
    IEnumerable<PadPlace> Pads { get; }

    /// <summary>Why this pilot cannot have a pad. It asks the save.</summary>
    PadRefusal AgainstPad(PlayerSession session, PadPlace pad);

    /// <summary>Reserves a pad for a pilot and tells the way there; null when it cannot be had.</summary>
    LandingGuide? GuideTo(PlayerSession session, PadPlace pad);

    /// <summary>The refusal text of a cell somebody else's base or a protected building holds, or null.</summary>
    string? ProtectedCell(PlayerSession session, Vector3i cell);

    /// <summary>Whether a block in the box was built by somebody who is neither the player nor an ally of theirs.</summary>
    bool BuiltByOthers(PlayerSession session, LandingBox box);

    /// <summary>Whether somebody else, or somebody else's vehicle, is in the box.</summary>
    bool SomebodyIn(PlayerSession session, LandingBox box);

    /// <summary>Reserves the nearest free landing pad for a pilot who found no spot; null when all are taken.</summary>
    LandingGuide? GuideToPad(PlayerSession session, LandingShip ship);

    /// <summary>Shows everybody on this world which landing pads are free.</summary>
    void BroadcastLandingPads();

    /// <summary>Puts the pilot's ship down on a spot of this world.</summary>
    void LandOnSpot(PlayerSession session, FreeLandingSpot spot);
}

/// <summary>A box of cells, corners included. X and Z may lie beyond the seams of the map.</summary>
internal readonly record struct LandingBox(int MinX, int MinY, int MinZ, int MaxX, int MaxY, int MaxZ)
{
    public LandingBox Grown(int by) => new(MinX - by, MinY - by, MinZ - by, MaxX + by, MaxY + by, MaxZ + by);

    /// <summary>Whether fewer than <paramref name="margin"/> free columns lie between this box and another (0 = they overlap), the
    /// short way round both seams.</summary>
    public bool Near(int minX, int minZ, int maxX, int maxZ, int margin, int circumference)
        => NearOnAxis(MinX, MaxX, minX, maxX, margin, circumference)
            && NearOnAxis(MinZ, MaxZ, minZ, maxZ, margin, WorldConstants.LatitudePeriodFor(circumference));

    /// <summary>One axis, in half cells: the distance of the two middles against the two halves.</summary>
    private static bool NearOnAxis(int minA, int maxA, int minB, int maxB, int margin, int period)
    {
        int apart = WorldConstants.WrapDeltaX((minA + maxA) - (minB + maxB), 2 * period);
        return Math.Abs(apart) <= (maxA - minA) + (maxB - minB) + (2 * margin);
    }
}

/// <summary>A running search for the next good spot around a wish, spread over several ticks.</summary>
internal sealed class LandingSearch
{
    public int CentreX { get; set; }
    public int CentreZ { get; set; }

    /// <summary>The next entry of <c>LandingSpotRules.SearchOrder</c>.</summary>
    public int Next { get; set; }

    /// <summary>The columns worth a look, by the generated ground alone; the lowest score is the best.</summary>
    public List<(int X, int Z, int Score)> Best { get; } = new();

    public double StartedAt { get; set; }

    /// <summary>What was wrong with the pad under the ship, for the pilot who is led somewhere else; empty without one.</summary>
    public string Why { get; set; } = string.Empty;
}

/// <summary>
/// Landing anywhere (#4795): judges a spot under a ship, shows the pilot the best one near by and finds the next good one when
/// they ask to land. The judging is in <c>LandingSpotSystem.Checks.cs</c>.
/// </summary>
internal sealed partial class LandingSpotSystem
{
    /// <summary>So many entries of the search order are ranked per tick.</summary>
    private const int RankedPerTick = 150;

    /// <summary>So many spots a search judges per tick, and how long (ms) it may rank and load their ground before it goes on next tick.
    /// One step of each is done whatever it takes.</summary>
    private const int ChecksPerTick = 3;
    private const double SearchBudgetMs = 6.0;

    /// <summary>A search that found nothing for this long leads to a landing pad.</summary>
    private const double SearchSeconds = 10;

    /// <summary>What a cell of height difference costs in the ranking, in blocks of distance.</summary>
    private const int StepPenalty = 4;

    /// <summary>The most spots the ring, "land here" and a ship that has to be placed now judge around one column.</summary>
    private const int RingChecks = 4;
    private const int NearChecks = 24;

    /// <summary>The search at once reads new ground up to this many chunks (<see cref="BestNear(PlayerSession, LandingShip, int, int, int, string?, int)"/>).</summary>
    private const int AtOnceChunks = 16;

    /// <summary>A ship is measured again after this long; in the air nobody builds on it.</summary>
    private const double ShipMeasureSeconds = 30;

    /// <summary>The ring asks the save about other people's blocks at a spot it shows already only this often.</summary>
    private const double BuiltAskSeconds = 2;

    private readonly ILandingSpotHost _host;
    private readonly GameContent _content;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;

    /// <summary>What the system remembers of a player, gone with their session.</summary>
    private readonly ConditionalWeakTable<PlayerSession, Pilot> _pilots = new();

    private LandingCell[]? _cellKinds;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal LandingSpotSystem(ILandingSpotHost host, GameContent content, IWorldRepository repo, IGameLogger log)
    {
        _host = host;
        _content = content;
        _repo = repo;
        _log = log;
    }

    private sealed class Pilot
    {
        public LandingShip? Ship { get; set; }
        public string ShipId { get; set; } = string.Empty;
        public double ShipMeasuredAt { get; set; }

        /// <summary>The column of the last "land here": the client repeats it to keep what it was answered.</summary>
        public (int X, int Z)? Wish { get; set; }

        /// <summary>The last spot the save was asked about, and what it said.</summary>
        public (string Body, int X, int DeckY, int Z) BuiltAt { get; set; }
        public double BuiltAskedAt { get; set; } = double.MinValue;
        public bool Built { get; set; }

        /// <summary>What the server said about the pads the ring looked at, and when.</summary>
        public Dictionary<(string Body, PadPlace Pad), (PadRefusal Against, double At)> Pads { get; } = new();

        /// <summary>A text that waits until the join is over: before that the client shows nothing.</summary>
        public string Waiting { get; set; } = string.Empty;
    }

    /// <summary>What the blocks are to a landing ship, by numeric id.</summary>
    internal LandingCell[] CellKinds => _cellKinds ??= LandingCells.KindsOf(_content);

    /// <summary>What each parked ship's gear was worked out from.</summary>
    internal LandingGearBook GearBook { get; } = new();

    /// <summary>Tells the owner that their parked ship stands somewhere else now.</summary>
    internal void TellAboutTheMove(PlayerSession session, string text)
    {
        MemoryOf(session).Waiting = text;
        if (!session.InJoinPlacement)
        {
            TellWhatWaits(session);
        }
    }

    internal void TellWhatWaits(PlayerSession session)
    {
        if (_pilots.TryGetValue(session, out var memory) && memory.Waiting.Length > 0)
        {
            _host.Send(session, new ServerMessage { Text = memory.Waiting });
            memory.Waiting = string.Empty;
        }
    }

    // ---------------- The ring ----------------

    /// <summary>The landing ring of a low, slow pilot.</summary>
    public void TickRing(PlayerSession session)
    {
        var flight = session.Flight;
        double now = _host.Uptime;
        if (flight.HeldSpot is not null && now >= flight.HeldSpotUntil)
        {
            LetGo(flight);
        }

        if (now < flight.RingAt)
        {
            return;
        }

        flight.RingAt = now + (1.0 / AtmosphereFlightRules.RingHz);
        var ground = _host.ReadGround(CellKinds, load: false);
        var shown = !RingIsOn(session, ground) ? new LandingSpotState()
            : _host.World.Planet.IsGasWorld ? StateOf(ColumnOf(session.State.Position), new LandingVerdict(LandingRefusal.DecksOnly, 0, 0))
            : RingFor(session, ground);
        if (shown is not null && !Same(shown, flight.RingSent ?? new LandingSpotState()))
        {
            flight.RingSent = shown;
            _host.Send(session, shown);
        }
    }

    private bool RingIsOn(PlayerSession session, ILandingGroundReader ground)
    {
        if (session.Flight.Speed >= AtmosphereFlightRules.RingSpeed)
        {
            return false;
        }

        var (x, z) = ColumnOf(session.State.Position);
        int top = ground.TopY(x, z);
        ground.Forget();
        int under = top != int.MinValue ? top : _host.GuessGround(x, z) ?? _host.World.Generator.SeaLevel(_host.World.Planet);
        return session.State.Position.Y - under < AtmosphereFlightRules.RingHeight;
    }

    /// <summary>The free pad under the ship, or beside it when that one is taken; else the spot under the ship when it is good; else the
    /// one shown last, as long as it is near and good — so the ring does not jump about; else the best one around; else a pad farther
    /// aside; else why the ship cannot stand under itself. Null while the ground is not there yet.</summary>
    private LandingSpotState? RingFor(PlayerSession session, ILandingGroundReader ground)
    {
        var ship = ShipOf(session);
        var (x, z) = ColumnOf(session.State.Position);
        var pads = PadsNear(ship, x, z, out bool over);
        var against = PadRefusal.None;
        if (over && FirstFree(session, ground, pads, forRing: true, out against) is { } under)
        {
            return StateOf(under);
        }

        var here = Judge(session, ground, ship, x, z, null, forRing: true);
        if (ground.Missed)
        {
            return null;
        }

        if (here.Ok)
        {
            return StateOf((x, z), here);
        }

        if (session.Flight.RingSent is { Grade: LandingGrades.Good or LandingGrades.Legs } last && Distance(x, z, last.X, last.Z) <= LandingSpotRules.NearRadius)
        {
            var again = Judge(session, ground, ship, last.X, last.Z, null, forRing: true);
            if (again.Ok && !ground.Missed)
            {
                return StateOf((last.X, last.Z), again);
            }
        }

        if (BestAround(session, ground, ship, x, z, RingChecks, forRing: true) is var (bx, bz, verdict))
        {
            return StateOf((bx, bz), verdict);
        }

        return over ? StateOf((x, z), here with { Refusal = against.Refusal })
            : FirstFree(session, ground, pads, forRing: true, out _) is { } aside ? StateOf(aside)
            : StateOf((x, z), here);
    }

    private static LandingSpotState StateOf((int X, int Z) at, LandingVerdict verdict)
        => new() { X = at.X, Z = at.Z, DeckY = verdict.DeckY, Grade = verdict.Grade, Reason = (byte)verdict.Refusal };

    private static bool Same(LandingSpotState a, LandingSpotState b)
        => a.Grade == b.Grade && (a.Grade == LandingGrades.Hidden
            || (a.X == b.X && a.Z == b.Z && a.DeckY == b.DeckY && a.Reason == b.Reason));

    // ---------------- "Land here" ----------------

    /// <summary>The pilot wants to land: first the spot is held, at the second step the ship is put down.</summary>
    public void LandHere(PlayerSession session, LandHereIntent intent)
    {
        if (!session.Flight.Airborne || float.IsNaN(intent.X + intent.Z) || float.IsInfinity(intent.X + intent.Z))
        {
            return;
        }

        var wish = ColumnOf(new Vector3f(intent.X, 0f, intent.Z));
        if (intent.TouchDown)
        {
            TouchDown(session, wish);
        }
        else if (!KeepsWhatItHas(session, wish))
        {
            Ask(session, wish, string.Empty);
        }
    }

    /// <summary>The client repeats its wish to stay the holder of what it was answered. True when that still stands.</summary>
    private bool KeepsWhatItHas(PlayerSession session, (int X, int Z) wish)
    {
        var flight = session.Flight;
        double now = _host.Uptime;
        bool sameWish = MemoryOf(session).Wish == wish;
        if (flight.Search is not null)
        {
            return sameWish; // the answer is on its way
        }

        if (HeldHere(flight, now) is { } held && (sameWish || (held.X == wish.X && held.Z == wish.Z)))
        {
            var ground = _host.ReadGround(CellKinds, load: false);
            var verdict = Judge(session, ground, ShipOf(session), held.X, held.Z, null);
            if (verdict.Ok || ground.Missed)
            {
                Hold(session, held.X, held.Z, ground.Missed ? held.DeckY : verdict.DeckY, string.Empty);
                return true;
            }
        }
        else if (sameWish && now < flight.ReservedUntil && ReservedPad(flight) is { } pad)
        {
            return LeadTo(session, pad, string.Empty);
        }

        return false;
    }

    /// <summary>Looks for a place for this wish: the pad there, open ground there or close by, a pad farther aside, or — over the next
    /// ticks — open ground farther off. Whatever comes of it, the client gets one answer. <paramref name="why"/> goes with a place close
    /// by.</summary>
    private void Ask(PlayerSession session, (int X, int Z) wish, string why)
    {
        LetGo(session.Flight);
        session.Flight.Search = null;
        MemoryOf(session).Wish = wish;
        var (x, z) = ColumnOf(session.State.Position);
        if (Distance(x, z, wish.X, wish.Z) > LandingSpotRules.MaxShipDistance)
        {
            _host.Send(session, new LandingGuide { Kind = LandingGuideKinds.None, Reason = TextOf(LandingRefusal.NoSpot) });
            return;
        }

        if (_host.World.Planet.IsGasWorld)
        {
            LeadToPad(session);
            return;
        }

        var ground = _host.ReadGround(CellKinds, load: false);
        var ship = ShipOf(session);
        var pads = PadsNear(ship, wish.X, wish.Z, out bool over);
        var against = PadRefusal.None;
        PadPlace? free = over ? FirstFree(session, ground, pads, forRing: false, out against) : null;
        why = why.Length == 0 ? against.Text : why; // the pad they meant cannot be had: that goes with every other place
        if (free is { } under && LeadTo(session, under, why))
        {
            return;
        }

        ground.Forget();
        var there = Judge(session, ground, ship, wish.X, wish.Z, null);
        if (there.Ok && !ground.Missed)
        {
            Hold(session, wish.X, wish.Z, there.DeckY, why);
        }
        else if (!ground.Missed && BestAround(session, ground, ship, wish.X, wish.Z, NearChecks, forRing: false) is var (bx, bz, near))
        {
            Hold(session, bx, bz, near.DeckY, why);
        }
        else if (over || FirstFree(session, ground, pads, forRing: false, out _) is not { } aside || !LeadTo(session, aside, why))
        {
            session.Flight.Search = new LandingSearch { CentreX = wish.X, CentreZ = wish.Z, StartedAt = _host.Uptime, Why = against.Text };
        }
    }

    /// <summary>The ship hangs over its spot and is put down — or, when that spot is lost meanwhile, gets the next one.</summary>
    private void TouchDown(PlayerSession session, (int X, int Z) wish)
    {
        var flight = session.Flight;
        var held = HeldHere(flight, _host.Uptime);
        var at = held is { } h ? (h.X, h.Z) : wish;
        if (_host.World.Planet.IsGasWorld)
        {
            LeadToPad(session);
            return;
        }

        var (x, z) = ColumnOf(session.State.Position);
        if (Distance(x, z, at.X, at.Z) > AtmosphereFlightRules.SpotTouchdownRange)
        {
            LeadThereAgain(held?.DeckY); // before the ground is read: that may load it, and only the pilot's own surroundings may be
            return;
        }

        var ground = _host.ReadGround(CellKinds, load: true);
        var verdict = Judge(session, ground, ShipOf(session), at.X, at.Z, null);
        if (!verdict.Ok)
        {
            Ask(session, at, TextOf(verdict.Refusal));
            return;
        }

        if (session.State.Position.Y - (verdict.DeckY + 1) > AtmosphereFlightRules.TouchdownHeight)
        {
            LeadThereAgain(held is null ? null : verdict.DeckY);
            return;
        }

        flight.ClearLanding();
        MemoryOf(session).Wish = null;
        _host.LandOnSpot(session, new FreeLandingSpot(_host.World.LocationId, at.X, verdict.DeckY, at.Z));

        // Not there yet: the way once more, to the held spot of this deck height or to one that is looked for now.
        void LeadThereAgain(int? heldDeckY)
        {
            if (heldDeckY is { } deckY)
            {
                Hold(session, at.X, at.Z, deckY, string.Empty);
            }
            else
            {
                Ask(session, at, string.Empty);
            }
        }
    }

    /// <summary>Keeps a spot for the pilot and leads the ship there.</summary>
    private void Hold(PlayerSession session, int x, int z, int deckY, string reason)
    {
        var flight = session.Flight;
        LetGo(flight);
        flight.Search = null;
        flight.HeldSpot = new FreeLandingSpot(_host.World.LocationId, x, deckY, z);
        flight.HeldSpotUntil = _host.Uptime + AtmosphereFlightRules.ReservationSeconds;
        flight.StreamTarget = new Vector3i(x, deckY, z);
        var ship = ShipOf(session);
        _host.Send(session, new LandingGuide
        {
            Kind = LandingGuideKinds.Spot,
            X = x - (ship.Width / 2) + (ship.Width / 2f),
            Y = deckY + 1,
            Z = z - (ship.Length / 2) + (ship.Length / 2f),
            Reason = reason,
        });
    }

    private void LeadToPad(PlayerSession session)
    {
        session.Flight.Search = null;
        var guide = _host.GuideToPad(session, ShipOf(session));
        if (guide is not null)
        {
            guide.Reason = "@srv.flight.guide_pad";
        }

        _host.Send(session, guide ?? new LandingGuide { Kind = LandingGuideKinds.None, Reason = "@srv.land.full" });
    }

    /// <summary>Gives a held spot or a reserved pad back; the ring and a running search stay. The others see at once that the pad is
    /// free (#4797).</summary>
    private void LetGo(PlayerSessionFlight flight)
    {
        bool reserved = flight.ReservedPadIndex >= 0 || flight.ReservedBasePad is not null;
        flight.HeldSpot = null;
        flight.HeldSpotUntil = 0;
        flight.ReservedPadIndex = -1;
        flight.ReservedBasePad = null;
        flight.ReservedUntil = 0;
        flight.StreamTarget = null;
        if (reserved)
        {
            _host.BroadcastLandingPads();
        }
    }

    // ---------------- The search ----------------

    /// <summary>Test seam: what a tick may spend on a search; 0 = one step per tick.</summary>
    internal double? SearchBudgetMsForTest { get; set; }

    /// <summary>The next slice of a running search.</summary>
    public void TickSearch(PlayerSession session)
    {
        if (session.Flight.Search is not { } search)
        {
            return;
        }

        if (_host.Uptime - search.StartedAt >= SearchSeconds)
        {
            LeadToPad(session);
            return;
        }

        long started = Stopwatch.GetTimestamp();
        var ship = ShipOf(session);
        search.Next = Rank(ship, search.CentreX, search.CentreZ, search.Next, search.Next + RankedPerTick, search.Best, Spent);
        var ground = _host.ReadGround(CellKinds, load: false);
        for (int looked = 0, judged = 0; judged < ChecksPerTick && (looked == 0 || !Spent()) && NextOf(search) is { } index; looked++)
        {
            var (x, z, _) = search.Best[index];
            if (AroundIt(session, BoxAt(ship, x, z, 0), null) == LandingRefusal.None)
            {
                while (LoadOne(ground, ship, x, z))
                {
                    if (Spent())
                    {
                        return; // the ground of this one goes on loading in the next tick
                    }
                }

                judged++;
                ground.Forget();
                var verdict = Judge(session, ground, ship, x, z, null);
                if (verdict.Ok && !ground.Missed)
                {
                    bool near = Distance(search.CentreX, search.CentreZ, x, z) <= LandingSpotRules.NearRadius;
                    Hold(session, x, z, verdict.DeckY, search.Why.Length > 0 ? search.Why : near ? string.Empty : "@srv.flight.guide_spot");
                    return;
                }
            }

            search.Best.RemoveAt(index);
        }

        if (search.Best.Count == 0 && search.Next >= LandingSpotRules.SearchOrder.Count)
        {
            LeadToPad(session);
        }

        bool Spent() => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency >= (SearchBudgetMsForTest ?? SearchBudgetMs);
    }

    /// <summary>The best candidate, once nothing better can come any more: what is not ranked yet is at least as far away as the next
    /// entry of the order.</summary>
    private static int? NextOf(LandingSearch search)
    {
        int best = -1;
        for (int i = 0; i < search.Best.Count; i++)
        {
            if (best < 0 || search.Best[i].Score < search.Best[best].Score)
            {
                best = i;
            }
        }

        return best >= 0 && (search.Next >= LandingSpotRules.SearchOrder.Count || search.Best[best].Score <= Length(LandingSpotRules.SearchOrder[search.Next]))
            ? best
            : null;
    }

    /// <summary>Adds the entries of the search order from <paramref name="from"/> on whose generated ground is worth a look; returns
    /// where to go on. The wish itself always is: somebody may have built a place there. Once <paramref name="spent"/> says so it stops,
    /// but not before the first entry.</summary>
    private int Rank(LandingShip ship, int cx, int cz, int from, int to, List<(int X, int Z, int Score)> into, Func<bool>? spent = null)
    {
        var order = LandingSpotRules.SearchOrder;
        int end = Math.Min(to, order.Count);
        for (int i = from; i < end; i++)
        {
            var (x, z) = Canonical(cx + order[i].Dx, cz + order[i].Dz);
            if (GuessedStep(ship, x, z) is { } step)
            {
                into.Add((x, z, Length(order[i]) + (step * StepPenalty)));
            }
            else if (i == 0)
            {
                into.Add((x, z, 0));
            }

            if (spent is not null && spent())
            {
                return i + 1;
            }
        }

        return end;
    }

    /// <summary>The height difference of the generated ground under the corners and the middle of a ship, null when no ship could stand
    /// there.</summary>
    private int? GuessedStep(LandingShip ship, int cx, int cz)
    {
        int min = int.MaxValue, max = int.MinValue;
        foreach (var (x, z) in Corners(ship, cx, cz))
        {
            if (_host.GuessGround(x, z) is not { } y)
            {
                return null;
            }

            min = Math.Min(min, y);
            max = Math.Max(max, y);
            if (max - min > LandingSpotRules.MaxStep)
            {
                return null;
            }
        }

        return max - min;
    }

    /// <summary>The nearest good spot around a column, searched at once; null when there is none.</summary>
    public FreeLandingSpot? BestNear(PlayerSession session, int cx, int cz, int radius, string? exceptShipKey)
        => BestNear(session, ShipOf(session), cx, cz, radius, exceptShipKey);

    /// <summary>The same for a ship that was just built. It loads the ground it needs, so it is only for a ship that has to be placed
    /// now — and in the browser the picture stands still meanwhile. So it reads new ground only until it has read
    /// <paramref name="maxChunks"/> chunks; after that it judges what lies on the ground it knows, and then gives up.</summary>
    internal FreeLandingSpot? BestNear(PlayerSession session, LandingShip ship, int cx, int cz, int radius, string? exceptShipKey,
        int maxChunks = AtOnceChunks)
    {
        if (_host.World.Planet.IsGasWorld)
        {
            return null;
        }

        var order = LandingSpotRules.SearchOrder;
        int near = 0;
        while (near < order.Count && Length(order[near]) <= Math.Min(radius, LandingSpotRules.NearRadius))
        {
            near++;
        }

        int far = near;
        while (far < order.Count && Length(order[far]) <= radius)
        {
            far++;
        }

        var ground = _host.ReadGround(CellKinds, load: true);
        return First(0, near) ?? (ground.ChunksRead < maxChunks ? First(near, far) : null);

        FreeLandingSpot? First(int from, int to)
        {
            var ranked = new List<(int X, int Z, int Score)>();
            Rank(ship, cx, cz, from, to, ranked);
            ranked.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
            int judged = 0;
            foreach (var (x, z, _) in ranked)
            {
                var box = BoxAt(ship, x, z, 0);
                if ((ground.ChunksRead >= maxChunks && !ground.HasRead(box.MinX, box.MinZ, box.MaxX, box.MaxZ))
                    || AroundIt(session, box, exceptShipKey) != LandingRefusal.None)
                {
                    continue;
                }

                if (Judge(session, ground, ship, x, z, exceptShipKey) is { Ok: true } verdict)
                {
                    return new FreeLandingSpot(_host.World.LocationId, x, verdict.DeckY, z);
                }

                if (++judged >= NearChecks)
                {
                    break;
                }
            }

            return null;
        }
    }
}
