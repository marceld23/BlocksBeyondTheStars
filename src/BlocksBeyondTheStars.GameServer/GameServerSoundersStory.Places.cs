// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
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
        "s1.2", "s1.2a", "s2.1", "s2.1a", SoundersMoreDiscsStep, SoundersChamberStep, "s5.1", "s5.1a", "s5.2", "s5.3",
        "s6.2", "s6.2a", "s9.5", "s10.3",
    };

    private static bool IsSoundersStep(CompiledStep step)
        => string.Equals(step.Pack.Id, Shared.Sounders.SoundersIds.PackId, StringComparison.Ordinal);

    private static bool IsSoundersPlaceStep(CompiledStep step) => SoundersPlaceSteps.Contains(step.Id) && IsSoundersStep(step);

    /// <summary>The steps that need a singing shrine with all its pillars: the echo game and the Song of Return.</summary>
    private static bool NeedsWholeShrine(string stepId) => stepId is "s2.1" or "s2.1a" or "s6.2" or "s6.2a";

    /// <summary>The steps that need three rune stones close together: the Echoes, the way to the other side, its cracks.</summary>
    private static bool NeedsRuneGate(string stepId) => stepId is "s5.1" or "s5.1a" or "s5.2" or "s5.3" or "s9.5" or "s10.3";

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

    /// <summary>Nothing to mark here: a step that knows a unique site (s2.1, s5.1, s6.2: the Singing Shrine) names the way to
    /// it (<see cref="SpeakUniqueSiteWay"/>).</summary>
    private void SpeakSoundersSiteWay(PlayerSession s, CompiledStep step, string reveal)
    {
        if (StoryRevealProviders.ArgumentOf(reveal, StoryRevealProviders.UniqueSite) is { } kind
            && RouteToUniqueSite(s, kind, world: null) is { Exists: true } site
            && s.Story.StepEscalation.TryGetValue(step.ProgressKey, out var esc))
        {
            SpeakUniqueSiteWay(s, step, site, esc, InSpace(s.State.PlayerId));
        }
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
            case var id when NeedsWholeShrine(id):
                return Nearest(from, SingingShrines(from, DiscShrineStands));
            case "s5.1" or "s5.1a" or "s5.2" or "s5.3":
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

    /// <summary>The next story disc's place: a whole singing shrine that has not given this player one, or a relic cache they may
    /// open. Null while both discs the step counts are decoded or at hand (then they want decoding, not searching).</summary>
    private Vector3f? NextDiscPlace(PlayerSession s)
    {
        if (!SoundersStoryLootDue(s) || !SearchedDiscMissing(s.State))
        {
            return null;
        }

        string pid = s.State.PlayerId;
        var caches = _containers
            .Where(c => IsRelicCache(c) && (c.Owner.Length == 0 || string.Equals(c.Owner, pid, StringComparison.Ordinal)))
            .Select(RelicCacheSpot);
        var from = s.State.Position;
        return Nearest(from, SingingShrines(from, shrine => !ShrineGaveDisc(s.State.Milestones, shrine) && DiscShrineStands(shrine)).Concat(caches));
    }

    private static Vector3f RelicCacheSpot(StoredContainer c) => new(c.Position.X + 0.5f, c.Position.Y + 1f, c.Position.Z + 0.5f);

    /// <summary>Whether the shrine marked at <paramref name="at"/> can still play its echo game. The Singing Shrine always can (its
    /// pillars are known without their stones). A rune shrine needs its altar and all eight pillars: counted where its chunks
    /// are loaded, else as the last look left it.</summary>
    private bool DiscShrineStands(Vector3f at)
    {
        if (ShrineMelodySite() is { } unique && WrapDistSq(unique.CentreF, at) < 1.0)
        {
            return true;
        }

        var altar = Canon((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y) - 1, (int)MathF.Floor(at.Z));
        if (!_world.IsNeighbourhoodLoaded(altar, MelodySiteGeometry.RingSearchRadius))
        {
            return !_soundersState.IsShrineBroken(_world.LocationId, altar);
        }

        BlockId rune = MelodyBlockId("rune_stone");
        bool stands = IsRingCentre(altar) && MelodySiteGeometry.FindRing(altar, (x, y, z)
            => _world.GetBlockIfLoaded(new Vector3i(altar.X + x, altar.Y + y, altar.Z + z)).Value == rune.Value) is not null;
        _soundersState.NoteShrineRing(_world.LocationId, altar, stands);
        return stands;
    }

    /// <summary>Whether the marker of a step that needs a whole shrine or a rune gate points at one that turned out to be broken
    /// once its stones were loaded.</summary>
    private bool MarksBrokenStones(CompiledStep step, StepEscalationState esc)
        => NeedsRuneGate(step.Id) ? !MarkedGateStands(esc.MarkerAt) : MarksBrokenShrine(step, esc);

    private bool MarksBrokenShrine(CompiledStep step, StepEscalationState esc)
        => (NeedsWholeShrine(step.Id) || string.Equals(step.Id, SoundersMoreDiscsStep, StringComparison.Ordinal))
           && !_containers.Any(c => IsRelicCache(c) && WrapDistSq(RelicCacheSpot(c), esc.MarkerAt) < 1.0)
           && !DiscShrineStands(esc.MarkerAt);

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

    /// <summary>Whether three rune stones stand at the gate <paramref name="gate"/>: counted where its chunks are loaded, else as
    /// the last look left it. A gate nobody has looked at is taken at its word.</summary>
    private bool MarkedGateStands(Vector3f gate)
    {
        string location = _world.LocationId;
        var cell = Canon((int)MathF.Floor(gate.X), (int)MathF.Floor(gate.Y), (int)MathF.Floor(gate.Z));
        if (!_world.IsNeighbourhoodLoaded(cell, EchoRuneScanRadius))
        {
            return !_soundersState.IsGateBroken(location, cell);
        }

        bool stands = IsGate(gate, out _);
        _soundersState.NoteGate(location, cell, stands);
        return stands;
    }

    /// <summary>The nearest group of three or more rune stones that <paramref name="accept"/> takes: a gate somebody took apart
    /// is none (<see cref="MarkedGateStands"/>).</summary>
    private Vector3f? NearestRuneGate(Vector3f from, Func<Vector3f, bool> accept)
    {
        bool Counts(Vector3f gate) => accept(gate) && MarkedGateStands(gate);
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

    /// <summary>The player came to another world while the step is open, or near a marked shrine or gate that is broken: the marker is
    /// looked for again. That holds for every step of the story whose marker stands on the ground; back on its world, a marker
    /// that never moved counts as sent.</summary>
    private void RenewSoundersMarkerElsewhere(PlayerSession s, CompiledStep step, StepEscalationState esc)
    {
        if (esc.MarkerLocationId is null || !IsSoundersStep(step) || !OnFootInActiveWorld(s))
        {
            return;
        }

        bool here = string.Equals(esc.MarkerLocationId, _world.LocationId, StringComparison.Ordinal);
        if (!here || !IsSoundersPlaceStep(step))
        {
            esc.MarkerSent = here;
        }
        else if (esc.MarkerSent && MarksBrokenStones(step, esc))
        {
            RenewSoundersMarker(step, esc);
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
