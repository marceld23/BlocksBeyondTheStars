// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4300: landing-pad search results shared by every server of the process. A new body's pad search (the dry, flat nudge of
/// <see cref="ComputeLandingPadsUncached"/>) costs 0.3–3 s, and the per-server memo (<c>_padCache</c>) and the save's pins
/// (<see cref="BlocksBeyondTheStars.Shared.State.WorldMetadata.BodyLandingPads"/>) only help the same server or the same save. A test process starts hundreds
/// of servers on fresh saves, many of them on the same seed and start planet, and each searched the same pads again.
/// <para>The search is a pure function of what <see cref="PadSearchKey"/> holds, and of the content object: the results
/// live per <see cref="GameContent"/> instance in a <see cref="ConditionalWeakTable{TKey,TValue}"/>, so a server built on
/// another content object never shares one and the table keeps no content alive. Only computed results are stored, never
/// pinned ones (a save may pin pads an older rule searched), each as private copies; every caller gets fresh copies, because
/// a <see cref="LandingPad"/> is mutable and a server shares its instances into the active world.</para>
/// <para>A type whose place list names pads (#3981) is not cached: its pads are decided, not searched, and a test may change
/// the list on a live content object. The rest of the content — the block table, the biome tables, the planet maps — is
/// assumed unchanged while servers are built on it (a test that changes content loads its own copy); the generator's own
/// process-wide caches assume more still, keyed by the planet type's key alone.</para>
/// <para>The lock guards the bookkeeping only; a search runs outside it. Two servers that miss the same key at the same
/// moment both search and store the same answer — cheaper than making one wait on the other's generator.</para>
/// </summary>
public sealed partial class GameServer
{
    private static readonly ConditionalWeakTable<GameContent, PadResultCache> PadResults = new();

    /// <summary>Everything the pad search reads besides the content object (#4300). The world seed seeds the pad count
    /// (<see cref="PadRng"/>) and, with the other galaxy-global generator settings, the terrain; the location id salts the
    /// body's terrain and the pads' latitude scatter; planet key and definition, celestial kind, circumference and the
    /// airless-moon cratering set the body generator's mode and the size class; <see cref="BlocksBeyondTheStars.Shared.Configuration.ServerConfig.MaxPlayers"/> is the
    /// pad-count floor of a full-size planet.</summary>
    internal readonly record struct PadSearchKey(long WorldSeed, string LocationId, string PlanetKey, string PlanetDefinition,
        CelestialKind Kind, int Circumference, bool Cratered, int MaxPlayers,
        (long Seed, double FloraFactor, double OreFactor, bool Continents, bool LavaCoreVolcanoes, int TerrainGeneration, string StartBody) Generator);

    /// <summary>A body's searched pads: another server's result for the same key when there is one, else the search's own
    /// (stored for the next server). Fresh instances either way.</summary>
    private List<LandingPad> ComputeLandingPadsShared(PlanetType planet, CelestialKind kind, string locationId, int circ)
    {
        _bodyPrewarmSystem.FinishNow(locationId); // #4789: a search half done is finished, not started again; its pads are kept below
        if (ListedPadCount(planet.Key) > 0 || PadSearchKeyFor(planet, kind, locationId, circ) is not { } key)
        {
            return ComputeLandingPadsUncached(planet, kind, locationId, circ);
        }

        var results = PadResults.GetValue(_content, _ => new PadResultCache());
        if (results.TryGet(key) is { } known)
        {
            return known;
        }

        var computed = ComputeLandingPadsUncached(planet, kind, locationId, circ);
        results.Store(key, computed);
        return computed;
    }

    /// <summary>The key of a body's pad search, or null when the planet definition cannot be fingerprinted (then the search
    /// is not shared).</summary>
    private PadSearchKey? PadSearchKeyFor(PlanetType planet, CelestialKind kind, string locationId, int circ)
    {
        if (PlanetDefinitionFingerprint(planet) is not { } definition)
        {
            return null;
        }

        bool cratered = kind == CelestialKind.Moon
            && string.Equals(planet.Atmosphere, "none", System.StringComparison.OrdinalIgnoreCase);
        return new PadSearchKey(_meta.Seed, locationId, planet.Key, definition, kind, circ, cratered, _config.MaxPlayers,
            _generatorTemplate.GlobalSettings);
    }

    /// <summary>A digest of the whole planet definition as it stands now (its JSON form plus the terrain tags derived at
    /// load), so a definition a test changed on a shared content object is a different key.</summary>
    private static string? PlanetDefinitionFingerprint(PlanetType planet)
    {
        byte[] json;
        try
        {
            json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(planet);
        }
        catch (System.Exception e) when (e is System.NotSupportedException or System.Text.Json.JsonException)
        {
            return null;
        }

        // The instance SHA256 and base64: the static helpers do not exist in the netstandard2.1 (browser) flavour.
        using var sha = System.Security.Cryptography.SHA256.Create();
        return System.Convert.ToBase64String(sha.ComputeHash(json)) + ":" + ((long)planet.Tags).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The searched pads of one content object, by key, as private copies. Bounded oldest-out: a pad set is a few
    /// hundred bytes, and a galaxy has a few hundred bodies.</summary>
    private sealed class PadResultCache
    {
        private const int Cap = 512;
        private readonly Dictionary<PadSearchKey, LandingPad[]> _done = new();
        private readonly Queue<PadSearchKey> _order = new();
        private readonly Lock _lock = new(); // System.Threading.Lock; an object in the netstandard2.1 flavour (NetStandardCompat.cs)
        private int _hits;

        /// <summary>How many searches another server's result answered (test seam).</summary>
        public int Hits => System.Threading.Volatile.Read(ref _hits);

        /// <summary>Whether the pads of a key are known, without counting as an answer.</summary>
        public bool Holds(PadSearchKey key)
        {
            lock (_lock)
            {
                return _done.ContainsKey(key);
            }
        }

        public List<LandingPad>? TryGet(PadSearchKey key)
        {
            LandingPad[]? pads;
            lock (_lock)
            {
                if (!_done.TryGetValue(key, out pads))
                {
                    return null;
                }

                _hits++;
            }

            return Copies(pads); // the stored copies are never written, so they may be read outside the lock
        }

        public void Store(PadSearchKey key, List<LandingPad> pads)
        {
            var snapshot = Copies(pads).ToArray();
            lock (_lock)
            {
                if (_done.ContainsKey(key))
                {
                    return; // a concurrent search of the same body got here first, with the same answer
                }

                while (_done.Count >= Cap && _order.Count > 0)
                {
                    _done.Remove(_order.Dequeue());
                }

                _done[key] = snapshot;
                _order.Enqueue(key);
            }
        }

        private static List<LandingPad> Copies(IReadOnlyList<LandingPad> pads)
        {
            var copies = new List<LandingPad>(pads.Count);
            foreach (var pad in pads)
            {
                copies.Add(pad.Copy());
            }

            return copies;
        }
    }

    /// <summary>Test seam (#4300): drops this content object's shared pad results, so a test can time or compare a search
    /// that no other server answered before it.</summary>
    internal static void ForgetSharedPadResultsForTest(GameContent content) => PadResults.Remove(content);

    /// <summary>Test seam (#4300): how many pad searches of servers on this content object another server's result
    /// answered.</summary>
    internal static int SharedPadResultHitsForTest(GameContent content)
        => PadResults.TryGetValue(content, out var results) ? results.Hits : 0;
}
