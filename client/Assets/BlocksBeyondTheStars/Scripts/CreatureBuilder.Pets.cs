// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The dog and the cat of the earth. They share the hound's rig (four jointed legs, a tail of four links, a jaw, two
    /// ears that prick and lie back, <c>CreatureAnimator.PoseHound</c>), but not the Schuppenhund's look: they are children's
    /// pets, so they have a deep chest and a waist, a head a little too big for the body, a soft muzzle with a nose, cheeks,
    /// legs that thin out to small paws, a tail that is carried up — and no teeth, unless a dog has to defend itself. Their
    /// measures stand in <see cref="PetLayout"/>; where their hide is a fur the big parts wear it as geometry
    /// (<see cref="FinishFur"/>).
    /// <para>What does not move on its own (cheeks, muzzle, nose, brows, toes) is in the mesh of the part it sits on. The
    /// Schuppenhund and every other species with a muzzle or styled ears keep <c>CreatureBuilder.Hound.cs</c>.</para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private static readonly Color PetPink = new Color(0.9f, 0.52f, 0.55f);

        /// <summary>Builds a dog or a cat; false for every other species, and with the look switch <c>animals=off</c>.</summary>
        private bool BuildPet(GameObject root, NetCreature c)
        {
            var layout = LookProbe.AnimalsOff ? null : PetLayout.For(c.SpeciesId);
            if (layout == null)
            {
                return false;
            }

            float unit = 0.5f * Mathf.Clamp(c.Size, 0.4f, 3f);
            NewCoat(c, MoodOf(c, 0.25f, true, true), 1.6f, 1.4f);
            _bodyMat = _coat.Mat(CoatPart.Torso);
            StartFur();

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);
            AddShapedTorso(body.transform, layout.Torso, unit);
            AddPetNeck(body.transform, layout, unit);
            for (int leg = 0; leg < 4; leg++)
            {
                _legs.Add(AddPetLeg(body.transform, layout, leg >> 1, leg & 1, unit));
            }

            AddPetHead(c, body.transform, layout, unit);
            AddPetTail(c, body.transform, layout, unit);
            AddBodyGlow(c, body.transform, layout.HipHeight * unit, unit);

            var rig = Describe(c, body.transform, unit, layout.HipHeight * unit, CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed));
            FinishFur(root, c, body.transform, unit, "Body", "Coat", "NeckRoot", "Thigh", "HeadUpper", "TailSeg");
            root.AddComponent<CreatureAnimator>().Init(rig);
            return true;
        }

        private static bool IsDog(PetLayout layout) => ReferenceEquals(layout, PetLayout.Dog);

        /// <summary>The neck leans forward out of the chest; a bib in the belly's colour runs down in front of it.</summary>
        private void AddPetNeck(Transform body, PetLayout layout, float unit)
        {
            var lean = Quaternion.Euler(layout.NeckLean, 0f, 0f);
            var size = Blocks(layout.Neck) * unit;
            var at = Blocks(layout.NeckAt) * unit;
            var neck = AddTaperedPart(body, "NeckRoot", at, size, PartTaper.Top(0.86f, 0.84f), _coat.Mat(CoatPart.Neck));
            neck.transform.localRotation = lean;
            WearCoatOf(neck, CoatForms.Slab, CoatPart.Neck, CoatForms.FaceBottom | CoatForms.FaceTop);

            var chest = layout.Torso[1];
            var bibAt = new Vector3(0f, chest.BottomAt(chest.Front) + (chest.Size.Y * 0.42f), chest.Front) * unit;
            var bibSize = new Vector3(chest.Size.X * 0.56f, chest.Size.Y * 0.72f, 0.12f) * unit; // as high as the felt round it
            BakeOnto(neck, new BakedPart(bibAt, bibSize, _coat.Mat(CoatPart.Belly), new PartForm(PartTaper.Bottom(0.7f, 0.5f, -1f))));
        }

        /// <summary>One leg: a thigh that starts up on the flank (behind a round haunch), a slim lower leg and a small paw
        /// with three toes that stands on the ground.</summary>
        private LegRig AddPetLeg(Transform parent, PetLayout layout, int row, int side, float unit)
        {
            bool front = row == 0;
            float wide = (front ? layout.FrontLeg : layout.HindLeg) * unit, slim = layout.FrontLeg * unit;
            float upper = layout.HipHeight * UpperLegShare * unit, lower = (layout.HipHeight * unit) - upper;
            float x = layout.HipX(front) * unit, z = front ? layout.FrontZ : layout.HindZ;
            var lowerMat = _coat.Mat(CoatPart.LowerLimb);

            var hip = NewPivot(parent, (side == 0 ? "LegL" : "LegR") + row, new Vector3(side == 0 ? -x : x, layout.HipHeight * unit, z * unit));
            float rise = PetLayout.ThighRise * unit;
            AddTaperedPart(hip, "Thigh", new Vector3(0f, (rise - upper) * 0.5f, 0f), new Vector3(wide, upper + rise, wide * (front ? 1.2f : 1.6f)),
                PetLayout.ThighTaper(front), _coat.Mat(CoatPart.Limb));

            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            float lap = 0.07f * unit, end = 0.03f * unit;
            AddTaperedPart(knee, "LowerLeg", new Vector3(0f, (lap + end - lower) * 0.5f, 0f), new Vector3(slim * 0.7f, lower + lap - end, slim * 0.76f),
                PartTaper.Bottom(0.88f, 0.84f), lowerMat);

            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            float high = slim * 0.56f, reach = slim * 1.4f;
            var paw = AddTaperedPart(foot, "Paw", new Vector3(0f, high * 0.5f, slim * 0.24f), new Vector3(slim * 1.04f, high, reach), PartTaper.Top(0.84f, 0.78f, -0.5f), lowerMat);
            var toes = new BakedPart[3];
            for (int k = 0; k < toes.Length; k++)
            {
                toes[k] = new BakedPart(new Vector3((k - 1) * slim * 0.34f, high * 0.36f, (slim * 0.24f) + (reach * 0.5f) - (k == 1 ? 0f : slim * 0.05f)),
                    new Vector3(slim * 0.3f, high * 0.68f, slim * 0.24f), lowerMat, new PartForm(PartTaper.Front(0.8f, 0.7f, -1f)));
            }

            BakeOnto(paw, toes);
            return LegRigOf(hip, knee, foot, row, side, 2, upper, lower);
        }

        /// <summary>The tail stands up from the rump (that lean is on a joint of its own) and ends in a point — on a cat, and
        /// on a dog behind a fluffy middle; the tip has the belly's colour.</summary>
        private void AddPetTail(NetCreature c, Transform body, PetLayout layout, float unit)
        {
            if (!c.HasTail)
            {
                return;
            }

            var rump = layout.Torso[0];
            var root = NewPivot(body, "TailRoot", new Vector3(0f, rump.TopAt(rump.Rear) - 0.1f, rump.Rear + 0.05f) * unit);
            root.localRotation = Quaternion.Euler(layout.TailLift, 0f, 0f);
            var thick = new float[layout.Tail.Count];
            for (int i = 0; i < thick.Length; i++)
            {
                thick[i] = layout.Tail[i] * unit;
            }

            float length = layout.TailLength * unit;
            AddTaperedTail(root, Vector3.zero, length, thick, _coat.Mat(CoatPart.Tail));
            int last = thick.Length - 2;
            float link = length / (last + 1), tip = thick[last + 1] * 1.3f;
            BakeOnto(_tailChain[last].GetChild(0).gameObject, new BakedPart(new Vector3(0f, 0f, -link * 1.06f), new Vector3(tip, tip, link * 0.4f),
                _coat.Mat(CoatPart.Belly), new PartForm(PartTaper.Back(0.5f, 0.5f))));
        }

        private void AddPetHead(NetCreature c, Transform body, PetLayout layout, float unit)
        {
            float s = layout.HeadScale * unit;
            var skullSize = Blocks(layout.Skull) * s;
            _headPivot = NewPivot(body, "Head", Blocks(layout.Head) * unit);
            _faceZ = skullSize.z;
            _pinV = _coat.PinsHead;
            var skull = AddTaperedPart(_headPivot, "HeadUpper", new Vector3(0f, 0.15f * s, skullSize.z * 0.5f), skullSize, PartTaper.Top(0.86f, 0.86f, 1f), _coat.Mat(CoatPart.Head));
            _pinV = false;

            var parts = new List<BakedPart>();
            AddCheeks(parts, layout, s);
            if (IsDog(layout))
            {
                AddDogMuzzle(parts, c, layout, s, unit);
            }
            else
            {
                AddCatMuzzle(parts, s, unit);
            }

            BakeOnto(skull, parts.ToArray());
            AddPetJaw(c, layout, s, unit);
            AddPetEyes(c, layout, s);
            AddPetEars(c, layout, s, unit);
            _heads.Add(_headPivot);
            _jaws.Add(_jawPivot);
        }

        /// <summary>The round cheeks: one box through the skull that stands out on both sides, narrower towards the neck. They
        /// stand higher than the felt of a furry head and stay short-haired.</summary>
        private void AddCheeks(List<BakedPart> parts, PetLayout layout, float s)
        {
            parts.Add(new BakedPart(new Vector3(0f, -0.05f, layout.Skull.Z * 0.62f) * s, new Vector3(layout.Skull.X + 0.12f, 0.27f, 0.36f) * s,
                _coat.Mat(CoatPart.Jaw), new PartForm(PartTaper.Back(0.8f, 0.7f))));
        }

        /// <summary>A dog's muzzle in the belly's colour, its black nose at the tip, a light spot over each eye. Its length is
        /// the one the server reckons with (<see cref="CreatureFootprint.HoundMuzzleDepth"/>). Teeth show only while the dog is
        /// angry.</summary>
        private void AddDogMuzzle(List<BakedPart> parts, NetCreature c, PetLayout layout, float s, float unit)
        {
            float length = CreatureFootprint.HoundMuzzleDepth(c.SnoutLength, unit), root = 0.06f * unit;
            float w = layout.Muzzle.X * s, h = layout.Muzzle.Y * s, y = -0.03f * s;
            var light = _coat.Mat(CoatPart.Belly);
            parts.Add(new BakedPart(new Vector3(0f, y, _faceZ + ((length - root) * 0.5f)), new Vector3(w, h, length + root), light, new PartForm(PartTaper.Front(0.78f, 0.78f, -0.5f))));
            parts.Add(new BakedPart(new Vector3(0f, y + (h * 0.2f), _faceZ + length - (0.01f * unit)), new Vector3(w * 0.5f, h * 0.4f, 0.09f * unit), Lit(HoundNoseColor, null),
                new PartForm(PartTaper.Bottom(0.7f, 0.8f, -1f))));
            for (int side = -1; side <= 1; side += 2)
            {
                parts.Add(new BakedPart(new Vector3(side * layout.EyeX * 0.86f, 0.35f, layout.Skull.Z) * s, new Vector3(0.13f, 0.07f, 0.09f) * s, light));
                if (c.Hostile && c.HasTeeth)
                {
                    parts.Add(new BakedPart(new Vector3(side * w * 0.3f, y - (h * 0.5f), _faceZ + (length * 0.8f)), new Vector3(0.05f, 0.1f, 0.05f) * unit, Lit(HoundToothColor, null, gloss: HornGloss),
                        new PartForm(PartTaper.Bottom(0.4f, 0.4f))));
                }
            }
        }

        /// <summary>A cat's: two round pads under a small pink nose.</summary>
        private void AddCatMuzzle(List<BakedPart> parts, float s, float unit)
        {
            var light = _coat.Mat(CoatPart.Belly);
            for (int side = -1; side <= 1; side += 2)
            {
                parts.Add(new BakedPart(new Vector3(side * 0.095f * s, -0.045f * s, _faceZ + (0.06f * unit)), new Vector3(0.19f * s, 0.17f * s, 0.24f * unit), light,
                    new PartForm(PartTaper.Front(0.8f, 0.8f, -0.25f, side * -0.5f))));
            }

            parts.Add(new BakedPart(new Vector3(0f, 0.045f * s, _faceZ + (0.12f * unit)), new Vector3(0.11f * s, 0.075f * s, 0.12f * unit), Lit(PetPink, null),
                new PartForm(PartTaper.Bottom(0.5f, 0.8f, -1f))));
        }

        /// <summary>The jaw under skull and muzzle, with a tongue on it that shows when the mouth opens.</summary>
        private void AddPetJaw(NetCreature c, PetLayout layout, float s, float unit)
        {
            float length = layout.Skull.Z * 0.9f * s, reach = IsDog(layout) ? CreatureFootprint.HoundMuzzleDepth(c.SnoutLength, unit) * 0.88f : 0.12f * unit;
            float w = layout.Skull.X * 0.7f * s, thin = IsDog(layout) ? layout.Muzzle.X * 0.8f * s : 0.22f * s;
            var mat = _coat.Mat(CoatPart.Jaw);
            _jawPivot = NewPivot(_headPivot, "Jaw", new Vector3(0f, -0.235f * s, 0.07f * s));
            var jaw = AddTaperedPart(_jawPivot, "JawMesh", new Vector3(0f, 0f, length * 0.5f), new Vector3(w, 0.19f * s, length), PartTaper.Front(0.86f, 0.84f, 1f), mat);
            float front = (_faceZ - (0.07f * s)) + reach;
            BakeOnto(jaw,
                new BakedPart(new Vector3(0f, 0.015f * s, front - (reach * 0.5f) - (0.06f * unit)), new Vector3(thin, 0.13f * s, reach + (0.12f * unit)), _coat.Mat(CoatPart.Belly), new PartForm(PartTaper.Front(0.84f, 0.8f, 1f))),
                new BakedPart(new Vector3(0f, 0.085f * s, front - (0.18f * unit)), new Vector3(thin * 0.55f, 0.02f * s, 0.24f * unit), Lit(PetPink, null)));
        }

        private void AddPetEyes(NetCreature c, PetLayout layout, float s)
        {
            var eyeMat = EyeFaceMaterial(c);
            var lidMat = _coat.Lid;
            float size = layout.EyeSize, room = layout.EyeX + (0.56f * size);
            int index = 0;
            foreach (var spot in HeadEyes.On(c.Eyes, room, room, 0.17f, size))
            {
                var at = new Vector3(spot.X * s, spot.Y * s, _faceZ - (spot.Size * s * 0.12f));
                AddEye(_headPivot, "Eye" + index++, at, spot.Size * s, Vector3.forward, eyeMat);
                AddEyelid(at, spot.Size * s, lidMat);
            }
        }

        /// <summary>Ears cut to a shape: hanging flaps with a fold over the edge of the skull, or upright points with a pink
        /// inside. A flap stands on its joint turned over, as the shared floppy ear does — the animator's prick and lay-back
        /// turn the right way only like that.</summary>
        private void AddPetEars(NetCreature c, PetLayout layout, float s, float unit)
        {
            bool floppy = c.EarStyle == nameof(CreatureEarStyle.Floppy);
            var mat = _coat.Mat(CoatPart.Ornament);
            for (int e = 0; e < 2; e++)
            {
                float sx = e == 0 ? -1f : 1f;
                var ear = NewPivot(_headPivot, e == 0 ? "EarL" : "EarR",
                    floppy ? new Vector3(sx * 0.41f, 0.42f, layout.Skull.Z * 0.5f) * s : new Vector3(sx * 0.27f, 0.43f, layout.Skull.Z * 0.56f) * s);
                if (floppy)
                {
                    ear.localRotation = Quaternion.Euler(0f, 0f, -sx * 163f);
                    var flap = AddPlatePart(ear, "EarFlap", new Vector3(0f, 0.24f, 0f) * s, new Vector3(0.09f, 0.5f, 0.38f) * s, PlateAxis.X, AnimalOutlines.LeafEar, mat);
                    BakeOnto(flap, new BakedPart(new Vector3(sx * 0.03f, 0.02f, 0f) * s, new Vector3(0.15f, 0.12f, 0.24f) * s, mat));
                }
                else
                {
                    ear.localRotation = Quaternion.Euler(-6f, 0f, -sx * 10f);
                    var size = new Vector3(0.32f, 0.36f, 0.1f) * s;
                    var plate = AddPlatePart(ear, "EarPlate", new Vector3(0f, size.y * 0.42f, 0f), size, PlateAxis.Z, PartOutline.EarPointed, mat, sx < 0f);
                    BakeOnto(plate, new BakedPart(new Vector3(0f, size.y * 0.38f, size.z * 0.42f), new Vector3(size.x * 0.6f, size.y * 0.66f, size.z * 0.3f), Lit(PetPink, null),
                        Plate(PlateAxis.Z, PartOutline.EarPointed, sx < 0f)));
                }

                _ears.Add(ear);
            }
        }

        // ---- the fur of the pets and the monkey

        /// <summary>True when this part of the animal will wear fur as geometry: a flat patch on it would be grown over.</summary>
        private bool WearsFur(CoatPart part) => _coatParts != null && FurKind(_coat.HideOf(part)) >= 0;

        /// <summary>Starts noting parts for the fur (<see cref="BeginCoat"/>) on a body plan of its own: the shared start only
        /// serves the standard animals. <see cref="FinishFur"/> hangs it.</summary>
        private void StartFur()
        {
            _coatParts = null;
            _feathered = false;
            _coatEveryone = false;
            _wingPanels.Clear();
            _coatRoles.Clear();
            if (!GameLook.Coats)
            {
                return;
            }

            _coatShader ??= Shader.Find("BlocksBeyondTheStars/CreatureCoat");
            _coatParts = _coatShader != null ? new List<CoatPartRecord>() : null;
        }

        /// <summary>Hangs the fur on the parts whose name begins with one of <paramref name="worn"/>, where their own hide is a
        /// fur. Every furred part costs a renderer for its felt, and a second one where strands grow, so only the parts that
        /// make the outline wear it; feet, lower legs, arms and jaw are short-haired, which is their hide's picture.</summary>
        private void FinishFur(GameObject root, NetCreature c, Transform body, float unit, params string[] worn)
        {
            _coatParts?.RemoveAll(p => p.Go == null || !System.Array.Exists(worn, name => p.Go.name.StartsWith(name, System.StringComparison.Ordinal)));
            FinishCoat(root, c, body, unit);
        }
    }
}
