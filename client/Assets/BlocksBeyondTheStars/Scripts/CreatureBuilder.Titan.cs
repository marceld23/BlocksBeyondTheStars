// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The titan's body: shoulders with a hump over them, a saddle, a rump, a rounded belly that hangs under the coat, a
    /// neck that grows out of the chest, pillar legs with thick thighs and nails, a hanging tail with a tuft. Where the
    /// boxes sit says <see cref="TitanLayout"/>; the head is in <c>CreatureBuilder.TitanHead.cs</c>, the pattern that belongs
    /// to a body this size in <c>CreatureBuilder.BigCoat.cs</c>.
    /// <para>The rig is the titan's old one (<see cref="BuildTitan"/>): the same neck and head joints, tail and trunk chains,
    /// and the hips at the old height but further in, under the flank instead of beside it. So it walks, grazes and lies down
    /// as before, and it reaches no further than before. The old body of equal boxes is what
    /// <see cref="LookProbe.AnimalsOff"/> brings back.</para>
    /// <para>A furry titan wears its fur as the picture on its hide, as it always did: blades on a body this big would cost a
    /// renderer for every part.</para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private const float BellyDepth = 0.26f;   // how far up the flanks the belly's colour reaches from the lowest point
        private const float BellyProud = 0.012f;  // and how far it stands out of the hide: only enough not to flicker
        private const float FurProud = 0.055f;    // on a furred hide: as high as the felt beside it, or the body's colour shows through

        private static readonly float[] TitanTail = { 0.24f, 0.19f, 0.15f, 0.12f, 0.1f };

        private void BuildShapedTitan(GameObject root, NetCreature c)
        {
            float unit = 0.5f * Mathf.Clamp(c.Size, 0.4f, 8f);
            NewCoat(c, MoodOf(c, 0.25f, true, true), 1.6f, 1.4f);
            _coat.Big = BigCoats.RoomFor(root);
            _bodyMat = _coat.Mat(CoatPart.Torso);

            int idh = CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed);
            float headScale = 0.8f + ((idh >> 2) & 7) / 7f * 0.4f; // 0.8..1.2, as on the old body
            float bodyWide = 1.0f + ((idh >> 5) & 7) / 7f * 0.3f;  // 1.0..1.3
            var layout = new TitanLayout(c.BodySegments, bodyWide, CreatureCoat.SpeciesSeed(c.SpeciesId, c.VoiceSeed));

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);
            AddTitanTorso(body.transform, layout, unit);
            for (int leg = 0; leg < 4; leg++)
            {
                _legs.Add(AddPillarLeg(c, body.transform, leg >> 1, leg & 1, Blocks(layout.Hip(leg >> 1, (leg & 1) == 1)) * unit, unit));
            }

            AddTitanHeads(c, body.transform, layout, bodyWide, headScale, unit);
            if (c.HasTail)
            {
                AddHangingTail(body.transform, layout, unit);
            }

            AddBodyGlow(c, body.transform, (TitanLayout.HipHeight + 0.45f) * unit, unit);
            LayBigCoat(body.transform, unit, BigCoat.BackLine * unit);
            var rig = Describe(c, body.transform, unit, TitanLayout.HipHeight * unit, idh);
            rig.Aquatic = false;
            var anim = root.AddComponent<CreatureAnimator>();
            anim.Init(rig);
            anim.CadenceScale = Mathf.Clamp(1.15f / Mathf.Max(1f, c.Size * 0.35f), 0.6f, 1f); // the small extra drag of the old body
        }

        /// <summary>
        /// A torso of tapered boxes, rear first, with the pale belly up to one level and the back pattern the species wears.
        /// The bands are in the mesh of the box they lie on. On an animal with real fur (<see cref="WearsFur"/>) the belly is
        /// short-haired and as high as the felt beside it, and only a back pattern is a part of its own, with its own blades.
        /// </summary>
        private void AddShapedTorso(Transform body, BodyBox[] torso, float unit)
        {
            bool furred = WearsFur(CoatPart.Torso);
            float proud = furred ? FurProud : BellyProud, low = float.MaxValue, high = float.MinValue;
            foreach (var box in torso)
            {
                low = Mathf.Min(low, box.BottomAt(box.Rear), box.BottomAt(box.Front));
                high = Mathf.Max(high, box.TopAt(box.Rear), box.TopAt(box.Front));
            }

            var baked = new System.Collections.Generic.List<BakedPart>();
            for (int i = 0; i < torso.Length; i++)
            {
                var box = torso[i];
                var world = box.Times(unit);
                var part = AddBodyBox(body, "Body" + i, world, _bodyMat);
                _torsoBoxes.Add((Blocks(world.At), Blocks(world.Size)));

                var belly = box.BandTo(box.Rear - proud, box.Front + proud, low + BellyDepth, true, proud).Times(unit);
                bool marked = BackBand(torso, i, Mathf.Lerp(low, high, 0.54f), proud * 1.4f, out var back, out string backName);
                baked.Clear();
                baked.Add(Baked(belly, _coat.Mat(CoatPart.Belly)));
                if (marked && furred)
                {
                    AddBodyBox(body, backName, back.Times(unit), _coat.Mat(CoatPart.Overlay)); // the coat knows these names
                }
                else if (marked)
                {
                    baked.Add(Baked(back.Times(unit), _coat.Mat(CoatPart.Overlay)));
                }

                BakeOnto(part, baked.ToArray());
                if (furred && i == torso.Length - 1)
                {
                    WearCoatOf(part, CoatForms.Torso, CoatPart.Torso, CoatForms.FaceBottom | CoatForms.FaceBack); // felt, but no tuft that hangs over the bib
                }
            }
        }

        private static BakedPart Baked(BodyBox box, Material mat)
            => new BakedPart(Blocks(box.At), Blocks(box.Size), mat, new PartForm(box.Taper));

        /// <summary>The placed back patterns (<see cref="AddCoatOverlays"/>) on a torso whose back slopes: they follow the back
        /// line of every box, and a cape ends at one level (<paramref name="level"/>) along the whole animal.</summary>
        private bool BackBand(BodyBox[] torso, int index, float level, float proud, out BodyBox band, out string bandName)
        {
            var box = torso[index];
            float rear = box.Rear - proud, front = box.Front + proud;
            float spine = Mathf.Min(box.TopAt(box.Rear), box.TopAt(box.Front)) - 0.06f;
            switch (_coat.Pattern)
            {
                case CoatPattern.DorsalStripe:
                    bandName = "CoatStripe" + index;
                    band = box.BandTo(rear, front, spine, false, proud, 0.24f);
                    return true;
                case CoatPattern.TwoTone:
                    bandName = "CoatCape" + index;
                    band = box.BandTo(rear, front, level, false, proud);
                    return true;
                case CoatPattern.Saddle:
                    float length = torso[torso.Length - 1].Front - torso[0].Rear, middle = (torso[torso.Length - 1].Front + torso[0].Rear) * 0.5f;
                    rear = Mathf.Max(rear, middle - (length * 0.3f));
                    front = Mathf.Min(front, middle + (length * 0.12f));
                    bandName = "CoatSaddle";
                    band = front - rear > 0.05f ? box.BandTo(rear, front, level, false, proud) : default;
                    return front - rear > 0.05f;
                default:
                    bandName = null;
                    band = default;
                    return false;
            }
        }

        /// <summary>The titan's trunk: every mass is one part with its belly and its back pattern in the same mesh, and the
        /// shoulders carry the hump in theirs. The hump goes on with the back pattern: a caped titan has a caped hump, and the
        /// stripe runs over it.</summary>
        private void AddTitanTorso(Transform body, TitanLayout layout, float unit)
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (var box in layout.Torso)
            {
                low = Mathf.Min(low, box.BottomAt(box.Rear), box.BottomAt(box.Front));
                high = Mathf.Max(high, box.TopAt(box.Rear), box.TopAt(box.Front));
            }

            var baked = new System.Collections.Generic.List<BakedPart>();
            for (int i = 0; i < layout.Coat.Length; i++)
            {
                var part = AddBodyBox(body, "Body" + i, layout.Coat[i].Times(unit), _bodyMat);
                var mass = layout.Torso[i].Times(unit);
                _torsoBoxes.Add((Blocks(mass.At), Blocks(mass.Size)));

                baked.Clear();
                baked.Add(Baked(layout.Belly[i].Times(unit), _coat.Mat(CoatPart.Belly)));
                if (BackBand(layout.Coat, i, Mathf.Lerp(low, high, 0.54f), BellyProud * 1.4f, out var back, out _))
                {
                    baked.Add(Baked(back.Times(unit), _coat.Mat(CoatPart.Overlay)));
                }

                if (i == layout.Coat.Length - 1)
                {
                    var hump = layout.Hump.Times(unit);
                    baked.Add(Baked(hump, _coat.Pattern == CoatPattern.TwoTone ? _coat.Mat(CoatPart.Overlay) : _bodyMat));
                    if (_coat.Pattern == CoatPattern.DorsalStripe)
                    {
                        Vector3 at = Blocks(hump.At), size = Blocks(hump.Size); // the same arch, narrower and a little higher
                        baked.Add(new BakedPart(at + new Vector3(0f, 0.02f * unit, 0f), new Vector3(size.x * 0.4f, size.y, size.z), _coat.Mat(CoatPart.Overlay), new PartForm(hump.Taper)));
                    }
                }

                BakeOnto(part, baked.ToArray());
            }
        }

        /// <summary>Lifts the foot of a shared leg (<see cref="AddLeg"/>) out of the ground: its sole hangs below the ankle, and
        /// the ankle is what the foot planner puts on the ground, so all of the foot was inside the block it stands on.</summary>
        private static void StandOnFoot(LegRig leg)
        {
            var sole = LookProbe.AnimalsOff ? null : leg.Foot.Find("Sole");
            if (sole != null)
            {
                sole.localPosition += new Vector3(0f, sole.localScale.y * 0.96f, 0f);
            }
        }

        /// <summary>
        /// One pillar: a heavy thigh whose top draws in and sinks into the flank, a shin that carries its line on, and a broad
        /// foot that spreads under it, with three pale nails.
        /// The foot stands ON the ground — its box sits above the ankle joint, which is where the foot planner puts the
        /// ground (the shared <see cref="AddLeg"/> hangs the sole below that joint, inside the block it stands on).
        /// </summary>
        private LegRig AddPillarLeg(NetCreature c, Transform parent, int row, int side, Vector3 hipPos, float unit)
        {
            float upper = TitanLayout.HipHeight * UpperLegShare * unit, lower = (TitanLayout.HipHeight * unit) - upper;
            float rise = TitanLayout.ThighRise * unit, wide = TitanLayout.ThighWidth * unit;
            var lowerMat = _coat.Mat(CoatPart.LowerLimb);

            var hip = NewPivot(parent, (side == 0 ? "LegL" : "LegR") + row, hipPos);
            float over = 0.06f * unit; // the thigh ends a little under the knee, around the shin
            AddTaperedPart(hip, "Thigh", new Vector3(0f, (rise - upper - over) * 0.5f, 0f), new Vector3(wide, upper + rise + over, wide * (row == 0 ? 1.2f : 1.5f)),
                (row == 0 ? PartTaper.Bottom(0.78f, 0.68f) : PartTaper.Bottom(0.78f, 0.56f, -0.25f)).With(PartSoft.Crown(0.45f, 0.55f)), _coat.Mat(CoatPart.Limb));

            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            float top = 0.12f * unit, end = 0.05f * unit; // the shin starts inside the thigh and ends inside the foot
            AddTaperedPart(knee, "Shin", new Vector3(0f, (top + end - lower) * 0.5f, 0f), new Vector3(0.47f * unit, lower + top - end, 0.48f * unit),
                PartTaper.Bottom(0.86f, 0.86f), lowerMat);

            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            var sole = AddTaperedPart(foot, "Sole", new Vector3(0f, 0.12f * unit, 0.05f * unit), new Vector3(0.66f, 0.24f, 0.74f) * unit,
                PartTaper.Top(0.72f, 0.7f, -0.25f), lowerMat);
            var nailMat = TuskMaterial(c);
            var nails = new BakedPart[3];
            for (int k = 0; k < nails.Length; k++)
            {
                nails[k] = new BakedPart(new Vector3((k - 1) * 0.2f, 0.075f, 0.4f - (k == 1 ? 0f : 0.035f)) * unit, new Vector3(0.17f, 0.15f, 0.13f) * unit,
                    nailMat, new PartForm(PartTaper.Top(0.74f, 0.6f, -1f)));
            }

            BakeOnto(sole, nails);
            return LegRigOf(hip, knee, foot, row, side, 2, upper, lower);
        }

        /// <summary>A thin tail that hangs from the end of the back, with a dark tuft. The lean is on a joint of its own,
        /// because the animator turns every link of the chain from straight.</summary>
        private void AddHangingTail(Transform body, TitanLayout layout, float unit)
        {
            float top = layout.BackAt(0.05f - layout.Half);
            var root = NewPivot(body, "TailRoot", new Vector3(0f, top - 0.14f, 0.05f - layout.Half) * unit);
            root.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            var thick = new float[TitanTail.Length];
            for (int i = 0; i < thick.Length; i++)
            {
                thick[i] = TitanTail[i] * unit;
            }

            float length = 0.95f * unit, link = length / (thick.Length - 1);
            AddTaperedTail(root, Vector3.zero, length, thick, _coat.Mat(CoatPart.Tail));
            var last = _tailChain[_tailChain.Count - 1];
            BakeOnto(last.GetChild(0).gameObject, new BakedPart(new Vector3(0f, 0f, -link * 1.1f), new Vector3(0.2f, 0.17f, 0.32f) * unit,
                _coat.Mat(CoatPart.Ornament), new PartForm(PartTaper.Front(0.5f, 0.5f))));
        }
    }
}
