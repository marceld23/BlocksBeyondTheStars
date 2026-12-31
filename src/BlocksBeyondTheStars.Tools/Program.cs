// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;

// BlocksBeyondTheStars server tools — a small CLI for hosts and developers: validate content,
// inspect a world, and create backups without starting the full server (§19).

if (args.Length == 0)
{
    PrintUsage();
    return 1;
}

try
{
    switch (args[0].ToLowerInvariant())
    {
        case "validate":
            return ValidateContent(args.Length > 1 ? args[1] : "data");

        case "info":
            RequireArgs(args, 3, "info <savesRoot> <worldName>");
            return WorldInfo(args[1], args[2]);

        case "steps":
            RequireArgs(args, 3, "steps <savesRoot> <worldName> [playerId]");
            return StepTimes(args[1], args[2], args.Length > 3 ? args[3] : null);

        case "backup":
            RequireArgs(args, 3, "backup <savesRoot> <worldName>");
            return Backup(args[1], args[2]);

        case "export-pack":
            RequireArgs(args, 4, "export-pack <savesRoot> <worldName> <outFile>");
            return ExportPack(args[1], args[2], args[3]);

        case "import-pack":
            RequireArgs(args, 4, "import-pack <savesRoot> <worldName> <inFile> [dataDir]");
            return ImportPack(args[1], args[2], args[3], args.Length > 4 ? args[4] : "data");

        case "layers":
            RequireArgs(args, 3, "layers <seed> <planetType> [--circumference N] [--generation N] [--body id] [--start] [--step N] [--out dir] [--data dir]");
            return ExportLayers(args);

        case "giantship":
            return BlocksBeyondTheStars.Tools.GiantShipTool.Run(args);

        case "plain-structure":
            return BlocksBeyondTheStars.Tools.PlainStructureTool.Run(args);

        case "filmset":
            return BlocksBeyondTheStars.Tools.FilmSetTool.Run(args);

        default:
            PrintUsage();
            return 1;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}

static void PrintUsage()
{
    Console.WriteLine("BlocksBeyondTheStars Tools");
    Console.WriteLine("Usage:");
    Console.WriteLine("  BlocksBeyondTheStars.Tools validate [dataDir]          Validate data-driven content definitions");
    Console.WriteLine("  BlocksBeyondTheStars.Tools info <savesRoot> <world>    Show world metadata and stats");
    Console.WriteLine("  BlocksBeyondTheStars.Tools steps <savesRoot> <world> [player]  When each story step was through, in time played");
    Console.WriteLine("  BlocksBeyondTheStars.Tools backup <savesRoot> <world>  Create a consistent world backup");
    Console.WriteLine("  BlocksBeyondTheStars.Tools export-pack <savesRoot> <world> <outFile>          Export admin content pack");
    Console.WriteLine("  BlocksBeyondTheStars.Tools import-pack <savesRoot> <world> <inFile> [dataDir]  Import & validate a content pack");
    Console.WriteLine("  BlocksBeyondTheStars.Tools layers <seed> <planetType> [--circumference N] [--generation N] [--body id] [--start] [--step N] [--out dir] [--data dir]");
    Console.WriteLine("                                                         Write a body's terrain layers as PNG images (developer view)");
    Console.WriteLine("  BlocksBeyondTheStars.Tools giantship <key|file.json> [--data dir] [--check] [--setting intact|planet|space] [--seed N] [--airless] [--turns N] [--out file.json]");
    Console.WriteLine("                                                         Check a giant ship; write it intact or as a wreck (a template preview.py renders)");
    Console.WriteLine("  BlocksBeyondTheStars.Tools plain-structure <bundle dir> [--data dir] [--based-on key] [--out file.json]");
    Console.WriteLine("                                                         Is the look of new worlds in an exported building? Write its plain plan");
    Console.WriteLine("  BlocksBeyondTheStars.Tools filmset bake|check|view ...");
    Console.WriteLine("                                                         The landscape of the first-start film: bake it, check every camera, look through one");
    Console.WriteLine("Set BBS_DATABASE_PROVIDER=postgresql and BBS_POSTGRES_CONNECTION_STRING for hosted PostgreSQL worlds.");
}

static void RequireArgs(string[] args, int count, string usage)
{
    if (args.Length < count)
    {
        throw new ArgumentException($"Usage: {usage}", nameof(args));
    }
}

// #3566: the geography package's whole-planet view — height, water, valley depth, fresh-water and coast distance, biomes.
static int ExportLayers(string[] args)
{
    string Option(string name, string fallback)
    {
        int at = Array.IndexOf(args, name);
        return at > 0 && at + 1 < args.Length ? args[at + 1] : fallback;
    }

    long seed = long.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
    var content = ContentLoader.LoadFromDirectory(Option("--data", "data"));
    var planet = content.GetPlanet(args[2]) ?? throw new ArgumentException($"Unknown planet type '{args[2]}'.", nameof(args));
    int circumference = int.Parse(Option("--circumference", "6000"), System.Globalization.CultureInfo.InvariantCulture);
    int generation = int.Parse(Option("--generation", BlocksBeyondTheStars.Shared.World.WorldDescription.CurrentTerrainGeneration.ToString(
        System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.CultureInfo.InvariantCulture);
    int step = int.Parse(Option("--step", Math.Max(1, circumference / 512).ToString(System.Globalization.CultureInfo.InvariantCulture)),
        System.Globalization.CultureInfo.InvariantCulture);
    string outDir = Option("--out", "layers");

    var generator = new BlocksBeyondTheStars.WorldGeneration.WorldGenerator(seed, content);
    generator.SetContinentsEnabled(true);
    generator.SetLavaCoreVolcanoes(true);
    generator.SetTerrainGeneration(generation);
    string body = Option("--body", "sys0-p1");
    generator.SetStartBody(args.Contains("--start") ? body : null); // #4549: a start planet's landscape is always an average one
    generator.SetWorldMode(circumference, planet.Cratered, landingPads: null, body);
    Console.WriteLine($"  landscape: {generator.LandscapeOf(planet)}");
    Directory.CreateDirectory(outDir);
    foreach (var (layer, png) in BlocksBeyondTheStars.WorldGeneration.TerrainLayerExport.Render(generator, planet, circumference, step))
    {
        string path = Path.Combine(outDir, $"{planet.Key}-{seed}-{layer}.png");
        File.WriteAllBytes(path, png);
        Console.WriteLine($"  {path}");
    }

    return 0;
}

static int ValidateContent(string dataDir)
{
    var content = ContentLoader.LoadFromDirectory(dataDir); // throws on validation failure
    Console.WriteLine($"OK — content is valid:");
    Console.WriteLine($"  Blocks:       {content.Blocks.Count}");
    Console.WriteLine($"  Items:        {content.Items.Count}");
    Console.WriteLine($"  Recipes:      {content.Recipes.Count}");
    Console.WriteLine($"  Blueprints:   {content.Blueprints.Count}");
    Console.WriteLine($"  Ship modules: {content.ShipModules.Count}");
    Console.WriteLine($"  Planets:      {content.Planets.Count}");
    return 0;
}

static int WorldInfo(string savesRoot, string world)
{
    var paths = new SaveGamePaths(savesRoot, world);
    var config = ToolConfig(savesRoot, world);
    if (!WorldRepositoryFactory.IsPostgreSql(config) && !File.Exists(paths.DatabaseFile))
    {
        Console.Error.WriteLine($"No world database at {paths.DatabaseFile}");
        return 1;
    }

    using var repo = WorldRepositoryFactory.Create(config, paths);
    repo.Initialize();
    var meta = repo.LoadMetadata();
    Console.WriteLine($"World:        {meta?.WorldName ?? "(unknown)"}");
    Console.WriteLine($"Backend:      {WorldRepositoryFactory.DisplayName(config)}");
    Console.WriteLine($"Seed:         {meta?.Seed}");
    Console.WriteLine($"Start planet: {meta?.DefaultPlanetType}");
    Console.WriteLine($"Save version: {meta?.SaveVersion}");
    Console.WriteLine($"Players:      {repo.ListPlayerIds().Count}");
    if (!WorldRepositoryFactory.IsPostgreSql(config))
    {
        Console.WriteLine($"DB size:      {new FileInfo(paths.DatabaseFile).Length / 1024.0:0.0} KiB");
    }

    return 0;
}

static int StepTimes(string savesRoot, string world, string? player)
{
    var paths = new SaveGamePaths(savesRoot, world);
    if (!WorldRepositoryFactory.IsPostgreSql(ToolConfig(savesRoot, world)) && !File.Exists(paths.DatabaseFile))
    {
        Console.Error.WriteLine($"No world database at {paths.DatabaseFile}");
        return 1;
    }

    using var repo = OpenToolRepository(savesRoot, world);
    return BlocksBeyondTheStars.Tools.StepTimesTool.Run(repo, player, Console.Out);
}

static int Backup(string savesRoot, string world)
{
    var paths = new SaveGamePaths(savesRoot, world);
    var config = ToolConfig(savesRoot, world);
    if (!WorldRepositoryFactory.IsPostgreSql(config) && !File.Exists(paths.DatabaseFile))
    {
        Console.Error.WriteLine($"No world database at {paths.DatabaseFile}");
        return 1;
    }

    using var repo = WorldRepositoryFactory.Create(config, paths);
    repo.Initialize();
    var path = repo.CreateBackup("backup_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
    Console.WriteLine($"Backup created: {path}");
    return 0;
}

static int ExportPack(string savesRoot, string world, string outFile)
{
    using var repo = OpenToolRepository(savesRoot, world);
    repo.Initialize();
    var pack = new BlocksBeyondTheStars.Shared.Missions.ContentPack { Name = world + "-content", Missions = repo.ListMissions().ToList() };
    File.WriteAllText(outFile, System.Text.Json.JsonSerializer.Serialize(pack, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Exported {pack.Missions.Count} missions to {outFile}");
    return 0;
}

static int ImportPack(string savesRoot, string world, string inFile, string dataDir)
{
    if (!File.Exists(inFile))
    {
        Console.Error.WriteLine($"File not found: {inFile}");
        return 1;
    }

    var content = ContentLoader.LoadFromDirectory(dataDir);
    var pack = System.Text.Json.JsonSerializer.Deserialize<BlocksBeyondTheStars.Shared.Missions.ContentPack>(File.ReadAllText(inFile));
    if (pack is null)
    {
        Console.Error.WriteLine("Empty or invalid content pack.");
        return 1;
    }

    using var repo = OpenToolRepository(savesRoot, world);
    repo.Initialize();
    int imported = 0, rejected = 0;
    foreach (var mission in pack.Missions)
    {
        var problems = BlocksBeyondTheStars.Shared.Missions.MissionValidator.Validate(mission, content);
        if (problems.Count > 0)
        {
            rejected++;
            Console.Error.WriteLine($"Rejected '{mission.Id}': {string.Join("; ", problems)}");
            continue;
        }

        repo.SaveMission(mission);
        imported++;
    }

    Console.WriteLine($"Imported {imported}, rejected {rejected}.");
    return rejected == 0 ? 0 : 2;
}

static ServerConfig ToolConfig(string savesRoot, string world)
{
    var config = new ServerConfig();
    config.ApplyEnvironment();
    config.SavesRoot = savesRoot;
    config.WorldName = world;
    return config;
}

static IWorldRepository OpenToolRepository(string savesRoot, string world)
{
    var config = ToolConfig(savesRoot, world);
    return WorldRepositoryFactory.Create(config, new SaveGamePaths(savesRoot, world));
}
