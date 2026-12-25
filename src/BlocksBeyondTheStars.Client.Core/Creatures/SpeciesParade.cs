// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How an animal of the parade is held for its picture.</summary>
    public enum ParadePose
    {
        /// <summary>Standing on the ground.</summary>
        Stand,

        /// <summary>A flier on the ground with its wings folded.</summary>
        Perch,

        /// <summary>A flier in the air, a little above the ground.</summary>
        Fly,

        /// <summary>A swimmer, held a little above the ground (there is no water to put it in).</summary>
        Swim,
    }

    /// <summary>
    /// A fixed row of animals for look checks: rolled land animals of several planet themes, birds, swimmers, cave
    /// animals, the special body plans and some authored ones, always the same for the same content and generator. The
    /// recorder shows them one by one (<c>ClipSpec.parade</c>), so two builds — or the old and the new body
    /// in one build — can be laid side by side. Nothing here reaches a world: the species are rolled with the server's own
    /// generator and turned into the wire form (<see cref="ToNet"/>) the client's builder reads.
    /// </summary>
    public static class SpeciesParade
    {
        /// <summary>The world seed the row is rolled from.</summary>
        public const long WorldSeed = 20261225;

        /// <summary>How many worlds of one theme are looked through for an animal that fits.</summary>
        private const int WorldsTried = 60;

        /// <summary>The planet types that send two land animals each.</summary>
        private static readonly string[] LandThemes = { "savanna", "jungle", "desert", "tundra", "boreal", "meadowlands", "crystal_living", "fungal" };

        /// <summary>One animal of the row.</summary>
        public sealed class Entry
        {
            public Entry(string key, CreatureSpecies species, string planet, long worldSeed, ParadePose pose)
            {
                Key = key;
                Species = species;
                Planet = planet;
                WorldSeed = worldSeed;
                Pose = pose;
            }

            /// <summary>The name a manifest asks for it by, e.g. <c>savanna_1</c>, <c>bird_2</c>, <c>cow</c>.</summary>
            public string Key { get; }

            public CreatureSpecies Species { get; }

            /// <summary>The planet type it was rolled on — the theme its hide follows.</summary>
            public string Planet { get; }

            public long WorldSeed { get; }

            public ParadePose Pose { get; }
        }

        /// <summary>The whole row in its order.</summary>
        public static IReadOnlyList<Entry> All(GameContent content)
        {
            var row = new List<Entry>();
            AddLand(row, content);
            AddRolled(row, content, "bird_1", "jungle", ParadePose.Perch, IsBird);
            AddRolled(row, content, "bird_2", "boreal", ParadePose.Perch, IsBird);
            AddRolled(row, content, "bird_3", "karst", ParadePose.Fly, IsBird);
            AddRolled(row, content, "swimmer_1", "coral_sea", ParadePose.Swim, sp => IsStandard(sp, CreatureHabitat.Water));
            AddRolled(row, content, "swimmer_2", "ocean", ParadePose.Swim, sp => IsStandard(sp, CreatureHabitat.Water));
            AddRolled(row, content, "cave_1", "karst", ParadePose.Stand, sp => IsStandard(sp, CreatureHabitat.Cave));
            AddRolled(row, content, "cave_2", "fungal", ParadePose.Stand, sp => IsStandard(sp, CreatureHabitat.Cave));
            AddRolled(row, content, "titan", "savanna", ParadePose.Stand, sp => sp.BodyPlan == CreatureBodyPlan.Titan);
            AddMade(row, content, "arachnid", "badlands", CreatureGenerator.GenerateArachnid);
            AddMade(row, content, "hound", "desert", CreatureGenerator.GenerateScaleHound);
            foreach (string key in new[] { "cat", "monkey", "glitzerpferd", "cow", "sheep", "hai_schwein", "kuh_alien" })
            {
                AddAuthored(row, content, key);
            }

            return row;
        }

        /// <summary>The animals a manifest asks for: their keys in the order asked, or the whole row when it names none.
        /// A key the row does not hold but <c>data/creatures.json</c> does is added; an unknown one is left out and named in
        /// <paramref name="unknown"/>.</summary>
        public static IReadOnlyList<Entry> Pick(GameContent content, IEnumerable<string> keys, out IReadOnlyList<string> unknown)
        {
            var all = All(content);
            var picked = new List<Entry>();
            var missing = new List<string>();
            bool named = false;
            foreach (string key in keys)
            {
                named = true;
                var entry = all.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
                if (entry != null)
                {
                    picked.Add(entry);
                }
                else if (!AddAuthored(picked, content, key))
                {
                    missing.Add(key);
                }
            }

            unknown = missing;
            return named ? picked : all;
        }

        /// <summary>The animal as the server would put it on the wire, at its species' own size, calm and awake.</summary>
        public static NetCreature ToNet(Entry entry)
        {
            var sp = entry.Species;
            string id = "parade_" + entry.Key;
            int animalSeed = CoatVariants.AnimalSeedOf(id);
            var n = new NetCreature
            {
                Id = id,
                SpeciesId = sp.Id,
                AnimalSeed = animalSeed,
                Motion = CreatureMotion.Key(CreatureMotion.ClassOf(sp)),
                Airborne = entry.Pose == ParadePose.Fly,
                Perched = entry.Pose == ParadePose.Perch,
                Glides = CreatureMotion.Glides(sp),
                Hull = sp.MaxHealth,
                HullMax = sp.MaxHealth,
            };
            WriteSpecies(n, sp, entry.Planet, FaunaLooks.WorldLookSeed(entry.WorldSeed, entry.Planet), animalSeed);
            n.Size = n.SpeciesSize;
            return n;
        }

        /// <summary>The species half of the wire message, a copy of the server's own mapping
        /// (<c>CreatureWireMapping.WriteSpecies</c>, internal to the server). A test holds the two together, property by
        /// property, so a new trait cannot be missing here.</summary>
        public static void WriteSpecies(NetCreature n, CreatureSpecies sp, string lookPlanet, int lookSeed, int animalSeed)
        {
            n.NameKey = sp.NameKey;
            n.Name = sp.Name;
            n.Habitat = sp.Habitat.ToString();
            n.Activity = sp.Activity.ToString();
            n.Temperament = sp.Temperament.ToString();
            n.SpeciesSize = sp.Size;
            WriteBody(n, sp);
            WriteHeadAndTail(n, sp);
            WriteLook(n, sp, lookPlanet, lookSeed);
            WriteCoat(n, sp, animalSeed);
            n.VoiceSeed = sp.VoiceSeed;
            n.Voices = sp.Voices?.Encode() ?? string.Empty;
        }

        private static void WriteBody(NetCreature n, CreatureSpecies sp)
        {
            n.BodyPlan = sp.BodyPlan.ToString();
            n.Legs = sp.Legs;
            n.Arms = sp.Arms;
            n.HasWings = sp.HasWings;
            n.HasTail = sp.HasTail;
            n.BodySegments = sp.BodySegments;
            n.Tentacles = sp.Tentacles;
            n.HasGasSac = sp.HasGasSac;
            n.HasFins = CreatureMotion.HasFins(sp);
            n.HasClaws = sp.HasClaws;
            n.DorsalFins = Math.Clamp(sp.DorsalFins, 0, 2);
            n.Sparkles = sp.Sparkles;
            n.BitesInChunks = CreatureReach.BitesInChunks(sp);
            n.Heads = Math.Max(1, sp.Heads);
            n.WingPairs = Math.Max(1, sp.WingPairs);
            n.FinPairs = Math.Max(1, sp.FinPairs);
        }

        private static void WriteHeadAndTail(NetCreature n, CreatureSpecies sp)
        {
            n.Horns = sp.Horns;
            n.HasCrest = sp.HasCrest;
            n.EyeStalks = sp.EyeStalks;
            n.NeckLength = sp.NeckLength;
            n.HasTrunk = sp.HasTrunk;
            n.HeadShape = sp.HeadShape.ToString();
            n.HeadRatio = sp.HeadRatio > 0f ? sp.HeadRatio : 1f;
            n.EarStyle = sp.EarStyle.ToString();
            n.SnoutLength = sp.SnoutLength;
            n.SnoutStyle = sp.SnoutStyle.ToString();
            n.HasTeeth = sp.HasTeeth;
            n.BeakStyle = sp.BeakStyle.ToString();
            n.BeakLength = sp.BeakLength;
            n.BeakRgb = sp.BeakRgb;
            n.HasComb = sp.HasComb;
            n.TailFluke = sp.TailFluke;
            n.Antennae = Math.Clamp(sp.Antennae, 0, 4);
        }

        private static void WriteLook(NetCreature n, CreatureSpecies sp, string lookPlanet, int lookSeed)
        {
            n.ColorRgb = sp.ColorRgb;
            n.BellyRgb = sp.BellyRgb;
            n.Glows = sp.Glows;
            n.Eyes = sp.Eyes;
            n.EyeRgb = sp.EyeRgb;
            n.Hide = sp.Hide ?? string.Empty;
            n.LookPlanet = sp is { LookPlanet: { Length: > 0 } } ? sp.LookPlanet : lookPlanet;
            n.LookSeed = sp.LookSeed != 0 ? sp.LookSeed : lookSeed;
        }

        private static void WriteCoat(NetCreature n, CreatureSpecies sp, int animalSeed)
        {
            if (CoatVariants.Pick(sp.Coats, animalSeed) is not { } coat)
            {
                return;
            }

            n.ColorRgb = coat.BodyRgb;
            n.BellyRgb = coat.BellyRgb;
            if (coat.Hide.Length > 0)
            {
                n.Hide = coat.Hide;
            }

            n.CoatPattern = coat.Pattern.Length > 0 ? coat.Pattern : CoatVariants.PlainPattern;
            n.CoatPatternRgb = coat.PatternRgb;
            n.CoatMask = CoatVariants.MaskVariant(animalSeed);
        }

        private static bool IsStandard(CreatureSpecies sp, CreatureHabitat habitat)
            => sp.BodyPlan == CreatureBodyPlan.Standard && sp.Habitat == habitat;

        private static bool IsBird(CreatureSpecies sp) => IsStandard(sp, CreatureHabitat.Air) && sp.HasWings && sp.Legs > 0;

        /// <summary>Two land animals from every theme, each with an outline no earlier one has (legs, segments, wings, horns,
        /// crest, tail), so the row is not a herd.</summary>
        private static void AddLand(List<Entry> row, GameContent content)
        {
            var outlines = new HashSet<(int, int, bool, bool, bool, bool)>();
            foreach (string theme in LandThemes)
            {
                for (int i = 1; i <= 2; i++)
                {
                    AddRolled(row, content, theme + "_" + i, theme, ParadePose.Stand, sp => IsStandard(sp, CreatureHabitat.Land)
                        && outlines.Add((sp.Legs, sp.BodySegments, sp.HasWings, sp.Horns > 0, sp.HasCrest, sp.HasTail)));
                }
            }
        }

        /// <summary>The first animal that <paramref name="fits"/> on the worlds of a type, looked through from
        /// <see cref="WorldSeed"/> on; nothing when none does (the type may be missing from a content pack).</summary>
        private static void AddRolled(List<Entry> row, GameContent content, string key, string planetKey, ParadePose pose, Func<CreatureSpecies, bool> fits)
        {
            var planet = content.GetPlanet(planetKey);
            if (planet == null)
            {
                return;
            }

            for (int world = 0; world < WorldsTried; world++)
            {
                long seed = WorldSeed + world;
                foreach (var sp in CreatureGenerator.GenerateRoster(planet, seed, WorldDescription.CurrentTerrainGeneration))
                {
                    if (fits(sp))
                    {
                        row.Add(new Entry(key, sp, planetKey, seed, pose));
                        return;
                    }
                }
            }
        }

        private static void AddMade(List<Entry> row, GameContent content, string key, string planetKey, Func<PlanetType, long, CreatureSpecies> make)
        {
            var planet = content.GetPlanet(planetKey);
            if (planet != null)
            {
                row.Add(new Entry(key, make(planet, WorldSeed), planetKey, WorldSeed, ParadePose.Stand));
            }
        }

        /// <summary>An animal of <c>data/creatures.json</c> on its first home, or on a meadow world when it has none; false
        /// for an unknown key and for a giant (those never join a roster).</summary>
        private static bool AddAuthored(List<Entry> row, GameContent content, string key)
        {
            if (!content.AuthoredCreatures.TryGetValue(key, out var record))
            {
                return false;
            }

            string planetKey = record.Homes is { Count: > 0 } homes ? homes[0] : "meadowlands";
            var planet = content.GetPlanet(planetKey);
            var species = planet == null ? null : CreatureGenerator
                .GenerateRoster(planet, WorldSeed, WorldDescription.CurrentTerrainGeneration, new[] { record })
                .LastOrDefault(sp => CreatureCoat.IsAuthored(sp.Id));
            if (species == null)
            {
                return false;
            }

            var pose = species.Habitat == CreatureHabitat.Water ? ParadePose.Swim
                : species.Habitat == CreatureHabitat.Air ? ParadePose.Perch : ParadePose.Stand;
            row.Add(new Entry(key.ToLowerInvariant(), species, planetKey, WorldSeed, pose));
            return true;
        }
    }
}
