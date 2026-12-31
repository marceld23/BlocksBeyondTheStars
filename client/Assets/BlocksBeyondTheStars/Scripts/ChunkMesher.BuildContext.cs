// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- the per-build context (#4298)
    //
    // What one BuildGeometry call shares between its cells: the world it reads, the trait table, the output sink, and the
    // three samplers the faces ask — light (MeshLight), ambient occlusion (MeshAo) and water (WaterCells, Client.Core).
    // One instance per meshing thread, reused build after build (the SkylightField / TerrainFormContext pattern), and
    // every delegate it hands out is bound once, so a build allocates none of it. End() drops the world references so the
    // reused context never keeps a build's chunks alive.
    public static partial class ChunkMesher
    {
        [System.ThreadStatic] private static MeshBuild _meshBuildScratch;

        /// <summary>The per-build state of <see cref="BuildGeometry"/> and the rules its cells share.</summary>
        private sealed partial class MeshBuild
        {
            public ChunkMeshData Data;
            public ChunkData Chunk;
            public GameContent Content;
            public BlockTextureAtlas Atlas;
            public BlockTraits Traits;
            public System.Func<int, int, int, BlockId> World;
            public System.Func<int, int, int, int> Shape;
            public System.Func<BlockId, Color> FloraTint;

            /// <summary>The placed cells of the other chunks; null = none known.</summary>
            public System.Func<int, int, int, bool> WorldEdited;

            /// <summary>Device forms (ChunkMesher.DeviceForms.cs) are drawn: an atlas build.</summary>
            public bool DeviceForms;

            /// <summary>#1902: the content's water block (air when it has none) — the water a wet plant cell draws.</summary>
            public BlockId WetWaterId;

            /// <summary>
            /// The preset's share of the look (GameLook.Tiers.cs), read once at the start of the build so a preset change
            /// during the build cannot give one chunk two tiers (#4304): the near drawers' data only where they run, the crown
            /// far forms by tier, the terrain forms, the soft edges. The cells read only these.
            /// </summary>
            public bool RecordCrowns, RecordTufts, RecordPlants, RecordGrass;

            /// <summary>The crown far-form tier (GameLook.CrownFarFormsTier).</summary>
            public int CrownFarTier;

            /// <summary>Crown forms are drawn (ChunkMesher.CrownForms.cs): a far-form tier, an atlas and a flora tint.</summary>
            public bool CrownForms;

            /// <summary>The tier lets the terrain forms run (GameLook.TerrainFormsNow; the caller still asks for them).</summary>
            public bool TerrainForms;

            /// <summary>The terrain forms are the calm steps with cut edges (ChunkMesher.TerrainSteps.cs), else the older ones.</summary>
            public bool TerrainSteps;

            /// <summary>Player forms and device forms get soft edges (<see cref="BlockShapeGeometry.SoftTierAllows"/>).</summary>
            public bool SoftEdges;

            /// <summary>Faces and building forms take the direction of the lamp light at their corners (GameLook.Rooms.cs).</summary>
            public bool SmoothLamp;

            /// <summary>A crystal plant is drawn as cut stones, not as the cone it collides with (ChunkMesher.CrystalFar.cs).</summary>
            public bool CrystalFarForms;

            /// <summary>
            /// Collider faces are collected as per-cell direction bits and greedy-merged AFTER the main loop: the collider
            /// mesh carries no UVs/AO, so merging coplanar faces into big rectangles is lossless — and fewer collider tris cut
            /// exactly the costs that hurt most (the synchronous MeshCollider cook on WebGL and Physics.BakeMesh time on
            /// desktop). Cleared at the start of every build.
            /// </summary>
            public byte[] ColliderFaces;

            /// <summary>#4728: the triangles of the calm water sides below the top layer, placed by <see cref="PlaceLowerSides"/>.</summary>
            public readonly List<int> LowerSides = new List<int>();

            /// <summary>#2209: the forms of the bred plants met in this build (packed form → its resolved tiles and look).</summary>
            private readonly Dictionary<int, BredLook> _bredLooks = new Dictionary<int, BredLook>();

            public readonly MeshLight Light = new MeshLight();
            public readonly MeshAo Ao = new MeshAo();
            public readonly WaterCells Water = new WaterCells();

            /// <summary>The giant conifers around the chunk (ChunkMesher.CrownGiants.cs).</summary>
            public readonly GiantConiferField GiantConifers = new GiantConiferField();

            /// <summary>#1823: <see cref="BlocksSight"/> as a delegate, bound once.</summary>
            public readonly System.Func<int, int, int, bool> BlocksSightFn;

            /// <summary>#4708: <see cref="HoldsWaterAsForm"/> as a delegate, bound once.</summary>
            public readonly System.Func<int, int, int, bool> WaterFormFn;

            public MeshBuild()
            {
                BlocksSightFn = BlocksSight;
                WaterFormFn = HoldsWaterAsForm;
            }

            /// <summary>Drops every reference to the last build's world and output.</summary>
            public void End()
            {
                Light.End();
                Ao.End();
                Water.End();
                GiantConifers.End();
                Data = null;
                Chunk = null;
                Content = null;
                Atlas = null;
                Traits = null;
                World = null;
                Shape = null;
                FloraTint = null;
                WorldEdited = null;
                Hull = null;
            }

            /// <summary>Whether a world cell holds a stored edit: this chunk's own mark, or what the caller knows of the others.</summary>
            public bool Edited(int wx, int wy, int wz)
                => WorldConstants.WorldToChunk(new Vector3i(wx, wy, wz)) == Chunk.Coord
                    ? Chunk.IsEditedLocal(WorldConstants.LocalIndex(wx & 15, wy & 15, wz & 15))
                    : WorldEdited != null && WorldEdited(wx, wy, wz);

            /// <summary>A bred plant's packed form (#2209), resolved once per distinct form per build
            /// (<see cref="ResolveBredLook"/>).</summary>
            public BredLook BredLookOf(int packed, BlockId own)
            {
                if (!_bredLooks.TryGetValue(packed, out var look))
                {
                    look = ResolveBredLook(packed, own, Content, Atlas, Traits, FloraTint);
                    _bredLooks[packed] = look;
                }

                return look;
            }

            /// <summary>Takes the preset's share of the look for this build, clears the collider bits and forgets the last
            /// build's bred forms.</summary>
            public void BeginCells()
            {
                RecordCrowns = GameLook.RecordCrownCells;
                RecordTufts = GameLook.RecordCrownTufts;
                RecordPlants = GameLook.RecordPlantCells;
                RecordGrass = GameLook.RecordGrassClumps;
                CrownFarTier = GameLook.CrownFarFormsTier;
                CrownForms = CrownFarTier != GameLook.CrownFarNone && Atlas != null && FloraTint != null;
                TerrainForms = GameLook.TerrainFormsNow;
                TerrainSteps = TerrainForms && !LookProbe.BevelOff;
                CrystalFarForms = !LookProbe.BevelOff;
                SoftEdges = BlockShapeGeometry.SoftTierAllows;
                SmoothLamp = GameLook.SmoothLampLight;
                BellLevel = HullDetails.LevelNow;
                StandingEngineCells.Clear();
                int n = WorldConstants.ChunkSize;
                ColliderFaces = _colliderFaceScratch ??= new byte[n * n * n];
                System.Array.Clear(ColliderFaces, 0, ColliderFaces.Length);
                LowerSides.Clear();
                FormRuns.Clear();
                if (_bredLooks.Count > 0)
                {
                    _bredLooks.Clear();
                }
            }

            /// <summary>
            /// A non-cube SHAPED neighbour doesn't fill its cell, so it cannot seal a face toward it. A torch or lantern
            /// carrying its wall/ceiling mount (#2683) is the exception: its descriptor is a mount, not a building form, and
            /// its cell is already handled by the slim-prop traits — a stamped light must cull its neighbours exactly as an
            /// unstamped one does (no water sheet between a wet lantern and the pond around it). A device drawn as a form
            /// (ChunkMesher.DeviceForms.cs) does not fill its cell either — by its block id alone, so the answer is the same
            /// in every chunk.
            /// </summary>
            public bool FormNeighbourOpens(int px, int py, int pz)
                => (Shape != null && !ShapeCode.IsCube(Shape(px, py, pz)) && !Traits.Has(World(px, py, pz), TraitTorchProp))
                   || (DeviceForms && Traits.DeviceFormOf(World(px, py, pz)) != null);

            /// <summary><see cref="FormNeighbourOpens"/>, or a crown body that a cluster replaces near the eye
            /// (ChunkMesher.CrownBodies.cs).</summary>
            public bool ShapedNeighbourOpens(int px, int py, int pz)
                => FormNeighbourOpens(px, py, pz) || (RecordCrowns && CrownBodyAt(px, py, pz) != CrownBodyKind.None);

            /// <summary>#4708: whether the cell holds a building form or a lamp water can stand in, by the shared non-full list
            /// (<see cref="WetCell.IsNonFullKey"/>) or its shape. Not a trapdoor, which is a door however thin it is, and not
            /// a formed machine or crate: they are no non-full blocks for the rule either, the tight ones hold a room's air.</summary>
            private bool HoldsWaterAsForm(int px, int py, int pz)
            {
                var id = World(px, py, pz);
                return !id.IsAir && !Traits.IsDoor(id)
                    && (Traits.IsNonFull(id) || (Shape != null && !ShapeCode.IsCube(Shape(px, py, pz))));
            }

            /// <summary>Whether water shows a face toward a form or a formed device: only while that one stands dry. A wet one
            /// draws the water of its own cell (#4708).</summary>
            public bool DryFormOpensWater(int px, int py, int pz)
                => FormNeighbourOpens(px, py, pz) && !Water.WetForm(px, py, pz);

            /// <summary>Whether the water of a cell ends in it, a little below the cell's top: under open air, a dry plant or a dry
            /// form. One rule for the water blocks and for the wet cells between them (#4708), or the surface under a jetty would
            /// lie on two levels with an open step around every post and plant.</summary>
            public bool IsWaterSurface(int px, int py, int pz)
                => Water.OpenForWater(px, py + 1, pz)
                   || (World(px, py + 1, pz).Value != WetWaterId.Value && DryFormOpensWater(px, py + 1, pz));

            /// <summary>Only a device form opens the face: the neighbour draws it, but records no collider face (the
            /// device's collider is still the cube). #4339: only for a device that HAS a collider — a furniture lamp is
            /// walked through like the lantern, so the wall, floor or ceiling beside it must keep its own collider face
            /// (otherwise a player standing beside a table lamp would fall into the floor under it). A crown body is the same
            /// case: a full cube to everything but the eye.</summary>
            public bool FormOnlyOpens(int px, int py, int pz)
            {
                var id = World(px, py, pz);
                if (RecordCrowns && CrownBodyAt(id, px, py, pz) != CrownBodyKind.None)
                {
                    return true;
                }

                return DeviceForms && Traits.DeviceFormOf(id) != null && Traits.Has(id, TraitCollidable)
                       && (Shape == null || ShapeCode.IsCube(Shape(px, py, pz)));
            }

            /// <summary>#1823: whether a cell of the chunk blocks sight for the visibility walk — only a plain opaque cube
            /// does; air, glass, fluids, flora, foliage, props, shaped blocks and formed devices let it through.</summary>
            private bool BlocksSight(int x, int y, int z)
            {
                var id = Chunk.Get(x, y, z);
                return Traits.ExposesOpaqueFace(id) || !ShapeCode.IsCube(Chunk.GetShape(x, y, z)) // a cube with a stored front (#2124) is still a cube
                    || (DeviceForms && Traits.DeviceFormOf(id) != null) // Device forms: a formed device has gaps to look through
                    || (RecordCrowns && CrownBodyAt(id, (Chunk.Coord.X * WorldConstants.ChunkSize) + x,
                        (Chunk.Coord.Y * WorldConstants.ChunkSize) + y, (Chunk.Coord.Z * WorldConstants.ChunkSize) + z) != CrownBodyKind.None);
            }

            /// <summary>
            /// Corner-smoothed water weights for the water-surface corner at (cwx, cwz) (<see cref="WaterCells.CornerSums"/>):
            /// averaged over the 4 cells meeting there, so a corner shared by neighbouring faces gets the IDENTICAL value from
            /// each — foam, openness and the brook weights all fade in smooth gradients instead of per-block steps, and wave
            /// displacement stays crack-free across block boundaries. Layout: x = 1 + open (the "is water" marker stays
            /// &gt; 0.5, #1374), y = foam, z = brook along X, w = brook along Z.
            /// </summary>
            public Vector4 WaterCorner(BlockId waterId, int cwx, int cwy, int cwz)
            {
                Water.CornerSums(waterId, cwx, cwy, cwz, out float open, out float foam, out float flowX, out float flowZ);
                return new Vector4(1f + open * 0.25f, foam * 0.25f, flowX * 0.25f, flowZ * 0.25f);
            }

            /// <summary>
            /// #1902: the water volume of a wet plant/prop cell, or (<paramref name="form"/>, #4708) of a wet building form or
            /// lamp — the faces a water block in that cell would draw (toward open air and dry bank plants, the inset surface on
            /// top, calm sides under water, #4728), in the transparent submesh with the water tile and the water-surface corner weights.
            /// The block itself is meshed as usual.
            /// </summary>
            public void EmitWetCellWater(int lx, int ly, int lz, int cwx, int cwy, int cwz, bool form = false)
            {
                var d = Data;
                var cell = new Vector3(lx, ly, lz);
                Rect waterUv = Atlas.TileUv(WetWaterId.Value);
                var waterMat = Traits.MaterialOf(WetWaterId);
                float waterEmission = Traits.EmissionOf(WetWaterId);
                bool surface = IsWaterSurface(cwx, cwy, cwz);
                bool submerged = Water.WaterContinues(cwx, cwy + 1, cwz);
                bool falls = submerged && Water.RunsFree(cwx, cwy, cwz);
                for (int f = 0; f < Faces.Length; f++)
                {
                    var dir = Faces[f];
                    int nx = cwx + dir.X, ny = cwy + dir.Y, nz = cwz + dir.Z;
                    bool draw = Water.OpenForWater(nx, ny, nz) || DryFormOpensWater(nx, ny, nz);
                    bool lower = submerged && dir.Y == 0 && !falls;
                    if (!draw || (lower && ClosedUnderWater(nx, ny, nz)))
                    {
                        continue;
                    }

                    var col = new Color(waterMat.x, waterMat.y, FaceShade(f), waterEmission);
                    AddFace(d.Verts, lower ? LowerSides : d.TransparentTris, d.Colors, d.Uvs, d.Tangents, cell, f, col, col, col, col, waterUv, 0,
                        WetCellQuad(cell, f, surface, form));
                    if (surface && dir.Y == 1)
                    {
                        Light.AddCornerLight(d.SkyUv, d.BlockLight, cwx, ny, cwz, 0, 0, 0f);
                        Light.AddCornerLight(d.SkyUv, d.BlockLight, cwx, ny, cwz, 0, 1, 0f);
                        Light.AddCornerLight(d.SkyUv, d.BlockLight, cwx, ny, cwz, 1, 1, 0f);
                        Light.AddCornerLight(d.SkyUv, d.BlockLight, cwx, ny, cwz, 1, 0, 0f);
                        d.LeafUv.Add(WaterCorner(WetWaterId, cwx, cwy, cwz));
                        d.LeafUv.Add(WaterCorner(WetWaterId, cwx, cwy, cwz + 1));
                        d.LeafUv.Add(WaterCorner(WetWaterId, cwx + 1, cwy, cwz + 1));
                        d.LeafUv.Add(WaterCorner(WetWaterId, cwx + 1, cwy, cwz));
                    }
                    else
                    {
                        AddFlatFaceLight(d, Light.Skylight(nx, ny, nz), Light.BlockLightAt(nx, ny, nz), falls && dir.Y == 0 ? FallingWaterMode : lower ? LowerSideMark : 0f);
                    }

                    Vector3 faceBlDir = Light.BlockLightDirAt(nx, ny, nz);
                    d.BlockLightDir.Add(faceBlDir); d.BlockLightDir.Add(faceBlDir); d.BlockLightDir.Add(faceBlDir); d.BlockLightDir.Add(faceBlDir);
                }
            }

            /// <summary>#4728: whether the cell holds a machine or a door the water stands around: it takes no water in (#4708), and the
            /// layers below the top one show no wall toward it. One in the bank, with water on one side, keeps the wall.</summary>
            public bool ClosedUnderWater(int px, int py, int pz)
                => !World(px, py, pz).IsAir && Water.WaterStandsAround(px, py, pz);

            /// <summary>
            /// #4728: puts the calm lower sides into the see-through part. It writes no depth and is drawn in the order of its triangles.
            /// Along a view that goes down the surface of a lake lies before the walls in its depth, along one that goes up (out of a
            /// dug pit or a dry room) the wall lies before the surface. So each side is there twice, before everything else and after
            /// it, and the shader shows the one that fits the view (<see cref="LowerSideMark"/>, <see cref="LowerSideMarkUp"/>).
            /// </summary>
            public void PlaceLowerSides()
            {
                var d = Data;
                for (int t = 0; t < LowerSides.Count; t += 6)
                {
                    int from = LowerSides[t], to = d.Verts.Count;
                    for (int v = from; v < from + 4; v++)
                    {
                        d.Verts.Add(d.Verts[v]);
                        d.Colors.Add(d.Colors[v]);
                        d.Uvs.Add(d.Uvs[v]);
                        d.Tangents.Add(d.Tangents[v]);
                        d.SkyUv.Add(d.SkyUv[v]);
                        d.BlockLight.Add(d.BlockLight[v]);
                        d.BlockLightDir.Add(d.BlockLightDir[v]);
                    }

                    AddWaterMode(d.LeafUv, LowerSideMarkUp);
                    for (int i = t; i < t + 6; i++)
                    {
                        d.TransparentTris.Add(LowerSides[i] - from + to);
                    }
                }

                d.TransparentTris.InsertRange(0, LowerSides);
            }

            private static void AddFlatFaceLight(ChunkMeshData d, float sky, Vector3 faceBl, float mode)
            {
                d.SkyUv.Add(new Vector2(sky, 0f)); d.SkyUv.Add(new Vector2(sky, 0f));
                d.SkyUv.Add(new Vector2(sky, 0f)); d.SkyUv.Add(new Vector2(sky, 0f));
                d.BlockLight.Add(faceBl); d.BlockLight.Add(faceBl); d.BlockLight.Add(faceBl); d.BlockLight.Add(faceBl);
                AddWaterMode(d.LeafUv, mode);
            }
        }

        /// <summary>#4728: TEXCOORD2.x of a calm water side with water above it. Below the 0.5 from which the transparent shader
        /// reads a water mode, so the side stays one (0 = the side of the top layer), without the bright edge of the surface.</summary>
        public const float LowerSideMark = 0.25f;

        /// <summary>The same side once more, for a view that goes up; <see cref="LowerSideMark"/> shows only where the view goes
        /// down.</summary>
        public const float LowerSideMarkUp = 0.375f;

        /// <summary>TEXCOORD2.x of a falling flank: the transparent shader draws strands that run straight down.</summary>
        public const float FallingWaterMode = 4f;

        private static void AddWaterMode(List<Vector4> leafUv, float mode)
        {
            var v = new Vector4(mode, 0f, 0f, 0f);
            leafUv.Add(v); leafUv.Add(v); leafUv.Add(v); leafUv.Add(v);
        }

        /// <summary>Starts the per-build context of one <see cref="BuildGeometry"/> call.</summary>
        private static MeshBuild BeginMeshBuild(ChunkMeshData data, ChunkData chunk, GameContent content, BlockTextureAtlas atlas,
            BlockTraits traits, System.Func<int, int, int, BlockId> worldBlock, System.Func<int, int, int, int> worldShape,
            System.Func<BlockId, Color> floraTint, System.Func<int, int, int, bool> worldLoaded, Vector3i origin,
            IReadOnlyList<(Vector3i Pos, int Rgb)> lights)
        {
            var b = _meshBuildScratch ??= new MeshBuild();
            b.Data = data;
            b.Chunk = chunk;
            b.Content = content;
            b.Atlas = atlas;
            b.Traits = traits;
            b.World = worldBlock;
            b.Shape = worldShape;
            b.FloraTint = floraTint;
            b.DeviceForms = atlas != null;
            b.BeginCells();
            b.GiantConifers.Begin(b, origin);

            // Coloured block-light field: a per-channel flood-fill from nearby light sources (placed glow blocks + dedicated
            // light blocks), baked per-vertex so placed lights actually illuminate their surroundings (in caves/at night),
            // independent of the sun + flora tint. Cost is proportional to the lit volume — chunks with no light nearby pay
            // nothing. The skylight of the air cell a face looks into: ChunkMesher.Skylight.cs.
            b.Light.Begin(BuildBlockLight(chunk, content, worldBlock, origin, WorldConstants.ChunkSize, lights, GameLook.WindowLevel),
                BeginSkylight(worldBlock, traits, origin), origin);

            var wetWaterDef = content.GetBlock("water");
            b.WetWaterId = wetWaterDef != null ? wetWaterDef.NumericId : BlockId.Air;
            b.Water.Begin(worldBlock, worldLoaded, traits.PassableInWaterFn, traits.WaterPropFn, b.WetWaterId,
                b.WaterFormFn, traits.WaterPlantFn);
            b.Ao.Begin(worldBlock, traits, origin, b.Light);
            return b;
        }

        /// <summary>
        /// The light a build's faces sample: the coloured block light of the cell a face looks into, its dominant
        /// direction, and the skylight (1 = open sky … 0 = sealed off; ChunkMesher.Skylight.cs and the Client.Core rules
        /// behind it — #1608 shade floor, #3265 caves and dug tunnels dark from eight blocks in).
        /// </summary>
        private sealed class MeshLight
        {
            private const int DirWidth = WorldConstants.ChunkSize + 2;

            private readonly Vector3[] _dirs = new Vector3[DirWidth * DirWidth * DirWidth];
            private readonly bool[] _dirKnown = new bool[DirWidth * DirWidth * DirWidth];
            private LightField _field;
            private SkylightField _sky;
            private Vector3i _origin;

            /// <summary>The build's block-light field; null when no light reaches the chunk.</summary>
            public LightField Field => _field;

            public void Begin(LightField field, SkylightField sky, Vector3i origin)
            {
                _field = field;
                _sky = sky;
                _origin = origin;
                if (field != null)
                {
                    System.Array.Clear(_dirKnown, 0, _dirKnown.Length);
                }
            }

            public void End()
            {
                _sky?.End(); // the reused field must not keep this build's chunks alive
                _sky = null;
                _field = null;
            }

            public Vector3 BlockLightAt(int wx, int wy, int wz) => _field != null ? _field.At(wx, wy, wz) : Vector3.zero;

            /// <summary>Whether a face looking into this cell can see light at its corners (<see cref="LightField.NearLit"/>).</summary>
            public bool NearLit(int wx, int wy, int wz) => _field != null && _field.NearLit(wx, wy, wz);

            /// <summary>The lamp light a pane shows on the face toward <paramref name="dir"/>: that of the room behind it — but
            /// only on the darker side, and never on the side that looks from the open into a covered room. Seen from inside
            /// the room a window stays plain glass. Only BlockAtlasTransparent reads it.</summary>
            public Vector3 LampBehindPane(int wx, int wy, int wz, Vector3i dir)
            {
                if (_field == null || Skylight(wx + dir.X, wy + dir.Y, wz + dir.Z) + 0.05f < Skylight(wx - dir.X, wy - dir.Y, wz - dir.Z))
                {
                    return Vector3.zero;
                }

                // From the open a pane always shows its room: the light it throws out itself (LightWindows) may be brighter than what is left in there.
                Vector3 behind = BlockLightAt(wx - dir.X, wy - dir.Y, wz - dir.Z);
                return Skylight(wx + dir.X, wy + dir.Y, wz + dir.Z) > Skylight(wx - dir.X, wy - dir.Y, wz - dir.Z) + 0.05f
                    || behind.sqrMagnitude > BlockLightAt(wx + dir.X, wy + dir.Y, wz + dir.Z).sqrMagnitude ? behind : Vector3.zero;
            }

            /// <summary>Dominant direction TOWARD the block-light source at a cell: the gradient of the light field's luminance
            /// (brighter neighbours pull the vector their way). Lets the shader shade placed lights with N·L + a glint +
            /// normal-map relief instead of a flat wash. Zero where there's no light (or a perfectly uniform field) → the
            /// shader falls back to the old flat additive look. Worked out once per cell and build: the corners of the
            /// formed ground ask for the same cells again and again.</summary>
            public Vector3 BlockLightDirAt(int wx, int wy, int wz)
            {
                if (!NearLit(wx, wy, wz))
                {
                    return Vector3.zero; // no cell beside this one holds light either
                }

                int ix = wx - _origin.X + 1, iy = wy - _origin.Y + 1, iz = wz - _origin.Z + 1;
                if ((uint)ix >= DirWidth || (uint)iy >= DirWidth || (uint)iz >= DirWidth)
                {
                    return LightGradient(wx, wy, wz);
                }

                int i = (((iy * DirWidth) + iz) * DirWidth) + ix;
                if (!_dirKnown[i])
                {
                    _dirs[i] = LightGradient(wx, wy, wz);
                    _dirKnown[i] = true;
                }

                return _dirs[i];
            }

            private Vector3 LightGradient(int wx, int wy, int wz)
            {
                Vector3 grad = Vector3.zero;
                for (int f = 0; f < Faces.Length; f++)
                {
                    var d = Faces[f];
                    var nb = BlockLightAt(wx + d.X, wy + d.Y, wz + d.Z);
                    float luma = nb.x * 0.299f + nb.y * 0.587f + nb.z * 0.114f;
                    grad += new Vector3(d.X, d.Y, d.Z) * luma;
                }

                return grad.sqrMagnitude > 1e-6f ? grad.normalized : Vector3.zero;
            }

            public float Skylight(int wx, int wy, int wz) => _sky.At(wx, wy, wz);

            /// <summary>#1701: per-corner light for a fluid's top face. Averages skylight and coloured block light over the
            /// four AIR cells meeting at the corner (lx, lz) ∈ {0,1}² above the cell — a corner shared by two neighbouring
            /// faces therefore gets the identical value from both, and a wide flat surface lights as one plane instead of a
            /// grid of per-face tiles with hard borders. The face mode rides along unchanged in the second channel (lava
            /// surface / falling flank / flora tint mode).</summary>
            public void AddCornerLight(List<Vector2> skyOut, List<Vector3> blOut, int bx, int airY, int bz, int lx, int lz, float mode)
            {
                float skySum = 0f;
                Vector3 blSum = Vector3.zero;
                for (int ox = -1; ox <= 0; ox++)
                for (int oz = -1; oz <= 0; oz++)
                {
                    int cx = bx + lx + ox, cz = bz + lz + oz;
                    skySum += Skylight(cx, airY, cz);
                    blSum += BlockLightAt(cx, airY, cz);
                }

                skyOut.Add(new Vector2(skySum * 0.25f, mode));
                blOut.Add(blSum * 0.25f);
            }
        }

        /// <summary>
        /// Per-vertex ambient occlusion ("smooth lighting"): each face corner is darkened by how many of the three solid
        /// blocks meeting at it (its two edge neighbours + the diagonal, in the outward layer) are filled. Turns the flat
        /// per-face shade into soft contact shadows in every crevice, so the blocky world reads far more grounded/organic.
        /// Baked into vertex-colour .b, which the atlas shader already multiplies into the lighting. Air, glass, water,
        /// plants + slim props (torch/lantern/ladder) don't occlude; opaque solids do. The probes are cached for the chunk
        /// (<see cref="OccluderWindow"/>, Client.Core); the corners' probe cells come from <see cref="FaceCorners"/>.
        /// </summary>
        private sealed partial class MeshAo
        {
            /// <summary>AO brightness of a fully occluded corner (1 = open).</summary>
            private const float AoDark = 0.55f;

            private readonly OccluderWindow _window = new OccluderWindow(WorldConstants.ChunkSize);
            private MeshLight _light;

            public void Begin(System.Func<int, int, int, BlockId> worldBlock, BlockTraits traits, Vector3i origin, MeshLight light)
            {
                _window.Begin(worldBlock, traits.OccludesFn, origin.X, origin.Y, origin.Z);
                _light = light;
            }

            public void End()
            {
                _window.End();
                _light = null;
            }

            /// <summary>AO brightness for a face's four corners in FaceQuad vertex order (AoDark = fully occluded .. 1 =
            /// open). Samples the outward layer (block + face normal) offset along the face's two in-plane axes; the classic
            /// voxel rule is that two touching side blocks fully darken the shared corner.</summary>
            public Vector4 FaceAo(int bx, int by, int bz, int f)
            {
                var dir = Faces[f];
                int cx = bx + dir.X, cy = by + dir.Y, cz = bz + dir.Z; // the outward (air) layer
                var res = Vector4.one;
                for (int i = 0; i < 4; i++)
                {
                    ref readonly var p = ref FaceCorners.Probe(f, i);
                    bool s1 = _window.IsOccluder(cx + p.E1X, cy + p.E1Y, cz + p.E1Z);
                    bool s2 = _window.IsOccluder(cx + p.E2X, cy + p.E2Y, cz + p.E2Z);
                    bool cn = _window.IsOccluder(cx + p.E1X + p.E2X, cy + p.E1Y + p.E2Y, cz + p.E1Z + p.E2Z);
                    int ao = FaceCorners.OpenLevel(s1, s2, cn);
                    res[i] = Mathf.Lerp(AoDark, 1f, ao / 3f);
                }

                return res;
            }

            /// <summary>
            /// #2881: per-corner coloured block light for an opaque cube face — the #1701 rule carried from fluid tops to every
            /// opaque face. Each corner averages the outward cell with the outward-layer cells <see cref="FaceAo"/> probes at
            /// that corner, in FaceQuad vertex order. Occluders are left out — they hold no light, and counting them would
            /// darken every edge a second time on top of AO — and so is the diagonal when both edge cells are occluders, so no
            /// light leaks round a wall corner. Two coplanar faces meeting at an edge sample the same cells there and agree.
            /// </summary>
            public void AddFaceCornerBlockLight(List<Vector3> blOut, int bx, int by, int bz, int f, Vector3 faceBl)
            {
                for (int i = 0; i < 4; i++)
                {
                    blOut.Add(CornerMean(bx, by, bz, f, i, faceBl, false));
                }
            }

            /// <summary>
            /// The direction the block light of a cube face comes from, for the four vertices whose light was just added. The
            /// shader turns light and direction into brightness, so with one direction per face two blocks of a wall disagreed
            /// along their shared edge although their light agreed. <paramref name="smooth"/>: each corner takes the mean of the
            /// cells its light comes from; else, and in the dark, all four take the face's own.
            /// </summary>
            public void AddFaceLightDir(ChunkMeshData data, bool smooth, int bx, int by, int bz, int f, Vector3 faceDir)
            {
                var light = data.BlockLight;
                bool lit = false;
                for (int i = light.Count - 4; smooth && !lit && i < light.Count; i++)
                {
                    lit = light[i] != Vector3.zero;
                }

                for (int i = 0; i < 4; i++)
                {
                    data.BlockLightDir.Add(lit ? CornerMean(bx, by, bz, f, i, faceDir, true) : faceDir);
                }
            }

            /// <summary>
            /// The same corner lights for side <paramref name="f"/> of a formed cell (a device, natural ground), so it agrees
            /// with the cubes beside it, and the directions they come from as the mean of the same cells; both into the
            /// side's four slots. False when the side lies in the dark and its one value says it all.
            /// </summary>
            public bool FaceCornerBlockLight(Vector3[] light, Vector3[] dirs, int bx, int by, int bz, int f, Vector3 faceBl, Vector3 faceDir)
            {
                bool lit = false;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = CornerMean(bx, by, bz, f, i, faceBl, false);
                    light[(f * 4) + i] = corner;
                    lit |= corner.x > 0f || corner.y > 0f || corner.z > 0f;
                }

                for (int i = 0; lit && i < 4; i++)
                {
                    dirs[(f * 4) + i] = CornerMean(bx, by, bz, f, i, faceDir, true);
                }

                return lit;
            }

            /// <summary>The mean over the open cells that meet at a corner of a face, in front of it: of the block light, or of
            /// the direction it comes from. <paramref name="own"/> = the value of the cell the face looks into.</summary>
            private Vector3 CornerMean(int bx, int by, int bz, int f, int corner, Vector3 own, bool direction)
            {
                var dir = Faces[f];
                int cx = bx + dir.X, cy = by + dir.Y, cz = bz + dir.Z; // the outward (air) layer
                ref readonly var p = ref FaceCorners.Probe(f, corner);
                Vector3 sum = own;
                int count = 1;
                bool s1 = _window.IsOccluder(cx + p.E1X, cy + p.E1Y, cz + p.E1Z);
                bool s2 = _window.IsOccluder(cx + p.E2X, cy + p.E2Y, cz + p.E2Z);
                if (!s1)
                {
                    sum += LightAt(cx + p.E1X, cy + p.E1Y, cz + p.E1Z, direction);
                    count++;
                }

                if (!s2)
                {
                    sum += LightAt(cx + p.E2X, cy + p.E2Y, cz + p.E2Z, direction);
                    count++;
                }

                if (!(s1 && s2) && !_window.IsOccluder(cx + p.E1X + p.E2X, cy + p.E1Y + p.E2Y, cz + p.E1Z + p.E2Z))
                {
                    sum += LightAt(cx + p.E1X + p.E2X, cy + p.E1Y + p.E2Y, cz + p.E1Z + p.E2Z, direction);
                    count++;
                }

                return sum / count;
            }

            private Vector3 LightAt(int wx, int wy, int wz, bool direction)
                => direction ? _light.BlockLightDirAt(wx, wy, wz) : _light.BlockLightAt(wx, wy, wz);
        }

        private sealed partial class BlockTraits
        {
            private System.Func<BlockId, bool> _occludesFn, _passableInWaterFn, _waterPropFn;
            private System.Func<ushort, bool> _waterPlantFn;

            /// <summary>Whether a block darkens the AO corners beside it: everything that does not expose an opaque
            /// neighbour's face (see <see cref="ExposesOpaqueFace"/>). One delegate per content.</summary>
            public System.Func<BlockId, bool> OccludesFn => _occludesFn ??= id => !ExposesOpaqueFace(id);

            /// <summary>#1749: whether a water body runs through a block — a plant, a crown or a slim prop standing in it
            /// does not bound the body (a reed is not a shore). One delegate per content.</summary>
            public System.Func<BlockId, bool> PassableInWaterFn
                => _passableInWaterFn ??= b => Has(b, TraitFlora) || Has(b, TraitFoliage) || Has(b, TraitSlimProp);

            /// <summary>#1902: whether a block is a plant or slim prop that water can stand in. One delegate per content.</summary>
            public System.Func<BlockId, bool> WaterPropFn
                => _waterPropFn ??= b => (FlagsOf(b) & (TraitFloraPrefix | TraitSlimProp)) != 0;

            /// <summary>#4707: whether a block is a plant that carries the water through a bed. One delegate per content.</summary>
            public System.Func<ushort, bool> WaterPlantFn => _waterPlantFn ??= WetCell.WaterPlantTest(Content);
        }
    }
}
