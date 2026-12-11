// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Item frames (#4338): a wooden frame with a dark felt inset on the wall, or a small stone pedestal on top of a block,
    /// showing the item it holds as its icon — the very icon the inventory shows (<see cref="IconResolver.Resolve"/>: the
    /// generated picture, or a block's tile). Primitive boxes and one quad, no collider; the icon material is cached per
    /// item key and shared by every frame showing it. The same on every graphics tier and in the browser.
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>The wall frame: its outer size, depth, the felt inset and the icon in front of it.</summary>
        private const float FrameOuter = 0.8f, FrameD = 0.05f, FeltSize = 0.66f, FeltD = 0.01f, FrameIcon = 0.56f;

        /// <summary>The pedestal: its column, its top slab and the icon standing on it.</summary>
        private const float PedestalW = 0.42f, PedestalH = 0.46f, SlabH = 0.05f, PedestalIcon = 0.46f;

        private static readonly Color FeltColour = new Color(0.1f, 0.14f, 0.2f, 1f);
        private static readonly Color PedestalColour = new Color(0.62f, 0.6f, 0.56f, 1f);
        private static readonly Color SlabColour = new Color(0.42f, 0.4f, 0.38f, 1f);

        private static Material _feltMaterial, _pedestalMaterial, _slabMaterial;
        private static Shader _iconShader;
        private readonly Dictionary<string, Material> _itemIcons = new Dictionary<string, Material>(System.StringComparer.Ordinal);
        private readonly IconRetryQueue _iconRetry = new IconRetryQueue();
        private readonly List<(string Frame, int Id)> _retryScratch = new List<(string Frame, int Id)>();

        /// <summary>Frames built without their icon (the atlas or a generated picture was not ready) are tried again now and
        /// then — <see cref="IconRetryQueue"/> says when, at most every half second and backing off to every 8 s, never with
        /// nothing waiting. A frame whose icon resolves now is dropped and its frame marked, so the reconcile builds it anew.</summary>
        private void RetryMissingIcons()
        {
            if (!_iconRetry.Due(Time.unscaledTime))
            {
                return;
            }

            _retryScratch.Clear();
            _retryScratch.AddRange(_iconRetry.Waiting);
            foreach (var key in _retryScratch)
            {
                if (!_hung.TryGetValue(key, out var hung) || hung.Poster == null || hung.Poster.Kind != PosterKinds.ItemFrame
                    || string.IsNullOrEmpty(hung.Poster.Text))
                {
                    _iconRetry.Forget(key.Frame, key.Id); // gone or changed meanwhile
                    continue;
                }

                if (ItemIconMaterial(hung.Poster.Text) == null)
                {
                    continue; // still not there — the next due moment tries again
                }

                _iconRetry.Forget(key.Frame, key.Id);
                Free(hung);
                _hung.Remove(key);
                _dirtyFrames.Add(key.Frame);
            }
        }

        /// <summary>Builds one item frame (false for a shape the server never sends).</summary>
        private bool BuildItemFrame(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            int facing = SignFormat.Facing(p.Face, p.Dir);
            if (!BoardFurnishing.IsItemFrameShape(p.Style, p.Face, p.W, p.H, p.Dir) || !PosterFormat.IsWallFace(facing))
            {
                return false;
            }

            hung.Go = NewFurnishingRoot(hung, parent, "ItemFrame " + p.Id, facing);
            var root = hung.Go.transform;
            var icon = string.IsNullOrEmpty(p.Text) ? null : ItemIconMaterial(p.Text);
            if (icon == null && !string.IsNullOrEmpty(p.Text))
            {
                _iconRetry.Note(hung.Frame, p.Id, Time.unscaledTime); // built empty: rebuilt once the icon can be had
            }
            else
            {
                _iconRetry.Forget(hung.Frame, p.Id);
            }

            if (SignFormat.IsStanding(p.Face))
            {
                AddBox(root, "Pedestal", new Vector3(0f, PedestalH * 0.5f, 0f), new Vector3(PedestalW, PedestalH, PedestalW), LitMaterial(ref _pedestalMaterial, PedestalColour));
                AddBox(root, "Slab", new Vector3(0f, PedestalH + (SlabH * 0.5f), 0f), new Vector3(PedestalW + 0.1f, SlabH, PedestalW + 0.1f), LitMaterial(ref _slabMaterial, SlabColour));
                if (icon != null)
                {
                    // Upright on the slab, readable from both sides.
                    var at = new Vector3(0f, PedestalH + SlabH + (PedestalIcon * 0.5f) + 0.02f, 0f);
                    AddIcon(root, at, PedestalIcon, icon, back: false);
                    AddIcon(root, at, PedestalIcon, icon, back: true);
                }

                return true;
            }

            // Hung: +Z points into the wall; the frame's back lies flush against it.
            float z = 0.5f - (FrameD * 0.5f);
            AddBox(root, "Frame", new Vector3(0f, 0.5f, z), new Vector3(FrameOuter, FrameOuter, FrameD), BoardMaterial());
            float feltZ = z - (FrameD * 0.5f) - (FeltD * 0.5f);
            AddBox(root, "Felt", new Vector3(0f, 0.5f, feltZ), new Vector3(FeltSize, FeltSize, FeltD), LitMaterial(ref _feltMaterial, FeltColour));
            if (icon != null)
            {
                AddIcon(root, new Vector3(0f, 0.5f, feltZ - (FeltD * 0.5f) - 0.006f), FrameIcon, icon, back: false);
            }

            return true;
        }

        /// <summary>The icon: a quad facing the reader (or, with <paramref name="back"/>, the other way), no collider.</summary>
        private static void AddIcon(Transform root, Vector3 at, float size, Material material, bool back)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = back ? "IconBack" : "Icon";
            if (quad.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            quad.transform.SetParent(root, false);
            quad.transform.localPosition = at;
            quad.transform.localRotation = back ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            quad.transform.localScale = new Vector3(size, size, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The icon material of an item key (cached): the inventory's icon sprite on a transparent unlit quad, cut
        /// to the sprite's rectangle (an atlas tile for a block). Null when the item has no icon yet (the atlas may not be
        /// ready) — the frame then stands empty until it is built again.</summary>
        private Material ItemIconMaterial(string item)
        {
            if (_itemIcons.TryGetValue(item, out var cached) && cached != null)
            {
                return cached;
            }

            var sprite = IconResolver.Resolve(item, Game);
            var tex = sprite != null ? sprite.texture : null;
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                return null;
            }

            if (_iconShader == null)
            {
                _iconShader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            }

            var rect = sprite.textureRect;
            var material = new Material(_iconShader)
            {
                name = "ItemFrameIcon " + item,
                mainTexture = tex,
                mainTextureScale = new Vector2(rect.width / tex.width, rect.height / tex.height),
                mainTextureOffset = new Vector2(rect.x / tex.width, rect.y / tex.height),
            };
            _itemIcons[item] = material;
            return material;
        }

        /// <summary>A plain lit colour material, made once.</summary>
        private static Material LitMaterial(ref Material slot, Color srgb)
        {
            if (slot == null)
            {
                slot = new Material(LitShader()) { color = ShaderColor.Srgb(srgb) };
            }

            return slot;
        }

        private void FreeItemIcons()
        {
            foreach (var material in _itemIcons.Values)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }

            _itemIcons.Clear();
        }
    }
}
