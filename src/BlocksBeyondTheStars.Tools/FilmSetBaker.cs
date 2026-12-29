// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Tools;

/// <summary>
/// Cuts the landscape of the first-start film out of the showcase planet: the columns its cameras see, from the lowest ground in the
/// picture to the highest crown, without what lies hidden in the rock, and the town as a layer of its own.
/// </summary>
internal sealed class FilmSetBaker
{
    /// <summary>The blocks round every camera belong to the set on all sides: their shadows fall into the picture.</summary>
    private const float Around = 24f;

    /// <summary>The widest screen the set is cut for, and a little more on each side.</summary>
    private const float Widest = 2.4f, Spare = 3f;

    private const int Size = WorldConstants.ChunkSize;
    private const string Filler = "stone";

    private readonly GameContent _content;
    private readonly Action<string> _log;
    private readonly PlanetType _planet;
    private readonly WorldGenerator _generator;
    private readonly Dictionary<ChunkCoord, ChunkData> _chunks = new();
    private readonly List<string> _keys = new() { string.Empty };
    private readonly Dictionary<string, ushort> _indexes = new();

    public FilmSetBaker(GameContent content, Action<string> log)
    {
        (_content, _log) = (content, log);
        _planet = content.GetPlanet(ShowcaseMotif.PlanetType) ?? throw new InvalidOperationException("No showcase planet in the data.");
        _generator = Generator(content);
        FellTheGiant();
    }

    /// <summary>The generator of the showcase planet, as the menu's planet uses it.</summary>
    public static WorldGenerator Generator(GameContent content)
    {
        var generator = new WorldGenerator(ShowcaseMotif.WorldSeed, content);
        generator.SetContinentsEnabled(ShowcaseMotif.Continents);
        generator.SetTerrainGeneration(ShowcaseMotif.Generation);
        generator.SetStartBody(ShowcaseMotif.BodyId);
        generator.SetWorldMode(ShowcaseMotif.Circumference, false, null, ShowcaseMotif.BodyId);
        return generator;
    }

    /// <summary>Every camera of the landscape: the views the set is planned for and four pictures a second of the film's own shots.</summary>
    public static IEnumerable<(string Name, FilmFrame Frame, bool Town)> Cameras()
    {
        foreach (var view in FilmViews.All)
        {
            yield return (view.Shot, new FilmFrame(view.Pose.Eye, view.Pose.Aim, view.Pose.Lens, null, Vector3.UnitZ, 0f), view.Town);
        }

        foreach (var shot in IntroFilm.Surface)
        {
            for (float t = 0f; t <= shot.Length; t += 0.25f)
            {
                yield return ($"{shot.Id} {t:0.00}", shot.Frame(t, still: false), FilmViews.HasTown(shot.Id));
            }

            yield return (shot.Id + " still", shot.Frame(0f, still: true), FilmViews.HasTown(shot.Id));
        }
    }

    /// <summary>Bakes the set; <paramref name="disc"/> (x, z, radius) takes a round piece instead of what the cameras see, for the
    /// search for a place.</summary>
    public FilmSet Bake(float[]? disc)
    {
        var full = Columns(disc, FilmViews.Reach);
        var small = disc is null ? Columns(null, FilmViews.SmallReach) : new HashSet<(int X, int Z)>();
        var town = new FilmTownBuilder(_content, _planet, _generator, KeyIndex, index => _keys[index]).Build(BlockAt, _log);
        foreach (var cell in town)
        {
            full.Add((cell.At.X >> 4, cell.At.Z >> 4));
            small.Add((cell.At.X >> 4, cell.At.Z >> 4));
        }

        var fullMargin = Grown(full);
        var smallMargin = Grown(small);
        fullMargin.UnionWith(smallMargin);
        var chunks = new List<FilmChunk>();
        foreach (var column in fullMargin.OrderBy(c => c.X).ThenBy(c => c.Z))
        {
            var use = (full.Contains(column) ? FilmChunkUse.Full : FilmChunkUse.None)
                | (small.Contains(column) ? FilmChunkUse.Small : smallMargin.Contains(column) ? FilmChunkUse.SmallMargin : FilmChunkUse.None);
            chunks.AddRange(Column(column.X, column.Z, use));
        }

        _log($"columns: full {full.Count}, small {small.Count}, with neighbours {fullMargin.Count}; generated {_chunks.Count} chunks");
        return new FilmSet(World(), _keys, chunks, town);
    }

    private static HashSet<(int X, int Z)> Grown(HashSet<(int X, int Z)> columns)
    {
        var grown = new HashSet<(int X, int Z)>();
        foreach (var (x, z) in columns)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    grown.Add((x + dx, z + dz));
                }
            }
        }

        return grown;
    }

    /// <summary>The chunk columns the cameras see up to a distance.</summary>
    private static HashSet<(int X, int Z)> Columns(float[]? disc, float reach)
    {
        var columns = new HashSet<(int X, int Z)>();
        if (disc is not null)
        {
            AddWhere(columns, disc[0], disc[1], disc[2], (_, _) => true);
            return columns;
        }

        foreach (var (_, frame, _) in Cameras())
        {
            float across = Across(frame) + (Spare * MathF.PI / 180f);
            var way = Vector2.Normalize(new Vector2(frame.Aim.X, frame.Aim.Z));
            AddWhere(columns, frame.Eye.X, frame.Eye.Z, reach, (dx, dz) =>
            {
                float far = MathF.Sqrt((dx * dx) + (dz * dz));
                return far <= Around || Vector2.Dot(new Vector2(dx, dz) / far, way) >= MathF.Cos(MathF.Min(MathF.PI, across));
            });
        }

        return columns;
    }

    /// <summary>How far to the side of its aim the widest picture reaches on the map. A camera that looks down sees more round itself in
    /// its lower corners.</summary>
    private static float Across(FilmFrame frame)
    {
        float reach = FilmLens.Reach(frame.Lens), across = 0f;
        var (right, up) = FilmLens.Sides(frame.Aim);
        var ahead = Vector2.Normalize(new Vector2(frame.Aim.X, frame.Aim.Z));
        foreach (float y in new[] { -reach, reach })
        {
            var corner = frame.Aim + (up * y) + (right * reach * Widest);
            across = MathF.Max(across, MathF.Acos(Vector2.Dot(Vector2.Normalize(new Vector2(corner.X, corner.Z)), ahead)));
        }

        return across;
    }

    /// <summary>Adds every column with a place inside: nine places of each are asked.</summary>
    private static void AddWhere(HashSet<(int X, int Z)> columns, float x, float z, float reach, Func<float, float, bool> inside)
    {
        for (int cx = (int)MathF.Floor((x - reach) / Size); cx <= (x + reach) / Size; cx++)
        {
            for (int cz = (int)MathF.Floor((z - reach) / Size); cz <= (z + reach) / Size; cz++)
            {
                for (int i = 0; i < 9; i++)
                {
                    float dx = (cx * Size) + (i % 3 * 7.9f) - x, dz = (cz * Size) + (i / 3 * 7.9f) - z;
                    if ((dx * dx) + (dz * dz) <= reach * reach && inside(dx, dz))
                    {
                        columns.Add((cx, cz));
                        break;
                    }
                }
            }
        }
    }

    /// <summary>One column of the set: from the lowest chunk with an open cell to the highest with a block.</summary>
    private IEnumerable<FilmChunk> Column(int cx, int cz, FilmChunkUse use)
    {
        int low = int.MaxValue, high = int.MinValue;
        for (int x = -2; x < Size + 2; x++)
        {
            for (int z = -2; z < Size + 2; z++)
            {
                int ground = _generator.SurfaceHeight(_planet, (cx * Size) + x, (cz * Size) + z);
                (low, high) = (Math.Min(low, ground), Math.Max(high, ground));
            }
        }

        int bottom = (low - 3) >> 4, top = Math.Max(high, _generator.SeaLevel(_planet)) >> 4;
        while (top - (high >> 4) < 4 && !IsAir(Chunk(cx, top, cz)))
        {
            top++; // a crown reaches into the next chunk
        }

        if (IsAir(Chunk(cx, top, cz)))
        {
            top--;
        }

        for (int cy = bottom; cy <= top; cy++)
        {
            yield return Cut(new ChunkCoord(cx, cy, cz), use);
        }
    }

    private static bool IsAir(ChunkData chunk) => chunk.RawBlocks.IndexOfAnyExcept((ushort)0) < 0;

    /// <summary>A chunk with everything hidden in the rock turned into plain stone: nobody sees it, and it packs away.</summary>
    private FilmChunk Cut(ChunkCoord coord, FilmChunkUse use)
    {
        var data = Chunk(coord.X, coord.Y, coord.Z);
        var cells = new ushort[WorldConstants.BlocksPerChunk];
        var looks = new SortedDictionary<int, FilmCellLook>();
        ushort filler = KeyIndex(Filler);
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int z = 0; z < Size; z++)
                {
                    int i = WorldConstants.LocalIndex(x, y, z);
                    var id = data.Get(x, y, z);
                    if (Hidden((coord.X * Size) + x, (coord.Y * Size) + y, (coord.Z * Size) + z))
                    {
                        cells[i] = filler;
                        continue;
                    }

                    if (id.IsAir)
                    {
                        continue;
                    }

                    cells[i] = KeyIndex(_content.BlockById(id)!.Key);
                    var (tint, glow) = data.GetModifierLocal(i);
                    var look = new FilmCellLook(data.GetShapeLocal(i), tint, glow);
                    if (!look.IsPlain)
                    {
                        looks[i] = look;
                    }
                }
            }
        }

        return new FilmChunk(coord, use, cells, looks);
    }

    /// <summary>Whether a cell lies more than three blocks below the ground: caves and ores there are never in the picture.</summary>
    private bool Hidden(int x, int y, int z)
    {
        const int Skin = 3;
        int ground = int.MaxValue;
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                ground = Math.Min(ground, GroundAt(x + dx, z + dz));
            }
        }

        return y < ground - Skin;
    }

    private readonly Dictionary<(int X, int Z), int> _ground = new();

    /// <summary>The top of the solid ground of a column as it was generated (a carved hollow lowers it), not of a tree on it.</summary>
    private int GroundAt(int x, int z)
    {
        if (_ground.TryGetValue((x, z), out int ground))
        {
            return ground;
        }

        int y = _generator.SurfaceHeight(_planet, x, z);
        for (int open = y; open > y - 24; open--)
        {
            if (BlockAt(x, open, z) is not { Solid: true })
            {
                y = open - 1; // a mouth of a cave: everything down to its floor can be seen
            }
        }

        return _ground[(x, z)] = y;
    }

    private BlockDefinition? BlockAt(int x, int y, int z)
        => _content.BlockById(Chunk(x >> 4, y >> 4, z >> 4).Get(x & 15, y & 15, z & 15));

    private ChunkData Chunk(int x, int y, int z)
    {
        var coord = new ChunkCoord(x, y, z);
        if (!_chunks.TryGetValue(coord, out var chunk))
        {
            _chunks[coord] = chunk = _generator.Generate(_planet, coord);
            foreach (var (at, key) in FilmViews.Dressing())
            {
                if (WorldConstants.WorldToChunk(at) == coord && _content.BlockById(chunk.Get(at.X & 15, at.Y & 15, at.Z & 15)) is not { Solid: true, Category: not "flora" })
                {
                    chunk.Set(at.X & 15, at.Y & 15, at.Z & 15, _content.GetBlock(key)!.NumericId);
                }
            }
        }

        return chunk;
    }

    private ushort KeyIndex(string key)
    {
        if (!_indexes.TryGetValue(key, out ushort index))
        {
            _indexes[key] = index = (ushort)_keys.Count;
            _keys.Add(key);
        }

        return index;
    }

    /// <summary>A giant tree stands where the town will be, and its crown would hang over the roofs without its trunk. It is not in the
    /// set at all: the shore and the landing do not miss it.</summary>
    private void FellTheGiant()
    {
        Vector3i low = new(961, 70, 246), high = new(986, 140, 271);
        bool Giant(Vector3i at) => BlockAt(at.X, at.Y, at.Z)?.Key is "giant_log" or "giant_leaves";
        var trunk = Enumerable.Range(low.Y, high.Y - low.Y).Select(y => new Vector3i(973, y, 256)).Where(Giant).ToList();
        if (trunk.Count == 0)
        {
            _log("no giant tree stands in the town any more: FellTheGiant can go");
            return;
        }

        var tree = FilmGrowth.Group(trunk[0], low, high, Giant);
        foreach (var at in tree)
        {
            Chunk(at.X >> 4, at.Y >> 4, at.Z >> 4).Set(at.X & 15, at.Y & 15, at.Z & 15, default);
        }

        _log($"the giant tree of the town's place: {tree.Count} cells taken out");
    }

    /// <summary>The colours and the air of the world, by the rules the server uses when it loads a world.</summary>
    private FilmWorld World()
    {
        const long Seed = ShowcaseMotif.WorldSeed;
        const string Body = ShowcaseMotif.BodyId;
        int generation = ShowcaseMotif.Generation;
        int sky = AtmosphereTints.SkyRgb(Seed, Body, _planet, generation);
        double air = _planet.AtmosphereDensity ?? (0.2 + ((((uint)AtmosphereTints.StableHash(Body) ^ (uint)Seed) & 0xFFFFu) / 65535.0 * 0.6));
        var mist = MistProfiles.For(Seed, Body, _planet, air, airless: false, _generator.SurfaceAltitudes(_planet), generation);
        bool toxic = WorldTraits.For(_planet, WorldGenerator.RosterSeedFor(Seed, Body), generation).ToxicWater;
        var (water, mode) = FluidTints.ForWorld(Seed, Body, _planet, generation, toxic);
        return new FilmWorld
        {
            TerrainGeneration = generation,
            Seed = Seed,
            PlanetType = _planet.Key,
            BodyId = Body,
            FloraKey = ShowcaseMotif.FloraKey,
            Circumference = ShowcaseMotif.Circumference,
            SeaLevel = _generator.SeaLevel(_planet),
            SkyRgb = sky,
            CloudRgb = AtmosphereTints.CloudRgb(Seed, Body, _planet, sky, generation),
            FloraRgb = FloraTints.ForWorld(Seed, Body, generation, _planet),
            WaterRgb = water,
            WaterMode = (int)mode,
            MistRgb = mist.ColorRgb,
            CloudDensity = (float)_planet.CloudDensity,
            AirDensity = (float)air,
            MistAmount = mist.Amount,
            MistWispiness = mist.Wispiness,
            CloudBaseY = mist.CloudBaseY,
            CloudTopY = mist.CloudTopY,
        };
    }
}
