// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The body of every ROLLED standard animal — the ones children meet most. The old body was a row of slabs on posts, the
    /// same for all of them; here the species' build (<see cref="CreatureStance"/>) gives it an outline of its own: chest,
    /// waist and rump, a neck with a carriage, legs with a thigh and a foot. Everything is laid out in
    /// <see cref="CreatureBodyLayout"/> (Unity-free, tested) and only drawn here; the head is in
    /// <c>CreatureBuilder.Face.cs</c>, legs, tail and back in <c>CreatureBuilder.Limbs.cs</c>.
    /// <para>The rig is the one the animator knows: same pivots, same names, same rest pose, so gait, foot planting, lying
    /// down, fur and feathers work on it unchanged. What does not move by itself is baked into the part it sits on
    /// (<see cref="BakeOnto"/>), which pays for the new neck and ears in draw objects.</para>
    /// <para>Authored animals keep the body they were designed on, and the look switch <c>animals=off</c> brings the old one
    /// back for all (<see cref="WearsBuild"/>).</para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>One animal while it is being built: its plan and what the parts share.</summary>
        private sealed class Built
        {
            public NetCreature C;
            public Transform Body;
            public float Unit;
            public BodyTraits Traits;
            public CreatureBodyLayout Plan;
            public CreatureFaceKit Face;

            /// <summary>The torso wears fur or feathers as geometry: its back patches must be parts of their own, or nothing
            /// would grow on them.</summary>
            public bool Furred;

            /// <summary>The body colour under this animal's mood, for the plain parts.</summary>
            public Color BaseColor;

            public BuildShape Shape => Plan.Shape;
        }

        /// <summary>True for an animal that gets a build: rolled, on the standard plan, and the old bodies are not asked
        /// for.</summary>
        private static bool WearsBuild(NetCreature c) => !LookProbe.AnimalsOff && CreatureStance.Fits(c);

        private void BuildStanced(GameObject root, NetCreature c)
        {
            var mood = MoodOf(c, 0.25f, true, true);
            NewCoat(c, mood, 1.6f, 1.4f);
            _bodyMat = _coat.Mat(CoatPart.Torso);
            BeginCoat(c);

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);

            // Whether it is a bird is asked of the hide, not of _feathered: that one is false where feathers are not drawn, and
            // a species must have the same beak on every device.
            bool feathered = c.HasWings && (IsFeatherHide(_coat.HideOf(CoatPart.Wing)) || IsFeatherHide(_coat.HideOf(CoatPart.Torso)));
            var traits = BodyTraits.Of(c, feathered);
            var build = CreatureStance.BuildFor(traits);
            var shape = CreatureStance.ShapeFor(traits, build);
            var face = CreatureFaceKit.For(traits, build, shape);
            var b = new Built
            {
                C = c,
                Body = body.transform,
                Unit = 0.5f * Mathf.Clamp(c.Size, 0.4f, 3f),
                Traits = traits,
                Plan = CreatureBodyLayout.For(traits, build, shape, face.Depth),
                Face = face,
                Furred = _coatParts != null && (_feathered || _coatEveryone || FurKind(_coat.HideOf(CoatPart.Torso)) >= 0),
                BaseColor = mood.Tint(Rgb(c.ColorRgb)) * mood.Dim,
            };

            AddBuiltTorso(b);
            AddBuiltHeads(b);
            AddBuiltLegs(b);
            AddBuiltTail(b);
            AddBuiltBack(b);
            AddBuiltExtras(b);

            // Measured before the coat is hung: hair may touch the ground, it does not hold a lying animal up.
            var rig = Describe(c, body.transform, b.Unit, b.Plan.LegLength * b.Unit, CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed));
            rig.RestHeadPitch = LayHeadDown(rig);
            FinishCoat(root, c, body.transform, b.Unit);
            root.AddComponent<CreatureAnimator>().Init(rig);
        }

        /// <summary>The pitch of this animal's head when it lies down, and with it the room to lie down
        /// (<see cref="CreatureHeadRest"/>): a flat animal lays its chin on the ground instead of pushing it in.</summary>
        private float LayHeadDown(RigDescription rig)
        {
            var root = rig.Body.parent;
            float belly = float.MaxValue;
            var head = new List<CreatureHeadRest.Corner>();
            foreach (var filter in rig.Body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || HangsFromALimb(filter.transform, rig.Body))
                {
                    continue;
                }

                var joint = HeadOf(filter.transform, rig.Body);
                var from = joint != null ? root.InverseTransformPoint(joint.position) : Vector3.zero;
                foreach (var corner in RestCornersOf(filter.sharedMesh))
                {
                    var at = root.InverseTransformPoint(filter.transform.TransformPoint(corner)) - from;
                    if (joint != null)
                    {
                        head.Add(new CreatureHeadRest.Corner(from.y, at.y, at.z));
                    }
                    else
                    {
                        belly = Mathf.Min(belly, at.y);
                    }
                }
            }

            float pitch = CreatureHeadRest.PitchFor(head, belly, rig.LegLength, rig.Giant, rig.Unit);
            rig.LieDownLimit = CreatureRestPose.LieDownLimit(Mathf.Min(belly, CreatureHeadRest.LowestAt(head, pitch)), rig.Unit);
            return pitch;
        }

        /// <summary>The torso, rump first: pieces that run into each other, each a coat above the belly line and a pale belly set
        /// in below it (<see cref="TrunkHalves"/>), and the back pattern the species wears.</summary>
        private void AddBuiltTorso(Built b)
        {
            var plan = b.Plan;

            // A furred animal's belly is short-haired: bare, in the body's own mesh, with the hair of the flanks hanging over it. One
            // with blades of its own would cost three renderers per box. Only a bird's breast has to carry its feathers. What lies on
            // the back stands as high as the felt beside it.
            float felt = FurKind(_coat.HideOf(CoatPart.Torso)) == CoatForms.Bristle ? 0.085f : 0.055f;
            float proud = _feathered ? 0.035f : b.Furred ? felt : CreatureBodyLayout.Proud;
            var baked = new List<BakedPart>();
            for (int i = 0; i < plan.Torso.Length; i++)
            {
                var world = plan.Coat[i].Times(b.Unit);
                var part = AddBodyBox(b.Body, "Body" + i, world, _bodyMat);
                _torsoBoxes.Add((Blocks(world.At), Blocks(world.Size)));

                var belly = plan.Belly[i].Times(b.Unit);
                baked.Clear();
                if (_feathered)
                {
                    int hidden = CoatForms.FaceTop | (i > 0 ? CoatForms.FaceBack : 0) | (i < plan.Torso.Length - 1 ? CoatForms.FaceFront : 0);
                    WearCoatOf(AddBodyBox(b.Body, "Belly" + i, belly, _coat.Mat(CoatPart.Belly)), CoatForms.Belly, CoatPart.Torso, hidden);
                }
                else
                {
                    baked.Add(Baked(belly, _coat.Bare(CoatPart.Belly)));
                }

                if (BackBand(b, i, proud, out var band, out string bandName))
                {
                    if (b.Furred)
                    {
                        AddBodyBox(b.Body, bandName, band, _coat.Mat(CoatPart.Overlay)); // the coat knows these names
                    }
                    else
                    {
                        baked.Add(Baked(band, _coat.Mat(CoatPart.Overlay)));
                    }
                }

                BakeOnto(part, baked.ToArray());
            }
        }

        /// <summary>The placed back patterns (<see cref="AddCoatOverlays"/>) on this body: a stripe along the spine, a saddle
        /// over the middle, a cape down to one level.</summary>
        private bool BackBand(Built b, int index, float proud, out BodyBox band, out string bandName)
        {
            var plan = b.Plan;
            var box = plan.Coat[index];
            float back = box.Rear - proud, front = box.Front + proud, lowTop = Mathf.Min(box.TopAt(box.Rear), box.TopAt(box.Front));
            proud *= 1.3f; // never level with the belly's
            switch (_coat.Pattern)
            {
                case CoatPattern.DorsalStripe:
                    bandName = "CoatStripe" + index;
                    band = box.BandTo(back, front, lowTop - 0.06f, false, proud, 0.24f).Times(b.Unit);
                    return true;
                case CoatPattern.TwoTone:
                    bandName = "CoatCape" + index;
                    band = box.BandTo(back, front, plan.CapeLine, false, proud).Times(b.Unit);
                    return true;
                case CoatPattern.Saddle when index == plan.Torso.Length / 2:
                    float half = box.Size.Z * 0.31f;
                    bandName = "CoatSaddle";
                    band = box.BandTo(box.At.Z - half, box.At.Z + half, Mathf.Max(plan.CapeLine, lowTop - (box.Size.Y * 0.5f)), false, proud).Times(b.Unit);
                    return true;
                default:
                    bandName = null;
                    band = default;
                    return false;
            }
        }

        /// <summary>The neck and the head on it; a body with several heads carries each on a neck of its own, fanned out from
        /// the chest.</summary>
        private void AddBuiltHeads(Built b)
        {
            var plan = b.Plan;
            var shape = b.Shape;
            int heads = b.Traits.Heads;
            for (int hd = 0; hd < heads; hd++)
            {
                float side = hd - ((heads - 1) * 0.5f); // −0.5 / 0.5, or −1 / 0 / 1
                float headX = side * shape.HeadW * 1.04f;
                float rootX = shape.NeckLinks == 0 ? headX : side * shape.Chest.Width * (heads == 2 ? 0.5f : 0.32f);
                string mark = heads == 1 ? string.Empty : "_" + hd;
                var parent = b.Body;
                var at = new Vector3(rootX, plan.NeckY, plan.NeckZ) * b.Unit;
                var step = new Vector3((headX - rootX) / Mathf.Max(1, shape.NeckLinks), plan.LinkY, plan.LinkZ) * b.Unit;
                for (int link = 0; link < shape.NeckLinks; link++)
                {
                    parent = NewPivot(parent, "Neck" + link + mark, at);
                    AddBuiltNeckLink(b, parent, link, step);
                    _neckChain.Add(parent);
                    at = step;
                }

                _headPivot = NewPivot(parent, heads == 1 ? "Head" : "Head" + hd, at);
                AddBuiltHead(b);
            }
        }

        /// <summary>One link of a neck along <paramref name="step"/>: thick at the shoulders, slimmer at the head, a little
        /// longer than its way so that it sinks into both neighbours. The joint itself keeps its rest pose level; only the box
        /// leans — every angle of the animator goes on top of the joint. It is a piece of the trunk, long in Z like the torso
        /// boxes, and wears their coat: the one for necks is drawn for parts long in Y and would run its stripes lengthwise.</summary>
        private void AddBuiltNeckLink(Built b, Transform joint, int link, Vector3 step)
        {
            var shape = b.Shape;
            float slim = Mathf.Min(shape.NeckWidth * 0.86f, shape.HeadW * 0.66f);
            float root = Mathf.Lerp(shape.NeckWidth, slim, link / (float)shape.NeckLinks) * b.Unit;
            float end = Mathf.Lerp(shape.NeckWidth, slim, (link + 1f) / shape.NeckLinks) * b.Unit;
            float length = step.magnitude, before = link == 0 ? 0.1f * b.Unit : length * 0.12f, after = length * 0.12f;
            var way = step.normalized;
            var part = AddTaperedPart(joint, "NeckSeg" + link, way * ((length + after - before) * 0.5f),
                new Vector3(root, root * 1.12f, length + before + after), PartTaper.Front(end / root, end / root), _bodyMat);
            part.transform.localRotation = Quaternion.LookRotation(way, Vector3.up);
            WearCoatOf(part, CoatForms.Torso, CoatPart.Torso, CoatForms.FaceFront | CoatForms.FaceBack);
        }
    }
}
