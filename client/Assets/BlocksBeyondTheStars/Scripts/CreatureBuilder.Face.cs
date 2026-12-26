// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The face of a rolled standard animal (<see cref="CreatureFaceKit"/>): a skull that narrows upwards, a snout with a
    /// nose, a dark mouth line, cheeks, ears or a beak, and eyes that stay on it. The snout's upper half is baked into the
    /// skull and its lower half into the hinged jaw, so the whole face costs two renderers — and when the jaw opens, the dark
    /// line turns out to be the inside of the mouth.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private static readonly Color PaleNose = new Color(0.62f, 0.45f, 0.44f);

        /// <summary>The skull of the head being built, in blocks from the head's joint.</summary>
        private readonly struct Skull
        {
            public readonly float W, H, D;
            public readonly Vector3 Mid;   // the middle of the whole head, jaw included
            public readonly BodyBox Upper; // the part above the mouth, as it is drawn

            public Skull(float w, float h, float d, Vector3 mid, PartTaper taper)
            {
                W = w;
                H = h;
                D = d;
                Mid = mid;
                float jaw = CreatureFaceKit.JawShare;
                Upper = new BodyBox(new System.Numerics.Vector3(0f, mid.y + (h * jaw * 0.5f), mid.z), new System.Numerics.Vector3(w, h * (1f - jaw), d), taper);
            }

            /// <summary>The height of the mouth: the skull's lower edge and the jaw's upper one.</summary>
            public float Mouth => Mid.y - (H * (0.5f - CreatureFaceKit.JawShare));

            /// <summary>The height of the crown at a place along the head: a fish's falls off to the front.</summary>
            public float CrownAt(float z) => Upper.TopAt(z);

            public float Front => Mid.z + (D * 0.5f);
        }

        /// <summary>The head on <c>_headPivot</c>: skull, jaw, face, eyes, ears, horns.</summary>
        private void AddBuiltHead(Built b)
        {
            var shape = b.Shape;
            bool fish = b.Plan.Build == CreatureBuild.Swimmer;
            var s = new Skull(shape.HeadW * b.Unit, shape.HeadH * b.Unit, shape.HeadD * b.Unit, new Vector3(0f, b.Plan.SkullY, b.Plan.SkullZ) * b.Unit,
                CreatureFaceKit.SkullFor(b.Plan.Build));

            _pinV = _coat.PinsHead;
            var upper = AddBodyBox(_headPivot, "HeadUpper", s.Upper, _coat.Mat(CoatPart.Head));
            _pinV = false;

            // The jaw hangs on its rear end, as on every head (AddHeadBox).
            float jawH = s.H * CreatureFaceKit.JawShare;
            _jawPivot = NewPivot(_headPivot, "Jaw", new Vector3(0f, s.Mouth - (jawH * 0.5f), s.Mid.z - (s.D * 0.44f)));
            var jaw = AddTaperedPart(_jawPivot, "JawMesh", new Vector3(0f, 0f, s.D * 0.44f), new Vector3(s.W * 0.92f, jawH, s.D * 0.88f),
                fish ? PartTaper.Front(0.74f, 0.6f, 1f) : PartTaper.Bottom(0.9f, 0.92f), _coat.Mat(CoatPart.Jaw));
            _heads.Add(_headPivot);
            _jaws.Add(_jawPivot);

            var above = new List<BakedPart>();
            var below = new List<BakedPart>();
            if (b.Face.HasBeak)
            {
                AddBuiltBeak(b, s, above, below);
            }
            else
            {
                AddSnout(b, s, above, below);
            }

            BakeOnto(upper, above.ToArray());
            BakeOnto(jaw, below.ToArray());
            AddBuiltEyes(b, s, fish);
            AddBuiltEars(b, s);
            AddBuiltHorns(b, s);
        }

        /// <summary>The snout's two halves, the nose, the mouth and the cheeks. A head without a snout (a fish) still gets its
        /// mouth line.</summary>
        private void AddSnout(Built b, Skull s, List<BakedPart> above, List<BakedPart> below)
        {
            var face = b.Face;
            var skin = _coat.Bare(face.Pale ? CoatPart.Belly : CoatPart.Jaw);
            var dark = Lit(MouthColor, null);
            float u = b.Unit, line = s.H * 0.045f, jawTop = s.H * CreatureFaceKit.JawShare * 0.5f;
            float jawZ = s.Mid.z - (s.D * 0.44f);
            if (face.Muzzle == CreatureMuzzle.None)
            {
                float w = s.W * 0.75f, d = s.D * 0.3f;
                above.Add(new BakedPart(new Vector3(0f, s.Mouth, s.Front - (d * 0.5f) + (0.012f * u)), new Vector3(w, line, d), dark));
                return;
            }

            float width = face.Width * u, depth = face.Depth * u, upper = face.Upper * u, lower = face.Lower * u;
            float sunk = s.D * CreatureMouth.Sunk, length = depth + sunk, z = s.Front - sunk + (length * 0.5f);
            above.Add(new BakedPart(new Vector3(0f, s.Mouth + (upper * 0.5f), z), new Vector3(width, upper, length), skin,
                new PartForm(PartTaper.Front(face.TipWidth, face.TipHeight, -1f))));
            below.Add(new BakedPart(new Vector3(0f, jawTop - (lower * 0.5f), z - jawZ - (depth * 0.02f)), new Vector3(width * 0.94f, lower, length * 0.96f), skin,
                new PartForm(PartTaper.Front(face.TipWidth, 0.8f, 1f))));

            // The mouth: a dark line on the snout, and a dark inset on the jaw that shows when it opens.
            AddMouthLine(b, s, dark, width, length, z, above);
            below.Add(new BakedPart(new Vector3(0f, jawTop, z - jawZ - (depth * 0.05f)), new Vector3(width * 0.74f, line * 0.6f, length * 0.86f), dark,
                new PartForm(PartTaper.Front(face.TipWidth, 1f))));
            AddNose(b, s, skin, upper, width, depth, above);

            if (face.Cheeks)
            {
                float high = s.H * 0.30f;
                above.Add(new BakedPart(new Vector3(0f, s.Mouth + (high * 0.5f) + (0.01f * u), s.Mid.z + (s.D * 0.2f)), new Vector3(s.W * 1.12f, high, s.D * 0.42f), skin));
            }
        }

        /// <summary>The closed mouth: from Medium up on the desktop a fine line with raised corners (<see cref="CreatureMouth"/>),
        /// and a dark palate behind it for the open one. Elsewhere one board is both.</summary>
        private static void AddMouthLine(Built b, Skull s, Material dark, float width, float length, float z, List<BakedPart> above)
        {
            float u = b.Unit, thick = s.H * 0.045f;
            var narrow = new PartForm(PartTaper.Front(b.Face.TipWidth, 1f));
            if (LookProbe.FacesOff || !GameLook.Coats)
            {
                above.Add(new BakedPart(new Vector3(0f, s.Mouth, z + (0.004f * u)), new Vector3(width + (0.016f * u), thick, length), dark, narrow));
                return;
            }

            above.Add(new BakedPart(new Vector3(0f, s.Mouth, z - (b.Face.Depth * u * 0.05f)), new Vector3(width * 0.8f, thick, length * 0.9f), dark, narrow));
            var mouth = CreatureMouth.For(b.Face, b.Shape, GameLook.RoundShare);
            var from = new Vector3(0f, s.Mouth, s.Front);
            above.Add(new BakedPart(from + (Blocks(mouth.Line.At) * u), Blocks(mouth.Line.Size) * u, dark, new PartForm(mouth.Line.Taper)));
            above.Add(new BakedPart(from + (Blocks(mouth.Corner.At) * u), Blocks(mouth.Corner.Size) * u, dark, new PartForm(mouth.Corner.Taper),
                Quaternion.Euler(CreatureMouth.CornerDegrees, 0f, 0f)));
        }

        /// <summary>The nose on the tip of the snout: two nostrils on a broad one, else a pad — dark, or pink on a dark
        /// animal, where a dark one would not be seen.</summary>
        private static void AddNose(Built b, Skull s, Material skin, float upper, float width, float depth, List<BakedPart> parts)
        {
            var face = b.Face;
            float u = b.Unit, front = s.Front + depth, tipW = width * face.TipWidth, tipH = upper * face.TipHeight, thick = 0.07f * u;
            var mat = Lit(skin.color.maxColorComponent < 0.3f ? PaleNose : MouthColor, null);
            if (face.Muzzle == CreatureMuzzle.Broad)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    parts.Add(new BakedPart(new Vector3(side * tipW * 0.26f, s.Mouth + (tipH * 0.6f), front + (0.01f * u) - (thick * 0.5f)), new Vector3(tipW * 0.17f, tipH * 0.32f, thick), mat));
                }

                return;
            }

            float share = face.Muzzle == CreatureMuzzle.Pointed ? 0.84f : face.Muzzle == CreatureMuzzle.Blunt ? 0.34f : 0.5f;
            float high = tipH * (face.Muzzle == CreatureMuzzle.Pointed ? 0.7f : 0.42f);
            parts.Add(new BakedPart(new Vector3(0f, s.Mouth + tipH - (high * 0.5f) + (0.012f * u), front + (0.014f * u) - (thick * 0.5f)), new Vector3(tipW * share, high, thick), mat,
                new PartForm(PartTaper.Bottom(0.7f, 1f))));
        }

        /// <summary>The beak of a rolled bird, inside the head's own reach: a cone, a hooked one, or a duck's bill. Its lower
        /// half opens with the jaw.</summary>
        private void AddBuiltBeak(Built b, Skull s, List<BakedPart> above, List<BakedPart> below)
        {
            var face = b.Face;
            var horn = HornMaterial(b.C);
            float u = b.Unit, width = face.Width * u, depth = face.Depth * u, upper = face.Upper * u, lower = face.Lower * u;
            float sunk = s.D * 0.2f, length = depth + sunk, z = s.Front - sunk + (length * 0.5f);
            float jawTop = s.H * CreatureFaceKit.JawShare * 0.5f, jawZ = s.Mid.z - (s.D * 0.44f);
            bool bill = face.Muzzle == CreatureMuzzle.Bill, hook = face.Muzzle == CreatureMuzzle.HookedBeak;
            var top = bill ? PartTaper.Back(0.72f, 1f) : PartTaper.Front(face.TipWidth, face.TipHeight, hook ? 0f : -0.75f);
            above.Add(new BakedPart(new Vector3(0f, s.Mouth + (upper * 0.5f), z), new Vector3(width, upper, length), horn, new PartForm(top)));
            if (hook)
            {
                // The tip bends down over the lower half.
                above.Add(new BakedPart(new Vector3(0f, s.Mouth + (upper * 0.22f), s.Front + depth - (0.16f * u * 0.5f)), new Vector3(width * 0.5f, upper * 0.95f, 0.16f * u), horn,
                    new PartForm(PartTaper.Bottom(0.5f, 0.5f, 0.5f))));
            }

            float reach = length * (bill ? 0.94f : hook ? 0.7f : 0.82f);
            below.Add(new BakedPart(new Vector3(0f, jawTop - (lower * 0.5f), s.Front - sunk + (reach * 0.5f) - jawZ), new Vector3(width * 0.88f, lower, reach), horn,
                new PartForm(bill ? PartTaper.Back(0.72f, 1f) : PartTaper.Front(0.4f, 0.5f, 1f))));
        }

        /// <summary>The eyes, on the face and above the snout (<see cref="CreatureHeadSpots"/>); a fish looks out to the sides.
        /// Stalked eyes stand on the crown.</summary>
        private void AddBuiltEyes(Built b, Skull s, bool fish)
        {
            int count = b.Traits.Eyes;
            if (count == 0)
            {
                return;
            }

            var eyeMat = EyeFaceMaterial(b.C);
            var skin = _coat.Mat(CoatPart.Jaw);
            if (b.Traits.Stalks)
            {
                AddBuiltStalks(count, s, CreatureFaceKit.EyeSize(b.Shape.HeadW) * b.Unit * 0.9f, eyeMat, skin);
                return;
            }

            var spots = b.Face.EyesOn(count, b.Shape);
            for (int e = 0; e < spots.Length; e++)
            {
                var spot = spots[e];
                float y = s.Mid.y + (spot.Y * b.Unit), size = spot.Size * b.Unit;
                var at = new Vector3(spot.X * b.Unit, y, s.Upper.FaceAt(y) - (size * 0.12f));
                var look = Vector3.forward;
                if (fish && e < 2 && count >= 2)
                {
                    float side = e == 0 ? -1f : 1f, z = s.Mid.z + (s.D * 0.14f);
                    at = new Vector3(side * ((s.Upper.WidthAt(z) * 0.5f) - (size * 0.16f)), y, z);
                    look = new Vector3(side, 0f, 0.45f);
                }

                AddEye(_headPivot, "Eye" + e, at, size, look, eyeMat);
                AddRoundLid(at, size);
            }
        }

        /// <summary>The lid of a round eye: as round as the eye itself. A box over it stood out at the corners and looked like a
        /// patch on the face whenever the animal blinked. <see cref="RoundLod"/> has to let go of that box, or it would bring it
        /// back as soon as the animal had been further away once.</summary>
        private void AddRoundLid(Vector3 at, float eyeSize)
        {
            AddEyelid(at, eyeSize, _coat.Lid);
            RoundLod.Assign(_eyelids[_eyelids.Count - 1].GetComponentInChildren<MeshFilter>(true), EyeSphereMesh(), null, 0f);
        }

        private void AddBuiltStalks(int eyes, Skull s, float size, Material eyeMat, Material skin)
        {
            int stalks = Mathf.Min(eyes, 4); // more than 4 stalks turns to visual noise
            for (int e = 0; e < stalks; e++)
            {
                float x = stalks == 1 ? 0f : Mathf.Lerp(-s.W * 0.34f, s.W * 0.34f, e / (float)(stalks - 1));
                float high = s.H * (0.5f + (0.13f * (e % 2))), sunk = s.H * 0.06f, z = s.Mid.z + (s.D * 0.12f), crown = s.CrownAt(z);
                AddTaperedPart(_headPivot, "Stalk" + e, new Vector3(x, crown + ((high - sunk) * 0.5f), z), new Vector3(size * 0.36f, high + sunk, size * 0.36f), PartTaper.Top(0.7f, 0.7f), skin);
                var at = new Vector3(x, crown + high, z);
                AddEye(_headPivot, "Eye" + e, at, size, Vector3.forward, eyeMat);
                AddRoundLid(at, size);
            }
        }

        /// <summary>Two ears cut to a shape, on joints at their roots so the animator's flick and lay-back play. Left first: it
        /// tells the sides apart by the order. The pale inside and the lynx's tuft are in the ear's mesh.</summary>
        private void AddBuiltEars(Built b, Skull s)
        {
            var kind = b.Face.Ears;
            if (kind == CreatureEars.None)
            {
                return;
            }

            var (x, y, z, turn, lean) = EarPlace(kind);
            var outline = kind switch
            {
                CreatureEars.Round => PartOutline.EarRound,
                CreatureEars.Upright or CreatureEars.Tufted => PartOutline.EarPointed,
                _ => PartOutline.EarLeaf,
            };
            float length = b.Face.EarLength * b.Unit, width = b.Face.EarWidth * b.Unit, thick = Mathf.Max(0.07f * b.Unit, width * 0.24f);
            for (int e = 0; e < 2; e++)
            {
                bool left = e == 0;
                float side = left ? -1f : 1f;
                var ear = NewPivot(_headPivot, left ? "EarL" : "EarR", new Vector3(side * x * s.W, s.Mid.y + (y * s.H), s.Mid.z + (z * s.D)));
                ear.localRotation = Quaternion.Euler(lean, 0f, -side * turn);
                var at = new Vector3(0f, length * 0.44f, 0f); // a little of the root inside the skull
                var plate = AddPlatePart(ear, "EarPlate", at, new Vector3(width, length, thick), PlateAxis.Z, outline, _coat.Mat(CoatPart.Wing), left);
                var parts = new List<BakedPart>
                {
                    new BakedPart(at + new Vector3(0f, -length * 0.03f, thick * 0.34f), new Vector3(width * 0.6f, length * 0.66f, thick * 0.4f), _coat.Bare(CoatPart.Belly),
                        Plate(PlateAxis.Z, outline, left)),
                };
                if (kind == CreatureEars.Tufted)
                {
                    parts.Add(new BakedPart(new Vector3(side * width * 0.1f, length * 1.0f, 0f), new Vector3(width * 0.3f, length * 0.34f, thick * 0.8f), Lit(MouthColor, null),
                        new PartForm(PartTaper.Top(0.4f, 0.6f))));
                }

                BakeOnto(plate, parts.ToArray());
                _ears.Add(ear);
            }
        }

        /// <summary>Where an ear's root sits (shares of the head from its middle), how far it is turned outwards and how far it
        /// leans back (degrees).</summary>
        private static (float X, float Y, float Z, float Turn, float Lean) EarPlace(CreatureEars kind) => kind switch
        {
            CreatureEars.Round => (0.36f, 0.42f, -0.08f, 26f, -4f),
            CreatureEars.Long => (0.22f, 0.46f, -0.14f, 9f, -14f),
            CreatureEars.Drooping => (0.44f, 0.38f, -0.06f, 162f, 0f),
            CreatureEars.Sideways => (0.44f, 0.30f, -0.12f, 80f, 0f),
            _ => (0.30f, 0.46f, -0.10f, 12f, -6f),
        };

        /// <summary>The horns: on the skull, slim towards a blunt tip. A pair on a heavy grass eater goes out first and then up,
        /// like a cow's.</summary>
        private void AddBuiltHorns(Built b, Skull s)
        {
            var horns = CreatureHeadSpots.HornsFor(b.Traits.Horns);
            if (horns.Length == 0)
            {
                return;
            }

            var mat = HornMaterial(b.C);
            bool bow = horns.Length == 2 && b.Plan.Build is CreatureBuild.Grazer or CreatureBuild.Lumberer;
            for (int i = 0; i < horns.Length; i++)
            {
                var h = horns[i];
                float length = s.H * 0.62f * h.Share, thick = 0.15f * b.Unit * Mathf.Lerp(0.8f, 1f, h.Share);
                float z = s.Mid.z + ((h.Z + (bow ? 0.12f : 0f)) * s.D); // a cow's stand before its ears
                var root = new Vector3(h.X * s.W * (bow ? 1.4f : 1f), s.CrownAt(z) - (bow ? s.H * 0.07f : 0f), z);
                var turn = Quaternion.Euler(-8f, 0f, -(bow ? Mathf.Sign(h.X) * 68f : h.LeanDeg));
                float first = bow ? length * 0.62f : length;
                var horn = AddTaperedPart(_headPivot, "Horn" + i, root + (turn * new Vector3(0f, first * 0.4f, 0f)), new Vector3(thick, first, thick),
                    bow ? PartTaper.Top(0.86f, 0.86f) : PartTaper.Top(0.34f, 0.34f), mat);
                horn.transform.localRotation = turn;
                if (bow)
                {
                    var bend = root + (turn * new Vector3(0f, first * 0.86f, 0f));
                    BakeOnto(horn, new BakedPart(bend + new Vector3(0f, length * 0.24f, 0f), new Vector3(thick * 0.86f, length * 0.62f, thick * 0.86f), mat, new PartForm(PartTaper.Top(0.36f, 0.36f))));
                }
            }
        }
    }
}
