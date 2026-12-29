// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- the rare cell kinds (#4298)
    //
    // The cells BuildGeometry hands over whole, each drawn by one static method that writes into the build's ChunkMeshData
    // and reads the build's context (MeshBuild): a bred plant, a ladder, a solid plant, a shaped block (with the flower in
    // a pot), a formed device and a terrain form. The conifer's spire is in ChunkMesher.CrownForms.cs, the vent's
    // opening in ChunkMesher.VentForm.cs. The cube faces, the cross plants and the crown cells of every other cell stay in
    // the loop.
    public static partial class ChunkMesher
    {
        /// <summary>One cell of a build as the cell kinds read it: its place in the chunk and in the world, its block, the
        /// surface its own tile gives it (the tile after the variant pick, gloss, metal, glow, animation code) and its
        /// colour (the player's dye, the species' colour on this world). Built only where a cell kind takes the cell.</summary>
        private readonly struct MeshCell
        {
            public readonly int X, Y, Z, Wx, Wy, Wz;
            public readonly BlockId Id;
            public readonly Rect Uv;
            public readonly float MatR, MatG, Emission, AnimCode;
            public readonly bool Dyed, FloraTinted;
            public readonly Color Dye, SpeciesTint;

            public MeshCell(int x, int y, int z, int wx, int wy, int wz, BlockId id, Rect uv, float matR, float matG, float emission,
                float animCode, bool dyed, Color dye, bool floraTinted, Color speciesTint)
            {
                X = x;
                Y = y;
                Z = z;
                Wx = wx;
                Wy = wy;
                Wz = wz;
                Id = id;
                Uv = uv;
                MatR = matR;
                MatG = matG;
                Emission = emission;
                AnimCode = animCode;
                Dyed = dyed;
                Dye = dye;
                FloraTinted = floraTinted;
                SpeciesTint = speciesTint;
            }

            public Vector3 Local => new Vector3(X, Y, Z);

            /// <summary>The cell's world hash the plant and crown records share.</summary>
            public int Hash => unchecked((Wx * 92837111) ^ (Wy * 689287499) ^ (Wz * 283923481));
        }

        /// <summary>The look the cube path gives a cell's six faces — what a formed device and a terrain form keep of it: the
        /// cap tile, the top's quarter turns, the per-side tiles and the front (#2124), the tint mode and the cutout code
        /// with the face tint (TEXCOORD2).</summary>
        private readonly struct CubeLook
        {
            public readonly bool HasCap;
            public readonly Rect CapUv;
            public readonly int UvRot;
            public readonly CubeFaceTiles Tiles;
            public readonly int Front;
            public readonly float TintMode;
            public readonly Vector4 Leaf;

            public CubeLook(bool hasCap, Rect capUv, int uvRot, CubeFaceTiles tiles, int front, float tintMode, float leafFlag, Color tint)
            {
                HasCap = hasCap;
                CapUv = capUv;
                UvRot = uvRot;
                Tiles = tiles;
                Front = front;
                TintMode = tintMode;
                Leaf = new Vector4(leafFlag, tint.r, tint.g, tint.b);
            }
        }

        // ---------------------------------------------------------------- the bred plant (#2209)

        /// <summary>Where and how big the parts of a bred plant stand, and the light they take.</summary>
        private struct BredPose
        {
            public Vector3 Cell;
            public float Height, Width, Sky, Spin;
            public Vector3 Light, LightDir;
            public Vector2 Lean, Offset;
        }

        /// <summary>
        /// The bred plant (#2209): the one block of every plant the bio lab grows. Its colour rides in the cell's tint
        /// channel and its form — the two species it is drawn from, a layout, a size class and a glow level — packed in the
        /// glow channel (<see cref="FloraForm"/>). A clone is its wild species again (body = crown, plain layout); a cross
        /// puts the tiles of two species together into a plant that looks like neither parent. Render-only like every cross
        /// plant, except a solid body, which collides like its wild species.
        /// </summary>
        private static void AddBredPlant(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, int modTint, int modGlow)
        {
            var look = ctx.BredLookOf(modGlow, cell.Id);
            var body = look.Body;
            var crown = look.Crown;
            int wx = cell.Wx, wy = cell.Wy, wz = cell.Wz;
            // The plant's own colour is drawn in the dye mode (3): the very recolour the flora mode (1) does, but not
            // switched off together with the planet's flora hue — so a bred plant keeps its colour in a base, aboard a ship
            // and on a station. The value is converted like the per-species tints and takes their per-column wobble (#675),
            // so a clone matches its wild original. No colour of its own = each part in the colour (and the mode) of the
            // species it is drawn from.
            if (modTint != 0)
            {
                float tintJit = CrossPlantScale(wx, 0, wz, 0x9, 0.08f);
                var own = SrgbTint(modTint);
                own = new Color(Mathf.Clamp01(own.r * tintJit), Mathf.Clamp01(own.g * tintJit), Mathf.Clamp01(own.b * tintJit));
                body.Tint = crown.Tint = own;
                body.TintMode = crown.TintMode = 3f;
            }

            // A glowing form shines itself (the light it casts is the light index's business); a part drawn from a species
            // that glows by nature keeps at least that glow.
            body.Emission = Mathf.Max(body.Emission, look.Glow);
            crown.Emission = Mathf.Max(crown.Emission, look.Glow);

            // In a flower pot the plant stands in the cell above the pot: smaller, lowered into it, dead centre.
            bool potted = ctx.Traits.Has(ctx.World(wx, wy - 1, wz), TraitFlowerPot);
            float potScale = potted ? BredPotScale : 1f;
            // The size class sets the height (0.65 … 1.9 of a plain plant — a giant rises above its cell like the tall wild
            // plants do) and the width follows it; a small per-plant wobble keeps a bed of clones from standing like a row of
            // stamps. Lean, offset and spin are the wild plants' own deterministic rolls; a solid body stands on the cell
            // centre like every solid plant.
            var pose = new BredPose
            {
                Cell = new Vector3(cell.X, potted ? cell.Y - BredPotDrop : cell.Y, cell.Z),
                Sky = ctx.Light.Skylight(wx, wy + 1, wz),
                Light = ctx.Light.BlockLightAt(wx, wy, wz),
                LightDir = ctx.Light.BlockLightDirAt(wx, wy, wz),
                Height = Mathf.Clamp(look.Height * FloraScale(wx, wy, wz, 0x1, 0.12f), 0.45f, 2.1f) * potScale,
                Width = Mathf.Clamp(look.Height * FloraScale(wx, wy, wz, 0x2, 0.10f), 0.55f, 1.2f) * potScale,
                Lean = new Vector2(
                    (CrossPlantScale(wx, wy, wz, 0x4, 1f) - 1f) * 0.12f,
                    (CrossPlantScale(wx, wy, wz, 0x8, 1f) - 1f) * 0.12f) * potScale,
                Offset = potted || body.SolidShape >= 0 ? Vector2.zero : new Vector2(
                    (CrossPlantScale(wx, 0, wz, 0x10, 1f) - 1f) * 0.13f,
                    (CrossPlantScale(wx, 0, wz, 0x20, 1f) - 1f) * 0.13f),
                Spin = (CrossPlantScale(wx, 0, wz, 0x40, 1f) - 1f) * 30f,
            };

            // Plant bodies: on a planet the leafy parts are recorded as bodies (AddBredPart).
            _bredStage = ctx.RecordPlants && ctx.FloraTint != null;
            _bredCrystals = ctx.CrystalFarForms;
            _bredHash = cell.Hash;
            AddBredLayout(data, look.Layout, body, crown, in pose);
        }

        /// <summary>The parts of a bred plant by its layout (<see cref="FloraForm"/>): a solid body with the crown on top, the
        /// star, the tiered plant, the fan, or the plain rosette.</summary>
        private static void AddBredLayout(ChunkMeshData data, int layout, BredPart body, BredPart crown, in BredPose p)
        {
            if (body.SolidShape >= 0)
            {
                // A solid body (cactus, cap, crystal …) is its 3D form with its collider, like the solid flora; every layout
                // but the plain one sets the crown on top of it.
                float bodyTop = AddBredPart(data, body, p.Cell, p.Height, p.Width, p.Sky, p.Light, p.LightDir,
                    Vector2.zero, p.Offset, p.Spin, collide: true);
                if (layout != FloraForm.LayoutPlain)
                {
                    AddBredPart(data, crown, p.Cell + new Vector3(0f, bodyTop, 0f), p.Height * 0.45f, p.Width * 0.6f,
                        p.Sky, p.Light, p.LightDir, p.Lean, p.Offset, p.Spin, collide: false);
                }
            }
            else if (layout == FloraForm.LayoutStar)
            {
                // Star: the body twice — the second rosette turned by half a plane spacing and a little wider, so six planes
                // ring the stem.
                AddBredPart(data, body, p.Cell, p.Height, p.Width, p.Sky, p.Light, p.LightDir, p.Lean, p.Offset, p.Spin, collide: false);
                AddBredPart(data, body, p.Cell, p.Height, p.Width * 1.15f, p.Sky, p.Light, p.LightDir,
                    p.Lean, p.Offset, p.Spin + 30f, collide: false);
            }
            else if (layout == FloraForm.LayoutTiered)
            {
                // Tiered: the body fills the lower two thirds, the crown stands narrower on its tip (the tip of a leaning
                // body sits off the root by exactly its lean).
                float bodyTop = AddBredPart(data, body, p.Cell, p.Height * 0.65f, p.Width, p.Sky, p.Light, p.LightDir,
                    p.Lean, p.Offset, p.Spin, collide: false);
                AddBredPart(data, crown, p.Cell + new Vector3(0f, bodyTop, 0f), p.Height * 0.35f, p.Width * 0.6f,
                    p.Sky, p.Light, p.LightDir, p.Lean * 0.5f, p.Offset + p.Lean, p.Spin + 30f, collide: false);
            }
            else if (layout == FloraForm.LayoutFan)
            {
                // Fan: the body twice, leaning apart, and a small crown in the gap between the two.
                float fanRad = p.Spin * Mathf.Deg2Rad;
                var fan = new Vector2(Mathf.Cos(fanRad), Mathf.Sin(fanRad)) * Mathf.Min(0.3f * p.Height, 0.4f);
                AddBredPart(data, body, p.Cell, p.Height * 0.9f, p.Width, p.Sky, p.Light, p.LightDir,
                    p.Lean + fan, p.Offset, p.Spin, collide: false);
                AddBredPart(data, body, p.Cell, p.Height * 0.9f, p.Width, p.Sky, p.Light, p.LightDir,
                    p.Lean - fan, p.Offset, p.Spin + 30f, collide: false);
                AddBredPart(data, crown, p.Cell, p.Height * 0.55f, p.Width * 0.5f, p.Sky, p.Light, p.LightDir,
                    p.Lean, p.Offset, p.Spin + 15f, collide: false);
            }
            else
            {
                AddBredPart(data, body, p.Cell, p.Height, p.Width, p.Sky, p.Light, p.LightDir, p.Lean, p.Offset, p.Spin, collide: false);
            }
        }

        // ---------------------------------------------------------------- ladder, solid plant, shaped block

        /// <summary>
        /// Ladder (#803): a thin wall plate WITHOUT a collider, so the player can step into the cell and the climb detection
        /// (PlayerController.OnLadder) can actually engage — the old full collidable cube made the climb state unreachable
        /// from the side. Collider tris go to a throwaway list on purpose.
        ///
        /// Which wall it hugs is STORED since #909: a ladder placed by a player carries its own form (plate + mount face, or
        /// the free-standing pole) in the shape descriptor, so it keeps the side it was given and no longer flips when a
        /// neighbouring wall is mined. A ladder with no descriptor — placed before #909, by worldgen, or inside a ship
        /// layout — falls back to the original heuristic: lean on the first solid horizontal neighbour, else stand as a pole.
        /// </summary>
        private static void AddLadder(ChunkMeshData data, MeshBuild ctx, in MeshCell cell)
        {
            var dumpTris = _ladderColliderTrisDump ??= new List<int>();
            var dumpVerts = _ladderColliderVertsDump ??= new List<Vector3>();
            dumpTris.Clear();
            dumpVerts.Clear();
            int wx = cell.Wx, wy = cell.Wy, wz = cell.Wz;
            float ladSky = ctx.Light.Skylight(wx, wy + 1, wz);
            Vector3 ladBl = ctx.Light.BlockLightAt(wx, wy, wz);
            Vector3 ladBlDir = ctx.Light.BlockLightDirAt(wx, wy, wz);
            int ladDesc = ctx.Chunk.GetShapeLocal(WorldConstants.LocalIndex(cell.X, cell.Y, cell.Z));
            int ladShape = ShapeCode.ShapeOf(ladDesc);
            int ladUp = ladShape == (int)BlockShape.Panel ? ShapeCode.UpFaceOf(ladDesc)
                : ladShape == (int)BlockShape.Post ? -1
                : LadderMountUpFace(ctx.Content, ctx.World, wx, wy, wz);
            // #2439: the plate's picture is projected top-down (u = x, v = z) and rides the tilt. Tilting onto a ±X wall
            // (up-faces 2 and 3) maps the picture's u axis onto world Y, so the rails lay flat and the rungs stood up on those
            // two walls; a quarter turn before the tilt puts the rungs back across. The ±Z walls tilt about X and keep v
            // vertical — they were fine.
            int ladYaw = ladUp == 2 || ladUp == 3 ? 1 : 0;
            AddShapedBlock(data.Verts, data.OpaqueTris, dumpTris, dumpVerts, data.Colors, data.Uvs, data.Tangents, data.SkyUv, data.LeafUv,
                data.BlockLight, data.BlockLightDir,
                ladUp >= 2 ? (int)BlockShape.Panel : (int)BlockShape.Post,
                ladYaw, ladUp >= 2 ? ladUp : ShapeCode.UpPlusY, cell.Local, cell.Uv,
                cell.MatR, cell.MatG, cell.Emission, Color.black, 0f, ladSky, ladBl, ladBlDir,
                slots: ShapeFaceTextures.SlotsFor(ctx.Content, cell.Id), slotAtlas: ctx.Atlas);
        }

        /// <summary>
        /// Solid flora (cactus/crystal/mushroom/puffball/…): a fitting 3D form (cylinder/cone/dome/sphere) from the tested
        /// building-shape geometry instead of a plain cube — a big step up in "plant" read at ~cube cost, carrying the same
        /// flora tint (mode 1) + emission (glowcaps etc.). <paramref name="accentCode"/> is the cell's accent pick (#4012).
        /// </summary>
        private static void AddSolidFlora(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, float accentCode)
        {
            int wx = cell.Wx, wy = cell.Wy, wz = cell.Wz;
            // #2519: ONE skylight value for the whole form — the shader scales the flora sway by it (BbtsSwayShelter), so
            // per-face values would move the faces apart. Keep solid flora on this path.
            float flSky = ctx.Light.Skylight(wx, wy + 1, wz);
            Vector3 flBl = ctx.Light.BlockLightAt(wx, wy + 1, wz);
            Vector3 flBlDir = ctx.Light.BlockLightDirAt(wx, wy + 1, wz);
            Color flTint = cell.Dyed ? cell.Dye : cell.FloraTinted ? cell.SpeciesTint : Color.black;
            float flMode = cell.Dyed ? 3f : cell.FloraTinted ? 1f : 0f;
            // Per-plant scale + squash (#675): solid flora used to stamp the identical full-cell shape for every individual —
            // the single strongest "all flora is the same size" tell. A patchy bell (FloraScale) × rare runt/giant outliers
            // gives ~0.45..1.0 overall size, and an independent height-vs-radius squash makes cones read tall-thin vs
            // short-fat. SHRINK-ONLY (≤ the cell), anchored at the cell-floor centre; AddShapedBlock scales the collider with
            // the visual, so no invisible walls. All rolls per COLUMN (wy = 0): if a solid species ever stacks, the segments
            // agree.
            float flOutlier = FloraOutlier(wx, wz);
            float flBase = Mathf.Clamp(0.82f * FloraScale(wx, 0, wz, 0x1, 0.22f) * flOutlier, 0.45f, 1f);
            float flSquash = CrossPlantScale(wx, 0, wz, 0x3, 0.20f) - 1f; // ±0.2
            float flSizeY = Mathf.Clamp(flBase * (1f + flSquash), 0.4f, 1f);
            float flSizeXZ = Mathf.Clamp(flBase * (1f - flSquash * 0.6f), 0.4f, 1f);
            // Plant bodies: a solid plant has a generated body too (PlantForms.Solid). Its plain form stays in the mesh — it
            // is the far picture (a crystal: a few cut stones, ChunkMesher.CrystalFar.cs), marked like a crossed picture, and it
            // is the COLLIDER, which is why the body is scaled exactly like it (width and height apart).
            float flCode = accentCode;
            if (ctx.RecordPlants && ctx.FloraTint != null && ctx.Traits.PlantFamilyOf(cell.Id) >= 0)
            {
                int flHash = cell.Hash;
                data.PlantCells.Add(new PlantCell
                {
                    Local = cell.Local, Block = cell.Id.Value, Hash = flHash, Column = flHash,
                    Tint = flTint, Accent = cell.Dyed ? 0 : Mathf.RoundToInt(accentCode * 10f), Size = flSizeY, Width = flSizeXZ,
                    Sky = flSky, Light = flBl, Emission = cell.Emission,
                    Flags = (byte)(PlantCell.Solid | (flMode < 0.5f || flTint == Color.black ? PlantCell.OwnColour : 0)),
                });
                flCode += PlantBodies.StagedMark;
            }

            AddShapedBlock(data.Verts, data.OpaqueTris, data.ColliderTris, data.ColliderVerts, data.Colors, data.Uvs, data.Tangents, data.SkyUv,
                data.LeafUv, data.BlockLight, data.BlockLightDir,
                ctx.Traits.SolidFloraShapeOf(cell.Id), 0, ShapeCode.UpPlusY, cell.Local, cell.Uv,
                cell.MatR, cell.MatG, cell.Emission, flTint, flMode, flSky, flBl, flBlDir, flSizeXZ, flSizeY, animCode: cell.AnimCode,
                leafCode: flCode, farForm: ctx.CrystalFarForms ? CrystalFar.Of(ctx.Traits.CrystalFarOf(cell.Id), cell.Hash) : null);
        }

        /// <summary>
        /// A custom building SHAPE (sphere/dome/pyramid/ramp/…) stamped on a placed block: its own geometry (+ a matching
        /// collider) instead of the cube faces, carrying the dye colour through; it bows out of the neighbours' face culling,
        /// so a cube beside it still draws the face between them, unless a full side of it lies there (ChunkMesher.FormSides.cs).
        /// A painted design (#819) is its surface, in the paint
        /// submesh. A flower pot (#809) also gets its flower. <paramref name="paint"/> = the hull paint of a ship's block
        /// (black = none, #4761).
        /// </summary>
        private static void AddShapedCell(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, uint tf, int shapeDesc, int designId,
            Rect designRect, bool isWood, bool transparent, float leafFlag, Color paint)
        {
            int wx = cell.Wx, wy = cell.Wy, wz = cell.Wz;
            FormLight(ctx, in cell, out float shSky, out Vector3 shBl, out Vector3 shBlDir, out int openSides); // ChunkMesher.FormSides.cs
            int formKey = FormSides.KeyOf(shapeDesc), hiddenSides = 0;
            if (formKey >= 0)
            {
                hiddenSides = ctx.HiddenFormSides(wx, wy, wz, out int untouchable);
                ctx.FormRuns.Add(cell.X, cell.Y, cell.Z, formKey, untouchable, ctx.ColliderFaces);
            }
            Color shTint = designId != 0 ? Color.black : cell.Dyed ? cell.Dye : (isWood || cell.FloraTinted) ? cell.SpeciesTint : paint;
            bool painted = paint.r + paint.g + paint.b > 0.001f; // #4761: the ship's hull paint, as on the cube beside it
            float shTintMode = designId != 0 ? 0f : cell.Dyed ? 3f : isWood ? 4f : cell.FloraTinted ? 1f : painted ? 2f : 0f; // matches the cubes
            // #3287: a shaped see-through block (a glass stair or sphere) goes to the transparent submesh like a glass cube
            // does, and clear glass keeps its clear-pane code — otherwise it would be drawn opaque.
            var tris = designId != 0 ? data.PaintTris : transparent ? data.TransparentTris : data.OpaqueTris;
            int firstPane = data.TransparentTris.Count, firstVert = data.Verts.Count, firstTri = tris.Count;
            AddShapedBlock(data.Verts, tris, data.ColliderTris,
                data.ColliderVerts, data.Colors, data.Uvs, data.Tangents, data.SkyUv, data.LeafUv, data.BlockLight, data.BlockLightDir,
                ShapeCode.ShapeOf(shapeDesc), ShapeCode.OrientationOf(shapeDesc), ShapeCode.UpFaceOf(shapeDesc), cell.Local,
                designId != 0 ? designRect : cell.Uv,
                cell.MatR, cell.MatG, cell.Emission, shTint, shTintMode, shSky, shBl, shBlDir,
                slots: designId != 0 ? null : ShapeFaceTextures.SlotsFor(ctx.Content, cell.Id), slotAtlas: ctx.Atlas, // a painted design IS the surface
                formCell: ShapeCode.CellOf(shapeDesc), // #1961: which block of a form over several blocks this is
                animCode: designId != 0 ? 0f : cell.AnimCode, ownTile: cell.Uv, leafCode: transparent ? leafFlag : 0f,
                colourSlots: designId == 0 && !transparent, // Painted and see-through forms as today
                softEdges: ctx.SoftEdges, // #4304: the build's tier, not the preset of the moment
                hiddenSides: hiddenSides, collides: formKey < 0);
            if (openSides != 0)
            {
                LightCoveredForm(data, ctx.Light, in cell, tris, firstTri, openSides, lamps: !transparent || designId != 0);
            }

            LightShapedPane(data, ctx.Light, in cell, firstPane);
            if (!transparent || designId != 0)
            {
                SmoothFormLight(data, ctx, in cell, firstVert, shBl, shBlDir); // ChunkMesher.LampLight.cs
            }

            // Flower pot (#809): a small cross-billboard flower sits on the shaped planter, tinted like wild flora on this
            // world (per-world species hue). Purely visual — no collider. A bred plant planted in the pot (#2209 — the cell
            // above) takes the flower's place.
            if ((tf & TraitFlowerPot) != 0 && !ctx.Traits.Has(ctx.World(wx, wy + 1, wz), TraitBredPlant)
                && ctx.Content.GetBlock("flora_flower") is { } potFlower
                && potFlower.NumericId.Value != 0)
            {
                AddPotFlower(data, ctx, in cell, potFlower.NumericId, shSky, shBl, shBlDir);
            }
        }

        /// <summary>A shaped see-through block (a glass stair, slab or sphere) reads its block light like a glass cube: on every
        /// face only the lamp light of the room behind it (<see cref="MeshLight.LampBehindPane"/>). A slanted face blends the
        /// sides it leans toward. <paramref name="firstIndex"/> = where the block's triangles start in the transparent list.</summary>
        private static void LightShapedPane(ChunkMeshData data, MeshLight light, in MeshCell cell, int firstIndex)
        {
            if (light.Field == null)
            {
                return; // no lamp light near the chunk: every vertex carries zero already
            }

            var tris = data.TransparentTris;
            for (int t = firstIndex; t + 2 < tris.Count; t += 3)
            {
                Vector3 a = data.Verts[tris[t]];
                Vector3 n = Vector3.Cross(data.Verts[tris[t + 1]] - a, data.Verts[tris[t + 2]] - a).normalized;
                Vector3 lamp = Vector3.zero;
                for (int axis = 0; axis < 3; axis++)
                {
                    float share = n[axis] * n[axis];
                    if (share > 1e-4f)
                    {
                        lamp += share * light.LampBehindPane(cell.Wx, cell.Wy, cell.Wz, Faces[FaceIndexFor(axis, n[axis] > 0f ? 1 : -1)]);
                    }
                }

                data.BlockLight[tris[t]] = lamp;
                data.BlockLight[tris[t + 1]] = lamp;
                data.BlockLight[tris[t + 2]] = lamp;
            }
        }

        /// <summary>The flower of a flower pot (#809): a small cross billboard on the planter; with the plant bodies a small
        /// body too (half size, dead centre).</summary>
        private static void AddPotFlower(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, BlockId flower, float sky, Vector3 bl,
            Vector3 blDir)
        {
            var flowerUv = ctx.Atlas.TileUv(flower.Value);
            Color flowerTint = ctx.FloraTint != null ? ctx.FloraTint(flower) : Color.black;
            float potCode = LeafCodePlant;
            if (ctx.RecordPlants && ctx.FloraTint != null && ctx.Traits.PlantFamilyOf(flower) >= 0)
            {
                int potHash = cell.Hash;
                data.PlantCells.Add(new PlantCell
                {
                    Local = new Vector3(cell.X, cell.Y + 0.4f, cell.Z), Block = flower.Value, Hash = potHash, Column = potHash,
                    Tint = flowerTint, Accent = Mathf.RoundToInt(AccentCodeAt(cell.Wx, cell.Wz) * 10f), Size = 0.5f, Sky = sky, Light = bl,
                    Flags = (byte)(PlantCell.Exact | (flowerTint == Color.black ? PlantCell.OwnColour : 0)),
                });
                potCode += PlantBodies.StagedMark;
            }

            AddCrossPlant(data.Verts, data.OpaqueTris, data.Colors, data.Uvs, data.Tangents, data.SkyUv, data.LeafUv, data.BlockLight,
                data.BlockLightDir, new Vector3(cell.X, cell.Y + 0.4f, cell.Z), new Color(0.05f, 0f, 0.9f, 0f), flowerUv, sky, flowerTint,
                bl, blDir, Vector2.zero, Vector2.zero, 0f, 0.5f, 0.45f, 1f, leafCode: potCode);
        }

        // ---------------------------------------------------------------- formed devices and terrain forms

        /// <summary>
        /// The six cube faces of a cell drawn as a form (a formed device, a terrain form): per face whether the neighbour
        /// leaves it open, the skylight, block light and its direction of the cell it looks into, and the AO of an open face;
        /// near a lamp an open side also gets the light at its four corners, by the plain cubes' rule.
        /// The collider faces are recorded with the cube loop's rule — a full unit face toward each neighbour that leaves it
        /// open, a formed neighbour not counting — so the collision body is the cube's. <paramref name="sealable"/> = the cell
        /// ends flush with its closed sides (natural ground, not a device), so the full side of a slope or a slab closes one like
        /// a cube does. <paramref name="exposed"/> = the open faces as bits.
        /// </summary>
        private static DeviceCell ProbeFormFaces(MeshBuild ctx, in MeshCell cell, bool collidable, bool sealable, out int exposed)
        {
            var c = DeviceCellScratch();
            var traits = ctx.Traits;
            var world = ctx.World;
            var light = ctx.Light;
            int li = WorldConstants.LocalIndex(cell.X, cell.Y, cell.Z);
            exposed = 0;
            for (int f = 0; f < Faces.Length; f++)
            {
                var d = Faces[f];
                int ox = cell.Wx + d.X, oy = cell.Wy + d.Y, oz = cell.Wz + d.Z;
                bool open = traits.ExposesOpaqueFace(world(ox, oy, oz))
                    || (ctx.ShapedNeighbourOpens(ox, oy, oz) && !(sealable && ctx.FormSeals(ox, oy, oz, f)));
                if (open)
                {
                    exposed |= 1 << f;
                    if (collidable && !ctx.FormOnlyOpens(ox, oy, oz))
                    {
                        ctx.ColliderFaces[li] |= (byte)(1 << f);
                    }
                }

                c.Set(f, open, light.Skylight(ox, oy, oz), light.BlockLightAt(ox, oy, oz), light.BlockLightDirAt(ox, oy, oz),
                    open ? ctx.Ao.FaceAo(cell.Wx, cell.Wy, cell.Wz, f) : Vector4.one);
                // Open sides only: a side against a wall would take the light from beyond the wall's edge.
                c.Lit[f] = open && light.NearLit(ox, oy, oz)
                    && ctx.Ao.FaceCornerBlockLight(c.CornerLight, c.CornerLightDir, cell.Wx, cell.Wy, cell.Wz, f, c.Light[f], c.LightDir[f]);
                c.SkyVaries[f] = open && ctx.SmoothLamp && ctx.Ao.FaceCornerSky(c.CornerSky, f * 4, cell.Wx, cell.Wy, cell.Wz, f, c.Sky[f]);
            }

            return c;
        }

        /// <summary>
        /// Device forms (ChunkMesher.DeviceForms.cs): a device with a form is drawn from the form's boxes instead of its six
        /// cube faces. A device without a front turns its form toward the side the cube path would make its front
        /// (CubeFacing.DeriveFront); its tiles stay the cube's.
        /// </summary>
        private static void AddFormedDevice(ChunkMeshData data, MeshBuild ctx, in MeshCell cell, DeviceFormInfo info, in CubeLook look,
            bool collidable)
        {
            var c = ProbeFormFaces(ctx, in cell, collidable, sealable: false, out _);
            int front = look.Front >= 0 ? look.Front : OpenFront(ctx, cell.Wx, cell.Wy, cell.Wz);
            c.SetCubeTiles(ctx.Atlas, cell.Uv, look.HasCap, look.CapUv, look.UvRot, look.Tiles, look.Front);
            AddDeviceForm(data, ctx.Atlas, info, cell.Local, DeviceFormFaces.YawForFront(front), c,
                cell.MatR, cell.MatG, cell.Emission, look.TintMode, cell.AnimCode, look.Leaf, ctx.SoftEdges);
        }

        /// <summary>The side of a machine that looks into the open (<see cref="CubeFacing.DeriveFront"/>).</summary>
        private static int OpenFront(MeshBuild ctx, int wx, int wy, int wz)
        {
            var traits = ctx.Traits;
            var world = ctx.World;
            return CubeFacing.DeriveFront(
                traits.ExposesOpaqueFace(world(wx + 1, wy, wz)), traits.ExposesOpaqueFace(world(wx - 1, wy, wz)),
                traits.ExposesOpaqueFace(world(wx, wy, wz + 1)), traits.ExposesOpaqueFace(world(wx, wy, wz - 1)));
        }

        /// <summary>
        /// #3964 terrain forms (ChunkMesher.TerrainForms.cs): a natural terrain cell drawn as its form (a terrain step:
        /// ChunkMesher.TerrainSteps.cs), the collider faces by the cube rule as for a formed device. False when one of the older
        /// forms is over its budget: the cell's collider faces are cleared again and the cube path draws (and records) it.
        /// </summary>
        private static bool AddTerrainCell(ChunkMeshData data, MeshBuild ctx, TerrainFormContext terrain, in MeshCell cell,
            in CubeLook look, bool collidable)
        {
            var c = ProbeFormFaces(ctx, in cell, collidable, sealable: true, out int exposed);
            if (terrain.Steps)
            {
                ShareTerrainLight(c);
                c.SetCubeTiles(ctx.Atlas, cell.Uv, look.HasCap, look.CapUv, look.UvRot, look.Tiles, -1);
                AddTerrainStep(data, ctx, terrain, in cell, in look, c, exposed);
                return true;
            }

            if (!terrain.BuildFaces(cell.Wx, cell.Wy, cell.Wz, exposed))
            {
                ctx.ColliderFaces[WorldConstants.LocalIndex(cell.X, cell.Y, cell.Z)] = 0; // over budget: the cube path records them again
                return false;
            }

            ShareTerrainLight(c);
            c.SetCubeTiles(ctx.Atlas, cell.Uv, look.HasCap, look.CapUv, look.UvRot, look.Tiles, -1);
            AddTerrainForm(data, terrain.Rects, cell.Local, c, cell.MatR, cell.MatG, cell.Emission, look.TintMode, cell.AnimCode, look.Leaf);
            return true;
        }

        /// <summary>How high the crossed picture of a strand in the water (kelp, seagrass) may stand: it ends under the lowest
        /// trough of the waves. The waves only ever sink the surface, so a taller one looked out of the open sea as a row of
        /// dashes a pixel high.</summary>
        private static float HeightUnderWater(MeshBuild build, int wx, int wy, int wz, float height)
        {
            for (int up = 1; up <= 4; up++)
            {
                if (build.IsWaterSurface(wx, wy + up - 1, wz))
                {
                    return Mathf.Min(height, up - WaterSurfaceInset - 0.17f);
                }
            }

            return height;
        }
    }
}
