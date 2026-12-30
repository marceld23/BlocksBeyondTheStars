// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Where the Sounders' Song sends its players (#4841). The steps that want something found (rune stones, discs, a sound chamber,
/// the Echoes, rune gates) mark the nearest place of the player's world that still counts for THAT step and THAT player: no
/// fossil without runes, no opened chamber, no shrine or cache that has nothing left, no stones an Echo was heard at, no gate
/// that is whole again. Such a marker is not spent with its first place: after every partial success, and on every world the
/// player comes to while the step is open, the search runs again. The steps' <c>reveal</c> in <c>story.json</c> stays what a
/// reader of the pack sees; this code only answers it more exactly.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Added to the Echoes' own spacing when a marker is chosen, so the stones around the marked middle count too.</summary>
    private const float EchoMarkerMargin = 12f;

    /// <summary>The step that sends the player to a sound chamber.</summary>
    private const string SoundersChamberStep = "s4.4";

    /// <summary>The step that asks for two more discs.</summary>
    private const string SoundersMoreDiscsStep = "s3.4";

    /// <summary>The steps whose place this file chooses.</summary>
    private static readonly HashSet<string> SoundersPlaceSteps = new(StringComparer.Ordinal)
    {
        "s1.2", "s1.2a", SoundersMoreDiscsStep, SoundersChamberStep, "s5.2", "s5.3", "s9.5", "s10.3",
    };

    private static bool IsSoundersPlaceStep(CompiledStep step)
        => SoundersPlaceSteps.Contains(step.Id) && string.Equals(step.Pack.Id, Shared.Sounders.SoundersIds.PackId, StringComparison.Ordinal);

    /// <summary>The marker of a Sounders step: raised with VEGA's line at a new place, left alone (and silent) when the place is
    /// still the same one, taken down when this world has none any more. Returns whether a marker stands.</summary>
    private bool MarkSoundersPlace(PlayerSession s, CompiledStep step)
    {
        if (!OnFootInActiveWorld(s) || !s.Story.StepEscalation.TryGetValue(step.ProgressKey, out var esc))
        {
            return false;
        }

        bool here = string.Equals(esc.MarkerLocationId, _world.LocationId, StringComparison.Ordinal);
        if (SoundersPlaceOf(s, step.Id) is not { } at)
        {
            if (here)
            {
                esc.MarkerLocationId = null;
                SyncStoryMarkers(s);
            }

            if (step.Id == SoundersChamberStep)
            {
                TellSoundersOnce(s, step.Pack, SoundersNoChamberLine, _world.LocationId);
            }

            return false;
        }

        if (here && WrapDistSq(esc.MarkerAt, at) < 1.0)
        {
            return true;
        }

        if (!RaiseStoryMarker(s, step, at))
        {
            return false;
        }

        SendPackLine(s, step.Pack, StepMarkedLine);
        return true;
    }

    /// <summary>The nearest place of the player's world that counts for the step, or null.</summary>
    private Vector3f? SoundersPlaceOf(PlayerSession s, string stepId)
    {
        var from = s.State.Position;
        string location = _world.LocationId;
        switch (stepId)
        {
            case SoundersMoreDiscsStep:
                return NextDiscPlace(s);
            case SoundersChamberStep:
                return Nearest(from, _monuments
                    .Where(m => !MonumentGenerator.IsFossil(m.Archetype) && !ChamberOpened(m) && !_soundersState.HasNoRoom(location, m.Min))
                    .Select(m => m.Center));
            case "s5.2" or "s5.3":
                return NextSoundersEcho(s.State.Milestones) is { } echo
                    ? NearestRuneGate(from, gate => EchoSiteAllowed(s.State.Milestones, echo, gate, EchoMarkerMargin))
                    : null;
            case "s9.5":
                return NearestRuneGate(from, _ => true);
            case "s10.3":
                return NearestRuneGate(from, gate => !GateIsWhole(gate));
            default:
                return Nearest(from, RunePlaces(from));
        }
    }

    /// <summary>Where rune stones stand: every monument with runes, the nearest rune shrine, the Singing Shrine.</summary>
    private IEnumerable<Vector3f> RunePlaces(Vector3f from)
    {
        foreach (var m in _monuments)
        {
            if (!MonumentGenerator.IsFossil(m.Archetype))
            {
                yield return m.Center;
            }
        }

        foreach (var shrine in SingingShrines(from, _ => true))
        {
            yield return shrine;
        }
    }

    /// <summary>The next story disc's place: a singing shrine that has not given this player one, or a relic cache they may
    /// open. Null while every disc of this kind is at hand already (then it wants decoding, not searching).</summary>
    private Vector3f? NextDiscPlace(PlayerSession s)
    {
        if (!SoundersStoryLootDue(s) || NextShrineDisc(s.State) is null)
        {
            return null;
        }

        string pid = s.State.PlayerId;
        var caches = _containers
            .Where(c => IsRelicCache(c) && (c.Owner.Length == 0 || string.Equals(c.Owner, pid, StringComparison.Ordinal)))
            .Select(c => new Vector3f(c.Position.X + 0.5f, c.Position.Y + 1f, c.Position.Z + 0.5f));
        var from = s.State.Position;
        return Nearest(from, SingingShrines(from, shrine => !ShrineGaveDisc(s.State.Milestones, shrine)).Concat(caches));
    }

    /// <summary>The nearest rune shrine and the Singing Shrine of the active world, those that <paramref name="accept"/> takes —
    /// at the marker's spot on the altar.</summary>
    private IEnumerable<Vector3f> SingingShrines(Vector3f from, Func<Vector3f, bool> accept)
    {
        if (NearestRuneShrine(from, accept: accept) is { } altar)
        {
            yield return new Vector3f(altar.X + 0.5f, altar.Y + 1f, altar.Z + 0.5f);
        }

        if (ShrineMelodySite() is { } shrine && accept(shrine.CentreF))
        {
            yield return shrine.CentreF;
        }
    }

    /// <summary>The nearest group of three or more rune stones that <paramref name="accept"/> takes. Where the chunks are
    /// loaded the stones themselves are counted: a gate somebody took apart is none.</summary>
    private Vector3f? NearestRuneGate(Vector3f from, Func<Vector3f, bool> accept)
    {
        bool Counts(Vector3f gate) => accept(gate) && GateStandsAt(gate, trusted: true, out _);
        var gates = _monuments.Where(m => m.RuneGate is not null).Select(m => m.RuneGate!.Value).Where(Counts);
        return Nearest(from, gates.Concat(SingingShrines(from, Counts)));
    }

    /// <summary>Whether the crack of the gate at <paramref name="gate"/> is closed — also for a gate far away, whose stones are
    /// not loaded: its structure tells the site.</summary>
    private bool GateIsWhole(Vector3f gate)
    {
        string location = _world.LocationId;
        var cell = Canon((int)MathF.Floor(gate.X), (int)MathF.Floor(gate.Y), (int)MathF.Floor(gate.Z));
        return IsCrackMended(location, gate) || (RuneStoneStructure(cell) is { } site && IsSiteMended(location, site));
    }

    private Vector3f? Nearest(Vector3f from, IEnumerable<Vector3f> places)
    {
        Vector3f? best = null;
        double bestSq = double.MaxValue;
        foreach (var place in places)
        {
            double d = WrapDistSq(from, new Vector3f(place.X, from.Y, place.Z));
            if (d < bestSq)
            {
                bestSq = d;
                best = place;
            }
        }

        return best;
    }

    /// <summary>The player walks on the world under the cursor (not in flight, not aboard a station).</summary>
    private bool OnFootInActiveWorld(PlayerSession s)
        => !InSpace(s.State.PlayerId) && !InStation(s.State.PlayerId)
           && string.Equals(s.CurrentLocationId, _world.LocationId, StringComparison.Ordinal);

    /// <summary>The player came to another world while the step is open: its marker is looked for again there.</summary>
    private void RenewSoundersMarkerElsewhere(PlayerSession s, CompiledStep step, StepEscalationState esc)
    {
        if (esc.MarkerSent && IsSoundersPlaceStep(step) && OnFootInActiveWorld(s)
            && !string.Equals(esc.MarkerLocationId, _world.LocationId, StringComparison.Ordinal))
        {
            esc.MarkerSent = false;
        }
    }

    /// <summary>A part of the step is done: the next place may be another one.</summary>
    private static void RenewSoundersMarker(CompiledStep step, StepEscalationState esc)
    {
        if (IsSoundersPlaceStep(step))
        {
            esc.MarkerSent = false;
            esc.MarkerMissAt = null;
        }
    }

    /// <summary>A place of this world has nothing left for the player (or for everybody): their open steps look again.</summary>
    private void RenewSoundersMarkers(PlayerSession s)
    {
        foreach (var (key, esc) in s.Story.StepEscalation)
        {
            if (_stepByProgressKey.TryGetValue(key, out var step))
            {
                RenewSoundersMarker(step, esc);
            }
        }
    }

    /// <summary>See <see cref="RenewSoundersMarkers(PlayerSession)"/>: a sound chamber was opened or cannot be dug here.</summary>
    private void RenewSoundersMarkersForWorld()
    {
        foreach (var s in JoinedInActiveWorld())
        {
            RenewSoundersMarkers(s);
        }
    }

    /// <summary>Test seam: the place a step of the pack would mark for the player now.</summary>
    internal Vector3f? SoundersPlaceForTest(PlayerSession s, string stepId) => SoundersPlaceOf(s, stepId);
}
