// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The block texture atlas: 32×32 slots of 64×64 px (2048²), assembled at runtime. A block's tile sits in the
    /// slot of its numeric id and comes from <see cref="GameTextures"/> (the bundled tile, the player's local
    /// pack or the world's textures); a block without any tile is painted in code from its base colour plus
    /// per-block detail. Variant tiles, log end grain and the normal/cavity atlas are derived from the result.
    /// The slot bands are described in <see cref="AtlasBands"/>. The chunk mesher UV-maps faces into this atlas.
    /// <para>
    /// The atlas is not frozen after the build (#1952): when a texture layer changes, the affected tiles are
    /// repainted in ONE batch — derived tiles follow, the normal atlas is rebuilt and <see cref="Changed"/> tells
    /// the owners to re-bind it. Slots and UVs stay, so no chunk mesh has to be rebuilt for an override.
    /// </para>
    /// </summary>
    public sealed partial class BlockTextureAtlas
    {
        public const int Tile = 64;
        // 16x16 = 256 tile slots (1024x1024 atlas). data/blocks.json already has 80 blocks; the old 8x8 = 64
        // slots silently left every block with id >= 64 (the newer flora + doors) untextured — a grey, alpha-
        // less tile, which also broke their cutout leaves. Keep this comfortably above the block count.
        // School club wave 3 (#1765): 32x32 = 1024 slots (2048x2048 atlas) — the wave adds ~15 blocks to 173 and the
        // variants fill 33 slots from the top. Since #1952 the slots are shared out in bands (AtlasBands): only the
        // first band belongs to blocks, and GameContent.AtlasTileCapacity mirrors that band's end (512 since #4268).
        public const int Cols = AtlasBands.Cols;
        public const int Rows = AtlasBands.Rows;

        public Texture2D Texture { get; }

        /// <summary>A tangent-space normal map derived from the colour atlas (Sobel on luminance), so flat
        /// block faces catch the light with micro-relief (cracks, rivets, grain). Same tile layout as
        /// <see cref="Texture"/>; the block shader samples it for per-pixel lighting. The ALPHA channel
        /// carries a cavity/crevice AO (steep luminance edges → darker) the shader multiplies into the
        /// diffuse for texture-scale depth.</summary>
        public Texture2D NormalTexture { get; private set; }

        /// <summary>Frees the atlas textures. Unity never garbage-collects <c>Texture2D</c>s created via
        /// <c>new</c>, so the owner (GameBootstrap / MenuBackground) must call this when it is destroyed —
        /// otherwise every menu↔world cycle permanently leaks both full atlases (#423).</summary>
        public void Destroy()
        {
            GameTextures.Changed -= OnTexturesChanged;
            DestroyCalmMask();
            FxKit.ForgetDebrisAtlas(this, _shared); // the textured debris must not keep reading a destroyed atlas
            if (Texture != null)
            {
                UnityEngine.Object.Destroy(Texture);
            }

            if (NormalTexture != null)
            {
                UnityEngine.Object.Destroy(NormalTexture);
                NormalTexture = null;
            }
        }

        // #1523: one atlas per process and content snapshot. Five owners (GameBootstrap, MenuBackground,
        // IntroCinematic, ShipEditor, StructureEditor) used to build + destroy their own 2 × 4 MiB atlas on
        // every menu↔world↔editor transition — ~100 ms of main-thread painting and Sobel each time. Now the
        // first owner builds it, the others share it, and the current one stays warm for the next owner.
        private static BlockTextureAtlas _shared;
        private static GameContent _sharedContent;
        private int _refs;

        /// <summary>The process-wide atlas for this content snapshot (built on first request), with one
        /// reference for the caller — pair with <see cref="Release"/>. A different content snapshot (a
        /// content re-load) gets a fresh atlas; the old one lives until its last owner releases it.</summary>
        public static BlockTextureAtlas Acquire(GameContent content)
        {
            if (_shared == null || _sharedContent != content || _shared.Texture == null)
            {
                _shared = new BlockTextureAtlas(content);
                _sharedContent = content;
            }

            _shared._refs++;
            FxKit.UseDebrisAtlas(_shared); // the textured debris reads the atlas the game draws with
            return _shared;
        }

        /// <summary>Drops one owner's reference. The current shared atlas stays cached for the next owner;
        /// a superseded one is destroyed with its last reference.</summary>
        public void Release()
        {
            if (_refs > 0)
            {
                _refs--;
            }

            if (_refs == 0 && !ReferenceEquals(this, _shared))
            {
                Destroy();
            }
        }

        private readonly GameContent _content;

        /// <summary>The content snapshot this atlas was painted from. Its face tiles (#2124) were dealt from exactly this
        /// content, so a caller that only holds the atlas (an icon, an editor view) resolves a block's faces against it and
        /// can never pair the slots with a different block table (#2744).</summary>
        public GameContent Content => _content;

        /// <summary>Raised after tiles were repaired in place (a texture layer changed). The normal atlas is a
        /// NEW texture object afterwards, so every owner must re-bind <see cref="NormalTexture"/> on its
        /// materials and drop what it derived from tile colours (far terrain, minimap, icons).</summary>
        public event System.Action Changed;

        public BlockTextureAtlas(GameContent content)
        {
            _content = content;
            Texture = new Texture2D(Cols * Tile, Rows * Tile, TextureFormat.RGBA32, mipChain: true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            foreach (var b in content.Blocks.Values)
            {
                int id = b.NumericId.Value;
                if (id > 0 && id < AtlasBands.BlockEnd)
                {
                    PaintTile(id, b);
                }
            }

            PaintFaceTiles(content);
            RefreshBiomeLooks(); // #3289: which extras-band slot each biome look sits in
            BuildVariants(content);
            BuildCapTiles(content);
            foreach (var b in content.Blocks.Values)
            {
                UpdateStrip(b.NumericId.Value, b); // animated tiles (#1957): their frames as a strip in the dynamic band
            }

            PublishAnimation();
            PublishGasPalette();
            Texture.Apply(updateMipmaps: true);
            BuildNormalAtlas(); // derives from the final atlas, so variants get normals automatically
            PublishCalmMask(); // which slots hold a calm tile
            FxKit.UseDebrisAtlas(this); // the debris cubes show pieces of these tiles
            GameTextures.Changed += OnTexturesChanged;
        }

        private static readonly int GasLoId = Shader.PropertyToID("_Sc_GasLo");
        private static readonly int GasMidId = Shader.PropertyToID("_Sc_GasMid");
        private static readonly int GasHiId = Shader.PropertyToID("_Sc_GasHi");

        /// <summary>#2128: the gas sea is shaded as a drifting haze in world space, not by tiling its tile once per block —
        /// but in the tile's own colours. Its darkest, average and brightest tones (the mean of the darkest and of the
        /// brightest fifth of its pixels) go to the transparent block shader as three globals, so a texture pack that
        /// repaints the gas recolours the haze too. No gas block (older content) → nothing to publish.</summary>
        private void PublishGasPalette()
        {
            var gas = _content.GetBlock("gas");
            int id = gas != null ? gas.NumericId.Value : 0;
            if (id <= 0 || id >= AtlasBands.BlockEnd)
            {
                return;
            }

            var pixels = Texture.GetPixels((id % Cols) * Tile, (id / Cols) * Tile, Tile, Tile);
            var lum = new float[pixels.Length];
            var order = new int[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                lum[i] = (0.299f * pixels[i].r) + (0.587f * pixels[i].g) + (0.114f * pixels[i].b);
                order[i] = i;
            }

            System.Array.Sort(lum, order); // ascending luminance; `order` follows
            int fifth = pixels.Length / 5;
            Color Mean(int from, int count)
            {
                Color sum = Color.black;
                for (int k = from; k < from + count; k++)
                {
                    sum += pixels[order[k]];
                }

                return sum / count;
            }

            Color lo = Mean(0, fifth), mid = Mean(0, pixels.Length), hi = Mean(pixels.Length - fifth, fifth);
            lo.a = mid.a = hi.a = 1f; // a > 0.5 = published
            Shader.SetGlobalColor(GasLoId, ShaderColor.Srgb(lo));
            Shader.SetGlobalColor(GasMidId, ShaderColor.Srgb(mid));
            Shader.SetGlobalColor(GasHiId, ShaderColor.Srgb(hi));
        }

        /// <summary>A texture layer changed: repaint the affected block tiles (an empty set = all of them), let the
        /// derived tiles follow, and rebuild the normal atlas once for the whole batch.</summary>
        private void OnTexturesChanged(System.Collections.Generic.IReadOnlyCollection<string> keys)
        {
            if (Texture == null || _content == null)
            {
                return;
            }

            bool any = false;
            if (keys == null || keys.Count == 0)
            {
                foreach (var b in _content.Blocks.Values)
                {
                    any |= RepaintBlock(b);
                }

                foreach (var kv in _faceTiles)
                {
                    PaintFaceTile(kv.Key, kv.Value);
                    any = true;
                }
            }
            else
            {
                foreach (string key in keys)
                {
                    var def = _content.GetBlock(key);
                    if (def != null)
                    {
                        any |= RepaintBlock(def);
                        // #2851: a block's own tile can be another block's look — the leaf slots share one pool, so
                        // tree_leaves_b may wear the tree_leaves tile on this world.
                        any |= RepaintLookWearers(key);
                    }
                    else if (_faceTiles.TryGetValue(key, out int faceSlot))
                    {
                        PaintFaceTile(key, faceSlot); // a casing or lid a player repainted in the texture editor (#2124)
                        any = true;
                    }
                    else
                    {
                        any |= RepaintLookWearers(key); // #2832: a look tile the current world shows
                    }
                }
            }

            if (!any)
            {
                return; // a creature hide or an icon changed — nothing in this atlas
            }

            FinishRepaint();
        }

        /// <summary>Publishes a batch of repainted slots: the animation strips, the gas palette, the mip chain, a new
        /// normal atlas, and <see cref="Changed"/> for the owners.</summary>
        private void FinishRepaint()
        {
            PublishAnimation();
            RefreshBiomeLooks(); // #3289: a repaint of a look block or of one of its looks may switch its looks on or off
            PublishGasPalette();
            Texture.Apply(updateMipmaps: true);
            PublishCalmMask(); // a repaint may have put a calm tile into a slot or taken one out
            var oldNormals = NormalTexture;
            BuildNormalAtlas();
            _avgColor.Clear();
            RebindNormals();
            Changed?.Invoke();
            DestroyRetired(oldNormals); // after the owners re-bound the new ones
        }

        /// <summary>The pixels in a block's slot right now (whatever layer won), as a raw RGBA32 frame with rows
        /// bottom-up — the texture editor opens a block that has no bundled tile from here.</summary>
        public byte[] ReadTile(ushort id) => ReadSlot(id % Cols * Tile, id / Cols * Tile);

        /// <summary>The block's tile as SHIPPED, ignoring the local pack and world textures: the bundled tile, or —
        /// for the blocks that have none — the tile painted in code. "Reset" and "before / after" in the texture
        /// editor show this. The code-painted ones are drawn into slot 0 (air, never rendered) and read back, so
        /// the live slot and the GPU copy stay untouched.</summary>
        public byte[] OfficialTile(BlockDefinition def)
        {
            var bundled = GameTextures.Official(def.Key);
            if (bundled != null)
            {
                return bundled.Frames[0];
            }

            _officialOnly = true;
            try
            {
                PaintTile(0, def);
            }
            finally
            {
                _officialOnly = false;
            }

            return ReadSlot(0, 0);
        }

        /// <summary>Test seam (#2906): the tile the CODE paints for a block — base colour, grain, tiled edge and the
        /// per-block look — even when a bundled tile, a pack or a world texture would win (every asset lookup, the world
        /// look included, is skipped). Drawn into slot 0 (air, never rendered) and read back like
        /// <see cref="OfficialTile"/>, so the live slots and the GPU copy stay untouched. Raw RGBA32, rows bottom-up.</summary>
        public byte[] ProceduralTileForTest(BlockDefinition def)
        {
            _proceduralOnly = true;
            try
            {
                PaintTile(0, def);
            }
            finally
            {
                _proceduralOnly = false;
            }

            return ReadSlot(0, 0);
        }

        private bool _officialOnly;
        private bool _proceduralOnly;

        private byte[] ReadSlot(int ox, int oy)
        {
            var px = Texture.GetPixels(ox, oy, Tile, Tile); // one tile, not the 16 MB the whole atlas would be
            var raw = new byte[Tile * Tile * 4];
            for (int i = 0, o = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                raw[o++] = c.r;
                raw[o++] = c.g;
                raw[o++] = c.b;
                raw[o++] = c.a;
            }

            return raw;
        }

        private static readonly int NormalTexId = Shader.PropertyToID("_NormalTex");
        private readonly System.Collections.Generic.List<Material> _normalUsers = new System.Collections.Generic.List<Material>();

        /// <summary>Binds <see cref="NormalTexture"/> to a block material and keeps it bound: a repaint replaces the
        /// normal atlas with a new texture object, and a material left on the old one would light every block
        /// flat. Owners call this instead of setting <c>_NormalTex</c> themselves.</summary>
        public void BindNormals(Material material)
        {
            if (material == null)
            {
                return;
            }

            SetDerivedTextures(material);
            _normalUsers.RemoveAll(m => m == null); // destroyed materials compare equal to null in Unity
            if (!_normalUsers.Contains(material))
            {
                _normalUsers.Add(material);
            }
        }

        private void RebindNormals()
        {
            _normalUsers.RemoveAll(m => m == null);
            foreach (var m in _normalUsers)
            {
                SetDerivedTextures(m);
            }
        }

        private bool RepaintBlock(BlockDefinition def)
        {
            int id = def.NumericId.Value;
            if (id <= 0 || id >= AtlasBands.BlockEnd)
            {
                return false;
            }

            PaintTile(id, def);
            UpdateStrip(id, def);
            if (_variants.TryGetValue((ushort)id, out var slots))
            {
                bool flora = System.Array.IndexOf(FloraVariantKeys, def.Key) >= 0;
                for (int v = 0; v < slots.Length; v++)
                {
                    PaintVariantSlot((ushort)id, slots[v], v, flora);
                }
            }

            if (_capTiles.TryGetValue((ushort)id, out ushort cap))
            {
                PaintCap(def, cap);
            }

            return true;
        }

        // ---------------------------------------------------------------- face tiles (#2124)
        //
        // The bundled textures a block FACE shows that are no block — a machine's casing side, a crate lid — named in
        // data/blocks.json (faces[].tile) and dealt into the extras band by FaceTileBand. ShapeFaceTextures derives the
        // same slots from the same content, so the mesher maps faces onto exactly the tiles painted here.

        private System.Collections.Generic.IReadOnlyDictionary<string, int> _faceTiles
            = new System.Collections.Generic.Dictionary<string, int>();

        private void PaintFaceTiles(GameContent content)
        {
            _faceTiles = ShapeFaceTextures.TextureSlots(content, out var overflow);
            foreach (var kv in _faceTiles)
            {
                PaintFaceTile(kv.Key, kv.Value);
            }

            foreach (string key in overflow)
            {
                // Loud on purpose: a face whose tile found no slot shows its block's own tile instead, and nobody
                // would notice a wrong casing until a player files it. BlockFaceTextureTests catches this in CI.
                Debug.LogError($"[BlockTextureAtlas] the extras band is full ({FaceTileBand.Capacity} face tiles): '{key}' got no slot");
            }
        }

        private void PaintFaceTile(string key, int slot)
        {
            int ox = (slot % Cols) * Tile, oy = (slot / Cols) * Tile;
            _paintedCalm = false;
            if (TryPaintFromAsset(key, ox, oy))
            {
                // A face tile drawn in the calm style keeps its pattern like a block's calm tile — the grass sod's earth
                // and green would else be mixed toward one colour by the texture calm.
                MarkCalmSlot(slot, _paintedCalm);
                return;
            }

            MarkCalmSlot(slot, false);

            // Named in the data but not in the build: a neutral grey plate, reported — never a random neighbour tile.
            Debug.LogError($"[BlockTextureAtlas] face tile '{key}' is named in blocks.json but has no texture (Resources/textures/{key}.bytes)");
            var grey = new Color32[Tile * Tile];
            for (int i = 0; i < grey.Length; i++)
            {
                int x = i % Tile, y = i / Tile;
                bool edge = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                byte v = edge ? (byte)70 : (byte)120;
                grey[i] = new Color32(v, v, v, 255);
            }

            Texture.SetPixels32(ox, oy, Tile, Tile, grey);
        }

        /// <summary>Natural blocks whose visible tiling is broken with procedural variant tiles
        /// (+ 90° face rotation in the mesher). Ship/tech panels are excluded — those must align.</summary>
        private static readonly string[] VariantKeys =
            { "stone", "dirt", "sand", "snow", "basalt", "deepslate", "granite", "mud" };

        /// <summary>High-visibility flora whose one-tile-per-species look is broken with variant tiles too
        /// (#675). These get the silhouette-aware <see cref="PaintFloraVariant"/> (cutout alpha respected,
        /// no cracks/speckles — those read as stone artefacts on a plant). Kept to ~8 signature species:
        /// each costs 2 of the 256 atlas slots, and the capacity guard skips the rest if the atlas fills.</summary>
        private static readonly string[] FloraVariantKeys =
            { "flora_plant", "flora_fern", "flora_flower", "flora_bush", "flora_grasstuft", "flora_dryshrub", "flora_mushroom", "flora_cactus" };

        private readonly System.Collections.Generic.Dictionary<ushort, ushort[]> _variants = new();

        /// <summary>The extra atlas slots painted as variants of this block's base tile, if any.</summary>
        public bool TryGetVariants(ushort id, out ushort[] slots) => _variants.TryGetValue(id, out slots);

        /// <summary>Paints 2 derived variant tiles per natural block (cracked-darker / speckled-lighter)
        /// into spare atlas slots, filled from the TOP slot downward so they never collide with real
        /// block ids (which grow upward). Deterministic per block, so all clients agree.</summary>
        private void BuildVariants(GameContent content)
        {
            int maxId = 0;
            foreach (var b in content.Blocks.Values)
            {
                maxId = Mathf.Max(maxId, b.NumericId.Value);
            }

            int next = DealVariants(content, VariantKeys, flora: false, maxId, Cols * Rows - 1);

            // Flora variants (#675) fill downward AFTER the ground blocks, so the long-shipped ground
            // variant slots keep their exact positions (saves/screenshots stay pixel-identical there).
            DealVariants(content, FloraVariantKeys, flora: true, maxId, next);
        }

        /// <summary>Gives each block of <paramref name="keys"/> two variant slots, counting down from
        /// <paramref name="next"/>, and paints them. Returns the next free slot. Stops at a full derived band.</summary>
        private int DealVariants(GameContent content, string[] keys, bool flora, int maxId, int next)
        {
            foreach (var key in keys)
            {
                var def = content.GetBlock(key);
                if (def == null || def.NumericId.Value == 0 || def.NumericId.Value >= Cols * Rows)
                {
                    continue;
                }

                if (next - 2 <= maxId || next - 1 < AtlasBands.DerivedStart)
                {
                    // The derived band is full — skip the remaining variants rather than overwrite other tiles, but say
                    // so (#2124): a skipped variant used to vanish without a trace.
                    Debug.LogError($"[BlockTextureAtlas] the derived band is full: '{key}' gets no variant tiles");
                    break;
                }

                ushort baseId = def.NumericId.Value;
                var slots = new ushort[2];
                for (int v = 0; v < 2; v++)
                {
                    slots[v] = (ushort)next--;
                    PaintVariantSlot(baseId, slots[v], v, flora);
                }

                _variants[baseId] = slots;
            }

            return next;
        }

        /// <summary>Paints one variant slot: the silhouette-aware plant variant (a painted plant stays as painted) or the
        /// ground variant.</summary>
        private void PaintVariantSlot(ushort baseId, ushort slot, int variant, bool flora)
        {
            if (!flora)
            {
                PaintVariant(baseId, slot, variant);
            }
            else if (!TryPaintPaintedFloraVariant(baseId, slot, variant))
            {
                PaintFloraVariant(baseId, slot, variant);
            }
        }

        /// <summary>
        /// Blocks that get their own TOP/BOTTOM tile — the first per-face textures in the atlas.
        /// <para>
        /// Until now every block wore one tile on all six sides, so a felled trunk showed bark on its cut
        /// ends. A player noticed immediately and filed it as "Keine Rille :(" — no growth rings in the logs,
        /// the way Minecraft does them. Cheap to fix once the mesher can pick a UV per face, and the same
        /// mechanism is what grass-on-top, crate lids and machine fronts will want next.
        /// </para>
        /// </summary>
        // #2851: the pale bark (TreeWood.PaleLogKey) appended, so the two older caps keep their slots. Every key here must
        // be a TreeWood trunk or the ground block of BlockTextureAtlas.GroundTops.cs. Used: 36 of the band's 40 slots.
        private static readonly string[] CapTileKeys = { TreeWood.LogKey, TreeWood.GiantLogKey, TreeWood.PaleLogKey, GroundTopKey };

        private readonly System.Collections.Generic.Dictionary<ushort, ushort> _capTiles = new();

        /// <summary>The atlas slot to use on this block's top and bottom faces, if it has a distinct one.</summary>
        public bool TryGetCapTile(ushort id, out ushort slot) => _capTiles.TryGetValue(id, out slot) && !WearsPaintingOnly(id);

        /// <summary>Paints one cap tile per <see cref="CapTileKeys"/> block into the spare slots left
        /// after the variants, continuing the same top-down fill so real block ids are never overwritten.</summary>
        private void BuildCapTiles(GameContent content)
        {
            int maxId = 0;
            foreach (var b in content.Blocks.Values)
            {
                maxId = Mathf.Max(maxId, b.NumericId.Value);
            }

            // Continue below whatever BuildVariants consumed rather than guessing: count the slots it took.
            int used = 0;
            foreach (var kv in _variants)
            {
                used += kv.Value.Length;
            }

            int next = Cols * Rows - 1 - used;
            foreach (var key in CapTileKeys)
            {
                var def = content.GetBlock(key);
                if (def == null || def.NumericId.Value == 0 || def.NumericId.Value >= Cols * Rows)
                {
                    continue;
                }

                if (next <= maxId || next < AtlasBands.DerivedStart)
                {
                    // Band full — the block keeps its single all-faces tile rather than eating another slot. Reported
                    // (#2124): per-face tiles belong in the extras band (blocks.json faces), not here.
                    Debug.LogError($"[BlockTextureAtlas] the derived band is full: '{key}' gets no cap tile");
                    break;
                }

                ushort slot = (ushort)next--;
                PaintCap(def, slot);
                _capTiles[def.NumericId.Value] = slot;
            }
        }

        /// <summary>Derives an end-grain tile from a log's bark tile: concentric growth rings around a slightly
        /// off-centre heart, over the bark's own colours so the per-world bark tint keeps matching, with the
        /// bark left as a rim so a stack of logs still reads as round.</summary>
        private void PaintEndGrain(ushort baseId, ushort slot)
        {
            int sx = (baseId % Cols) * Tile, sy = (baseId / Cols) * Tile;
            int dx = (slot % Cols) * Tile, dy = (slot / Cols) * Tile;
            var px = Texture.GetPixels(sx, sy, Tile, Tile);

            // Average the bark as the base wood colour, then lighten it: cut wood is paler than bark.
            float ar = 0f, ag = 0f, ab = 0f;
            for (int i = 0; i < px.Length; i++)
            {
                ar += px[i].r; ag += px[i].g; ab += px[i].b;
            }

            var wood = new Color(
                Mathf.Clamp01(ar / px.Length * 1.45f),
                Mathf.Clamp01(ag / px.Length * 1.38f),
                Mathf.Clamp01(ab / px.Length * 1.25f));

            const float centre = (Tile - 1) / 2f;
            float hx = centre + Tile * 0.06f, hy = centre - Tile * 0.05f; // heart slightly off-centre — trees are not lathes
            float rim = Tile * 0.46f;   // bark rim starts here
            float ringWidth = Tile / 14f;

            for (int y = 0; y < Tile; y++)
            {
                for (int x = 0; x < Tile; x++)
                {
                    int i = y * Tile + x;
                    float ddx = x - hx, ddy = y - hy;
                    float r = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    if (r >= rim)
                    {
                        continue; // keep the original bark around the edge
                    }

                    // Rings: a slow sine on the radius, wobbled by angle so they aren't perfect circles.
                    float wobble = Mathf.Sin(Mathf.Atan2(ddy, ddx) * 3f) * (Tile * 0.03f);
                    float band = Mathf.Sin((r + wobble) / ringWidth * Mathf.PI);
                    float k = 0.86f + 0.14f * (band * 0.5f + 0.5f);
                    if (r < Tile * 0.05f)
                    {
                        k *= 0.82f; // the darker heart at the very centre
                    }

                    px[i] = new Color(
                        Mathf.Clamp01(wood.r * k), Mathf.Clamp01(wood.g * k), Mathf.Clamp01(wood.b * k), px[i].a);
                }
            }

            Texture.SetPixels(dx, dy, Tile, Tile, px);
        }

        /// <summary>Variant tiles for flora (#675) — silhouette-aware, unlike <see cref="PaintVariant"/>:
        /// only pixels inside the plant's cutout alpha are touched. Variant A reads sparser + darker (edge
        /// pixels of the silhouette eroded away, the rest gently darkened); variant B lighter with a warm
        /// lean (silhouette untouched). Solid flora tiles without cutout alpha (cactus/mushroom map onto 3D
        /// shapes) skip the erosion — a zeroed pixel would render BLACK on an opaque shape, not transparent.</summary>
        private void PaintFloraVariant(ushort baseId, ushort slot, int variant)
        {
            int sx = (baseId % Cols) * Tile, sy = (baseId / Cols) * Tile;
            int dx = (slot % Cols) * Tile, dy = (slot / Cols) * Tile;
            var px = Texture.GetPixels(sx, sy, Tile, Tile);
            var rng = new System.Random(baseId * 31 + variant + 7777);

            static Color Tint(Color c, float kr, float kg, float kb)
                => new(Mathf.Clamp01(c.r * kr), Mathf.Clamp01(c.g * kg), Mathf.Clamp01(c.b * kb), c.a);

            bool hasCutout = false;
            for (int i = 0; i < px.Length && !hasCutout; i++)
            {
                hasCutout = px[i].a <= 0.5f;
            }

            if (variant == 0)
            {
                var src = (Color[])px.Clone();
                for (int y = 0; y < Tile; y++)
                {
                    for (int x = 0; x < Tile; x++)
                    {
                        int i = y * Tile + x;
                        if (src[i].a <= 0.5f)
                        {
                            continue;
                        }

                        // Boundary test: bounds checks FIRST so the neighbour reads never go out of range.
                        bool edge = hasCutout
                            && (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1
                                || src[i - 1].a <= 0.5f || src[i + 1].a <= 0.5f
                                || src[i - Tile].a <= 0.5f || src[i + Tile].a <= 0.5f);
                        if (edge && rng.Next(100) < 40)
                        {
                            px[i] = new Color(0f, 0f, 0f, 0f);
                            continue;
                        }

                        px[i] = Tint(px[i], 0.90f, 0.92f, 0.90f);
                    }
                }
            }
            else
            {
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i].a > 0.5f)
                    {
                        px[i] = Tint(px[i], 1.10f, 1.08f, 1.00f);
                    }
                }
            }

            Texture.SetPixels(dx, dy, Tile, Tile, px);
        }

        private void PaintVariant(ushort baseId, ushort slot, int variant)
        {
            if (IsCalmSlot(baseId))
            {
                PaintCalmVariant(baseId, slot, variant); // mirrored and a small tone step, no cracks or speckles
                return;
            }

            MarkCalmSlot(slot, false);
            int sx = (baseId % Cols) * Tile, sy = (baseId / Cols) * Tile;
            int dx = (slot % Cols) * Tile, dy = (slot / Cols) * Tile;
            var px = Texture.GetPixels(sx, sy, Tile, Tile);
            var rng = new System.Random(baseId * 31 + variant);

            static Color Scale(Color c, float k)
                => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

            if (variant == 0)
            {
                // Variant A: a touch darker with a few thin cracks. Kept SUBTLE (0.96/0.70 — was
                // 0.90/0.55): the old darkening made plain stone read as basalt once a player stared at a
                // whole tunnel of it (user playtest 2026-07-26, "everything turned to basalt").
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = Scale(px[i], 0.96f);
                }

                for (int c = 0; c < 3; c++)
                {
                    int x = rng.Next(Tile), y = rng.Next(Tile);
                    int steps = Tile / 2 + rng.Next(Tile / 2);
                    for (int s = 0; s < steps; s++)
                    {
                        px[Mathf.Clamp(y, 0, Tile - 1) * Tile + Mathf.Clamp(x, 0, Tile - 1)] =
                            Scale(px[Mathf.Clamp(y, 0, Tile - 1) * Tile + Mathf.Clamp(x, 0, Tile - 1)], 0.70f);
                        x += rng.Next(3) - 1;
                        y += rng.Next(3) - 1;
                    }
                }
            }
            else
            {
                // Variant B: slightly lighter with small two-tone speckles (pebbles/veins).
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = Scale(px[i], 1.06f);
                }

                for (int s = 0; s < 30; s++)
                {
                    int x = rng.Next(Tile - 1), y = rng.Next(Tile - 1);
                    float k = rng.Next(2) == 0 ? 0.72f : 1.18f;
                    px[y * Tile + x] = Scale(px[y * Tile + x], k);
                    px[y * Tile + x + 1] = Scale(px[y * Tile + x + 1], k);
                    px[(y + 1) * Tile + x] = Scale(px[(y + 1) * Tile + x], k);
                }
            }

            Texture.SetPixels(dx, dy, Tile, Tile, px);
        }

        private readonly System.Collections.Generic.Dictionary<ushort, Color> _avgColor = new();

        /// <summary>Average opaque colour of a block's atlas tile (cached) — "what this ground looks
        /// like from far away", used for the orbital planet-sphere colours.</summary>
        public Color AverageColor(ushort id)
        {
            if (_avgColor.TryGetValue(id, out var cached))
            {
                return cached;
            }

            var px = Texture.GetPixels(id % Cols * Tile, id / Cols * Tile, Tile, Tile);
            float r = 0f, g = 0f, b = 0f;
            int n = 0;
            for (int i = 0; i < px.Length; i += 4) // every 4th pixel is plenty for an average
            {
                if (px[i].a < 0.5f)
                {
                    continue;
                }

                r += px[i].r; g += px[i].g; b += px[i].b; n++;
            }

            var avg = n > 0 ? new Color(r / n, g / n, b / n) : new Color(0.5f, 0.5f, 0.5f);
            _avgColor[id] = avg;
            return avg;
        }

        /// <summary>UV rect of a block's tile (with a tiny inset to avoid bleeding).</summary>
        public Rect TileUv(ushort id)
        {
            int x = id % Cols, y = id / Cols;
            float w = 1f / Cols, h = 1f / Rows, inset = 0.001f;
            return new Rect(x * w + inset, y * h + inset, w - 2f * inset, h - 2f * inset);
        }

        private void PaintTile(int id, BlockDefinition def)
        {
            string key = def.Key;
            int ox = (id % Cols) * Tile, oy = (id / Cols) * Tile;
            _paintedCalm = false; // set by TryPaintFromAsset when the tile it blits is exempt from the texture calm

            // Prefer a generated block texture (Resources/textures/<key>.bytes); fall back to the
            // procedural tile when none is bundled. The procedural tint comes from the curated palette
            // when there is an entry, else from the authored `color` in blocks.json (#1051 — it used to
            // be ignored here, so every data-tinted block without a tile painted the same default grey).
            // #2048: an unlit lamp twin (<key>_off) wears its lit tile, darkened — no asset of its own.
            if (CrystalNetRules.IsLightOffKey(key) && TryPaintFromAsset(CrystalNetRules.LightOnKey(key), ox, oy))
            {
                DarkenTile(ox, oy, 0.42f);
            }
            else if (FailingLamps.IsFailingKey(key) && TryPaintFailingLamp(key, ox, oy))
            {
                // #4444: a failing lamp wears its lit lamp's tile, a little darkened (BlockTextureAtlas.CodeTiles.cs)
            }
            else if (key == "gas_dense" && !TryPaintFromAsset(key, ox, oy) && TryPaintFromAsset("gas", ox, oy))
            {
                DarkenTile(ox, oy, 0.34f); // #2134: the dense gas wears the gas tile, darkened (a pack may still ship its own)
            }
            else if (TryPaintLook(id, key, ox, oy))
            {
                // #2832: this world's look of the archetype (another tile of the same plant)
            }
            else if (!TryPaintFromAsset(key, ox, oy))
            {
                PaintCodeTile(def, ox, oy);
            }

            MarkCalmSlot(id, _paintedCalm);
            FadeFluidAlpha(key, ox, oy);
        }

        /// <summary>The tile painted in code for a block without any texture: its base colour with a per-pixel grain, a
        /// darker edge and the block's own look (<see cref="Decorate"/>).</summary>
        private void PaintCodeTile(BlockDefinition def, int ox, int oy)
        {
            string key = def.Key;
            Color baseCol = BaseColor(key) ?? DataColor(def) ?? DefaultTint;
            var rng = new System.Random(Hash(key));

            for (int px = 0; px < Tile; px++)
            {
                for (int py = 0; py < Tile; py++)
                {
                    float n = 0.86f + 0.28f * (float)rng.NextDouble(); // per-pixel grain
                    var c = new Color(baseCol.r * n, baseCol.g * n, baseCol.b * n, 1f);
                    if (px == 0 || py == 0 || px == Tile - 1 || py == Tile - 1)
                    {
                        c *= 0.65f; // darker edge → tiled look
                    }

                    Texture.SetPixel(ox + px, oy + py, new Color(c.r, c.g, c.b, 1f));
                }
            }

            Decorate(key, ox, oy, rng);
        }

        /// <summary>The see-through fluids get their tile alpha here, never from the asset.</summary>
        private void FadeFluidAlpha(string key, int ox, int oy)
        {
            // Water is semi-transparent (alpha < 1) so you can see down into a sea while swimming; the
            // transparent block shader keys off this tile alpha to render water clear-blue (vs frosted glass).
            if (key == "water")
            {
                FadeTileAlpha(ox, oy, 0.28f); // clear water → the bed reads through, only a light blue wash (depth tint adds blue with depth)
            }
            else if (key == "gas")
            {
                FadeTileAlpha(ox, oy, 0.62f); // #2112: the gas sea is a haze — thicker than water, you still see a little way down into it
            }
            else if (key == "gas_dense")
            {
                FadeTileAlpha(ox, oy, 0.92f); // #2134: the dense gas under it is nearly opaque — nothing shows through from below
            }
        }

        /// <summary>Sets a uniform alpha across a tile (used to make water see-through in the atlas).</summary>
        /// <summary>Scales a tile's colour down (an unlit lamp keeps its shape and loses its shine).</summary>
        private void DarkenTile(int ox, int oy, float factor)
        {
            for (int px = 0; px < Tile; px++)
            {
                for (int py = 0; py < Tile; py++)
                {
                    var c = Texture.GetPixel(ox + px, oy + py);
                    Texture.SetPixel(ox + px, oy + py, new Color(c.r * factor, c.g * factor, c.b * factor, c.a));
                }
            }
        }

        private void FadeTileAlpha(int ox, int oy, float alpha)
        {
            for (int px = 0; px < Tile; px++)
            {
                for (int py = 0; py < Tile; py++)
                {
                    var c = Texture.GetPixel(ox + px, oy + py);
                    c.a = alpha;
                    Texture.SetPixel(ox + px, oy + py, c);
                }
            }
        }

        /// <summary>
        /// Blits the block's tile from <see cref="GameTextures"/> — the world's texture, else the player's local
        /// pack, else the tile bundled as <c>Resources/textures/&lt;key&gt;.bytes</c> (raw RGBA32, rows bottom-up).
        /// Returns false when no layer has one; the caller then paints the tile in code.
        /// </summary>
        private bool TryPaintFromAsset(string key, int ox, int oy)
        {
            if (_proceduralOnly)
            {
                return false;
            }

            var frames = _officialOnly ? GameTextures.Official(key) : GameTextures.Resolve(key);
            byte[] raw = frames?.Frames[0];
            if (raw == null || raw.Length != Tile * Tile * 4)
            {
                return false;
            }

            BlitRaw(raw, ox, oy);
            // Read from the frames resolved once here (every Resolve of a bundled tile loads and copies the asset): a painted
            // tile stays as painted (GameTextures.ShowsPaintedTile), a still bundled calm tile keeps its pattern.
            _paintedPlayer = !_officialOnly && frames.Layer != TextureLayer.Official;
            _paintedCalm = _paintedPlayer
                || (!_officialOnly && !frames.Animated && CalmTileRule.IsCalmBundledKey(key));
            return true;
        }

        /// <summary>Writes one raw RGBA32 frame (rows bottom-up) into the atlas at a pixel origin.</summary>
        private void BlitRaw(byte[] raw, int ox, int oy)
        {
            var px = new Color32[Tile * Tile];
            for (int i = 0, o = 0; i < px.Length; i++, o += 4)
            {
                px[i] = new Color32(raw[o], raw[o + 1], raw[o + 2], raw[o + 3]);
            }

            Texture.SetPixels32(ox, oy, Tile, Tile, px);
        }

        /// <summary>Paints the block's own look over its code-painted base, from the <see cref="CodeTiles"/> table
        /// (BlockTextureAtlas.CodeTiles.cs); a key without an entry keeps the plain tile.</summary>
        private void Decorate(string key, int ox, int oy, System.Random rng)
        {
            if (CodeTiles.TryGetValue(key, out var paint))
            {
                paint(this, ox, oy, rng);
            }
        }

        private static int Hash(string key)
        {
            int h = 17;
            foreach (char c in key) h = h * 31 + c;
            return h;
        }

        /// <summary>The 0xRRGGBB <c>color</c> authored in blocks.json, if any.</summary>
        private static Color? DataColor(BlockDefinition def)
        {
            if (def.Color is not int rgb)
            {
                return null;
            }

            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }
    }
}
