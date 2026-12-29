// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Which line a train runs on after the lines were built anew (#4754, #4755). A line's number and the end it is walked from
/// belong to one build of the lines: a world load counts from 1 again, and a pylon more or less at a line's first end gives it
/// another number. So a train is tied to its <b>pylons</b>, never to the number:
/// <list type="bullet">
/// <item><b>In play</b> (<see cref="FitOnNewLines"/>) the train stays between the same two pylons, at the same place in the
/// world, on whichever line now holds the pylons it stands on.</item>
/// <item><b>After a load</b> (<see cref="FitFromRecord"/>) the record names the first two pylons of the train's line; the
/// train's arc counts from the first one toward the second, so a line walked from its other end changes nothing.</item>
/// <item><b>Without a line</b> a player's train is parked (<see cref="ParkTrain"/>): <c>LineId</c> 0, its pylons kept, on no
/// client's list. It goes back onto the line when those pylons carry one again, and into its owner's pack as soon as they are
/// in this world (<see cref="HandOverParkedTrains"/>). It is never thrown away.</item>
/// <item><b>Public trains</b> are bound the same way; one that found no generated line of its own, or shares it with another,
/// goes after the last rebuild (<see cref="DropSurplusPublicTrains"/>).</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    internal sealed partial class ServerTrain
    {
        /// <summary>#4754: the first two pylons of the line <see cref="Arc"/> counts on, from the save record or from the
        /// moment the train was parked. Null while the train runs on a line of this build, and for an old record.</summary>
        public (Vector3i First, Vector3i Second)? LinePylons;

        /// <summary>#4754: read from the save and not yet put on a line.</summary>
        public bool FromSave;

        /// <summary>#4755: the pylons it stood on still carry a line, but one too short for a wagon (the owner is told that
        /// instead of "its line is gone").</summary>
        public bool LineTooShort;
    }

    /// <summary>A place for a train on a line of this build: the cab's arc, and whether the line is walked the other way
    /// round now. No line = none carries the train.</summary>
    private readonly record struct RailFit(RailLine? Line, float Arc, bool Reversed);

    /// <summary>An old record's arc may lie this far past the end of the line its number names (rounding in the record).</summary>
    private const float OldRecordArcSlack = 0.5f;

    // ---------------- After a rebuild ----------------

    /// <summary>The last step of <see cref="RebuildRailLines"/>: every train finds its line among the new ones, and only when
    /// all of them have, the ones without a line are parked (a save in between must never see half of it).</summary>
    private void MatchTrainsToLines(List<RailLine> old)
    {
        var stranded = new List<(ServerTrain Train, RailLine? RanOn)>();
        foreach (var t in Rails.Trains.ToList())
        {
            var ranOn = t.FromSave || t.LineId == 0 ? null : old.FirstOrDefault(l => l.Id == t.LineId);
            var fit = ranOn is null ? FitFromRecord(t) : FitOnNewLines(t, ranOn);
            if (fit.Line is null && ranOn is not null && RailRules.IsPublic(t.OwnerId))
            {
                fit = new RailFit(IntercityRailLineFor(ranOn), t.Arc, false); // #2125: the public train stays on a generated line
            }

            // #3445: before the train moves: a passenger its new line cannot bring to the stop it rides to steps off
            // beside the wagon as it stood on the old one.
            SettleNpcPassengersAfterRebuild(t, ranOn, fit.Line);
            if (fit.Line is null)
            {
                stranded.Add((t, ranOn));
            }
            else
            {
                PutTrainOnLine(t, fit);
            }
        }

        foreach (var (t, ranOn) in stranded)
        {
            ParkTrain(t, ranOn);
        }

        Rails.ClearWagonBoxes(); // the same clock and the same arcs may mean other places now
        FollowRenumberedLines();
    }

    private static void PutTrainOnLine(ServerTrain t, RailFit fit)
    {
        var line = fit.Line!;
        t.LineId = line.Id;
        t.Arc = line.Spline.NormalizeArc(fit.Arc);
        if (fit.Reversed)
        {
            t.Direction = -t.Direction;
            t.Facing = -t.Facing;
        }

        t.LinePylons = null;
        t.LineTooShort = false;
        ClampTrainArc(t, line);
    }

    /// <summary>No line carries the train: a player's train waits off the lines for its owner, its riders set down where it
    /// stood. A public one only loses its number here (<see cref="DropSurplusPublicTrains"/> takes it out).</summary>
    private void ParkTrain(ServerTrain t, RailLine? ranOn)
    {
        bool news = t.LineId != 0;
        if (ranOn is not null)
        {
            SetDownRiders(t, ranOn);
            t.LinePylons = (ranOn.Pylons[0], ranOn.Pylons[1]); // t.Arc still counts from the first one
        }

        t.LineId = 0;
        t.Velocity = 0f;
        if (news && !RailRules.IsPublic(t.OwnerId))
        {
            _log.Warn($"Train {t.Id} of '{t.OwnerId}' has no line on {_world.LocationId}: kept for its owner ({t.Wagons.Count} wagon(s)).");
        }
    }

    /// <summary>The riders of a train whose line went away step off beside their wagon as it stood on
    /// <paramref name="ranOn"/>.</summary>
    private void SetDownRiders(ServerTrain t, RailLine ranOn)
    {
        foreach (var (riderId, rider) in t.Riders.ToList())
        {
            if (FindSessionByPlayerId(riderId) is { } session && session.State.InTrain.Length > 0)
            {
                var spot = RailExitSpot(t, ranOn, rider);
                t.Riders.Remove(riderId); // LeaveTrain would look for the wagon on the line that is gone
                session.State.Position = spot;
                LeaveTrain(session, setDown: true);
            }
        }

        t.Riders.Clear();
    }

    // ---------------- In play: the same place on the new line ----------------

    private static bool TooShortForATrain(RailLine line) => line.Spline.TotalArc < RailRules.WagonLength;

    /// <summary>Where a train that ran on <paramref name="was"/> stands on the new lines: on the line that holds a pylon it
    /// stands on. When none of them carries a line any more, it moves up to the nearest piece of its old line that is left;
    /// only when nothing usable is left has it no line.</summary>
    private RailFit FitOnNewLines(ServerTrain t, RailLine was)
    {
        t.LineTooShort = false;
        var lines = Rails.Lines.Values;
        if (lines.FirstOrDefault(l => l.Closed == was.Closed && l.Pylons.SequenceEqual(was.Pylons)) is { } same)
        {
            return new RailFit(same, t.Arc, false); // not this train's line that changed
        }

        var (under, others) = PylonsByDistance(t, was, TrainSpan(t));
        var fit = FitOnPylons(t, was, under);
        return fit.Line is null ? FitOnPylons(t, was, others) : fit;
    }

    /// <summary>The new line that holds the first of these pylons of <paramref name="was"/> — but a line with room for the
    /// whole train before a stub of one.</summary>
    private RailFit FitOnPylons(ServerTrain t, RailLine was, List<int> pylons)
    {
        var best = default(RailFit);
        foreach (int j in pylons)
        {
            var cell = was.Pylons[j];
            if (Rails.Lines.Values.FirstOrDefault(l => l.Pylons.Contains(cell)) is not { } line)
            {
                continue;
            }

            if (TooShortForATrain(line))
            {
                t.LineTooShort = true;
                continue;
            }

            if (line.Closed || line.Spline.TotalArc >= TrainSpan(t))
            {
                return CarryOver(t, was, j, line);
            }

            best = best.Line is null ? CarryOver(t, was, j, line) : best;
        }

        return best;
    }

    /// <summary>The line's pylons (indexes), the nearest to the train's middle first: the ones it stands on, which are those
    /// under its wagons (the whole wagon bodies, a lone cab is one long too) and the next one before and behind, and the rest.
    /// A pylon right under the cab is therefore never taken for the next one: it may be the very one that was mined.</summary>
    private static (List<int> Under, List<int> Others) PylonsByDistance(ServerTrain t, RailLine line, float span)
    {
        float middle = RailRules.MiddleArc(t.Arc, t.Facing, span), half = (span + RailRules.WagonLength) * 0.5f;
        var gaps = Enumerable.Range(0, line.Pylons.Count)
            .Select(j => (Index: j, Gap: NormDelta(line.Spline.ArcAtControl(j), middle, line)))
            .OrderBy(g => Math.Abs(g.Gap)).ToList();
        float before = gaps.Where(g => g.Gap < -half).Select(g => g.Gap).DefaultIfEmpty(float.NegativeInfinity).Max();
        float behind = gaps.Where(g => g.Gap > half).Select(g => g.Gap).DefaultIfEmpty(float.PositiveInfinity).Min();
        var near = gaps.ToLookup(g => g.Gap >= before && g.Gap <= behind, g => g.Index);
        return (near[true].ToList(), near[false].ToList());
    }

    /// <summary>The cab's place on <paramref name="line"/>: the same share of the way between the two pylons it is between, or
    /// — where these two are no neighbours any more — the same distance from pylon <paramref name="j"/> of the old line.</summary>
    private static RailFit CarryOver(ServerTrain t, RailLine was, int j, RailLine line)
    {
        float arc = was.Spline.NormalizeArc(t.Arc);
        int spans = was.Closed ? was.Pylons.Count : was.Pylons.Count - 1;
        int i = Enumerable.Range(0, spans).Last(k => k == 0 || was.Spline.ArcAtControl(k) <= arc);
        int a = line.Pylons.IndexOf(was.Pylons[i]);
        int step = StepAlong(line, a, line.Pylons.IndexOf(was.Pylons[(i + 1) % was.Pylons.Count]));
        if (step != 0)
        {
            float from = was.Spline.ArcAtControl(i), length = was.Spline.ArcAtControl(i + 1) - from;
            float share = length > 0f ? Math.Clamp((arc - from) / length, 0f, 1f) : 0f;
            return new RailFit(line, line.Spline.ArcAtControl(a) + (step * share * SpanLength(line, a, step)), step < 0);
        }

        int at = line.Pylons.IndexOf(was.Pylons[j]);
        int way = WayPast(was, j, line, at);
        return new RailFit(line, line.Spline.ArcAtControl(at) + (way * NormDelta(arc, was.Spline.ArcAtControl(j), was)), way < 0);
    }

    /// <summary>+1 when pylon <paramref name="b"/> is the next one after <paramref name="a"/> on the line, −1 when it is the
    /// one before, 0 when the two are no neighbours (or one is not on it).</summary>
    private static int StepAlong(RailLine line, int a, int b)
    {
        int n = line.Pylons.Count;
        if (a < 0 || b < 0)
        {
            return 0;
        }

        return b == a + 1 || (line.Closed && b == (a + 1) % n) ? 1
            : a == b + 1 || (line.Closed && a == (b + 1) % n) ? -1
            : 0;
    }

    /// <summary>The length of the span from pylon <paramref name="a"/> to its neighbour in <paramref name="step"/>'s way (a
    /// loop's last span ends at its full round).</summary>
    private static float SpanLength(RailLine line, int a, int step)
    {
        int first = step > 0 ? a : a == 0 ? line.Pylons.Count - 1 : a - 1;
        return line.Spline.ArcAtControl(first + 1) - line.Spline.ArcAtControl(first);
    }

    /// <summary>Whether the new line runs past pylon <paramref name="j"/> the same way as the old one (+1) or the other way
    /// (−1): told by a neighbour that is still one, else by the heading there.</summary>
    private static int WayPast(RailLine was, int j, RailLine line, int at)
    {
        int n = was.Pylons.Count;
        foreach (int side in new[] { 1, -1 })
        {
            int k = j + side;
            if (!was.Closed && (k < 0 || k >= n))
            {
                continue;
            }

            int step = StepAlong(line, at, line.Pylons.IndexOf(was.Pylons[(k + n) % n]));
            if (step != 0)
            {
                return step * side;
            }
        }

        float turn = line.Spline.YawAt(line.Spline.ArcAtControl(at)) - was.Spline.YawAt(was.Spline.ArcAtControl(j));
        return Math.Cos(turn) >= 0.0 ? 1 : -1;
    }

    // ---------------- After a load, and for a parked train ----------------

    /// <summary>Where a train without a line of this build belongs: on the line that holds the two pylons its record names. An
    /// old record names none: a public train then keeps its number for the check after the last rebuild, a player's train
    /// takes <see cref="LineForOldRecord"/> — once, on the load. A parked train (number 0, in the save too) never guesses: a
    /// line that is there now may be somebody else's.</summary>
    private RailFit FitFromRecord(ServerTrain t)
    {
        bool load = t.FromSave;
        t.FromSave = false;
        t.LineTooShort = false;
        if (t.LinePylons is { } key)
        {
            foreach (var line in Rails.Lines.Values)
            {
                int a = line.Pylons.IndexOf(key.First), b = line.Pylons.IndexOf(key.Second);
                if (a < 0 || b < 0)
                {
                    continue;
                }

                if (TooShortForATrain(line))
                {
                    t.LineTooShort = true;
                    return default;
                }

                int n = line.Pylons.Count;
                bool ahead = line.Closed ? (b - a + n) % n <= n / 2 : b > a;
                return new RailFit(line, line.Spline.ArcAtControl(a) + (ahead ? t.Arc : -t.Arc), !ahead);
            }

            return default;
        }

        if (!load || t.LineId == 0)
        {
            return default;
        }

        return new RailFit(RailRules.IsPublic(t.OwnerId) ? LineOf(t) : LineForOldRecord(t), t.Arc, false);
    }

    /// <summary>The line of a player's train whose record names no pylons (a save from before #4754): its number when that line
    /// can be the one, which a line shorter than the train's arc cannot; else the longest line. The longest may be shorter than
    /// the arc too (the old fault let trains wake up on a longer line and run on there): the train then stands at its end. A
    /// generated line never is the one.</summary>
    private RailLine? LineForOldRecord(ServerTrain t)
    {
        var generated = IntercityRailLines().ToList();
        var retired = new HashSet<Vector3i>(Intercity.Retired.SelectMany(p => p.Pylons));
        bool Usable(RailLine l) => !TooShortForATrain(l) && !generated.Contains(l) && !l.Pylons.Any(retired.Contains);

        return LineOf(t) is { } byNumber && Usable(byNumber) && byNumber.Spline.TotalArc >= t.Arc - OldRecordArcSlack
            ? byNumber
            : Rails.Lines.Values.Where(Usable).OrderByDescending(l => l.Spline.TotalArc).FirstOrDefault();
    }

    // ---------------- Parked trains ----------------

    /// <summary>A parked train goes into its owner's pack once they are in this world: joined and placed (the join itself runs
    /// before the pack can be told about it), on the ground and not merely watching. Called after every change of the lines
    /// and every tick, so it does not matter how they came here.</summary>
    private void HandOverParkedTrains()
    {
        if (!Rails.Trains.Exists(IsParkedTrain))
        {
            return;
        }

        foreach (var t in Rails.Trains.Where(IsParkedTrain).ToList())
        {
            if (FindSessionByPlayerId(t.OwnerId) is { } owner && owner.CurrentLocationId == _world.LocationId
                && !owner.InJoinPlacement && !owner.Watching && !OffGround(t.OwnerId))
            {
                ReturnTrain(t, t.LineTooShort ? "@srv.rail.line_short" : "@srv.rail.line_gone", owner);
            }
        }
    }

    /// <summary>A player's train without a line, kept for its owner.</summary>
    private static bool IsParkedTrain(ServerTrain t) => t.LineId == 0 && !RailRules.IsPublic(t.OwnerId);

    // ---------------- Public trains ----------------

    /// <summary>After the last rebuild: one public train per generated line. Any other (its line is gone, it woke up on a
    /// player's line, or a save holds two for one line) goes; the Guardian line has a train of its own. Returns whether one
    /// went.</summary>
    private bool DropSurplusPublicTrains()
    {
        var guardian = GuardianRailLineHere();
        var free = new HashSet<int>(IntercityRailLines().Where(l => !ReferenceEquals(l, guardian)).Select(l => l.Id));
        bool dropped = false;
        foreach (var t in Rails.Trains.ToList())
        {
            if (RailRules.IsPublic(t.OwnerId) && !IsGuardianTrain(t) && !free.Remove(t.LineId))
            {
                Rails.Trains.Remove(t);
                dropped = true;
            }
        }

        return dropped;
    }

    // ---------------- The villagers' trips ----------------

    /// <summary>A trip and a train guest's way home are two stops of one line: when that line has another number now, they
    /// follow it.</summary>
    private void FollowRenumberedLines()
    {
        foreach (var trip in Rails.Trips)
        {
            trip.LineId = LineWithStops(trip.LineId, trip.HomeStop, trip.AwayStop);
        }

        foreach (var guest in _baseGuests)
        {
            if (guest.ByTrain)
            {
                guest.TrainLineId = LineWithStops(guest.TrainLineId, guest.TrainStop, guest.HomeStop);
            }
        }
    }

    /// <summary>The number of the line that has both stops (<paramref name="id"/> itself when it does, or when none has).</summary>
    private int LineWithStops(int id, Vector3i a, Vector3i b)
        => StopOnLine(id, a) && StopOnLine(id, b)
            ? id
            : Rails.Lines.Values.FirstOrDefault(l => StopOnLine(l.Id, a) && StopOnLine(l.Id, b))?.Id ?? id;

    // ---------------- The save record ----------------

    /// <summary>The appended field of a train's save record: the first two pylons of the line its arc counts on, as
    /// <c>x;y;z;x;y;z</c>. Empty for a train that has none.</summary>
    private string TrainPylonField(ServerTrain t)
    {
        var key = LineOf(t) is { } line ? (line.Pylons[0], line.Pylons[1]) : t.LinePylons;
        return key is { } k
            ? string.Join(";", new[] { k.Item1.X, k.Item1.Y, k.Item1.Z, k.Item2.X, k.Item2.Y, k.Item2.Z }
                .Select(v => v.ToString(CultureInfo.InvariantCulture)))
            : string.Empty;
    }

    /// <summary>Reads <see cref="TrainPylonField"/> back; null for an old record or a broken field.</summary>
    private static (Vector3i First, Vector3i Second)? ParseTrainPylons(string field)
    {
        var n = new List<int>();
        foreach (string s in field.Split(';'))
        {
            if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            {
                return null;
            }

            n.Add(v);
        }

        return n.Count == 6 ? (new Vector3i(n[0], n[1], n[2]), new Vector3i(n[3], n[4], n[5])) : null;
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4754): the players' trains of the active world that wait without a line.</summary>
    public IReadOnlyList<(string Id, string OwnerId, IReadOnlyList<string> Wagons)> ParkedTrainsForTest()
        => Rails.Trains.Where(IsParkedTrain).Select(t => (t.Id, t.OwnerId, (IReadOnlyList<string>)t.Wagons)).ToList();

    /// <summary>Test seam (#4754): takes every generated line out as the load of a re-planned world does: the lines are
    /// retired and the rail state is loaded again from its record.</summary>
    internal void RetireGeneratedRailLinesForTest()
    {
        SaveRails();
        Intercity.Retired.AddRange(Intercity.Lines.Select(l => l.Plan));
        Intercity.Lines.Clear();
        LoadRails();
    }
}
