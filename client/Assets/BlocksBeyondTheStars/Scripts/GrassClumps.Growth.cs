// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living ground (LOOK.md §5): small growth in groups at the foot of rocks and trees, at shores, steps, crystals, glowing
    /// plants and lava, with calm ground between them. The mesher finds the cells (<c>ChunkMesher.GroundGrowth.cs</c>), the rules
    /// say what stands on them (<see cref="GroundGrowthRules"/>), this gives each thing its place and colours, and
    /// GrassClumps.GrowthField.cs draws the things of all chunks together with the clumps' own instances, material and passes.
    /// <para>
    /// It takes the place of the even cover (a tuft on every seventh cell, a pebble on every seventeenth), and the meadow under
    /// it swells and thins out, which pays for most of it. <see cref="GameLook.GrowthOff"/> brings both back as they were.
    /// </para>
    /// The colours are the world's: its ground, its rock, its grass, its wood, the crystal or the glowing plant beside the group.
    /// </summary>
    public sealed partial class GrassClumps
    {
        private static readonly int GrowthId = Shader.PropertyToID("_Sc_LookGrowth");

        // The world's own things the ground cannot know (UseWorld).
        private static bool _alive = true;
        private static Color _wood = new Color(0.12f, 0.08f, 0.05f), _cap = new Color(0.3f, 0.2f, 0.14f);
        private static int _stoneId, _snowId;

        private static readonly Color Shell = ShaderColor.Srgb(new Color(0.83f, 0.76f, 0.68f));
        private static readonly Color Melt = ShaderColor.Srgb(new Color(1f, 0.42f, 0.10f)); // the lava block's own light
        private static readonly Color Glimmer = ShaderColor.Srgb(new Color(0.45f, 0.95f, 0.80f));

        /// <summary>The end of a group fades (shrinks into the ground) over this share of its range.</summary>
        private const float GrowthFade = 0.22f;

        private static float _heartRange, _fillRange, _footRange;

        private readonly GrowthPatch _growth = new GrowthPatch();
        private int _bakedGrowth = -1;

        /// <summary>The world's own colours and stones for the growth: whether anything lives there, its wood (shader-ready) and
        /// the blocks that lend a stone on grass and a lump of snow their colour. Set with the world's flora tints.</summary>
        public static void UseWorld(GameContent content, bool alive, Color wood)
        {
            _alive = alive;
            _wood = wood;
            var flower = _palette.Length > 0 ? _palette[0] : wood;
            _cap = Color.Lerp(wood * 1.7f, flower, 0.35f); // a mushroom's cap: the world's wood, a breath of its flowers
            _stoneId = content?.GetBlock("stone")?.NumericId.Value ?? 0;
            _snowId = content?.GetBlock("snow")?.NumericId.Value ?? 0;
            _paletteVersion++; // every chunk bakes again on its next draw
        }

        /// <summary>Takes the chunk's group cells (copied), after <see cref="Setup"/>.</summary>
        public void SetupGrowth(List<GrowthCell> cells)
        {
            _growth.Take(GameLook.RecordGrassClumps ? cells : null);
            HasData |= _growth.Cells.Count > 0 && GameLook.GrassClumps;
        }

        /// <summary>What the baked instances depend on besides the world: with or without the groups, full or thin.</summary>
        private static int GrowthState => !GameLook.Growth ? 0 : GameLook.GrowthThin ? 1 : 2;

        /// <summary>How far anything of this drawer reaches this frame.</summary>
        private static float ReachNow => Mathf.Max(_range, _heartRange);

        private static void TickGrowth()
        {
            _heartRange = GameLook.GrowthRangeNow;
            _fillRange = GameLook.GrowthFillRangeNow;
            _footRange = GameLook.GrowthFootRangeNow;
            Shader.SetGlobalVector(GrowthId, new Vector4(_heartRange, _fillRange, GrowthFade, _footRange));
            GrowthField.Tick();
        }

        /// <summary>Hands the chunk's groups to the field for this frame, baked again first when something they depend on
        /// changed.</summary>
        private void ShowGrowth(Vector3 pos, float distanceSq)
        {
            if (_heartRange <= 0f || _growth.Cells.Count == 0 || distanceSq > (_heartRange + 1f) * (_heartRange + 1f))
            {
                return;
            }

            if (_growth.IsStale(pos))
            {
                BuildGrowth(pos);
            }

            GrowthField.Show(_growth, distanceSq, gameObject.layer);
        }

        /// <summary>How thick and how high the meadow stands on a grass top: one low clump in its calm parts, all of them at full
        /// height where it swells. Hardly higher than before anywhere: a flower must not drown in it.</summary>
        private static (int Clumps, float Tall) MeadowAt(int wx, int wz, int density)
        {
            float full = GroundGrowthRules.Meadow(wx, wz, ChunkMesher.GroveCircumference);
            return (full < 0.42f ? Mathf.Max(1, density - 1) : density, Mathf.Lerp(0.72f, 1.08f, full));
        }

        /// <summary>The groups: every cell the mesher found gets its few things (by the world cell's hash, so every client sees
        /// the same).</summary>
        private void BuildGrowth(Vector3 pos)
        {
            bool thin = GameLook.GrowthThin;
            _growth.Begin(pos);
            for (int i = 0; i < _growth.Cells.Count; i++)
            {
                var cell = _growth.Cells[i];
                int wx = _origin.x + (int)cell.Top.x, wy = _origin.y + (int)cell.Top.y - 1, wz = _origin.z + (int)cell.Top.z;
                uint hash = unchecked((uint)((wx * 83492791) ^ (wy * 19349663) ^ (wz * 73856093)));
                hash ^= hash >> 13;
                hash *= 0x5bd1e995u;
                hash ^= hash >> 15;
                var notch = TopNotch.Unpack(cell.Notch);
                int count = GroundGrowthRules.CountAt(cell.Level, thin, hash);
                for (int slot = 0; slot < count; slot++)
                {
                    var item = GroundGrowthRules.ItemAt(cell.Ground, cell.Site, cell.Level, slot, hash, _alive, notch);
                    (item.Far ? _growth.Leaders : _growth.Rest).Add(ThingOf(cell, item, pos + cell.Top));
                }
            }
        }

        private static GrowthThing ThingOf(in GrowthCell cell, GrowthItem item, Vector3 top)
        {
            var paint = PaintOf(cell, item.Kind);
            Vector2 centre = TileCentre(paint.Tile);
            // Three yes-or-no answers in one number, read back in BbtsClumpVert: wears its own colour, ends early, keeps the
            // ground's brightness.
            float flags = (paint.OwnColour ? 1f : 0f) + (item.Far ? 0f : 2f) + (paint.Plain ? 4f : 0f);
            float code = (GroundGrowthRules.IsBlades(item.Kind) ? 1f : 2f) + (Mathf.Clamp01(paint.Grass) * 0.98f);
            var at = top + new Vector3(item.X, 0f, item.Z);
            return new GrowthThing
            {
                Kind = item.Kind,
                Foot = item.Foot,
                Matrix = Matrix4x4.TRS(at, Quaternion.Euler(0f, item.Yaw, 0f), Vector3.one * item.Scale),
                Tile = new Vector4(centre.x, centre.y, cell.Sky, flags),
                Light = new Vector4(cell.Light.x, cell.Light.y, cell.Light.z, paint.Glow),
                Accent = new Vector4(paint.Colour.r, paint.Colour.g, paint.Colour.b, code),
            };
        }

        /// <summary>The colours of one thing.</summary>
        private struct Paint
        {
            public int Tile;       // the block whose top tile's average is its main colour
            public float Grass;    // its share of the world's grass hue
            public bool OwnColour; // it wears Colour where its mesh says so
            public bool Plain;     // as bright as the ground: snow on snow
            public Color Colour;
            public float Glow;     // 0 none, up to 1 like a glowing plant (rests by day), 1 to 2 like an ember
        }

        private static Paint PaintOf(in GrowthCell cell, GrowthKind kind)
        {
            var paint = new Paint { Tile = cell.Block, Colour = Color.white };
            switch (kind)
            {
                case GrowthKind.TuftLow:
                case GrowthKind.TuftTall:
                    paint.Grass = GrassShare(cell.Ground);
                    break;
                case GrowthKind.Reed:
                    paint.Grass = 0.75f;
                    Own(ref paint, _wood);
                    break;
                case GrowthKind.Chips:
                case GrowthKind.Stone:
                    paint.Tile = RockOf(cell);
                    // On living soil the top of a stone has a little moss; bare rock, sand and Mars have none.
                    paint.Grass = _alive && cell.Ground is GrowthGround.Grass or GrowthGround.Earth ? 0.7f : 0f;
                    break;
                case GrowthKind.Shell:
                    Own(ref paint, Shell);
                    break;
                case GrowthKind.Twig:
                    Own(ref paint, _wood);
                    break;
                case GrowthKind.Succulent:
                case GrowthKind.Moss:
                    paint.Grass = 0.85f;
                    break;
                case GrowthKind.Mushroom:
                    Own(ref paint, _cap);
                    break;
                case GrowthKind.Lump:
                    paint.Plain = true;
                    paint.Tile = cell.Ground == GrowthGround.Snow || _snowId == 0 ? cell.Block : _snowId;
                    break;
                case GrowthKind.Ember:
                    Own(ref paint, Melt);
                    paint.Glow = 1.9f;
                    break;
                case GrowthKind.Shard:
                case GrowthKind.GlowDot:
                    PaintLikeItsNeighbour(ref paint, cell, kind);
                    break;
            }

            return paint;
        }

        private static void Own(ref Paint paint, Color colour)
        {
            paint.OwnColour = true;
            paint.Colour = colour;
        }

        /// <summary>A shard has the colour of the crystal it lies beside, a glowing dot that of the plant.</summary>
        private static void PaintLikeItsNeighbour(ref Paint paint, in GrowthCell cell, GrowthKind kind)
        {
            bool tinted = cell.StuffTint.r + cell.StuffTint.g + cell.StuffTint.b > 0.001f;
            if (kind == GrowthKind.GlowDot)
            {
                paint.Grass = 0.8f;
                Own(ref paint, tinted ? cell.StuffTint : Glimmer);
                paint.Glow = 0.7f;
                return;
            }

            if (tinted)
            {
                Own(ref paint, cell.StuffTint);
                paint.Glow = 0.25f;
            }
            else if (cell.Stuff != 0)
            {
                paint.Tile = cell.Stuff; // a crystal block: the colour of its own tile
            }
        }

        /// <summary>The block a stone here broke off: the rock wall beside it, else a grey stone on grass, else the ground itself: a
        /// pebble has the hue of its sand, snow or ice, and the shader sets it off from them. The grey stone's own tile lay on
        /// snow like coal.</summary>
        private static int RockOf(in GrowthCell cell)
        {
            const GrowthAnchors notRock = GrowthAnchors.Crystal | GrowthAnchors.Glow | GrowthAnchors.Tree;
            if (cell.Stuff != 0 && (cell.Site.Anchors & notRock) == 0 && cell.StuffIsRock)
            {
                return cell.Stuff;
            }

            return cell.Ground == GrowthGround.Grass && _stoneId != 0 ? _stoneId : cell.Block;
        }

        /// <summary>How much of the world's grass hue a tuft takes: all of it in a meadow, half on sand, where it is dry. Through
        /// snow and ice it must be the grass's: a tuft in the colour of snow is not seen.</summary>
        private static float GrassShare(GrowthGround ground) => ground switch
        {
            GrowthGround.Grass => 1f,
            GrowthGround.Earth => 0.85f,
            GrowthGround.Rock => 0.7f,
            GrowthGround.Sand => 0.5f,
            GrowthGround.Snow or GrowthGround.Ice => 0.9f,
            _ => 0.35f,
        };
    }
}
