// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// "Kleinstlebewesen" — tiny, purely-cosmetic micro-fauna that make planets feel alive: fluttering
    /// butterflies / moths / fireflies, crawling beetles / ants / worms, hopping frogs, schooling little fish, jellyfish,
    /// crabs on the sea bed and glow-worms clinging to cave ceilings. Entirely client-side (no server / netcode / save) —
    /// the same philosophy as <see cref="AmbientParticles"/>: each client renders its own, they never attack, and nothing
    /// is synced.
    ///
    /// A pooled set of small bodies (<see cref="CritterBodies"/>; the lights stay camera-facing sprites. Desktop Medium and
    /// High: <see cref="CritterFineBody"/>, the lights too) is kept populated around the player. WHAT lives here is decided by Client.Core's rules, which the headless tests pin: the world's
    /// habitat from its planet type's data (<see cref="MicroFaunaRules"/>, #4147), day/night, rain and frost for the land
    /// and the air, and the zone, depth and light of a water cell for the water (<see cref="MicroFaunaWater"/>, #4149).
    /// Light-weight motion models drive them (this class's Motion and Water parts). Every individual rolls its own size
    /// and colour, and each planet gets a deterministic species subset + palette hue cast (seeded from the stable body id,
    /// nudged toward the world's flora tint) so worlds have their "own" bug life. Suppressed in space / stations / airless
    /// and lifeless worlds, and thinned out under reduced-effects. Wired up beside the ambient dust in <see cref="WorldRig"/>.
    /// </summary>
    public sealed partial class MicroFaunaView : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;
        public bool ReducedEffects;

        // --- tuning ---
        private const float CullRadius = 32f;      // despawn beyond this horizontal distance from the player
        private const float SpawnInner = 12f;      // spawn ring: nearest …
        private const float SpawnOuter = 26f;      // … and farthest distance from the player
        private const int BasePopulation = 64;     // target around the player on a normal-richness world by day
        private const int MaxAlive = 150;          // hard ceiling (reduced-effects halves the target, not this)
        private const int SpawnsPerFrame = 3;      // ease the population up rather than popping in all at once

        private Transform _container;
        private Material _matAlpha;   // alpha-blended sprites (most critters)
        private Material _matGlow;    // additive sprites (fireflies / glow-worms)
        private readonly List<Critter> _alive = new();
        private readonly Stack<GameObject> _pool = new();

        private readonly List<int> _roster = new(); // scratch: the weighted kinds of the spawn being decided
        private int _groupCounter;

        // Per-planet cosmetic identity (deterministic, seeded from the stable body id): a small hue rotation
        // for all palettes and a kept-subset of the rosters, so each world has "its" species mix and
        // colour cast while two visits to the same planet always look the same.
        private string _planetKey;
        private float _planetSeedTimer;
        private float _planetHueShift;                    // -0.12..+0.12 around the hue wheel
        private Color _planetOrbColor = Color.white;      // the wisp's full-circle per-world hue (#752)
        private bool[] _planetKeep;                       // per kind-index: does this planet host the species?

        // #4147: what kind of place this world is for its small life, from its planet type's data.
        private MicroHabitat _habitat = MicroHabitat.None;
        private string _habitatType;
        private int _signatureKind = -1; // the habitat's always-hosted species (MicroFaunaRules.SignatureKind), -1 = none

        // #3448: the world type's fauna palette (Soaniri's light blues and mints) — when it has entries, every critter takes
        // its colour from it instead of its kind's palette and the planet's hue cast. Re-read when the type changes.
        private Color[] _faunaPalette = System.Array.Empty<Color>();
        private string _faunaPaletteType;

        // scratch reused each frame (no per-frame allocations)
        private readonly Dictionary<int, Vector3> _groupSum = new();
        private readonly Dictionary<int, int> _groupCount = new();
        private readonly Dictionary<int, Vector3> _groupCentroid = new();
        private readonly List<Critter> _despawn = new();

        /// <summary>Nearest live critter within <paramref name="reach"/> of a WORLD position (#757), for the
        /// handheld scanner. Critter positions are canonical world coordinates (same frame as
        /// <see cref="GameBootstrap.PlayerPosition"/>). The optional <paramref name="filter"/> (world position →
        /// eligible) lets the scanner keep off-aim critters from answering the scan (#1005).</summary>
        public bool NearestCritter(Vector3 worldPos, float reach, out string kindKey, out Vector3 worldAt,
            System.Func<Vector3, bool> filter = null)
        {
            kindKey = null;
            worldAt = default;
            float bestSq = reach * reach;
            foreach (var c in _alive)
            {
                float d = (c.WorldPos - worldPos).sqrMagnitude;
                if (d < bestSq && (filter == null || filter(c.WorldPos)))
                {
                    bestSq = d;
                    kindKey = c.Kind.Key;
                    worldAt = c.WorldPos;
                }
            }

            return kindKey != null;
        }

        /// <summary>Streams every live critter (world position, kind key, glow flag) into the thermal-vision
        /// contact pass (#757) without exposing the internal pool.</summary>
        public void CollectCritters(List<(Vector3 World, string Key, bool Glow)> into)
        {
            foreach (var c in _alive)
            {
                into.Add((c.WorldPos, c.Kind.Key, c.Kind.Glow));
            }
        }

        private void Awake()
        {
            // The kind keys must match the shared catalogue the server validates scan intents against
            // (#757) — a drifted key would render fine but be rejected by every scan, silently. A headless test
            // compares the two lists too (#4150); this warning is for a client running against an older server.
            foreach (var k in MicroFauna.Kinds)
            {
                if (!BlocksBeyondTheStars.Shared.Content.MicroFaunaCatalog.IsKnown(k.Key))
                {
                    Debug.LogWarning($"MicroFauna kind '{k.Key}' is missing from MicroFaunaCatalog — scans of it will be rejected.");
                }
            }

            var alpha = Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
            var add = Shader.Find("BlocksBeyondTheStars/Particle");
            if (alpha == null || add == null)
            {
                enabled = false; // build-stripped shaders → quietly do nothing rather than throw
                return;
            }

            var atlas = MicroFaunaAtlas.Texture;
            _matAlpha = new Material(alpha) { mainTexture = atlas };
            _matGlow = new Material(add) { mainTexture = atlas };

            var go = new GameObject("MicroFauna");
            go.transform.SetParent(transform, false); // under the world rig → no leak into menus
            _container = go.transform;
        }

        private void Update()
        {
            if (Game?.World == null || Game.Content == null || Camera == null)
            {
                return;
            }

            // World time, not frame time (#908): micro-fauna is simulated entirely client-side, so a held world
            // kept swarming with insects until this read the world clock. At dt = 0 every Move* below is a no-op
            // while Render still runs, which parks the critters in place instead of making them disappear.
            float dt = Mathf.Min(Game.WorldDeltaTime, 0.1f);
            bool enclosed = !Game.ExposedToSky; // in a cave / under a roof — or under water (#4146)
            bool active = ContextAllows(out bool surfaceOk, enclosed);

            if (!active)
            {
                if (_alive.Count > 0) ClearAll();
                return;
            }

            _underwater = HeadInWater();
            RefreshPlanetSeed(dt);
            RefreshWaterCells(dt);
            if (_alive.Count > 0 && (_alive[0].Fine != null) != CritterFineBodies.Wanted)
            {
                ClearAll(); // the preset has changed: all of them in the new form, never two forms side by side
            }

            if (!Game.WorldPaused)
            {
                MaintainPopulation(surfaceOk, enclosed); // no critter pops into existence behind the pause menu
                MaintainHives(dt);                       // #4271: the honey insects round the beehives near the player
            }

            MoveAndRender(dt);
        }

        /// <summary>Re-derives the per-planet cosmetic seed when the active body changes. Uses the stable
        /// FNV hash (never string.GetHashCode) so the same planet always rolls the same look.</summary>
        private void RefreshPlanetSeed(float dt)
        {
            _planetSeedTimer -= dt;
            if (_planetSeedTimer > 0f && _planetKeep != null) return;
            _planetSeedTimer = 2f;
            RefreshFaunaPalette();
            RefreshHabitat();
            RefreshHoney(); // #4271: from Shared's rule, not from the generator below — no world's roll moves

            string key = Game.StarMap?.ActiveLocationId;
            if (string.IsNullOrEmpty(key)) key = Game.Environment?.Biome ?? string.Empty;
            if (key == _planetKey && _planetKeep != null) return;

            _planetKey = key;
            var rng = new System.Random(MicroFauna.StableHash(key));
            _planetHueShift = (float)(rng.NextDouble() * 0.24 - 0.12);
            _planetKeep = new bool[MicroFauna.Kinds.Length];
            for (int i = 0; i < MicroFaunaKinds.LegacyCount; i++)
            {
                // ~70 % of species live on any given planet; the first water + cave kinds always stay available so
                // ponds and caves never end up empty (no random number is drawn for them).
                _planetKeep[i] = MicroFaunaKinds.AlwaysHosted(i) || rng.NextDouble() < 0.7;
            }

            // The wisp's signature colour (#752): a FULL-circle hue per world (drawn after the loop above so
            // the established rolls don't shift), bright + saturated because the additive shader multiplies
            // the tint into a white radial tile — a dull colour would just dim the orb.
            _planetOrbColor = Color.HSVToRGB((float)rng.NextDouble(), 0.75f, 1f);

            // #4148/#4149: the kinds added later roll AFTER everything above, so every existing world keeps the
            // species and the colours it had. Three quarters of the new water kinds, 70 % of the new land kinds.
            for (int i = MicroFaunaKinds.LegacyCount; i < _planetKeep.Length; i++)
            {
                _planetKeep[i] = rng.NextDouble() < (MicroFauna.Kinds[i].Spec.Aquatic ? MicroFaunaWater.HostedShare : 0.7);
            }
        }

        /// <summary>#4147: the world's habitat, from its planet type's data — re-read when the type changes. Retried
        /// while the content is not loaded yet.</summary>
        private void RefreshHabitat()
        {
            string type = Game.Environment?.Biome;
            if (string.IsNullOrEmpty(type)) type = Game.LoadingPlanetType ?? string.Empty;
            if (type == _habitatType || Game.Content == null)
            {
                return;
            }

            _habitatType = type;
            _habitat = MicroFaunaRules.HabitatOf(Game.Content.GetPlanet(type));
            _signatureKind = MicroFaunaRules.SignatureKind(_habitat);
        }

        /// <summary>#3448: reads the world type's fauna palette (<c>FaunaTints.PaletteOf</c>) when the type changes — empty for
        /// a type without one, so the critters keep their own palettes. Retried while the content is not loaded yet.</summary>
        private void RefreshFaunaPalette()
        {
            string type = Game.LoadingPlanetType ?? string.Empty;
            if (type == _faunaPaletteType || Game.Content == null)
            {
                return;
            }

            _faunaPaletteType = type;
            var palette = BlocksBeyondTheStars.Shared.World.FaunaTints.PaletteOf(Game.Content.GetPlanet(type));
            _faunaPalette = new Color[palette.Count];
            for (int i = 0; i < palette.Count; i++)
            {
                _faunaPalette[i] = MicroFauna.Rgb(palette[i]);
            }
        }

        /// <summary>Whether micro-fauna may appear at all right now, and (out) whether surface kinds are valid
        /// here. False in space / stations / airless worlds; surface-off when the player is in a cave.</summary>
        private bool ContextAllows(out bool surfaceOk, bool enclosed)
        {
            surfaceOk = false;
            if (Game.SpaceViewActive || Game.OnFootInSpace || !string.IsNullOrEmpty(Game.StationName))
            {
                return false; // not on a planet surface
            }

            var env = Game.Environment;
            if (env == null || env.SpaceSky)
            {
                return false; // airless / asteroid skies have no air for critters
            }

            // Underground we only show the cave roster; in the open we show the surface roster (+ water).
            surfaceOk = !enclosed;
            return true;
        }

        private int TargetPopulation(bool surfaceOk)
        {
            // #4146: under water the world's water decides how much lives round the player — a cave's 35 % is for caves.
            float richness = _underwater ? MicroFaunaWater.Richness(_habitat) : MicroFaunaRules.Richness(_habitat);
            float density = ReducedEffects ? 0.42f : 1f;
            float baseN = surfaceOk || _underwater ? BasePopulation : BasePopulation * 0.35f; // caves are sparser
            int n = Mathf.RoundToInt(baseN * richness * density);
            return Mathf.Clamp(n, 0, ReducedEffects ? MaxAlive / 2 : MaxAlive);
        }

        private void MaintainPopulation(bool surfaceOk, bool enclosed)
        {
            // #4271: the hive insects come out of the same cap; this is the target of all the others.
            int target = MicroFaunaHoney.RegularTarget(TargetPopulation(surfaceOk), PopulationCap, _hiveAlive);

            // Despawn anything that wandered too far (and over-population after a density drop).
            _despawn.Clear();
            foreach (var c in _alive)
            {
                if (HorizDistance(c.WorldPos) > CullRadius)
                {
                    _despawn.Add(c);
                }
            }

            foreach (var c in _despawn) Recycle(c);
            while (_alive.Count - _hiveAlive > target)
            {
                if (!RecycleLastRegular()) break;
            }

            bool night = IsNight();
            int budget = SpawnsPerFrame;
            while (_alive.Count - _hiveAlive < target && budget-- > 0)
            {
                // #4146: the water over a diver's head is no cave roof — under water only the water spawns.
                bool spawned = _underwater ? SpawnWater(night, enclosed)
                    : enclosed ? SpawnCave(night)
                    : SpawnSurfaceOrWater(night);
                if (!spawned)
                {
                    break;
                }
            }
        }

        private Critter Spawn(int kindIdx, Vector3 worldPos, int group, float baseY)
        {
            var kind = MicroFauna.Kinds[kindIdx];
            var c = Acquire();
            c.KindIndex = kindIdx;
            c.Kind = kind;
            c.WorldPos = worldPos;
            c.BaseY = baseY;
            c.Heading = Random.value * Mathf.PI * 2f;
            c.Speed = kind.Speed * Random.Range(0.8f, 1.2f);
            c.Phase = Random.value * 10f;
            c.BobPhase = Random.value * Mathf.PI * 2f;
            c.FlapPhase = Random.value * Mathf.PI * 2f;
            c.RepathTimer = Random.Range(0.6f, 2.5f);
            c.PauseTimer = 0f;
            c.Group = group;
            c.FacingSign = 1f;
            c.VertVel = 0f;
            c.Airborne = false;
            // No two individuals are the same size; the rare giant makes a nice "look at that one!" moment.
            c.SizeScale = Random.Range(0.75f, 1.35f) * (Random.value < 0.02f ? 1.5f : 1f);
            c.Tint = TintFor(kind);
            c.HiveBound = false;
            // #4271: the world's honey insect wears its accent (stripes, the orb's band) — not on a world with a designed
            // fauna palette (Soaniri), where it wears that palette like every other critter.
            c.HasAccent = kindIdx == _honeyKind && _faunaPalette.Length == 0;
            c.Accent = _honeyAccent;

            Dress(c);
            c.Go.SetActive(true);
            _alive.Add(c);
            return c;
        }

        /// <summary>What a new critter is drawn as: the fine form on desktop Medium and High, else a small body of boxes, else (the six
        /// lights) a sprite.</summary>
        private void Dress(Critter c)
        {
            Color? accent = c.HasAccent ? c.Accent : (Color?)null;
            c.Fine = null;
            c.Body = false;
            if (CritterFineBodies.Wanted)
            {
                c.Fine = new CritterFineBody(c.Mr, BodyMesh(c), new CritterFineBody.Birth
                {
                    KindIndex = c.KindIndex,
                    Tint = c.Tint,
                    Accent = accent,
                    Chosen = c.HasAccent || (_faunaPalette.Length > 0 && !c.Kind.Glow),
                    SizeScale = c.SizeScale,
                    Phase = c.FlapPhase,
                    World = _planetKey,
                    ToCeiling = c.BaseY + CeilingGap - c.WorldPos.y + HigherCeiling(c),
                });
                return;
            }

            // A small body in place of the sprite, for every kind that is one (the lights stay sprites).
            var bodyMaterial = GameLook.CritterBodiesOn && CritterBodies.Has(c.Kind) ? CritterBodies.Material() : null;
            c.Body = bodyMaterial != null;
            if (c.Body)
            {
                CritterBodies.Fill(BodyMesh(c), c.Kind, c.Tint, c.FlapPhase, accent);
                c.Mr.sharedMaterial = bodyMaterial;
            }
            else
            {
                BuildQuad(c);
                c.Mr.sharedMaterial = c.Kind.Glow ? _matGlow : _matAlpha;
            }
        }

        private static Mesh BodyMesh(Critter c)
        {
            if (c.Mesh == null)
            {
                c.Mesh = new Mesh { name = "critter_body" };
                c.Mf.sharedMesh = c.Mesh;
            }

            return c.Mesh;
        }

        /// <summary>A new critter's tint. Glowing kinds keep their full saturated colour (additive). For the rest the tint is
        /// softened toward white so the generated sprite's own colours dominate (a hint of variety, not a muddy multiply) —
        /// while a procedural white-silhouette fallback still picks up a pastel of the palette. Variety on top: blend between
        /// two palette entries, vary the softening, then apply this planet's hue rotation and a nudge toward its flora tint so
        /// the local life shares the world's colour cast. #3448: on a world whose type has a fauna palette (Soaniri) every
        /// critter — the wisp too — blends two of ITS entries instead, without the hue rotation, and is softened less (the
        /// sprites are nearly grey), so the bugs wear the world's light blues and mints.</summary>
        private Color TintFor(CritterKind kind)
        {
            bool inPalette = _faunaPalette.Length > 0;
            if (!inPalette && _honeyKind >= 0 && kind == MicroFauna.Kinds[_honeyKind])
            {
                // #4271: the world's honey insect wears the world's honey colour, in the meadow too. A designed fauna
                // palette (Soaniri, #3448) wins: there the honey insect keeps the world's blues and mints.
                return HoneyTint(kind);
            }

            Color[] palette = inPalette ? _faunaPalette : kind.Palette;
            Color pick = Color.Lerp(palette[Random.Range(0, palette.Length)], palette[Random.Range(0, palette.Length)], Random.value);
            if (!inPalette)
            {
                pick = ShiftHue(pick, _planetHueShift);
            }

            if (kind.Key == "wisp")
            {
                // The wisp IS the world's colour (#752): every world rolls its own full-circle hue
                // (RefreshPlanetSeed), unlike the deliberately narrow ±0.12 shift other species get so
                // they stay recognisable. Slight per-individual value wobble keeps a swarm from being flat.
                return (inPalette ? pick : _planetOrbColor) * Random.Range(0.85f, 1.05f);
            }

            if (kind.Glow)
            {
                return pick;
            }

            Color tint = Color.Lerp(Color.white, pick, inPalette ? Random.Range(0.6f, 0.9f) : Random.Range(0.25f, 0.65f));
            return Color.Lerp(tint, FloraTintColor(), 0.2f);
        }

        // --- world sampling ---------------------------------------------------------------------------------

        /// <summary>Where a crawling/hopping critter's belly sits relative to the ground cell <see cref="FloorTopY"/>
        /// reports (#855). That cell is the last SOLID one, spanning world Y <c>gy..gy+1</c> — so the walkable
        /// surface is <c>gy + 1</c> and the old bare <c>gy + 0.12</c> parked beetles, ants and hoppers almost a
        /// full block INSIDE the ground (the flyers' <c>gy + 2</c> cruise height always used the right frame).</summary>
        private const float CrawlSurfaceY = 1.12f;

        /// <summary>Top surface Y near the player's vertical band at a column, or int.MinValue if none — a liquid
        /// surface (a pond, a lava lake, the gas giant's sea) included. The reference height for fliers and
        /// drifters, which may cruise over it; crawlers and hoppers use <see cref="FloorTopY"/> (#2581).</summary>
        private int GroundTopY(int wx, int wz) => ProbeColumn(wx, wz, liquidIsFloor: true);

        /// <summary>Top surface Y a crawler or hopper can stand on at a column, or int.MinValue when the column's
        /// surface is water, lava, oil or gas (#2581) — that is no floor, and the scan does not look below it.</summary>
        private int FloorTopY(int wx, int wz) => ProbeColumn(wx, wz, liquidIsFloor: false);

        private int ProbeColumn(int wx, int wz, bool liquidIsFloor)
        {
            int py = Mathf.FloorToInt(Game.PlayerPosition.y);
            return FaunaColumns.TopY(new WorldColumn(this, wx, wz), py + 8, py - 12, liquidIsFloor);
        }

        /// <summary>How the column probes see a world cell (#2581, #4149): air; water — the block, or a plant the water
        /// surrounds (kelp, a reed), which is part of the water and no floor in it; another liquid (the same test as
        /// <see cref="FloraGrowthFx"/> and <see cref="ChunkMesher"/> — lava, or a block the content marks
        /// <c>Liquid</c>: oil, gas, gas_dense, Ressaw); or anything else as ground.</summary>
        private FaunaCell ClassifyCell(int wx, int wy, int wz)
        {
            var id = Game.World.GetBlock(wx, wy, wz);
            if (id.IsAir)
            {
                return FaunaCell.Air;
            }

            var def = Game.Content.BlockById(id);
            if (def == null)
            {
                return FaunaCell.Ground;
            }

            if (def.Key == "water")
            {
                return FaunaCell.Water;
            }

            if (def.Key == "lava" || def.Liquid)
            {
                return FaunaCell.Liquid;
            }

            return def.Category == "flora" && Game.IsWaterAt(new Vector3(wx + 0.5f, wy + 0.5f, wz + 0.5f))
                ? FaunaCell.Water
                : FaunaCell.Ground;
        }

        /// <summary>One world column as the <see cref="FaunaColumns"/> probes read it. A struct, so the
        /// probes of up to <see cref="MaxAlive"/> critters every frame stay allocation-free (#1554).</summary>
        private readonly struct WorldColumn : IFaunaColumn
        {
            private readonly MicroFaunaView _view;
            private readonly int _wx, _wz;

            public WorldColumn(MicroFaunaView view, int wx, int wz)
            {
                _view = view;
                _wx = wx;
                _wz = wz;
            }

            public FaunaCell CellAt(int y) => _view.ClassifyCell(_wx, y, _wz);
        }

        /// <summary>First solid ceiling Y above the player at a column (for hanging glow-worms), or int.MinValue.</summary>
        private int CeilingY(int wx, int wz)
        {
            int py = Mathf.FloorToInt(Game.PlayerPosition.y);
            for (int y = py + 2; y <= py + 14; y++)
            {
                if (!Game.World.GetBlock(wx, y, wz).IsAir && Game.World.GetBlock(wx, y - 1, wz).IsAir)
                {
                    return y;
                }
            }

            return int.MinValue;
        }

        private bool IsWater(int wx, int wy, int wz)
            => Game.Content.BlockById(Game.World.GetBlock(wx, wy, wz))?.Key == "water";

        /// <summary>Whether a cell stops a critter (#855). Critters are cosmetic billboards with no colliders, so
        /// before this every motion model except swimming integrated straight through walls — a
        /// butterfly crossed a base like it wasn't there. Keyed on the same idea as the player's
        /// <c>IsCollidingKey</c>: `Solid` alone won't do (it defaults to true, so grass would be a wall), and a
        /// critter is small enough to slip through foliage and past a torch, so canopies stay passable too.</summary>
        private bool IsBlocking(int wx, int wy, int wz)
        {
            var def = Game.Content?.BlockById(Game.World.GetBlock(wx, wy, wz));
            if (def == null || !def.Solid)
            {
                return false; // air, water, lava, or a block the content DB marks as non-solid
            }

            string key = def.Key;
            return key != "water" && key != "lava" && !BlocksBeyondTheStars.Shared.Definitions.TreeFoliage.IsKey(key)
                && key != "torch" && key != "lantern" && key != "ladder"
                && !key.StartsWith("flora_", System.StringComparison.Ordinal);
        }

        /// <summary>Whether the cell a critter is about to occupy is free — the world-space variant of
        /// <see cref="IsBlocking"/>.</summary>
        private bool IsBlockingAt(float x, float y, float z)
            => IsBlocking(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z));

        private bool IsNight()
        {
            float t = Game.LocalTimeOfDay;
            return t < 0.24f || t > 0.78f;
        }

        /// <summary>>1 on light worlds, <1 on heavy ones — scales bob amplitudes so low gravity reads floaty.</summary>
        private float LowGravityScale()
        {
            float g = Mathf.Max(0.3f, Game.Environment?.GravityFactor ?? 1f);
            return Mathf.Clamp(1f / Mathf.Sqrt(g), 0.7f, 1.8f);
        }

        /// <summary>The planet's flora base hue as a Color (white when the world doesn't tint its plants).</summary>
        private Color FloraTintColor() => MicroFauna.Rgb(Game.Environment?.FloraTint ?? 0xFFFFFF);

        /// <summary>Rotates a colour's hue by <paramref name="shift"/> (fraction of the hue wheel).</summary>
        private static Color ShiftHue(Color color, float shift)
        {
            if (Mathf.Abs(shift) < 0.001f) return color;
            Color.RGBToHSV(color, out float h, out float s, out float v);
            return Color.HSVToRGB(Mathf.Repeat(h + shift, 1f), s, v);
        }

        private float HorizDistance(Vector3 worldPos)
        {
            Vector3 sp = Game.ScenePos(worldPos.x, worldPos.y, worldPos.z);
            float dx = sp.x - Game.PlayerPosition.x, dz = sp.z - Game.PlayerPosition.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // --- pooling + mesh ---------------------------------------------------------------------------------

        private Critter Acquire()
        {
            GameObject go;
            if (_pool.Count > 0)
            {
                go = _pool.Pop();
            }
            else
            {
                go = new GameObject("critter");
                go.transform.SetParent(_container, false);
                go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            var c = new Critter
            {
                Go = go,
                Mf = go.GetComponent<MeshFilter>(),
                Mr = go.GetComponent<MeshRenderer>(),
            };
            return c;
        }

        private void Recycle(Critter c)
        {
            if (_alive.Remove(c) && c.HiveBound)
            {
                _hiveAlive--;
            }

            if (c.Mesh != null) Destroy(c.Mesh);
            if (c.Go != null)
            {
                c.Go.SetActive(false);
                _pool.Push(c.Go);
            }
        }

        private void ClearAll()
        {
            foreach (var c in _alive)
            {
                if (c.Mesh != null) Destroy(c.Mesh);
                if (c.Go != null) { c.Go.SetActive(false); _pool.Push(c.Go); }
            }

            _alive.Clear();
            _hiveAlive = 0;
        }

        private void BuildQuad(Critter c)
        {
            if (c.Mesh == null)
            {
                c.Mesh = new Mesh { name = "critter_quad" };
                c.Mf.sharedMesh = c.Mesh;
            }

            Rect uv = MicroFaunaAtlas.UvRect(c.Kind.Tile);
            var verts = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
            };
            var uvs = new[]
            {
                new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin),
                new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax),
            };
            Color tint = ShaderColor.Srgb(c.Tint);
            var cols = new[] { tint, tint, tint, tint };
            var tris = new[] { 0, 2, 1, 0, 3, 2 };

            c.Mesh.Clear();
            c.Mesh.vertices = verts;
            c.Mesh.uv = uvs;
            c.Mesh.colors = cols;
            c.Mesh.triangles = tris;
            c.Mesh.RecalculateBounds();
        }

        private sealed class Critter
        {
            public GameObject Go;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public Mesh Mesh;
            public int KindIndex;
            public CritterKind Kind;
            public Vector3 WorldPos;
            public float BaseY;        // ground-relative cruising / cling height
            public float Heading;      // radians, atan2(z, x)
            public float Speed;
            public float Phase;
            public float BobPhase;
            public float FlapPhase;
            public float RepathTimer;
            public float PauseTimer;
            public int Group;          // swarm/school id, or -1 for a loner
            public float FacingSign;
            public float LastVelX;
            public Color Tint;
            public float SizeScale;    // per-individual size multiplier (~0.75..1.35, rare giants)
            public float VertVel;      // vertical velocity while a hopper is mid-arc
            public bool Airborne;      // hopper state: mid-hop vs sitting
            public bool Body;          // Drawn as a small body (CritterBodies), not as a sprite
            public CritterFineBody Fine; // Desktop Medium and High: its fine form, gait and lamp (null on every other preset)
            public bool HasAccent;     // #4271: the world's honey insect — its body takes Accent as its dark tone
            public Color Accent;
            public bool HiveBound;     // #4271: circles a beehive (the Hives part) instead of roaming
            public Vector3i HiveCell;  // the hive's canonical cell
            public Vector3 HiveCentre; // the hive's centre in the player's frame, refreshed with the hives
            public float OrbitAngle;   // radians round the hive
            public float OrbitSpeed;   // radians per second; the sign is the way round
            public float OrbitRadius;  // blocks from the hive's centre
            public float OrbitLift;    // blocks over the hive's centre
        }
    }
}
