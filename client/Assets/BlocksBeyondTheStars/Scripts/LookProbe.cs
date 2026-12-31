// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Measurement switches for the look (#4050): each turns one cost-bearing part of the picture off so PerfProbe's
    /// <c>-perfFeature</c> sweep can tell what that part costs on a preset. Nothing in play sets them, no setting stores
    /// them, and all are off by default — the game looks and runs exactly as without this class. They exist as statics
    /// because the parts they switch are republished from <see cref="GameLook"/> every frame, so a one-off override from
    /// outside would not hold.
    /// </summary>
    public static class LookProbe
    {
        /// <summary>The near crown clusters draw nothing (the far cubes stay): <c>crowns=off</c>.</summary>
        public static bool CrownsOff;

        /// <summary>No tufts on the leaf faces of the middle distance (<see cref="CrownTufts"/>), only the closed far cubes there:
        /// <c>crownmid=off</c>.</summary>
        public static bool CrownMidOff;

        /// <summary>Giant conifers are leaf cubes to the top, without boughs and spire (ChunkMesher.CrownGiants.cs):
        /// <c>giantboughs=off</c>. Read when a chunk is meshed.</summary>
        public static bool GiantBoughsOff;

        /// <summary>The grass clumps and the ground cover of bare ground draw nothing: <c>clumps=off</c>.</summary>
        public static bool ClumpsOff;

        /// <summary>The plant bodies draw nothing (the crossed pictures stay): <c>plants=off</c>.</summary>
        public static bool PlantsOff;

        /// <summary>The growth forms (<c>data/growth.json</c>: crystal groups, ball plants, corals, vines …) draw no near body: <c>growthforms=off</c>.
        /// For a measurement only: near the eye the shader hides their flat pictures, so a gap stays where they stand.</summary>
        public static bool GrowthFormsOff;

        /// <summary>The short felt on furry animals draws nothing: <c>felt=off</c>.</summary>
        public static bool FeltOff;

        /// <summary>Crown clusters and plant bodies cast no shadows of their own (the far forms cast instead):
        /// <c>nearshadows=off</c>.</summary>
        public static bool NearShadowsOff;

        /// <summary>Grass takes one sun-shadow lookup instead of the softened three: <c>grassshadow=single</c>.</summary>
        public static bool GrassShadowSingle;

        /// <summary>The sun keeps the pipeline's soft-shadow quality on desktop High too (9 taps instead of 16):
        /// <c>sunshadow=pipeline</c>.</summary>
        public static bool SunShadowPipelineQuality;

        /// <summary>No depth of field: <c>dof=off</c>.</summary>
        public static bool FocusBlurOff;

        /// <summary>The soft glows around lamps and glowing blocks draw nothing (<see cref="GlowHalos"/>): <c>glows=off</c>.</summary>
        public static bool GlowsOff;

        /// <summary>No mountain ranges behind the last land (<see cref="FarRanges"/>): <c>ranges=off</c>.</summary>
        public static bool RangesOff;

        /// <summary>No clouds overhead (<see cref="Clouds"/>); their shadows are <c>cloudshadow=off</c>: <c>clouds=off</c>.</summary>
        public static bool CloudsOff;

        /// <summary>The older terrain forms, one per block with sharp edges, instead of the terrain steps with their cut edges, and the
        /// cone instead of the cut stones as the far form of crystal plants: <c>bevel=off</c>. Read when a chunk is meshed.</summary>
        public static bool BevelOff;

        /// <summary>Block edges take the old even edge light instead of the one that faces its source: <c>edgelight=off</c>.</summary>
        public static bool EdgeLightOff;

        /// <summary>Figures, animals and plants take no light from lamps, lava, crystals or the traced light:
        /// <c>figurelight=off</c>.</summary>
        public static bool FigureLightOff;

        /// <summary>The blocks close to the player keep the plain tile: no fine relief, no calmer joints, no ground patches, no worn metal
        /// (<c>GameLook.Near.cs</c>): <c>neardetail=off</c>.</summary>
        public static bool NearDetailOff;

        /// <summary>Medium draws the world with the short shader versions of Low (blocks, water, models, far land, sky and clouds, all
        /// without what starts at Medium), which tells what the long ones cost together: <c>fineblocks=off</c>. Not for High: the
        /// short version is not built together with the traced light.</summary>
        public static bool FineBlocksOff;

        /// <summary>Medium draws the blocks, the water and the models with High's shader version instead of its own (#4886), the same
        /// picture: <c>middleblocks=off</c>.</summary>
        public static bool MiddleBlocksOff;

        /// <summary>Giant trees are cut where the drawn chunks end, as before: <c>treeedge=off</c>.</summary>
        public static bool TreeEdgeOff;

        /// <summary>The trees of the far land lie evenly over it, as before, instead of where the woods are: <c>fargroves=off</c>. A change
        /// builds the far patches anew.</summary>
        public static bool FarGrovesOff;

        /// <summary>Shallow water as before: <c>shallows=off</c>.</summary>
        public static bool ShallowsOff;

        /// <summary>Animals with their former bodies and skins: <c>animals=off</c>. Read when an animal is built.</summary>
        public static bool AnimalsOff;

        /// <summary>No great body in a planet's sky (<see cref="GreatSkyBody"/>), every one in the size its distance gives it:
        /// <c>bigplanet=off</c>.</summary>
        public static bool BigPlanetOff;

        /// <summary>The small discs of a planet's sky as opaque globes (<see cref="GreatSkyBody.IsSmall"/>): <c>smallmoons=off</c>.</summary>
        public static bool SmallMoonsOff;

        /// <summary>A new animal faces north until it moves, and its "z z z" hangs at a height guessed from its size:
        /// <c>sleepers=off</c>. The way it faces is read when the animal appears.</summary>
        public static bool SleepersOff;

        /// <summary>The mouth of a rolled animal as one board, and bristles on its bare skin too (<see cref="CreatureMouth"/>):
        /// <c>faces=off</c>. Read when an animal is built.</summary>
        public static bool FacesOff;

        /// <summary>Switches one part of the picture off by its token; false for a token this class does not know.</summary>
        public static bool SwitchOff(string part)
        {
            switch (part)
            {
                case "crowns": CrownsOff = true; return true;
                case "crownmid": CrownMidOff = true; return true;
                case "giantboughs": GiantBoughsOff = true; return true;
                case "clumps": ClumpsOff = true; return true;
                case "plants": PlantsOff = true; return true;
                case "growthforms": GrowthFormsOff = true; return true;
                case "felt": FeltOff = true; return true;
                case "nearshadows": NearShadowsOff = true; return true;
                case "dof": FocusBlurOff = true; return true;
                case "glows": GlowsOff = true; return true;
                case "ranges": RangesOff = true; return true;
                case "clouds": CloudsOff = true; return true;
                case "bevel": BevelOff = true; return true;
                case "edgelight": EdgeLightOff = true; return true;
                case "figurelight": FigureLightOff = true; return true;
                case "neardetail": NearDetailOff = true; return true;
                case "surfaceforms": SurfaceForms.Off = true; return true;
                case "fineblocks": FineBlocksOff = true; return true;
                case "middleblocks": MiddleBlocksOff = true; return true;
                case "treeedge": TreeEdgeOff = true; return true;
                case "fargroves": FarGrovesOff = true; return true;
                case "shallows": ShallowsOff = true; return true;
                case "animals": AnimalsOff = true; return true;
                case "bigplanet": BigPlanetOff = true; return true;
                case "smallmoons": SmallMoonsOff = true; return true;
                case "sleepers": SleepersOff = true; return true;
                case "faces": FacesOff = true; return true;
                case "coolshade": GameLook.CoolShadeOff = true; return true;
                case "meltlight": GameLook.MeltLightOff = true; return true;
                case "highlights": GameLook.HighlightsOff = true; return true;
                case "space": SpaceLook.Off = true; return true;
                case "hand": HeldHandLook.Off = true; return true; // the first-person hand as plain boxes
                case "cabin": CabinLook.Off = true; return true;   // the heal tank's capsule and the full selection frame
                case "cabinlamps": CabinLamps.LampsOff = true; return true;   // a parked ship's cabin by its baked light alone
                case "cabinstrips": CabinLamps.StripsOff = true; return true; // ... without the light line at the foot of its walls
                case "calmcorners": SsaoResolution.FormerPattern = true; return true; // the ambient occlusion with its grain
                case "brightglows": GameLook.BrightGlowsOff = true; return true;
                case "calmjoints": GameLook.CalmJointsOff = true; return true;
                case "patches": GameLook.GroundPatchesOff = true; return true;
                case "metalwear": GameLook.MetalWearOff = true; return true;
                case "growth": GameLook.GrowthOff = true; return true;
                case "push": GameLook.PushOff = true; return true;
                case "critters": CritterFineBodies.Off = true; return true; // the small animals as boxes, the lights as sprites
                case "weatherbits": WeatherBits.Off = true; return true; // the weather's particles as soft dots and bars
                case "cleanair": AirLook.AirOff = true; return true;
                case "rangelayers": AirLook.RangeLayersOff = true; return true;
                case "cloudlight": AirLook.CloudLightOff = true; return true;
                case "thinglow": AirLook.ThinGlowOff = true; return true;
                case "nightrim": AirLook.NightRimOff = true; return true;
                case "sundistance": SunDistanceLook.Off = true; return true;
                case "water": WaterLook.SurfaceOff = true; return true;
                case "lakeice": WaterLook.LakeIceOff = true; return true;
                case "frostpoints": WaterLook.FrostPointsOff = true; return true;
                default: return false;
            }
        }

        /// <summary><c>-lookOff a,b</c> on the command line of a capture run: the same place with and without a part, from one
        /// build. Returns what was switched off, for the log.</summary>
        public static string SwitchOffFromCommandLine()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.FindIndex(args, a => string.Equals(a, "-lookOff", System.StringComparison.OrdinalIgnoreCase));
            if (at < 0 || at + 1 >= args.Length)
            {
                return string.Empty;
            }

            var off = new System.Collections.Generic.List<string>();
            foreach (string part in args[at + 1].Split(','))
            {
                off.Add(SwitchOff(part.Trim().ToLowerInvariant()) ? part.Trim() : part.Trim() + " (unknown)");
            }

            return string.Join(", ", off);
        }
    }
}
