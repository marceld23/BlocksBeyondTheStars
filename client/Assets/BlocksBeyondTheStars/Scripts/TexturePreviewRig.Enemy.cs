// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Textures;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The texture editor's preview of a Guardian machine (#4902): the very model of the world
    /// (<see cref="WorldEntities.BuildPortraitModel"/>), the edited surface wearing the tile being painted — so one sees at once
    /// which part of the machine it is. The shared plating shows on the plain robot, on every surface that stands on it. "Pixels
    /// only" keeps the cube.
    /// </summary>
    internal sealed partial class TexturePreviewRig
    {
        /// <summary>The machine's longest side on the stage, in metres of the stage (the camera sees about 2.1).</summary>
        private const float EnemySize = 1.45f;

        private readonly List<Material> _enemyMaterials = new List<Material>();
        private GameObject _enemy;
        private bool _enemyTurned; // the first machine faces the camera; after that the turntable goes on turning

        /// <summary>Shows the machine of an enemy texture instead of the cube, or clears it for every other entry.</summary>
        private void ShowEnemy(TextureEntry entry)
        {
            ClearEnemy();
            bool show = entry != null && entry.Preview == TexturePreviewKind.Enemy && (_wall == null || LookPreview.AsInWorld);
            if (!show)
            {
                if (_wall == null)
                {
                    _renderer.enabled = true; // with a wall ShowLook has decided
                }

                return;
            }

            bool plating = !EnemyTextureKeys.TryParse(entry.Key, out string look, out string surface);
            if (plating)
            {
                look = EnemyCatalog.GuardianRobot;
            }

            _renderer.enabled = false;
            _enemy = WorldEntities.BuildPortraitModel(look, _spin);
            foreach (string s in EnemyTextureKeys.SurfacesOf(look))
            {
                if (plating ? EnemyTextures.WearsPlating(look, s) : s == surface)
                {
                    WearPainted(EnemyTextures.MaterialFor(look, s), tinted: plating);
                }
            }

            FitEnemy();
        }

        /// <summary>Every part of the machine in <paramref name="worn"/> wears the painted tile — under the surface's own tint
        /// where the game keeps it (the shared plating), plain where the texture replaces the surface.</summary>
        private void WearPainted(Material worn, bool tinted)
        {
            var painted = new Material(worn) { mainTexture = _tile };
            if (!tinted)
            {
                painted.color = Color.white;
            }

            _enemyMaterials.Add(painted);
            foreach (var r in _enemy.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == worn)
                {
                    r.sharedMaterial = painted;
                }
            }
        }

        /// <summary>Scales the machine to the stage, puts its middle on the turntable's and turns its face to the camera.</summary>
        private void FitEnemy()
        {
            var t = _enemy.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            var spin = _spin.rotation;
            _spin.rotation = Quaternion.identity; // measured upright, along the axes
            var bounds = new Bounds(_spin.position, Vector3.zero);
            bool any = false;
            foreach (var r in _enemy.GetComponentsInChildren<Renderer>())
            {
                if (any)
                {
                    bounds.Encapsulate(r.bounds);
                }
                else
                {
                    bounds = r.bounds;
                    any = true;
                }
            }

            float size = Mathf.Max(0.1f, bounds.size.x, bounds.size.y, bounds.size.z), scale = EnemySize / size;
            t.localScale *= scale;
            t.localPosition = (_spin.position - bounds.center) * scale;
            _spin.rotation = any && _enemyTurned ? spin : Quaternion.Euler(0f, 160f, 0f); // machines face +Z, the camera stands at -Z
            _enemyTurned = true;
        }

        private void ClearEnemy()
        {
            if (_enemy != null)
            {
                EditorSceneKit.Discard(_enemy);
                _enemy = null;
            }

            foreach (var m in _enemyMaterials)
            {
                EditorSceneKit.Discard(m);
            }

            _enemyMaterials.Clear();
        }
    }
}
