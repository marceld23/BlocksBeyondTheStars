// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- bells and raised plates (#4763, #4764)
    //
    // A build of a hull may carry the hull's HullDetailPlan (Client.Core): the bells on its engines and the plates over its
    // outer faces. The chunk that holds a detail's lowest block draws the whole detail, over its own border if need be, so
    // nothing is cut at a chunk seam. The blocks below stay what they are: their faces, their edges and their collider. With
    // a plan an engine block shows a plain dark casing instead of the painted ring (the bell is the nozzle now), and a dyed
    // hull plate is painted like the undyed one beside it. Planets, bases, trains and built vehicles have no plan; the bells of
    // a ship that stands in the world as blocks are in ChunkMesher.StandingBells.cs.
    public static partial class ChunkMesher
    {
        [System.ThreadStatic] private static List<HullQuad> _hullQuadScratch;

        /// <summary>The piece of a plate's tile without rivets, seams or frames, in fractions of the tile: the same on the five
        /// materials that carry plates.</summary>
        private static readonly Rect PlainPatch = new Rect(5f / 64f, 37f / 64f, 22f / 64f, 22f / 64f);

        /// <summary>The colours of a bell over the plain titanium tile; the throat is brighter than its light so it reads as hot.</summary>
        private static readonly Color BellMetal = new Color(0.6f, 0.62f, 0.66f), RimMetal = new Color(0.3f, 0.31f, 0.34f),
            LiningMetal = new Color(0.24f, 0.21f, 0.2f), MountMetal = new Color(0.4f, 0.42f, 0.46f);

        private const float BellGloss = 0.45f, BellMetalness = 0.6f, ThroatEmission = 0.6f, ThroatTint = 2.2f;

        /// <summary>The tint mode that multiplies the tile by the colour in TEXCOORD2.yzw: paint.</summary>
        private const float PaintMode = 2f;

        private sealed partial class MeshBuild
        {
            /// <summary>The hull's bells and plates; null = no ship.</summary>
            public HullDetailPlan Hull;
        }

        private sealed partial class BlockTraits
        {
            private ushort[] _hullIds;

            private ushort HullId(int i)
            {
                _hullIds ??= new[] { IdOf("engine_nozzle"), IdOf("metal_panel"), IdOf("titanium_block"), IdOf("iron_wall") };
                return _hullIds[i];
            }

            public ushort NozzleOf() => HullId(0);

            public ushort CasingOf() => HullId(1);

            public ushort BellOf() => HullId(2);

            public ushort HullPlateOf() => HullId(3);

            private ushort IdOf(string key) => Content.GetBlock(key)?.NumericId.Value ?? 0;
        }

        /// <summary>An engine block of a ship wears a plain dark casing on all sides, a gun's barrel too: the glowing ring belongs to a
        /// block without a bell, as players build it. Without a plan the ship's blocks are those that say where their exhaust goes
        /// (#4891); they are noted for <see cref="AddStandingBells"/>.</summary>
        private static void WearCasing(MeshBuild ctx, BlockId id, int x, int y, int z, ref Rect uv, ref float matR, ref float matG, ref float emission)
        {
            var traits = ctx.Traits;
            if (ctx.Atlas == null || id.Value != traits.NozzleOf() || traits.CasingOf() == 0)
            {
                return;
            }

            bool standing = CubeFacing.FrontOf(ctx.Chunk.GetShape(x, y, z)) >= 0;
            if (standing)
            {
                ctx.StandingEngineCells.Add(new Shared.Geometry.Vector3i(x, y, z));
            }
            else if (ctx.Hull == null)
            {
                return;
            }

            var casing = new BlockId(traits.CasingOf());
            var mat = traits.MaterialOf(casing);
            uv = ctx.Atlas.TileUv(casing.Value);
            matR = mat.x;
            matG = mat.y;
            emission = 0f;
        }

        /// <summary>How much a dye on a hull plate is lifted: the paint is multiplied over a tile that is a dark grey, and the dyes players
        /// choose and the recolouring on a base (which adds light) were made for about this much.</summary>
        private const float HullDyeLift = 2f;

        /// <summary>A dyed hull plate of a ship is the same painted plate in another colour: its dye takes the place of the ship's paint,
        /// multiplied over the tile like it, instead of the dye's recolouring. A glowing one stays a lamp.</summary>
        private static void PaintDyedPlate(MeshBuild ctx, uint tf, int tint, int glow, ref bool dyed, ref bool painted, ref Color paint)
        {
            if (ctx.Hull != null && dyed && glow == 0 && tint != 0 && (tf & TraitIronWall) != 0)
            {
                dyed = false;
                painted = true;
                paint = SrgbTint(tint) * HullDyeLift;
            }
        }

        /// <summary>Turns the face written last (the underside of a room's floor, <see cref="HullDetailPlan.WearsHullBelow"/>) into painted
        /// hull metal. Its shape, its light and its collider stay as they are, so it lies in one plane with the hull round it.</summary>
        private static void WearHullPlate(ChunkMeshData data, MeshBuild ctx, Rect shown, System.Func<BlockId, Color> paintTint)
        {
            var id = new BlockId(ctx.Traits.HullPlateOf());
            if (ctx.Atlas == null || id.IsAir)
            {
                return;
            }

            var tile = ctx.Atlas.TileUv(id.Value);
            var mat = ctx.Traits.MaterialOf(id);
            Color paint = paintTint != null ? paintTint(id) : Color.black;
            float mode = paint.r + paint.g + paint.b > 0.001f ? PaintMode : 0f;
            for (int i = data.Uvs.Count - 4; i < data.Uvs.Count; i++)
            {
                var uv = data.Uvs[i];
                data.Uvs[i] = new Vector2(tile.xMin + ((uv.x - shown.xMin) / shown.width * tile.width), tile.yMin + ((uv.y - shown.yMin) / shown.height * tile.height));
                data.Colors[i] = new Color(mat.x, mat.y, data.Colors[i].b, 0f);
                data.SkyUv[i] = new Vector2(data.SkyUv[i].x, mode);
                data.LeafUv[i] = new Vector4(0f, paint.r, paint.g, paint.b);
            }
        }

        /// <summary>Draws the bells and plates whose lowest block lies in this chunk.</summary>
        private static void AddHullDetails(ChunkMeshData data, MeshBuild ctx, System.Func<BlockId, Color> paintTint)
        {
            var hull = ctx.Hull;
            if (hull == null || ctx.Atlas == null)
            {
                return;
            }

            var quads = _hullQuadScratch ??= new List<HullQuad>();
            foreach (var bell in hull.BellsIn(ctx.Chunk.Coord))
            {
                quads.Clear();
                HullDetailGeometry.AddBell(quads, in bell, hull.Level);
                EmitBell(data, ctx, in bell, quads, paintTint);
            }

            foreach (var plate in hull.PlatesIn(ctx.Chunk.Coord))
            {
                quads.Clear();
                HullDetailGeometry.AddPlate(quads, in plate, hull.Level);
                EmitPlate(data, ctx, in plate, quads, paintTint);
            }
        }

        private static void EmitBell(ChunkMeshData data, MeshBuild ctx, in HullBell bell, List<HullQuad> quads, System.Func<BlockId, Color> paintTint)
        {
            var (dye, glow) = ctx.Chunk.GetModifierLocal(LocalIndexOf(bell.Anchor));
            var colors = BellColorsOf(ctx, dye, paintTint);
            colors.Throat = SrgbTint(glow != 0 ? glow : ctx.Hull.EngineRgb) * ThroatTint;
            colors.Hot = true;
            EmitBellFaces(data, ctx, in bell, quads, BellLookOf(ctx, in bell), in colors);
        }

        private struct BellColors
        {
            public Color Mount, Bell, Rim, Throat;

            /// <summary>The engine has power: the throat shines.</summary>
            public bool Hot;
        }

        private static BellColors BellColorsOf(MeshBuild ctx, int dye, System.Func<BlockId, Color> paintTint)
        {
            Color paint = paintTint != null ? paintTint(new BlockId(ctx.Traits.HullPlateOf())) : Color.black;
            var colors = new BellColors { Bell = BellMetal, Rim = RimMetal, Mount = paint.r + paint.g + paint.b > 0.001f ? paint * 0.35f : MountMetal };
            if (dye != 0)
            {
                colors.Bell = SrgbTint(dye) * 0.6f; // a dyed engine has a painted bell
                colors.Rim = colors.Bell * 0.55f;
            }

            return colors;
        }

        private static DetailLook BellLookOf(MeshBuild ctx, in HullBell bell) => new DetailLook
        {
            Tile = PatchOf(ctx.Atlas.TileUv(ctx.Traits.BellOf())), Gloss = BellGloss, Metal = BellMetalness, TintMode = PaintMode,
            Origin = new Vector3(bell.X, bell.Y, bell.Z),
            Along = new Vector3(1f / bell.W, 0f, -0.45f) * 0.7f, Across = new Vector3(0f, 1f / bell.H, -0.45f) * 0.7f,
        };

        private static void EmitBellFaces(ChunkMeshData data, MeshBuild ctx, in HullBell bell, List<HullQuad> quads, DetailLook look, in BellColors colors)
        {
            foreach (var quad in quads)
            {
                look.Tint = quad.Part switch
                {
                    HullPart.Mount => colors.Mount,
                    HullPart.Bell => colors.Bell,
                    HullPart.Rim => colors.Rim,
                    HullPart.Lining => LiningMetal,
                    _ => colors.Throat,
                };
                look.Emission = colors.Hot && quad.Part == HullPart.Throat ? ThroatEmission : 0f;
                EmitDetail(data, ctx, in quad, in look, new Vector3(0f, 0f, -1f), bell.Z - 1);
            }
        }

        private static void EmitPlate(ChunkMeshData data, MeshBuild ctx, in HullPlate plate, List<HullQuad> quads, System.Func<BlockId, Color> paintTint)
        {
            var traits = ctx.Traits;
            var id = ctx.Chunk.Get(plate.X & 15, plate.Y & 15, plate.Z & 15);
            var (tint, glow) = ctx.Chunk.GetModifierLocal(LocalIndexOf(plate.Anchor));
            if (plate.Face == 1 && ctx.Hull.WearsHullBelow(plate.X, plate.Y, plate.Z))
            {
                (id, tint, glow) = (new BlockId(traits.HullPlateOf()), 0, 0); // under a room's floor the plate lies on bare hull
            }

            int surface = SurfaceTintOf(ctx.Atlas, id, tint, glow);
            bool dyed = surface != 0;
            Color paint = paintTint != null ? paintTint(id) : Color.black;
            bool painted = paint.r + paint.g + paint.b > 0.001f;
            PaintDyedPlate(ctx, traits.FlagsOf(id), tint, glow, ref dyed, ref painted, ref paint);

            var mat = traits.MaterialOf(id);
            var normal = Faces[plate.Face];
            var up = new Vector3(normal.X, normal.Y, normal.Z);
            var corner = ToUnity(plate.Anchor);
            var look = new DetailLook
            {
                Tile = PatchOf(ctx.Atlas.TileUv(id.Value)), Gloss = mat.x, Metal = mat.y,
                Emission = glow != 0 ? GlowCellEmission : traits.EmissionOf(id),
                TintMode = dyed ? 3f : painted ? PaintMode : 0f, Tint = dyed ? RgbToColor(surface) : painted ? paint : Color.black,
                Origin = corner + Vector3.Max(up, Vector3.zero), // on the face itself
                Along = (((ToUnity(plate.Cell(1, 0)) - corner) / plate.A) + (up * 0.5f)) * 0.9f,
                Across = (((ToUnity(plate.Cell(0, 1)) - corner) / plate.B) + (up * 0.5f)) * 0.9f,
            };
            // A shade darker or lighter than its neighbours, so the plates read as single sheets of the same paint.
            look.Shade = FaceShade(plate.Face) * (0.9f + (plate.Shade * 0.02f));
            foreach (var quad in quads)
            {
                EmitDetail(data, ctx, in quad, in look, up, int.MinValue);
            }
        }

        /// <summary>A point of the plain piece of a block's tile (0..1 along both axes), for what draws plates outside the mesher.</summary>
        internal static Vector2 PlainPoint(Rect tile, float u, float v)
        {
            var patch = PatchOf(tile);
            return new Vector2(patch.xMin + (u * patch.width), patch.yMin + (v * patch.height));
        }

        private static int LocalIndexOf(Shared.Geometry.Vector3i cell) => WorldConstants.LocalIndex(cell.X & 15, cell.Y & 15, cell.Z & 15);

        private static Rect PatchOf(Rect tile)
            => new Rect(tile.xMin + (PlainPatch.xMin * tile.width), tile.yMin + (PlainPatch.yMin * tile.height),
                PlainPatch.width * tile.width, PlainPatch.height * tile.height);

        /// <summary>The surface of a detail: its plain piece of tile and how a point of the hull finds its place on it.</summary>
        private struct DetailLook
        {
            public Rect Tile;
            public float Gloss, Metal, Emission, TintMode;

            /// <summary>The shade of the side the detail stands on; 0 = by each face's own direction.</summary>
            public float Shade;
            public Color Tint;

            /// <summary>The two directions of the tile run a little along the height as well, so no face has an empty piece of tile.</summary>
            public Vector3 Origin, Along, Across;

            /// <summary>#4891: the detail belongs to a ship that stands in the chunk as blocks. Its faces are given in the ship's frame,
            /// counted from the chunk's own corner.</summary>
            public bool Standing;
            public EngineFrame Frame;
        }

        /// <summary>Writes one face. Each corner takes the light of the cell before the hull it lies in: <paramref name="outward"/> from the
        /// hull, or the cells of one plane (<paramref name="planeZ"/>) for a bell.</summary>
        private static void EmitDetail(ChunkMeshData data, MeshBuild ctx, in HullQuad quad, in DetailLook look, Vector3 outward, int planeZ)
        {
            int first = data.Verts.Count;
            int corners = quad.IsTriangle ? 3 : 4;
            Vector3 a = ToUnity(quad.A), b = ToUnity(quad.B), c = ToUnity(quad.C), d = ToUnity(quad.D);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector3 run = look.Standing ? ToUnity(look.Frame.Direction(quad.B - quad.A)).normalized : (b - a).normalized;
            var tangent = new Vector4(run.x, run.y, run.z, 1f);
            float shade = look.Shade > 0f ? look.Shade : Mathf.Lerp(0.6f, 1f, (normal.y + 1f) * 0.5f);
            var floor = quad.Part == HullPart.VentFloor ? 0.3f : 1f;
            bool hot = quad.Part == HullPart.Throat;
            var chunk = ctx.Chunk.Coord;
            var origin = new Vector3(chunk.X * WorldConstants.ChunkSize, chunk.Y * WorldConstants.ChunkSize, chunk.Z * WorldConstants.ChunkSize);
            for (int i = 0; i < corners; i++)
            {
                Vector3 p = i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
                float bright = i < 2 ? quad.ShadeAb : quad.ShadeCd;
                Vector3 at = p + (outward * 0.3f);
                int lx = Mathf.FloorToInt(at.x), ly = Mathf.FloorToInt(at.y), lz = planeZ != int.MinValue ? planeZ : Mathf.FloorToInt(at.z);
                Vector3 place = p - look.Origin, vertex = p - origin;
                if (look.Standing)
                {
                    var lit = look.Frame.Cell(new Shared.Geometry.Vector3i(lx, ly, lz));
                    (lx, ly, lz) = (lit.X + (int)origin.x, lit.Y + (int)origin.y, lit.Z + (int)origin.z);
                    vertex = ToUnity(look.Frame.Point(new System.Numerics.Vector3(p.x, p.y, p.z)));
                }

                data.Verts.Add(vertex);
                data.Colors.Add(new Color(look.Gloss, look.Metal, (hot ? 1f : bright) * shade * floor, look.Emission * (hot ? bright : 1f)));
                data.Uvs.Add(new Vector2(look.Tile.xMin + (Mathf.Clamp01(Vector3.Dot(place, look.Along)) * look.Tile.width),
                    look.Tile.yMin + (Mathf.Clamp01(Vector3.Dot(place, look.Across)) * look.Tile.height)));
                data.Tangents.Add(tangent);
                data.SkyUv.Add(new Vector2(ctx.Light.Skylight(lx, ly, lz), look.TintMode));
                data.LeafUv.Add(new Vector4(0f, look.Tint.r, look.Tint.g, look.Tint.b));
                data.BlockLight.Add(ctx.Light.BlockLightAt(lx, ly, lz));
                data.BlockLightDir.Add(ctx.Light.BlockLightDirAt(lx, ly, lz));
            }

            data.OpaqueTris.Add(first);
            data.OpaqueTris.Add(first + 1);
            data.OpaqueTris.Add(first + 2);
            if (corners == 4)
            {
                data.OpaqueTris.Add(first);
                data.OpaqueTris.Add(first + 2);
                data.OpaqueTris.Add(first + 3);
            }
        }

        private static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private static Vector3 ToUnity(Shared.Geometry.Vector3i v) => new Vector3(v.X, v.Y, v.Z);
    }
}
