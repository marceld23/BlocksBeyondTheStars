// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using BlocksBeyondTheStars.Shared.Content;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The planet map previews (#2172): an equirect map (full circumference × full latitude band) of a body's REAL
    /// generated world, baked by <see cref="PlanetMapBakeJob"/> — the generator ships with the client and is
    /// deterministic, so the map is the terrain you will land on. Used as the orbit sphere texture, by the bodies in
    /// the surface sky and by the landing-pad map; the per-pixel terrain facts it keeps (height, biome, temperature)
    /// are what the weather layers project onto. The two globes take a copy with polar caps (<see cref="RequestGlobe"/>,
    /// #3128); the landing map takes the raw map.
    /// <para><b>Never on the main thread in one go.</b> A whole system took seconds on Mono when every body baked
    /// synchronously. On desktop each bake runs on a worker thread; in the browser, where managed threads do not run,
    /// it is time-sliced into rows under a per-frame budget. Callers <see cref="Request"/> a map and get a callback
    /// once it exists; until then they show the flat data-driven colour. Cached per body + size, textures destroyed on
    /// world exit (#966).</para>
    /// </summary>
    public static class WorldMinimap
    {
        private sealed class Entry
        {
            public PlanetMapRequest Request = null!;
            public PlanetMapBakeJob Job = null!;
            public System.Threading.Tasks.Task Task;
            public Texture2D Texture;

            /// <summary>The globe's copy with polar caps (#3128), made on the first <see cref="RequestGlobe"/>.</summary>
            public Texture2D GlobeTexture;
            public PlanetMapData Data;
            public bool Failed;
            public int Priority;
            public readonly List<Action<Texture2D, PlanetMapData>> Waiters = new List<Action<Texture2D, PlanetMapData>>();
        }

        private static readonly Dictionary<string, Entry> _cache = new Dictionary<string, Entry>();
        private static readonly List<Entry> _pending = new List<Entry>();

        /// <summary>Main-thread budget per frame for time-sliced bakes (browser).</summary>
        private const double SliceBudgetMs = 4.0;

        private static int _pumpedFrame = -1; // the frame Pump last ran in (one drive per frame, whoever calls)

#if UNITY_WEBGL && !UNITY_EDITOR
        private static readonly bool Threaded = false;
#else
        private static readonly bool Threaded = true;
#endif

        /// <summary>Builds a bake request on the main thread: reads the ground colours this planet type can show from
        /// the block atlas (a Unity texture — the worker must not touch it).</summary>
        public static PlanetMapRequest MakeRequest(GameContent content, BlockTextureAtlas atlas, long worldSeed,
            string floraKey, string planetTypeKey, int circumference, int texW, int texH,
            string bodyId, TerrainSettings terrain, bool cratered)
        {
            var colors = new Dictionary<ushort, int>();
            if (content != null && atlas != null)
            {
                foreach (ushort id in PlanetMapBakeJob.GroundBlockIds(content, planetTypeKey))
                {
                    var c = atlas.AverageColor(id);
                    colors[id] = (Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255) << 16)
                        | (Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255) << 8)
                        | Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
                }
            }

            return new PlanetMapRequest
            {
                Content = content,
                WorldSeed = worldSeed,
                BodyId = bodyId ?? string.Empty,
                FloraKey = floraKey ?? string.Empty,
                PlanetTypeKey = planetTypeKey ?? string.Empty,
                Circumference = circumference,
                Width = texW,
                Height = texH,
                Continents = terrain.Continents,
                Generation = terrain.Generation,
                Cratered = cratered,
                LavaCoreVolcanoes = terrain.LavaCoreVolcanoes,
                StartBody = terrain.IsStartBody(bodyId), // #4550
                GroundColors = colors,
            };
        }

        /// <summary>The finished map of a request, if it has been baked.</summary>
        public static bool TryGet(PlanetMapRequest request, out Texture2D texture, out PlanetMapData data)
        {
            if (request != null && _cache.TryGetValue(request.Key, out var e) && e.Texture != null)
            {
                texture = e.Texture;
                data = e.Data;
                return true;
            }

            texture = null;
            data = null;
            return false;
        }

        /// <summary>Asks for a map: <paramref name="onReady"/> runs on the main thread once it exists (at once when it
        /// is cached). <paramref name="priority"/> orders the queue (higher first — the planet below you, the landing
        /// map); from <see cref="PlanetMapSchedule.InteractivePriority"/> a request also gets a worker slot of its own
        /// (#2761). A failed bake never calls back; the caller keeps its flat look.</summary>
        public static void Request(PlanetMapRequest request, Action<Texture2D, PlanetMapData> onReady, int priority = 0)
        {
            if (request == null)
            {
                return;
            }

            if (_cache.TryGetValue(request.Key, out var e))
            {
                if (e.Texture != null)
                {
                    onReady?.Invoke(e.Texture, e.Data);
                    return;
                }

                if (onReady != null && !e.Failed)
                {
                    e.Waiters.Add(onReady);
                }

                e.Priority = Math.Max(e.Priority, priority);
                return;
            }

            e = new Entry { Request = request, Job = new PlanetMapBakeJob(request), Priority = priority };
            if (onReady != null)
            {
                e.Waiters.Add(onReady);
            }

            _cache[request.Key] = e;
            _pending.Add(e);
        }

        /// <summary>Asks for a map to wrap a globe (#3128): the same bake and cache entry as <see cref="Request"/>, but
        /// <paramref name="onReady"/> gets a second texture with the polar caps (<see cref="PlanetGlobeCaps"/>) in the
        /// world's own average colour around its poles — the torus' first and last rows no longer streak into the poles. The raw texture stays
        /// untouched: the landing map's coarse preview shares this cache entry. The data passed on is the raw map (the
        /// weather projects onto it). The copy is made once per entry on the main thread (a 96×48 copy costs next to
        /// nothing, also in the browser) and destroyed with the cache.</summary>
        public static void RequestGlobe(PlanetMapRequest request, Action<Texture2D, PlanetMapData> onReady, int priority = 0)
        {
            if (request == null)
            {
                return;
            }

            string key = request.Key;
            Request(request, (tex, data) =>
            {
                if (!_cache.TryGetValue(key, out var e) || e.Texture != tex)
                {
                    return; // the cache was cleared (world exit) in between
                }

                if (!PlanetGlobeCaps.AppliesTo(data))
                {
                    onReady?.Invoke(tex, data); // #3978: a map world's poles are real — the globe wears the raw map
                    return;
                }

                if (e.GlobeTexture == null)
                {
                    int cap = PlanetGlobeCaps.PolarAverage(data.Rgba, data.Width, data.Height, data.GroundRgb);
                    e.GlobeTexture = NewMapTexture(PlanetGlobeCaps.Apply(data.Rgba, data.Width, data.Height, cap),
                        data.Width, data.Height, "PlanetGlobe_" + e.Request.BodyId);
                }

                onReady?.Invoke(e.GlobeTexture, data);
            }, priority);
        }

        /// <summary>Drives the queue — call once per frame (GameBootstrap does; in the shell the backdrop and the intro film do,
        /// #3705). Starts worker bakes on desktop, time-slices them in the browser, and turns finished maps into textures. A
        /// second call in the same frame is a no-op, so two drivers never double the browser's slice budget.</summary>
        public static void Pump()
        {
            if (_pending.Count == 0 || _pumpedFrame == Time.frameCount)
            {
                return;
            }

            _pumpedFrame = Time.frameCount;
            _pending.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            if (Threaded)
            {
                int running = 0, runningInteractive = 0;
                for (int i = _pending.Count - 1; i >= 0; i--)
                {
                    var e = _pending[i];
                    if (e.Task == null)
                    {
                        continue;
                    }

                    if (!e.Task.IsCompleted)
                    {
                        running++;
                        if (e.Priority >= PlanetMapSchedule.InteractivePriority)
                        {
                            runningInteractive++;
                        }

                        continue;
                    }

                    _pending.RemoveAt(i);
                    if (e.Task.IsFaulted)
                    {
                        Fail(e, e.Task.Exception?.GetBaseException());
                    }
                    else
                    {
                        Finish(e);
                    }
                }

                // #2761: the regular slots in priority order, plus a slot of its own for an interactive map (the landing
                // map) — it no longer waits behind the orbit bakes already running.
                for (int i = 0; i < _pending.Count; i++)
                {
                    var e = _pending[i];
                    if (e.Task == null && MapReady(e) && PlanetMapSchedule.MayStart(e.Priority, running, runningInteractive))
                    {
                        var job = e.Job;
                        e.Task = System.Threading.Tasks.Task.Run(() => job.Run());
                        running++;
                        if (e.Priority >= PlanetMapSchedule.InteractivePriority)
                        {
                            runningInteractive++;
                        }
                    }
                }

                return;
            }

            // Browser: bake rows of the most urgent map until the frame's budget is spent.
            var sw = Stopwatch.StartNew();
            int next;
            while ((next = FirstReady()) >= 0 && sw.Elapsed.TotalMilliseconds < SliceBudgetMs)
            {
                var e = _pending[next];
                bool done;
                try
                {
                    done = e.Job.Step(4);
                }
                catch (Exception ex)
                {
                    _pending.RemoveAt(next);
                    Fail(e, ex);
                    continue;
                }

                if (done)
                {
                    _pending.RemoveAt(next);
                    Finish(e);
                }
            }
        }

        /// <summary>#3979: whether a bake may start — a map body's bake waits until its planet map is here (the browser
        /// fetches it on demand; until then the caller keeps the flat colour). Always true where maps come from disk.</summary>
        private static bool MapReady(Entry e)
            => PlanetMapFetcher.For(e.Request.Content)?.IsReady(e.Request.PlanetTypeKey) ?? true;

        /// <summary>The most urgent pending bake whose map is here (the list is sorted), or -1.</summary>
        private static int FirstReady()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                if (MapReady(_pending[i]))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void Finish(Entry e)
        {
            if (!_cache.TryGetValue(e.Request.Key, out var live) || !ReferenceEquals(live, e))
            {
                return; // the cache was cleared (world exit) while the bake ran
            }

            var data = e.Job.Data;
            var tex = NewMapTexture(data.Rgba, data.Width, data.Height, "PlanetMap_" + e.Request.BodyId);
            e.Texture = tex;
            e.Data = data;
            var waiters = e.Waiters.ToArray();
            e.Waiters.Clear();
            foreach (var w in waiters)
            {
                try
                {
                    w(tex, data);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        private static Texture2D NewMapTexture(byte[] rgba, int width, int height, string name)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
            {
                wrapMode = TextureWrapMode.Repeat, // longitude wraps; the sphere/strips tile seamlessly
                filterMode = FilterMode.Bilinear,
                name = name,
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(true);
            return tex;
        }

        private static void Fail(Entry e, Exception ex)
        {
            e.Failed = true;
            e.Waiters.Clear();
            Debug.LogWarning($"[PlanetMap] Bake of {e.Request.BodyId} ({e.Request.PlanetTypeKey}) failed: {ex?.Message}");
        }

        /// <summary>Number of baked previews currently held (diagnostics).</summary>
        public static int CachedCount => _cache.Count;

        /// <summary>Destroys every cached preview and empties the cache (#966). The cache is static, so it used to
        /// outlive the world that filled it, and an unreferenced Texture2D is not garbage-collected by Unity — it has to
        /// be destroyed explicitly. A bake still running finishes into the void (its entry is gone).</summary>
        public static void ClearCache()
        {
            foreach (var e in _cache.Values)
            {
                if (e.Texture != null)
                {
                    Object.Destroy(e.Texture);
                }

                if (e.GlobeTexture != null)
                {
                    Object.Destroy(e.GlobeTexture);
                }
            }

            _cache.Clear();
            _pending.Clear();
        }
    }
}
