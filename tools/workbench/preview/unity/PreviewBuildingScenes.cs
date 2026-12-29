// Preview tool (tools/workbench, never part of the game): the pinned scenes of the group "buildings" and how each building is made.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>The ground a scene stands on. Bare = nothing around it: a station in space, or the underground parts of a building.</summary>
    internal enum SceneGround
    {
        Grass,
        Sand,
        Snow,
        Alien,
        Stone,
        Bare,
    }

    /// <summary>A building as blocks, and the part of its box the cameras look at (all of it unless the scene says otherwise).</summary>
    internal sealed class SceneBuild
    {
        public BuiltStructure Blocks;

        /// <summary>Local columns x0, z0, x1, z1 (ends included); null = where the blocks above the ground are.</summary>
        public (int X0, int Z0, int X1, int Z1)? Focus;
    }

    /// <summary>One pinned scene. Key, seed, ground and side never change: they make two runs comparable.</summary>
    internal sealed class BuildingScene
    {
        public string Key;
        public SceneGround Ground = SceneGround.Grass;

        /// <summary>The side the pictures are taken from, seen from above: 0 = -Z, 1 = +Z, 2 = -X, 3 = +X.</summary>
        public int Side;

        /// <summary>The camera stands aside of the front on the other hand than usual, where something would hide the building.</summary>
        public bool OtherHand;

        /// <summary>Where a visitor stands inside (local cell, the feet); null = at the arrival marker, if there is one.</summary>
        public (int X, int Y, int Z)? Inside;

        public Func<BuildingForge, SceneBuild> Build;
    }

    /// <summary>
    /// Makes the buildings of the scenes with the game's own generators. The terrain generation is handed over HERE and nowhere else
    /// (<see cref="Hand{T}"/> for requests and plans, <see cref="Make{T}"/> for generators that are called directly), so a new switch of the
    /// generators has one place to go to.
    /// </summary>
    internal sealed class BuildingForge
    {
        /// <summary>From this terrain generation on the buildings may have the refined look.</summary>
        private const int RefinedGeneration = 64;

        /// <summary>Knows where a module's door is; not public.</summary>
        private static readonly Type Planner = typeof(SettlementPlanBaker).Assembly.GetType("BlocksBeyondTheStars.WorldGeneration.SettlementPlanBuilder", throwOnError: true);

        private const long Seed = 20261229;
        private const int HouseColour = 0xC8553D;

        private readonly GameContent _content;
        private readonly int _generation;
        private readonly List<StructureTemplate> _modules;

        public BuildingForge(GameContent content, int generation)
        {
            _content = content;
            _generation = generation;
            _modules = content.SettlementTemplates.Where(t => t.IsModule).ToList();
        }

        public static string SurfaceOf(SceneGround ground) => ground switch
        {
            SceneGround.Sand => "sand",
            SceneGround.Snow => "snow",
            SceneGround.Alien => "alien_grass",
            SceneGround.Stone or SceneGround.Bare => "stone",
            _ => "grass",
        };

        public static string PlanetOf(SceneGround ground) => ground switch
        {
            SceneGround.Sand => "desert",
            SceneGround.Snow => "tundra",
            SceneGround.Alien => "corrupted",
            _ => "varied",
        };

        /// <summary>Whatever a generator's request or plan calls the world's generation, it gets it; what it does not know stays unset.</summary>
        private T Hand<T>(T to)
        {
            foreach (string name in new[] { "Generation", "TerrainGeneration" })
            {
                Reach.TrySet(to, name, _generation);
            }

            if (Reach.TryGet(to, "Look", out var look) && look is bool)
            {
                Reach.TrySet(to, "Look", _generation >= RefinedGeneration);
            }

            return to;
        }

        /// <summary>Calls a generator that has no source. A parameter named after the generation gets it, others that are not given keep their
        /// defaults, and a plain "look" says whether the generation has the refined one. This way the tool also compiles and runs against an
        /// older generator that asks for neither.</summary>
        private T Make<T>(Type generator, string method, params object[] given)
        {
            static bool IsGeneration(ParameterInfo p) => p.ParameterType == typeof(int) && (p.Name == "terrainGeneration" || p.Name == "generation");
            object Rest(ParameterInfo p) => IsGeneration(p) ? _generation : p.ParameterType == typeof(bool) && p.Name == "look" ? _generation >= RefinedGeneration : p.DefaultValue;
            var fits = generator.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == method).Select(m => (Method: m, Ps: m.GetParameters()))
                .Where(m => m.Ps.Length >= given.Length && given.Select((g, i) => g == null ? !m.Ps[i].ParameterType.IsValueType : m.Ps[i].ParameterType.IsInstanceOfType(g)).All(ok => ok)
                    && m.Ps.Skip(given.Length).All(p => p.HasDefaultValue || IsGeneration(p)))
                .OrderByDescending(m => m.Ps.Any(IsGeneration)).ThenBy(m => m.Ps.Length).ToList();
            if (fits.Count == 0)
            {
                throw new MissingMethodException(generator.Name, method);
            }

            var call = fits[0];
            var args = call.Ps.Select((p, i) => i < given.Length ? given[i] : Rest(p)).ToArray();
            try
            {
                return (T)call.Method.Invoke(null, args);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                throw new InvalidOperationException($"{generator.Name}.{method}: {e.InnerException}", e.InnerException);
            }
        }

        private StructureBuildRequest Request(SceneGround ground, Dictionary<string, string> values)
            => Hand(new StructureBuildRequest(_content, Seed) { Params = values, Surface = SurfaceOf(ground), PlanetType = PlanetOf(ground), AsInWorld = true });

        /// <summary>A building of one of the registered sources; <paramref name="settings"/> as "name=value;name=value".
        /// <paramref name="fromCode"/>: a settlement without any drawn houses, all of them the generator's own.</summary>
        public SceneBuild Source(string key, SceneGround ground, string settings = "", bool fromCode = false)
        {
            var values = settings.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(new[] { '=' }, 2)).ToDictionary(p => p[0], p => p[1]);
            var source = StructureSources.Get(key) ?? throw new ArgumentException("no structure source " + key);
            var known = source.GetParams(_content);
            foreach (string name in values.Keys)
            {
                var param = known.FirstOrDefault(p => p.Key == name) ?? throw new ArgumentException($"{key} has no parameter {name}");
                if (!param.TryNormalize(values[name], out _))
                {
                    throw new ArgumentException($"{key}: {name} cannot be '{values[name]}'");
                }
            }

            var request = Request(ground, values);
            request.AsEntry = fromCode;
            return new SceneBuild { Blocks = source.Build(request) };
        }

        /// <summary>A single house of a village, town or city on its lot, its door to the street in front of it.</summary>
        public SceneBuild House(string module, string tier, SceneGround ground) => Street(tier, ground, 0, new[] { module });

        /// <summary>Houses side by side along a street (two rows back to back when there is a second one), as a settlement's plan bakes them.</summary>
        public SceneBuild Street(string tier, SceneGround ground, int gap, params string[][] rows)
        {
            const int margin = 4, street = 4;
            var found = rows.Select(r => r.Select(Module).ToList()).ToList();
            int width = found.Max(r => r.Sum(m => Size(m).W + gap) - gap) + (2 * margin);
            int depth = found.Sum(r => r.Max(m => Size(m).L));
            bool twoStreets = rows.Length > 1;
            int length = depth + (rows.Length * street) + (2 * margin) + (twoStreets ? 2 : 0);
            var plan = Hand(new SettlementPlan(width, length)
            {
                Revision = SettlementPlan.RevisionFor(_generation), Colour = HouseColour, Dressing = StructureKit.DressingDefault, PlazaX = 1, PlazaZ = 1,
            });
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < length; z++)
                {
                    bool road = z < street || (twoStreets && z >= length - street);
                    plan.Set(x, z, road ? SettlementPlan.Lane : SettlementPlan.Yard, 0);
                }
            }

            int front = street + 1;
            Row(plan, found[0], margin, front, gap, toBack: false);
            if (twoStreets)
            {
                Row(plan, found[1], margin, length - street - 1, gap, toBack: true);
            }

            long seed = SeedFor(ground == SceneGround.Alien);
            var baked = Make<SettlementStructure>(typeof(SettlementPlanBaker), "Bake", plan, tier, false, seed, SurfaceOf(ground), _content, _modules);
            var lots = plan.Lots;
            return new SceneBuild
            {
                Blocks = From(baked, 0, null),
                Focus = (lots.Min(l => l.X), lots.Min(l => l.Z), lots.Max(l => l.X + l.W - 1), lots.Max(l => l.Z + l.L - 1)),
            };
        }

        /// <summary>One district of a big city as the city generator sets it, without the streets and the city wall round it.</summary>
        public SceneBuild District(string key, bool paris)
        {
            var module = _modules.FirstOrDefault(m => m.Key == key) ?? throw new ArgumentException("no district " + key);
            var layout = new CityLayoutSpec(1, module.Width, 4, module.Height + 2, new[] { LetterOf(module.Function) });
            var materials = paris ? ModuleMaterials.FromPalette(_content, Paris) : null;
            var city = CityGenerator.Generate(Seed, _content, Array.Empty<CityGenerator.OpenZone>(), composition: new List<string> { key }, warn: w => UnityEngine.Debug.LogWarning("[Preview] " + w),
                layout: layout, kitModules: _modules, terrainGeneration: _generation, materials: materials);
            return new SceneBuild { Blocks = From(city, 0, null, (city.Width - module.Width) / 2) };
        }

        /// <summary>A broken guide tower of the coast.</summary>
        public SceneBuild GuideTower(string key)
        {
            var template = _content.SpsTowers.First(t => t.Key == key);
            var tower = Make<LandmarkLayout>(typeof(SpsTowerGenerator), "Build", template, Seed, 0, _content, "grass", true, false, // in air, without a guard post
                SpsTowerGenerator.RuinRevisionFor(_generation));
            return new SceneBuild { Blocks = From(tower.Structure, tower.GroundRow, tower.IsCavity) };
        }

        /// <summary>The hall of a big city: one platform, the track in the street before it.</summary>
        public SceneBuild StreetHall()
            => new SceneBuild { Blocks = From(Make<SettlementStructure>(typeof(RailStationGenerator), "Generate", 0, _content, RailHallPlatforms.High, true), 0, null) };

        /// <summary>A station as the server composes it: its kit's purpose and a colour of its own.</summary>
        public SceneBuild Station(string kit, string purpose, int colour)
        {
            var s = StationKitComposer.Compose(_content.KitByKey(kit), key => _content.TemplateByKey(StructureKit.KindStation, key), Seed, _content, out _, out string failure,
                purpose, colour, _generation) ?? throw new InvalidOperationException(kit + ": " + failure);
            return new SceneBuild { Blocks = From(s) };
        }

        /// <summary>A station drawn as a whole.</summary>
        public SceneBuild WholeStation(string key)
            => new SceneBuild { Blocks = From(Make<StationStructure>(typeof(StationGenerator), "FromTemplate", _content.StationTemplateByKey(key), _content)) };

        private static BuiltStructure From(StationStructure s)
        {
            var b = new BuiltStructure("preview", s.Width, s.Height, s.Length);
            for (int x = 0; x < b.Width; x++)
            {
                for (int y = 0; y < b.Height; y++)
                {
                    for (int z = 0; z < b.Length; z++)
                    {
                        var (tint, glow) = s.GetModifier(x, y, z);
                        b.Set(x, y, z, s.Get(x, y, z), tint, glow, s.GetShape(x, y, z));
                    }
                }
            }

            return b;
        }

        /// <summary>A labyrinth as it stands in a world: fallen.</summary>
        public SceneBuild FallenMaze(string key)
        {
            var site = _content.CivilizationTemplates.First(t => t.Key == key);
            var built = SourceTemplates.Build(site, _content, Seed, "grass", null, _generation, out string failure) ?? throw new InvalidOperationException(failure);
            var maze = BuiltConverters.ToLandmarkLayout(built, site, Seed, _content, "grass", LandmarkGenerator.RuinRevisionFor(_generation),
                new RuinOptions { Overgrowth = false }, look: _generation >= RefinedGeneration);
            return new SceneBuild { Blocks = From(maze.Structure, maze.GroundRow, maze.IsCavity) };
        }

        public SceneBuild GuardianStation() => new SceneBuild { Blocks = From(Make<SettlementStructure>(typeof(GuardianStationGenerator), "Generate", 0, _content), 0, null) };

        private static readonly Dictionary<string, string> Paris = new Dictionary<string, string>
        {
            ["wall"] = "concrete#F0E2C0", ["accent"] = "glass#A9C2E0", ["roof"] = "metal_panel#4C6684", ["floor"] = "steel_floor", ["path"] = "concrete#CFC6B0",
        };

        private static string LetterOf(string function) => function switch
        {
            "city_market" => "M",
            "city_hall" => "H",
            "city_garden" => "G",
            "city_tower" => "T",
            "city_plaza" => "P",
            "city_quay" => "Q",
            _ => "R",
        };

        private static void Row(SettlementPlan plan, List<StructureTemplate> row, int x, int line, int gap, bool toBack)
        {
            foreach (var m in row)
            {
                var (w, l, turns) = Size(m);
                plan.Lots.Add(new PlanLot { Module = m.Key, Function = m.Function, X = x, Z = toBack ? line - l : line, Turns = toBack ? (turns + 2) & 3 : turns, W = w, L = l });
                for (int dx = 0; dx < w; dx++)
                {
                    for (int dz = 0; dz < l; dz++)
                    {
                        plan.Set(x + dx, (toBack ? line - l : line) + dz, SettlementPlan.LotColumn, 0);
                    }
                }

                x += w + gap;
            }
        }

        /// <summary>The quarter turns that bring a module's door to the -Z side, and its size then.</summary>
        private static (int W, int L, int Turns) Size(StructureTemplate m)
        {
            object door = Reach.CallOn(Planner, null, "FrontDoor", m);
            int turns = (int)Reach.CallOn(Planner, null, "TurnsBetween", (int)Reach.Get(door, "Item1"), 0);
            return (turns & 1) == 1 ? (m.Length, m.Width, turns) : (m.Width, m.Length, turns);
        }

        private StructureTemplate Module(string key) => _modules.FirstOrDefault(m => m.Key == key) ?? throw new ArgumentException("no module " + key);

        /// <summary>The first seed from the pinned one on whose settlement has these inhabitants.</summary>
        private static long SeedFor(bool alien)
        {
            long seed = Seed;
            while (SettlementPlanner.IsAlien(seed) != alien)
            {
                seed++;
            }

            return seed;
        }

        /// <param name="s">The generator's blocks.</param>
        /// <param name="groundRow">Its row at the height of the ground.</param>
        /// <param name="cavity">Cells that are hollow under the ground.</param>
        /// <param name="rim">Columns to leave out on each side.</param>
        private static BuiltStructure From(SettlementStructure s, int groundRow, Func<int, int, int, bool> cavity, int rim = 0)
        {
            var b = new BuiltStructure("preview", s.Width - (2 * rim), s.Height, s.Length - (2 * rim), groundRow);
            for (int x = 0; x < b.Width; x++)
            {
                for (int y = 0; y < b.Height; y++)
                {
                    for (int z = 0; z < b.Length; z++)
                    {
                        var (tint, glow) = s.GetModifier(x + rim, y, z + rim);
                        b.Set(x, y, z, s.Get(x + rim, y, z + rim), tint, glow, s.GetShape(x + rim, y, z + rim));
                        if (cavity != null && cavity(x + rim, y, z + rim))
                        {
                            b.Cavity.Add(b.Index(x, y, z));
                        }
                    }
                }
            }

            return b;
        }
    }

    /// <summary>The list. A new scene is a line here; its camera box is written by its first run (see <see cref="SceneBoxes"/>).</summary>
    internal static class BuildingScenes
    {
        /// <summary>Landmarks whose best side is not -Z.</summary>
        private static readonly Dictionary<string, int> LandmarkSides = new Dictionary<string, int> { ["earth_sps_hq_hangar"] = 3 };

        /// <summary>Landmarks that lie wholly under the ground: shown without it, and from a place inside.</summary>
        private static readonly Dictionary<string, (int, int, int)> Buried = new Dictionary<string, (int, int, int)>
        {
            ["earth_sps_hq_core"] = (35, 1, 13), ["earth_sps_hq_servers"] = (63, 1, 97),
        };

        public static List<BuildingScene> All(GameContent content)
        {
            var all = new List<BuildingScene>();
            Houses(all);
            TownBuildings(all);
            Districts(all);
            Stations(all);
            Sites(all);
            StoryPlaces(all);
            foreach (var t in content.Landmarks.Where(t => !t.IsSource).OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                string key = t.Key;
                bool buried = Buried.TryGetValue(key, out var inside);
                var ground = buried ? SceneGround.Bare : SceneGround.Grass;
                LandmarkSides.TryGetValue(key, out int side);
                all.Add(new BuildingScene
                {
                    Key = "landmark_" + key, Ground = ground, Side = side, Inside = buried ? inside : null,
                    Build = f => f.Source("landmark", ground, "ruin=no;template=" + key),
                });
            }

            return all;
        }

        private static void Add(List<BuildingScene> all, string key, SceneGround ground, Func<BuildingForge, SceneBuild> build, int side = 0, bool otherHand = false)
            => all.Add(new BuildingScene { Key = key, Ground = ground, Side = side, OtherHand = otherHand, Build = build });

        private static void Houses(List<BuildingScene> all)
        {
            var houses = new (string Key, string Module, string Tier)[]
            {
                ("village1", "lively_village_house_1", "village"), ("village2", "lively_village_house_2", "village"), ("village3", "lively_village_house_3", "village"),
                ("town1", "lively_town_house_1", "town"), ("town2", "lively_town_house_2", "town"), ("city", "lively_city_tall_house_1", "city"),
            };
            foreach (var ground in new[] { SceneGround.Grass, SceneGround.Sand, SceneGround.Snow })
            {
                foreach (var (key, module, tier) in houses)
                {
                    Add(all, $"house_{key}_{ground.ToString().ToLowerInvariant()}", ground, f => f.House(module, tier, ground));
                }
            }

            Add(all, "house_alien", SceneGround.Alien, f => f.House("lively_village_house_1_alien", "village", SceneGround.Alien));
            Add(all, "hamlet_code_stone", SceneGround.Stone, f => f.Source("settlement", SceneGround.Stone, "tier=hamlet", fromCode: true));
            Add(all, "town_row", SceneGround.Grass, f => f.Street("town", SceneGround.Grass, 2,
                new[] { "lively_town_house_1", "lively_town_shop_1", "lively_town_tavern_1", "lively_town_house_2", "lively_town_workshop_1" }));
            Add(all, "city_block", SceneGround.Grass, f => f.Street("city", SceneGround.Grass, 1,
                new[] { "lively_city_tall_house_1", "city_restaurant_1", "city_tall_house_1", "city_tall_family_house_1" },
                new[] { "city_supermarket_1", "city_tall_house_1", "lively_city_tall_house_1", "city_pharmacy_1" }));
        }

        private static void TownBuildings(List<BuildingScene> all)
        {
            foreach (string module in new[]
            {
                "city_town_hall_1", "city_clock_tower_1", "city_pharmacy_1", "city_school_1", "city_scrapyard_1", "city_scrapyard_2", "city_fire_station_1",
                "city_police_1", "city_garage_1", "city_implant_shop_1", "city_restaurant_1", "city_supermarket_1",
            })
            {
                Add(all, module, SceneGround.Grass, f => f.House(module, "city", SceneGround.Grass));
            }
        }

        private static void Districts(List<BuildingScene> all)
        {
            foreach (string key in new[]
            {
                "earth_civic_square_1", "earth_pharmacy_1", "earth_school_1", "earth_police_1", "earth_fire_station_1", "earth_garage_1", "earth_scrapyard_1",
                "earth_implant_shop_1", "earth_highrise_small_1", "earth_highrise_medium_1", "earth_highrise_large_1", "earth_housing_block_1", "earth_market_hall_1",
            })
            {
                Add(all, key, SceneGround.Grass, f => f.District(key, paris: true), otherHand: key == "earth_market_hall_1");
            }

            foreach (string key in new[]
            {
                "gds_housing_1", "gds_tower_1", "gds_hall_1", "gds_market_1", "gds_garden_1", "gds_services_1",
                "gds_ruin_flooded_1", "gds_ruin_flooded_2", "gds_ruin_pumphall_1", "gds_ruin_pumphall_2", "gds_ruin_housing_1", "gds_ruin_housing_2",
                "gds_ruin_lab_1", "gds_ruin_lab_2", "gds_ruin_corridor_1", "gds_ruin_corridor_2",
            })
            {
                Add(all, key, SceneGround.Grass, f => f.District(key, paris: false));
            }

            Add(all, "gds_city", SceneGround.Grass, f => f.Source("city", SceneGround.Grass, "kit=city_gds_grown_1"));
        }

        private static void Stations(List<BuildingScene> all)
        {
            foreach (string size in new[] { "small", "medium", "large", "huge", "colossal" })
            {
                Add(all, "station_" + size, SceneGround.Bare, f => f.Source("station_kit", SceneGround.Bare, $"kit=station_{size}_1"));
            }

            foreach (string purpose in new[] { "trade", "mining", "research" })
            {
                Add(all, "station_large_" + purpose, SceneGround.Bare, f => f.Station($"station_large_{purpose}_1", purpose, 0x2FA48E));
            }

            Add(all, "station_code", SceneGround.Bare, f => f.Source("station", SceneGround.Bare, "tier=large"));
            Add(all, "station_whole", SceneGround.Bare, f => f.WholeStation("twin_dock_bazaar"));
        }

        private static void Sites(List<BuildingScene> all)
        {
            const SceneGround grass = SceneGround.Grass;
            const int doors = 1; // these have them on +Z
            foreach (string job in new[] { "gatherer", "miner", "woodcutter", "hunter" })
            {
                Add(all, "lodge_" + job, grass, f => f.Source("lodge", grass, $"alien=no;profession={job}"), doors, otherHand: job == "woodcutter");
            }

            Add(all, "bandit_camp", grass, f => f.Source("bandit_camp", grass), doors);
            Add(all, "pioneer_outpost", grass, f => f.Source("pioneer_outpost", grass, "boat=yes;chests=2"), doors);
            Add(all, "factory", grass, f => f.Source("factory", grass, "machines=4"));
            Add(all, "sps_lab", grass, f => f.Source("sps_lab", grass), doors);
            Add(all, "rail_station", grass, f => f.Source("rail_station", grass, "heading=0"));
            Add(all, "rail_hall_street", grass, f => f.StreetHall());
            Add(all, "guardian_station", grass, f => f.GuardianStation());
            foreach (string monument in new[] { "gate", "ziggurat", "watchtower" })
            {
                Add(all, "monument_" + monument, grass, f => f.Source("monument", grass, "archetype=" + monument));
            }

            Add(all, "ruin_town", grass, f => f.Source("fallen_ruin", grass, "tier=town"));
            Add(all, "ruin_maze", grass, f => f.Source("maze_ruin", grass));
            Add(all, "ruin_rail", grass, f => f.Source("rail_ruin", grass, "heading=0"));
            foreach (string monument in new[] { "arcade", "aqueduct", "fossil_sauropod" })
            {
                Add(all, "monument_" + monument, grass, f => f.Source("monument", grass, "archetype=" + monument));
            }

            Add(all, "ruin_village", grass, f => f.Source("settlement", grass, "tier=village;ruined=true"));
            Add(all, "ruin_city", grass, f => f.Source("fallen_ruin", grass, "tier=city"));
            Add(all, "ruin_ancient", SceneGround.Bare, f => f.Source("ancient_ruin", SceneGround.Bare));
            Add(all, "fallen_maze", grass, f => f.FallenMaze("lb_maze_s"));
            foreach (string landmark in new[] { "porta_nigra", "soaniri_castle", "leaning_tower", "golden_bird_gate", "earth_pyramid_third", "earth_sps_hq_hangar", "suspension_bridge" })
            {
                Add(all, "fallen_" + landmark, grass, f => f.Source("landmark", grass, "ruin=yes;template=" + landmark), LandmarkSides.TryGetValue(landmark, out int side) ? side : 0);
            }

            Add(all, "text_tablet", grass, f => f.Source("text_tablet", grass, "lines=KuBa/West/Trier"));
            foreach (string tower in new[] { "broken", "leaning", "stump" })
            {
                Add(all, "guide_tower_" + tower, grass, f => f.GuideTower("sps_tower_" + tower));
            }
        }

        /// <summary>The places of the stories. What lies under the ground is shown twice: its mouth on the ground, and a visitor's view of the
        /// chamber with nothing round it.</summary>
        private static void StoryPlaces(List<BuildingScene> all)
        {
            const SceneGround grass = SceneGround.Grass, bare = SceneGround.Bare;
            Add(all, "story_vault_mouth", grass, f => f.Source("vault", grass));
            Add(all, "story_vault_well", grass, f => f.Source("vault", grass, "wellhead=true"));
            Add(all, "story_core_mouth", grass, f => f.Source("guardian_core", grass));
            foreach (var (key, source, settings, inside) in new[]
            {
                ("story_vault_chamber", "vault", string.Empty, (1, 1, 2)), ("story_vault_crystal", "vault", "crystal=true", (4, 1, 1)),
                ("story_core_chamber", "guardian_core", string.Empty, (1, 1, 2)),
            })
            {
                all.Add(new BuildingScene { Key = key, Ground = bare, Inside = inside, Build = f => f.Source(source, bare, settings) });
            }

            Add(all, "story_shrine", grass, f => f.Source("singing_shrine", grass));
            Add(all, "story_observatory", grass, f => f.Source("sealed_observatory", grass), side: 1); // its doorway is on +Z
            Add(all, "story_mirun", grass, f => f.Source("mirun", grass));
            Add(all, "story_ornasa", grass, f => f.Source("ornasa", grass));
            Add(all, "story_choir_tower", grass, f => f.Source("choir_tower", grass));
        }
    }
}
#endif
