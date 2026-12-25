// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The titan's neck and head: an old, friendly face. A domed skull, heavy pale brows that hang down at the outer ends, a
    /// broad muzzle with a closed mouth between two pale lips — or a trunk that grows out of the forehead and thins out link by
    /// link — big ears with a folded rim, tusks that curve up. Everything that does not move on its own is baked into the
    /// skull's or the jaw's mesh, so the whole face is still one skull, one jaw and the eyes.
    /// <para>The head ends where the old head box ended (the server measures a titan's reach by it), and every joint is where
    /// it was.</para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private static readonly Color MouthColor = new Color(0.13f, 0.09f, 0.09f);
        private static readonly Color TongueColor = new Color(0.91f, 0.72f, 0.71f); // a plain colour is converted twice: it shows as a soft pink (0.82, 0.48, 0.47)
        private const float MouthLine = -0.15f; // where the lips meet, in the frame of the head

        /// <summary>The scale of a titan's head: across and up by the species' head size, forward by the length the old head
        /// box had from its joint to its face.</summary>
        private readonly struct HeadFrame
        {
            private const float Bigger = 1.16f; // a head of the old width looked borrowed on the broad chest

            private readonly float _across, _forward;

            public HeadFrame(float headScale, float unit)
            {
                _across = Bigger * headScale * unit;
                _forward = TitanLayout.FaceReach(headScale) / 0.94f * unit; // the muzzle's front is at 0.94
            }

            public float Across => _across;

            public Vector3 At(float x, float y, float z) => new Vector3(x * _across, y * _across, z * _forward);
        }

        /// <summary>One neck and head, or a hydra's two or three fanned out from the shoulders.</summary>
        private void AddTitanHeads(NetCreature c, Transform body, TitanLayout layout, float bodyWide, float headScale, float unit)
        {
            int neck = Mathf.Clamp(c.NeckLength, 0, 3), heads = Mathf.Clamp(c.Heads, 1, 3);
            AddNeckRoot(body, layout, neck, bodyWide, unit);
            float girth = heads == 1 ? Mathf.Lerp(0.94f, 1.06f, (bodyWide - 1f) / 0.3f) : 0.74f;
            for (int hd = 0; hd < heads; hd++)
            {
                float fan = heads == 1 ? 0f : Mathf.Lerp(-1f, 1f, hd / (float)(heads - 1));
                var turn = Quaternion.Euler(0f, fan * 24f, 0f);
                var at = Blocks(layout.NeckBase(neck, fan * 0.5f * bodyWide)) * unit;
                var parent = body;
                for (int nk = 0; nk < neck; nk++)
                {
                    parent = AddNeckLink(parent, nk, neck, heads == 1 ? string.Empty : "_" + hd,
                        nk == 0 ? at : new Vector3(0f, TitanLayout.NeckUp, TitanLayout.NeckForward) * unit, girth, unit);
                    parent.localRotation = nk == 0 ? turn : Quaternion.identity;
                }

                _headPivot = NewPivot(parent, heads == 1 ? "Head" : "Head" + hd,
                    neck > 0 ? new Vector3(0f, TitanLayout.HeadUp, TitanLayout.HeadForward) * unit : at);
                _headPivot.localRotation = neck > 0 ? Quaternion.identity : turn;
                AddTitanFace(c, new HeadFrame(headScale, unit), unit);
            }
        }

        /// <summary>The chest the neck grows out of: one mass of muscle that leans forward out of the shoulders, thick and round
        /// below, and ends in the neck — or in the skull of a titan without one. Only the END of a part can round off at its upper
        /// side (<see cref="PartSoft.Crown"/>), so the box stands on its head.</summary>
        private void AddNeckRoot(Transform body, TitanLayout layout, int neck, float bodyWide, float unit)
        {
            var (at, size) = neck == 0
                ? (new Vector3(0f, 1.8f, layout.Half - 0.27f), new Vector3(1.1f * bodyWide, 1.24f, 1.12f))
                : (new Vector3(0f, 1.9f, layout.Half - 0.44f), new Vector3(1.12f * bodyWide, 1.36f, 1.16f));
            var up = neck == 0 ? PartTaper.Bottom(0.86f, 0.8f) : PartTaper.Bottom(0.7f, 0.74f);
            var chest = AddTaperedPart(body, "NeckRoot", at * unit, size * unit, up.With(PartSoft.Crown(0.5f, 0.61f)), _bodyMat);
            chest.transform.localRotation = Quaternion.Euler(neck == 0 ? 190f : 202f, 0f, 0f);
        }

        private Transform AddNeckLink(Transform parent, int index, int count, string mark, Vector3 at, float girth, float unit)
        {
            var joint = NewPivot(parent, "Neck" + index + mark, at);
            var piece = TitanLayout.Neck(index, count, girth);
            var lean = Quaternion.Euler(TitanLayout.NeckLean, 0f, 0f);
            var part = AddTaperedPart(joint, "NeckSeg" + index, lean * new Vector3(0f, (piece.Start + (piece.Length * 0.5f)) * unit, 0f),
                new Vector3(piece.Width, piece.Length, piece.Depth) * unit, piece.Taper, _coat.Mat(CoatPart.Neck));
            part.transform.localRotation = lean;
            _neckChain.Add(joint);
            return joint;
        }

        private void AddTitanFace(NetCreature c, HeadFrame f, float unit)
        {
            _faceZ = f.At(0f, 0f, 0.7f).z;
            _pinV = _coat.PinsHead;
            var skull = AddTaperedPart(_headPivot, "HeadUpper", f.At(0f, 0.155f, 0.27f), f.At(0.92f, 0.61f, 0.88f), PartTaper.Top(0.76f, 0.8f, 0.75f), _coat.Mat(CoatPart.Head));
            _pinV = false;

            var parts = new List<BakedPart>();
            AddDome(parts, c.HasTrunk, f);
            AddMuzzleOrTrunkRoot(parts, c, f);
            AddBrows(parts, c, f);
            BakeOnto(skull, parts.ToArray());

            AddTitanJaw(c, f);
            AddTitanEyes(c, f, unit);
            AddTitanEars(c, f);
            AddTitanTusks(c, f);
            if (c.HasTrunk)
            {
                AddTitanTrunk(f, unit);
            }

            _heads.Add(_headPivot);
            _jaws.Add(_jawPivot);
        }

        /// <summary>The top of the skull: two bumps on a head with a trunk, one broad one on the others.</summary>
        private void AddDome(List<BakedPart> parts, bool trunk, HeadFrame f)
        {
            var hide = _coat.Mat(CoatPart.Neck); // the head's own hide, without the pattern
            if (!trunk)
            {
                parts.Add(new BakedPart(f.At(0f, 0.45f, 0.27f), f.At(0.52f, 0.16f, 0.6f), hide, new PartForm(PartTaper.Top(0.66f, 0.6f))));
                return;
            }

            for (int s = -1; s <= 1; s += 2)
            {
                parts.Add(new BakedPart(f.At(s * 0.18f, 0.45f, 0.34f), f.At(0.32f, 0.2f, 0.52f), hide, new PartForm(PartTaper.Top(0.66f, 0.6f, 0.25f))));
            }
        }

        /// <summary>The middle of the face: the trunk's root from the forehead down, with a cheek beside it where a tusk
        /// grows — or the upper half of a broad muzzle with its nostrils, and under it the dark roof of the mouth: a thin line
        /// between the lips while the jaw is shut. The corners of the mouth are up, and down while the titan is angry.</summary>
        private void AddMuzzleOrTrunkRoot(List<BakedPart> parts, NetCreature c, HeadFrame f)
        {
            if (c.HasTrunk)
            {
                var hide = _coat.Mat(CoatPart.Neck);
                parts.Add(new BakedPart(f.At(0f, 0.12f, 0.71f), f.At(0.36f, 0.5f, 0.2f), hide, new PartForm(PartTaper.Top(0.56f, 0.4f, -1f))));
                for (int s = -1; s <= 1; s += 2)
                {
                    parts.Add(new BakedPart(f.At(s * 0.31f, -0.13f, 0.62f), f.At(0.24f, 0.26f, 0.26f), hide, new PartForm(PartTaper.Top(0.8f, 0.6f, -1f))));
                }

                return;
            }

            var dark = Lit(MouthColor, null);
            float corner = c.Hostile ? -0.035f : 0.035f;
            parts.Add(new BakedPart(f.At(0f, MouthLine + 0.13f, 0.74f), f.At(0.7f, 0.26f, 0.4f), _coat.Mat(CoatPart.Belly), new PartForm(PartTaper.Front(0.84f, 0.8f, -1f))));
            parts.Add(new BakedPart(f.At(0f, MouthLine, 0.725f), f.At(0.72f, 0.028f, 0.42f), dark, new PartForm(PartTaper.Front(0.84f, 1f))));
            for (int s = -1; s <= 1; s += 2)
            {
                parts.Add(new BakedPart(f.At(s * 0.352f, MouthLine + corner, 0.575f), f.At(0.03f, 0.08f, 0.05f), dark));
                parts.Add(new BakedPart(f.At(s * 0.13f, 0f, 0.935f), f.At(0.075f, 0.05f, 0.02f), dark));
            }
        }

        /// <summary>Two heavy brows that hang at their outer ends: they make the face old and kind. They turn the other way
        /// round while the titan is angry. A head with more than two eyes has no room for them.</summary>
        private void AddBrows(List<BakedPart> parts, NetCreature c, HeadFrame f)
        {
            if (c.EyeStalks || c.Eyes < 1 || c.Eyes > 2)
            {
                return;
            }

            float hang = c.Hostile ? 12f : -13f;
            for (int s = -1; s <= 1; s += 2)
            {
                parts.Add(new BakedPart(f.At(s * 0.265f, 0.385f, 0.7f), f.At(0.27f, 0.075f, 0.1f), _coat.Mat(CoatPart.Belly),
                    new PartForm(PartTaper.None), Quaternion.Euler(0f, 0f, s * hang)));
            }
        }

        /// <summary>The jaw, hung at the back of the skull and shut at rest: its lip meets the muzzle at the line of the mouth. On
        /// the desktop from Medium up the lip is pale like the muzzle, and a dark mouth with a tongue lies between them — in the jaw's
        /// mesh, and to be seen only while it is open. The others keep the jaw's one colour and one draw.</summary>
        private void AddTitanJaw(NetCreature c, HeadFrame f)
        {
            _jawPivot = NewPivot(_headPivot, "Jaw", f.At(0f, MouthLine - 0.02f, -0.08f));
            var mat = _coat.Mat(CoatPart.Jaw);
            if (c.HasTrunk)
            {
                AddTaperedPart(_jawPivot, "JawMesh", f.At(0f, -0.09f, 0.36f), f.At(0.6f, 0.2f, 0.72f), PartTaper.Front(0.56f, 0.7f, 1f), mat);
                return;
            }

            var jaw = AddTaperedPart(_jawPivot, "JawMesh", f.At(0f, -0.09f, 0.38f), f.At(0.84f, 0.24f, 0.76f), PartTaper.Front(0.84f, 0.72f, 1f), mat);
            bool full = GameLook.Toes;
            var parts = new List<BakedPart>
            {
                new BakedPart(f.At(0f, -0.075f, 0.8f), f.At(0.66f, 0.19f, 0.4f), full ? _coat.Mat(CoatPart.Belly) : mat, new PartForm(PartTaper.Front(0.84f, 0.72f, 1f))),
            };
            if (full)
            {
                parts.Add(new BakedPart(f.At(0f, 0.022f, 0.72f), f.At(0.5f, 0.02f, 0.5f), Lit(MouthColor, null), new PartForm(PartTaper.Front(0.8f, 1f))));
                parts.Add(new BakedPart(f.At(0f, 0.03f, 0.74f), f.At(0.27f, 0.03f, 0.4f), Lit(TongueColor, null), new PartForm(PartTaper.Front(0.7f, 1f))));
            }

            BakeOnto(jaw, parts.ToArray());
        }

        private void AddTitanEyes(NetCreature c, HeadFrame f, float unit)
        {
            if (c.EyeStalks)
            {
                AddEyes(c, unit, f.Across / unit); // the shared stalks on top of the skull
                return;
            }

            var eyeMat = EyeFaceMaterial(c);
            var lidMat = _coat.Lid;
            int index = 0;
            bool rows = c.Eyes > 2; // two rows have to fit between the muzzle and the top of the skull
            foreach (var spot in HeadEyes.On(c.Eyes, 0.39f, 0.37f, rows ? 0.2f : 0.235f, rows ? 0.19f : 0.24f))
            {
                float size = spot.Size * f.Across;
                var at = new Vector3(spot.X * f.Across, spot.Y * f.Across, _faceZ - (size * 0.12f));
                AddEye(_headPivot, "Eye" + index++, at, size, Vector3.forward, eyeMat);
                AddEyelid(at, size, lidMat);
            }
        }

        /// <summary>
        /// The ears, each one plate with its paler inside and its folded rim in the same mesh. A titan with a trunk has an
        /// elephant's: hung at the upper front corner, spread out sideways and back so they show from the front. The others
        /// draw one of three from the species' number: the same fan but smaller, a small round one, or a long hanging leaf.
        /// </summary>
        private void AddTitanEars(NetCreature c, HeadFrame f)
        {
            uint kind = c.HasTrunk ? 0u : CreatureCoat.SpeciesSeed(c.SpeciesId, c.VoiceSeed) / 7u % 3u;
            var size = kind == 0 ? f.At(0.08f, c.HasTrunk ? 0.84f : 0.6f, c.HasTrunk ? 0.8f : 0.58f) : kind == 1 ? f.At(0.1f, 0.34f, 0.32f) : f.At(0.09f, 0.68f, 0.32f);
            var outline = kind == 0 ? AnimalOutlines.FanEar : kind == 1 ? PartOutline.EarRound : AnimalOutlines.LeafEar;
            for (int e = 0; e < 2; e++)
            {
                float sx = e == 0 ? -1f : 1f;
                var ear = NewPivot(_headPivot, e == 0 ? "EarL" : "EarR", kind == 1 ? f.At(sx * 0.33f, 0.4f, 0.2f) : f.At(sx * 0.4f, 0.33f, 0.3f));
                ear.localRotation = kind switch
                {
                    0 => Quaternion.Euler(0f, sx * -52f, 0f),
                    1 => Quaternion.Euler(-22f, sx * -70f, 0f), // turned to the front and tipped outwards
                    _ => Quaternion.Euler(0f, sx * -38f, sx * -156f), // the leaf stands on its narrow end: turned over, it hangs
                };
                var at = kind == 0 ? new Vector3(0f, -size.y * 0.12f, -size.z * 0.46f) : new Vector3(0f, size.y * 0.42f, 0f);
                var part = AddPlatePart(ear, "EarPlate", at, size, PlateAxis.X, outline, _coat.Mat(CoatPart.Wing));
                float front = kind == 2 ? -sx : sx; // the side that looks forward, once the ear is turned
                BakeOnto(part, EarInside(at, size, outline, front, kind == 0));
                _ears.Add(ear);
            }
        }

        private BakedPart[] EarInside(Vector3 at, Vector3 size, PartOutline outline, float front, bool fold)
        {
            var inside = new BakedPart(at + new Vector3(front * size.x * 0.42f, -size.y * 0.03f, 0f), new Vector3(size.x * 0.4f, size.y * 0.72f, size.z * 0.72f),
                _coat.Mat(CoatPart.Belly), Plate(PlateAxis.X, outline));
            if (!fold)
            {
                return new[] { inside };
            }

            // The rim of the upper edge, turned over to the front.
            var rim = new BakedPart(at + new Vector3(front * size.x * 0.7f, size.y * 0.41f, -size.z * 0.05f), new Vector3(size.x * 1.7f, size.y * 0.15f, size.z * 0.56f),
                _coat.Mat(CoatPart.Wing), new PartForm(PartTaper.Back(0.7f, 0.7f)));
            return new[] { inside, rim };
        }

        /// <summary>The species' horns, worn as tusks: pairs beside the mouth that curve up, and a single or odd one as a nose
        /// horn in the middle (it used to stick out under the chin). None glows, none points at the player's face.</summary>
        private void AddTitanTusks(NetCreature c, HeadFrame f)
        {
            int tusks = Mathf.Clamp(c.Horns, 0, 4), index = 0;
            if (tusks == 0)
            {
                return;
            }

            var mat = TuskMaterial(c); // ivory, a tone per species
            if ((tusks & 1) == 1)
            {
                var at = c.HasTrunk ? f.At(0f, 0.54f, 0.44f) : f.At(0f, 0.17f, 0.82f);
                AddTusk(index++, at, Quaternion.Euler(-74f, 0f, 0f), 1.25f, mat, f);
            }

            for (int pair = 0; pair < tusks / 2; pair++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var at = pair == 0 ? f.At(s * 0.33f, -0.21f, 0.62f) : f.At(s * 0.39f, -0.06f, 0.56f);
                    AddTusk(index++, at, Quaternion.Euler(8f, s * (pair == 0 ? 6f : 20f), 0f), pair == 0 ? 1f : 0.72f, mat, f);
                }
            }
        }

        private void AddTusk(int index, Vector3 at, Quaternion turn, float share, Material mat, HeadFrame f)
        {
            float size = f.Across * share;
            var tusk = AddTaperedPart(_headPivot, "Tusk" + index, at, new Vector3(0.14f, 0.14f, 0.34f) * size, PartTaper.Front(0.74f, 0.74f), mat);
            tusk.transform.localRotation = turn;
            var bend = turn * Quaternion.Euler(-34f, 0f, 0f);
            BakeOnto(tusk, new BakedPart(at + (turn * new Vector3(0f, 0f, 0.15f * size)) + (bend * new Vector3(0f, 0f, 0.1f * size)),
                new Vector3(0.1f, 0.1f, 0.26f) * size, mat, new PartForm(PartTaper.Front(0.36f, 0.36f)), bend));
        }

        /// <summary>The trunk: four links that thin out in one line, each a little wider at its top than the one above ends —
        /// the rings of a trunk. It hangs in front of the mouth and leans a little forward; that lean is on its own joint,
        /// because the animator curls every link from straight.</summary>
        private void AddTitanTrunk(HeadFrame f, float unit)
        {
            var root = NewPivot(_headPivot, "TrunkRoot", f.At(0f, -0.02f, 0.7f));
            root.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            var mat = _coat.Mat(CoatPart.Neck);
            float[] wide = { 0.37f, 0.3f, 0.24f, 0.19f, 0.15f }, length = { 0.42f, 0.37f, 0.33f, 0.28f };
            var parent = root;
            for (int i = 0; i < length.Length; i++)
            {
                var link = NewPivot(parent, "Trunk" + i, i == 0 ? Vector3.zero : new Vector3(0f, -length[i - 1] * unit, 0f));
                float lap = 0.07f * unit, w = wide[i] * f.Across;
                AddTaperedPart(link, "TrunkSeg" + i, new Vector3(0f, (lap - (length[i] * unit)) * 0.5f, 0f), new Vector3(w, (length[i] * unit) + lap, w),
                    PartTaper.Bottom(0.94f * wide[i + 1] / wide[i], 0.94f * wide[i + 1] / wide[i]), mat);
                _trunkChain.Add(link);
                parent = link;
            }
        }
    }
}
