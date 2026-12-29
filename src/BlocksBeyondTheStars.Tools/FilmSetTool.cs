// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Tools;

/// <summary><c>filmset</c>: bakes the landscape of the first-start film and looks at it through the film's cameras, in numbers and
/// letters (docs/developer/INTRO_FILM_SET.md).</summary>
internal static class FilmSetTool
{
    private const string Usage = "filmset bake [--out file] [--disc x,z,r] | check [file] | view x,y,z,yaw,pitch,lens [--town] [--small] [--aspect a] [--columns n] [--file file] | ground x,z[;x,z] [--town] [--file file]   (all: [--data dir])";

    public static int Run(string[] args)
    {
        string file = Option(args, "--file") ?? Option(args, "--out") ?? Path.Combine("client", FilmSet.SourceFolder, FilmSet.FileName);
        var content = ContentLoader.LoadFromDirectory(Option(args, "--data") ?? "data");
        switch (args.Length > 1 ? args[1] : string.Empty)
        {
            case "bake":
                return Bake(content, file, Option(args, "--disc"));
            case "check":
                return Check(content, args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal) ? args[2] : file);
            case "view" when args.Length > 2:
                return View(content, file, args);
            case "ground" when args.Length > 2:
                return Ground(content, file, args);
            default:
                throw new ArgumentException("Usage: " + Usage, nameof(args));
        }
    }

    private static int Bake(GameContent content, string file, string? disc)
    {
        var clock = Stopwatch.StartNew();
        var baker = new FilmSetBaker(content, Console.WriteLine);
        var set = baker.Bake(disc is null ? null : Numbers(disc));
        byte[] bytes = FilmSetFile.Write(set);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllBytes(file + ".new", bytes);
        File.Move(file + ".new", file, overwrite: true);
        Console.WriteLine($"{file}: {bytes.Length / 1024.0:0.0} KB, {set.Chunks.Count} chunks, {set.Keys.Count - 1} blocks, town {set.Town.Count} cells in {set.TownSteps} steps, {clock.Elapsed.TotalSeconds:0.0} s");
        return 0;
    }

    /// <summary>Every camera on three screens; 1 when something is wrong with one of them.</summary>
    private static int Check(GameContent content, string file)
    {
        var set = FilmSetFile.Read(File.ReadAllBytes(file));
        var far = FilmSetBaker.Generator(content);
        var planet = content.GetPlanet(ShowcaseMotif.PlanetType)!;
        int wrong = 0;
        foreach (bool small in new[] { false, true })
        {
            var blocks = new FilmSetBlocks(set, content, small);
            Console.WriteLine($"{(small ? "small" : "full")}: {blocks.DrawnChunks().Count()} chunks drawn, {Faces(blocks) / 1000} k open faces, missing blocks: {(blocks.Missing.Count == 0 ? "none" : string.Join(", ", blocks.Missing))}");
            var framing = new FilmFraming(blocks, (x, z) => far.SurfaceHeight(planet, x, z));
            var looks = from camera in FilmSetBaker.Cameras().ToList().AsParallel().AsOrdered()
                        from aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f }
                        select (camera.Name, Aspect: aspect, Seen: framing.Look(camera.Frame, aspect, camera.Town));
            foreach (var (name, aspect, seen) in looks)
            {
                bool bad = seen.Inside != FilmCellKind.Air || seen.EdgeSeen(small ? FilmViews.SmallReach : FilmViews.Reach);
                wrong += bad ? 1 : 0;
                Console.WriteLine($"  {(bad ? "!!" : "ok")} {name} {aspect:0.00}: {seen}");
            }
        }

        return wrong == 0 ? 0 : 1;
    }

    /// <summary>The faces of ground and crowns that touch something one can look through: what the mesher starts from.</summary>
    private static int Faces(FilmSetBlocks blocks)
    {
        const int size = WorldConstants.ChunkSize;
        int open = 0;
        foreach (var c in blocks.DrawnChunks())
        {
            for (int i = 0; i < size * size * size; i++)
            {
                int x = (c.X * size) + (i % size), y = (c.Y * size) + (i / size % size), z = (c.Z * size) + (i / size / size);
                if (blocks.KindAt(x, y, z, false) is FilmCellKind.Ground or FilmCellKind.Leaves)
                {
                    open += Open(x + 1, y, z) + Open(x - 1, y, z) + Open(x, y + 1, z) + Open(x, y - 1, z) + Open(x, y, z + 1) + Open(x, y, z - 1);
                }
            }
        }

        return open;

        int Open(int x, int y, int z) => blocks.KindAt(x, y, z, false) is FilmCellKind.Air or FilmCellKind.Water or FilmCellKind.Plant ? 1 : 0;
    }

    private static int View(GameContent content, string file, string[] args)
    {
        var set = FilmSetFile.Read(File.ReadAllBytes(file));
        var far = FilmSetBaker.Generator(content);
        var planet = content.GetPlanet(ShowcaseMotif.PlanetType)!;
        var framing = new FilmFraming(new FilmSetBlocks(set, content, args.Contains("--small")), (x, z) => far.SurfaceHeight(planet, x, z));
        float aspect = Option(args, "--aspect") is { } a ? float.Parse(a, CultureInfo.InvariantCulture) : 16f / 9f;
        foreach (string view in args[2].Split(';'))
        {
            float[] n = Numbers(view);
            var frame = new FilmFrame(new Vector3(n[0], n[1], n[2]), FilmLens.Way(n[3], n[4]), n[5], null, Vector3.UnitZ, 0f);
            var seen = framing.Look(frame, aspect, args.Contains("--town"), Option(args, "--columns") is { } c ? int.Parse(c, CultureInfo.InvariantCulture) : 110);
            Console.WriteLine($"{view}: {seen}");
            Console.WriteLine(seen.Picture());
        }

        return 0;
    }

    /// <summary>What stands on some places of the set, from the top down to the solid ground.</summary>
    private static int Ground(GameContent content, string file, string[] args)
    {
        var blocks = new FilmSetBlocks(FilmSetFile.Read(File.ReadAllBytes(file)), content);
        foreach (string place in args[2].Split(';'))
        {
            float[] n = Numbers(place);
            var seen = new List<string>();
            for (int y = 200; y > 40; y--)
            {
                var kind = blocks.KindAt((int)n[0], y, (int)n[1], args.Contains("--town"));
                if (kind != FilmCellKind.Air)
                {
                    seen.Add($"{y} {kind} {blocks.KeyAt((int)n[0], y, (int)n[1])}".TrimEnd());
                }

                if (kind is FilmCellKind.Ground or FilmCellKind.Outside)
                {
                    break;
                }
            }

            Console.WriteLine($"{place}: {string.Join(", ", seen)}");
        }

        return 0;
    }

    private static float[] Numbers(string text) => text.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray();

    private static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
