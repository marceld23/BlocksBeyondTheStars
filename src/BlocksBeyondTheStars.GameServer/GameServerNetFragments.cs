// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Net fragments (implementation plan P2): text-only story finds scattered on a body's surface, modelled on
/// the data cubes (<see cref="StampDataCubes"/>) — deterministic from the world seed, server entities the
/// client renders + lightly collides, picked up by walking up and pressing E. Unlike dataqubes (knowledge
/// mini-games), a fragment opens a text reader and advances the shared story (<see cref="RecordStoryFragment"/>).
/// Each spot draws a fragment (weighted) from the active pack's still-needed pool, so an already-found
/// fragment never reappears. The same <c>RecordStoryFragment</c> hook is fed by structure-placed fragments
/// later; this file covers the surface, datacube-style source.
/// </summary>
public sealed partial class GameServer
{
    private const float NetFragmentReach = 3.2f; // how close to stand to pick up a fragment (press E)

    /// <summary>A net fragment living in the world. Server-only; the client sees a <see cref="NetStoryFragment"/>.</summary>
    internal sealed class ServerNetFragment
    {
        public int Id;
        public Vector3f Pos;
        public string Key = string.Empty;      // dedupe key (StoryState.FoundFragmentKeys)
        public string Category = string.Empty; // lore category (for the client icon/tint)
        public string TextKey = string.Empty;  // archive text revealed on pickup
        public bool Signalled;                 // its signal is on the map (spares the 1 Hz pass the lookup in the save's list)
    }

    private List<ServerNetFragment> _netFragments => _worlds.Active.NetFragments;
    private int _nextNetFragmentId { get => _worlds.Active.NextNetFragmentId; set => _worlds.Active.NextNetFragmentId = value; }

    /// <summary>Net fragments on the active world (id/key/category/pos) for tests + inspection.</summary>
    public IReadOnlyList<(int Id, string Key, string Category, Vector3f Pos)> NetFragmentSnapshots
        => _netFragments.Select(f => (f.Id, f.Key, f.Category, f.Pos)).ToList();

    /// <summary>Number of net fragments on the active world.</summary>
    public int NetFragmentCount => _netFragments.Count;

    /// <summary>How many dry bodies in a row the pity budget tolerates before the next one guarantees a
    /// fragment (#1109) — with the 50/35/15 roll this bounds the worst case at every third body.</summary>
    private const int NetFragmentPityAfter = 2;

    /// <summary>The surface roll of <see cref="StampNetFragments"/> with the pity budget applied (#1109):
    /// 50 % none / 35 % one / 15 % two, except that after <see cref="NetFragmentPityAfter"/> zero-fragment
    /// bodies in a row the next body is guaranteed one. Pure so tests can simulate long journeys.</summary>
    internal static int RollNetFragmentCount(System.Random rng, ref int bodiesWithoutFragment)
        => RollNetFragmentCount(rng, ref bodiesWithoutFragment, given: false, out _);

    /// <summary>The same roll for a world that may have been given a fragment before (#4907, <see cref="StoryState.FragmentWorlds"/>):
    /// it gets it again. <paramref name="gift"/> = the world has none of its own and gets one now.</summary>
    private static int RollNetFragmentCount(System.Random rng, ref int bodiesWithoutFragment, bool given, out bool gift)
    {
        double r = rng.NextDouble();
        int count = r < 0.5 ? 0 : r < 0.85 ? 1 : 2;
        gift = count == 0 && (given || bodiesWithoutFragment >= NetFragmentPityAfter);
        if (gift)
        {
            count = 1;
        }

        bodiesWithoutFragment = count == 0 ? bodiesWithoutFragment + 1 : 0;
        return count;
    }

    /// <summary>Scatters this world's net fragments (idempotent per resident world). Deterministic from the
    /// world seed; skips Void worlds, an inactive story, and a pack with no fragments. Each spot draws a
    /// not-yet-found fragment from the active pack (weighted), so found ones never reappear; most bodies carry
    /// none, the rest one or two — a meaningful, rarer find than data cubes. A pity budget (#1109) guarantees
    /// a fragment after <see cref="NetFragmentPityAfter"/> dry bodies in a row (persisted per save); the world it goes to keeps
    /// it (#4907) — before, the next load took it away again.</summary>
    private void StampNetFragments()
    {
        if (!StoryActive || _story is null || _story.Fragments.Count == 0)
        {
            return;
        }

        if (_worlds.Active.NetFragmentsStamped)
        {
            return; // already rolled for this resident world (a zero-roll world must not re-roll — pity!)
        }

        _worlds.Active.NetFragmentsStamped = true;

        var planet = _world.Planet;
        if (planet.Void)
        {
            return; // stations have no surface to scatter on
        }

        int pity = _storyState.BodiesWithoutFragment;
        var spots = RollSurfaceFragments(_world.LocationId, _world.Circumference, _netFragments.Select(f => f.Key), ref pity, out bool gift);
        bool given = gift && spots.Count > 0 && _storyState.FragmentWorlds.Add(_world.LocationId);
        if (given || pity != _storyState.BodiesWithoutFragment)
        {
            _storyState.BodiesWithoutFragment = pity;
            PersistStoryState();
        }

        foreach (var (frag, ax, az) in spots)
        {
            int surfaceY = _generator.SurfaceHeight(planet, ax, az);

            _netFragments.Add(new ServerNetFragment
            {
                Id = _nextNetFragmentId++,
                Pos = new Vector3f(ax + 0.5f, surfaceY + 1f, az + 0.5f),
                Key = frag.Key,
                Category = frag.Category,
                TextKey = frag.TextKey,
            });
        }

        if (_netFragments.Count > 0)
        {
            _log.Info($"Scattered {_netFragments.Count} net fragment(s) on '{_world.LocationId}'.");
        }
    }

    /// <summary>The surface fragments a body gets when it loads now: which ones and their columns, from the seed, the body's id,
    /// the pity budget and what the save has not found yet. <see cref="StampNetFragments"/> places them; the landing map asks for
    /// a body that is not loaded (#4727).</summary>
    private List<(StoryFragment Fragment, int X, int Z)> RollSurfaceFragments(string locationId, int circumference,
        IEnumerable<string> placedKeys, ref int bodiesWithoutFragment, out bool gift)
    {
        var rng = SurfaceFragmentRandom(locationId);
        int count = RollNetFragmentCount(rng, ref bodiesWithoutFragment, _storyState.FragmentWorlds.Contains(locationId), out gift);

        var placed = new HashSet<string>(placedKeys);
        var spots = new List<(StoryFragment Fragment, int X, int Z)>();
        for (int i = 0; i < count; i++)
        {
            var frag = PickNetFragment(rng, placed);
            if (frag is null)
            {
                break; // nothing left to offer (all found / already placed here)
            }

            int ax = WorldConstants.WrapX((60 + rng.Next(360)) * (rng.Next(2) == 0 ? 1 : -1), circumference);
            int az = (60 + rng.Next(360)) * (rng.Next(2) == 0 ? 1 : -1);
            placed.Add(frag.Key);
            spots.Add((frag, ax, az));
        }

        return spots;
    }

    /// <summary>The roll of a body's surface fragments, from the seed and the body's id.</summary>
    private System.Random SurfaceFragmentRandom(string locationId)
    {
        long fSeed = _meta.Seed ^ WorldGenerator.StableHash("netfragment:" + locationId);
        return new System.Random(unchecked((int)(fSeed ^ (fSeed >> 32))));
    }

    /// <summary>Whether a body's surface gets net fragments at all: not a void world, not the finale's core world, and the kind is
    /// switched on and allowed on its type (<c>data/structure_types.json</c>).</summary>
    private bool NetFragmentsLieOn(PlanetType planet, string locationId)
        => !planet.Void && locationId != GuardianCoreBodyId && StructureType(StructureTypeRules.NetFragment).Enabled
           && StructureKindAllowed(StructureTypeRules.NetFragment, planet, StructuresRestricted(planet));

    /// <summary>Chance that a lore-bearing structure marker holds a net fragment (#1109), by marker type.
    /// VEGA's onboarding promises "old ruins and wrecks sometimes hold fragments of my memory" — now true.</summary>
    private static double StructureFragmentChance(string markerType) => markerType switch
    {
        "data_terminal" => 0.5,
        "relic_cache" => 0.35,
        _ => 0.0,
    };

    /// <summary>Places a net fragment at a structure marker (#1109) — wreck/vault data terminals and monument
    /// relic caches. Runs every residency (structures re-derive each session), deterministic from the marker
    /// position, and only while the spot's roll succeeds AND the pack still has unfound fragments — so an
    /// unread structure fragment survives a reload, and a read one never comes back.</summary>
    private void TryPlaceStructureFragment(string markerType, Vector3f pos)
    {
        if (!StoryActive || _story is null || _story.Fragments.Count == 0 || StructureFragmentChance(markerType) <= 0)
        {
            return;
        }

        long seed = _meta.Seed ^ WorldGenerator.StableHash(
            $"structfrag:{_world.LocationId}:{(int)pos.X}:{(int)pos.Y}:{(int)pos.Z}");
        var rng = new System.Random(unchecked((int)(seed ^ (seed >> 32))));
        if (rng.NextDouble() > StructureFragmentChance(markerType))
        {
            return;
        }

        var spot = new Vector3f(pos.X, pos.Y + 1f, pos.Z);
        if (_netFragments.Any(f => WrapDistSq(f.Pos, spot) < 4.0))
        {
            return; // this marker's fragment is already placed (idempotent within a residency)
        }

        var frag = PickNetFragment(rng, new HashSet<string>(_netFragments.Select(f => f.Key)));
        if (frag is null)
        {
            return; // every fragment of the pack is found or already placed somewhere
        }

        _netFragments.Add(new ServerNetFragment
        {
            Id = _nextNetFragmentId++,
            Pos = spot,
            Key = frag.Key,
            Category = frag.Category,
            TextKey = frag.TextKey,
        });
        BroadcastNetFragments(); // players may already be on the world when a structure stamps
    }

    /// <summary>Weighted pick of a fragment not yet found and not already placed on this world (or null).</summary>
    private StoryFragment? PickNetFragment(System.Random rng, HashSet<string> placed)
    {
        var candidates = _story!.Fragments
            .Where(f => !string.IsNullOrEmpty(f.Key)
                        && !_storyState.FoundFragmentKeys.Contains(f.Key)
                        && !placed.Contains(f.Key))
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        int total = candidates.Sum(f => System.Math.Max(1, f.Weight));
        int roll = rng.Next(total);
        foreach (var f in candidates)
        {
            roll -= System.Math.Max(1, f.Weight);
            if (roll < 0)
            {
                return f;
            }
        }

        return candidates[candidates.Count - 1];
    }

    /// <summary>Whether a fragment still adds to the story: its text may have been read from another copy (one lying on a
    /// second loaded world, one handed over by a mission or a settler).</summary>
    private bool FragmentUnread(ServerNetFragment f) => !_storyState.FoundFragmentKeys.Contains(f.Key);

    /// <summary>Whose story asks for net fragments: their track runs and the story is not won. VEGA's hints muted changes nothing.</summary>
    private bool FragmentSignalsFor(PlayerSession session) => StoryTrackStarted(session) && !_storyState.GuardianDefeated;

    /// <summary>Marks the unread net fragments of the player's world on the map (#1859, #4723) while their story track runs and
    /// the story is not won — whatever the objective chip shows, and with VEGA's hints muted too (the Journal still names the
    /// fragment). A reveal is kept per world and save and everyone on the world sees it; it goes once the fragment is read.
    /// 1 Hz per player: each fragment is looked up in the save once per residency.</summary>
    private void RevealFragmentSignals(PlayerSession session)
    {
        if (!FragmentSignalsFor(session) || session.CurrentLocationId != _worlds.Active.LocationId)
        {
            return;
        }

        bool added = false;
        foreach (var f in _netFragments)
        {
            if (f.Signalled || !FragmentUnread(f))
            {
                continue;
            }

            f.Signalled = true;
            string revealKey = FragmentRevealKey(f.Key);
            if (!_meta.RevealedPois.Contains(revealKey))
            {
                _meta.RevealedPois.Add(revealKey);
                added = true;
            }
        }

        if (added)
        {
            _repo.SaveMetadata(_meta);
            BroadcastPlanetPois();
        }
    }

    /// <summary>A fragment's text was read (picked up, or handed over by a job or a settler): the players on a world where a copy
    /// still lies get their marker list anew, without its signal.</summary>
    private void TakeDownReadSignals(string fragmentKey)
    {
        string? active = _worlds.Active?.LocationId;
        foreach (string location in OccupiedLocations())
        {
            if (_worlds.Find(location) is { } world && world.NetFragments.Exists(f => f.Key == fragmentKey) && SetActiveWorld(location))
            {
                BroadcastPlanetPois();
            }
        }

        if (active is not null)
        {
            SetActiveWorld(active);
        }
    }

    /// <summary>The key of a fragment's signal on the active world in <c>WorldMetadata.RevealedPois</c>.</summary>
    private string FragmentRevealKey(string fragmentKey) => _worlds.Active.LocationId + "|frag:" + fragmentKey;

    /// <summary>The fragment signals of the active world for the planet's marker list (#1109; none while the story is off,
    /// #2506). They carry their height: a fragment may lie deep in a vault or on a seabed (#4723).</summary>
    private void AppendFragmentPois(PlayerSession session, List<NetPoi> pois)
    {
        if (!StoryActive)
        {
            return;
        }

        foreach (var f in _netFragments)
        {
            if (FragmentUnread(f) && _meta.RevealedPois.Contains(FragmentRevealKey(f.Key)))
            {
                pois.Add(FragmentPoi(session, f.Pos.X, f.Pos.Y, f.Pos.Z));
            }
        }
    }

    /// <summary>A fragment signal as every map shows it; <paramref name="y"/> null while the ground there is not known.</summary>
    private NetPoi FragmentPoi(PlayerSession session, float x, float? y, float z) => new()
    {
        Type = "fragment_signal",
        Name = Localize(session.Locale, "poi.fragment"),
        X = x,
        Z = z,
        Y = y ?? 0f,
        HasY = y.HasValue,
    };

    /// <summary>The most signals one landing map carries; a body has one or two on its surface and a few in its structures.</summary>
    internal const int MaxLandingSignals = 12;

    /// <summary>With fewer unread fragments than this, a world that is not loaded shows no signal: its wrecks, vaults and relics
    /// draw from the same few when it loads, before the surface does, and could leave the marked spot empty.</summary>
    internal const int LandingSignalMinUnread = 4;

    /// <summary>The unread net fragments of <paramref name="body"/> for the landing map (#4727), for whoever the compass would show
    /// them to on arrival. A loaded world answers with the fragments that lie there; the surface ones of a world that is not
    /// loaded are rolled as its load would roll them, without loading it, while enough are unread
    /// (<see cref="LandingSignalMinUnread"/>). What such a world's vaults, wrecks and relics hold is known only once they stand.
    /// Reveals nothing: that stays with <see cref="RevealFragmentSignals"/>.</summary>
    private NetPoi[] LandingSignalsFor(PlayerSession session, CelestialBody body)
    {
        if (!FragmentSignalsFor(session))
        {
            return System.Array.Empty<NetPoi>();
        }

        if (_worlds.Find(body.Id) is { } world)
        {
            return world.NetFragments.Where(FragmentUnread).Take(MaxLandingSignals)
                .Select(f => FragmentPoi(session, f.Pos.X, f.Pos.Y, f.Pos.Z)).ToArray();
        }

        if (_story!.Fragments.Count(f => !_storyState.FoundFragmentKeys.Contains(f.Key)) < LandingSignalMinUnread
            || _content.GetPlanet(body.PlanetType ?? string.Empty) is not { } planet || !NetFragmentsLieOn(planet, body.Id))
        {
            return System.Array.Empty<NetPoi>();
        }

        int pity = _storyState.BodiesWithoutFragment; // a look at the map spends none of it
        return RollSurfaceFragments(body.Id, WorldCircumferenceOf(body), Enumerable.Empty<string>(), ref pity, out _)
            .Select(s => FragmentPoi(session, s.X + 0.5f, null, s.Z + 0.5f)).ToArray();
    }

    /// <summary>The active world's fragments to one player — none while the world has no story (#2506: an admin switched it
    /// off; the fragments stay where they lie and show again when the story comes back).</summary>
    private void SendNetFragments(PlayerSession session)
        => Send(session, new NetFragmentList { Fragments = StoryActive ? _netFragments.Select(ToNetFragment).ToArray() : System.Array.Empty<NetStoryFragment>() });

    /// <summary>#2506: after a story switch every player's fragment list follows the story — hidden while it is off, back
    /// when it is on again. Each player gets the list of the loaded world they are on.</summary>
    private void ResendNetFragmentsToAll()
    {
        foreach (var session in _sessions.Values.Where(s => s.Joined).ToList())
        {
            if (_worlds.Find(session.CurrentLocationId) is { } world)
            {
                Send(session, new NetFragmentList
                {
                    Fragments = StoryActive ? world.NetFragments.Select(ToNetFragment).ToArray() : System.Array.Empty<NetStoryFragment>(),
                });
            }
        }
    }

    private static NetStoryFragment ToNetFragment(ServerNetFragment f) => new()
    {
        Id = f.Id,
        X = f.Pos.X,
        Y = f.Pos.Y,
        Z = f.Pos.Z,
        Category = f.Category,
    };

    /// <summary>Re-sends the active world's fragment list to everyone on that body (after a pickup removes one).</summary>
    private void BroadcastNetFragments()
    {
        foreach (var session in _sessions.Values.Where(s => s.Joined && s.CurrentLocationId == _world.LocationId))
        {
            SendNetFragments(session);
        }
    }

    /// <summary>A player picks up a net fragment they're standing at (press E). Validates it exists and is in
    /// reach, reveals its archive text, advances the shared story, then removes it (gone for everyone). A refused
    /// pickup re-sends the player's fragment list (#3010): the client pressed E at a fragment we don't have there —
    /// a ghost from the previous body (#3009) or a stale position — and the true list puts it right instead of
    /// leaving E a silent no-op.</summary>
    private void HandleNetFragmentFound(PlayerSession session, NetFragmentFoundIntent intent)
    {
        if (!StoryActive)
        {
            return; // the story is switched off (#2506: the fragments stay for later, the client shows none)
        }

        var frag = _netFragments.FirstOrDefault(f => f.Id == intent.FragmentId);
        if (frag is null || WrapDistSq(session.State.Position, frag.Pos) > NetFragmentReach * NetFragmentReach)
        {
            SendNetFragments(session); // unknown fragment (stale client / wrong world) or too far to reach
            return;
        }

        _netFragments.Remove(frag);
        Send(session, new NetFragmentRevealed { Category = frag.Category, TextKey = frag.TextKey });
        RaiseGameEvent(session, GameEventKeys.StoryFragment, frag.Key); // #2465 — #2475: before the record, so a chapter lead
        RecordStoryFragment(frag.Key); // counts for the chapter the find was made in; dedupes + advances the arc + the meter
        BroadcastNetFragments();
        BroadcastPlanetPois(); // #4723: its signal leaves the map and the compass with it
    }

    // ---------------- Test hook ----------------

    /// <summary>Test hook: pick up a fragment by id without the reach/network path (mirrors the gameplay
    /// event). Returns false if no such fragment is on the active world.</summary>
    public bool PickUpNetFragmentForTest(int fragmentId)
    {
        var frag = _netFragments.FirstOrDefault(f => f.Id == fragmentId);
        if (frag is null)
        {
            return false;
        }

        _netFragments.Remove(frag);
        RecordStoryFragment(frag.Key);
        return true;
    }

    /// <summary>Test hook: <paramref name="playerId"/> picks up a fragment by id without the reach/network path — the game
    /// event first, then the record, as the gameplay pickup does (#2475: a chapter lead may follow).</summary>
    public bool PickUpNetFragmentForTest(int fragmentId, string playerId)
    {
        var frag = _netFragments.FirstOrDefault(f => f.Id == fragmentId);
        var session = FindSessionByPlayerId(playerId);
        if (frag is null || session is null)
        {
            return false;
        }

        _netFragments.Remove(frag);
        RaiseGameEvent(session, GameEventKeys.StoryFragment, frag.Key);
        RecordStoryFragment(frag.Key);
        return true;
    }
}
