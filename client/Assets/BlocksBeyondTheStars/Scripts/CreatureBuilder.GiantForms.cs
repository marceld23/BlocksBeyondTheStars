// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The shaped parts of the giants (CreatureBuilder.Giants.cs): tubes that run on in one line instead of in steps, a
    /// dorsal fin that rises and falls over the segments it stands on, tusks and spikes with a point, jaws that narrow to the
    /// front. A giant is walked on, so its colliders stay the plain boxes they were: a shaped part lies inside its box
    /// (<see cref="PartTaper"/>), and only parts that never had a collider change their size.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>How thick a leviathan is at <paramref name="along"/> (0 head, 1 tail), as a share of its girth: thickest a
        /// third of the way back, tapering to a narrow tail stock for the fluke.</summary>
        private static float LeviathanGirth(float along)
        {
            float back = Mathf.Clamp01((along - 0.3f) / 0.7f);
            return Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(along / 0.3f)) * Mathf.Lerp(1f, 0.32f, back * back);
        }

        /// <summary>How thick a sky giant is at <paramref name="along"/> (0 head, 1 tail), as a share of its girth.</summary>
        private static float SkyGiantGirth(float along)
            => Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(along / 0.25f)) * Mathf.Lerp(1f, 0.3f, Mathf.Clamp01((along - 0.25f) / 0.75f));

        /// <summary>One segment's piece of the leviathan's dorsal fin, which stands over 15 to 50 percent of its length and is
        /// tallest over the thickest part. Its upper edge runs from the height at the segment's front to the height at its
        /// back, so the pieces draw one fin; <paramref name="step"/> is one segment as a share of the body.</summary>
        private void AddDorsalPiece(Transform seg, float along, float step, float girth, float segLen, Material mat)
        {
            if (LookProbe.AnimalsOff)
            {
                float fin = girth * (0.55f + 0.5f * Mathf.Sin((along - 0.15f) / 0.35f * Mathf.PI));
                AddPartTo(seg, "Dorsal", new Vector3(0f, girth * 0.46f + fin * 0.5f, 0f), new Vector3(girth * 0.08f, fin, segLen * 0.9f), mat);
                return;
            }

            float front = girth * DorsalHeight(along - (step * 0.5f)), back = girth * DorsalHeight(along + (step * 0.5f));
            float tall = Mathf.Max(front, back);
            var slope = front > back ? PartTaper.Back(1f, back / tall, -1f) : PartTaper.Front(1f, front / tall, -1f);
            AddTaperedPart(seg, "Dorsal", new Vector3(0f, (girth * 0.44f) + (tall * 0.5f), 0f), new Vector3(girth * 0.1f, tall, segLen * 1.02f), slope, mat);
        }

        private static float DorsalHeight(float along) => 0.14f + (0.92f * Mathf.Sin(Mathf.Clamp01((along - 0.13f) / 0.39f) * Mathf.PI));

        /// <summary>A thin spike standing on a giant's back: thick at the root, blunt at the tip.</summary>
        private void AddSpike(Transform parent, string partName, Vector3 at, Vector3 size, Material mat)
            => AddTaperedPart(parent, partName, at, size, Slim(PartTaper.Top(0.3f, 0.3f)), mat);

        /// <summary>One jaw of the leviathan on its pivot (its +Y points out of the mouth): it narrows to the front, and its
        /// five teeth follow its rim — in one mesh with it, where they used to be five more draws in a slanted row across the
        /// tongue.</summary>
        private void AddLeviathanJaw(Transform pivot, float girth, Material toothMat)
        {
            var at = new Vector3(0f, -girth * 0.12f, girth * 0.4f);
            var size = new Vector3(girth * 0.7f, girth * 0.12f, girth * 0.85f);
            var tooth = new Vector3(girth * 0.06f, girth * 0.14f, girth * 0.06f);
            if (LookProbe.AnimalsOff)
            {
                AddPartTo(pivot, "Petal", at, size, _coat.Mat(CoatPart.Jaw));
                for (int i = 0; i < 5; i++)
                {
                    float x = Mathf.Lerp(-girth * 0.26f, girth * 0.26f, i / 4f);
                    AddPartTo(pivot, "Tooth" + i, new Vector3(x, -girth * 0.02f, girth * 0.25f + i * girth * 0.12f), tooth, toothMat);
                }

                return;
            }

            var jaw = AddTaperedPart(pivot, "Petal", at, size, PartTaper.Front(0.62f, 0.7f), _coat.Mat(CoatPart.Jaw));
            var row = new BakedPart[5];
            for (int i = 0; i < row.Length; i++)
            {
                int place = i - 2; // −2..2: the middle one stands at the tip, the others along the sides
                float x = place * girth * (Mathf.Abs(place) == 2 ? 0.125f : 0.15f);
                float z = girth * (place == 0 ? 0.77f : Mathf.Abs(place) == 1 ? 0.72f : 0.5f);
                row[i] = new BakedPart(new Vector3(x, -girth * 0.02f, z), tooth, toothMat, new PartForm(PartTaper.Top(0.4f, 0.4f)));
            }

            BakeOnto(jaw, row);
        }

        /// <summary>
        /// The colossus' trunk under its pale belly. The torso keeps its box, its collider and its flat back — players walk on it —
        /// and draws in below and at both ends; the belly, a slab with four hard edges before, hangs out of it rounded. Neither the
        /// belly nor the new form has a collider.
        /// </summary>
        private void AddColossusBelly(GameObject torso, Vector3 at, Vector3 size, Material mat)
        {
            if (LookProbe.AnimalsOff)
            {
                AddPartTo(torso.transform.parent, "Belly", at, size, mat);
                return;
            }

            if (!CreatureCoat.IsOverlay(_coat.Pattern)) // a cape or a saddle lies on the plain box
            {
                TileCube(torso, PrimitiveType.Cube, torso.transform.localScale, _bodyMat, new PartForm(PartTaper.None.With(PartSoft.Trunk(true, true, 0.16f, 0.93f, 0f, 0.3f, 0.86f))));
            }

            BakeOnto(torso, new BakedPart(at - new Vector3(0f, size.y * 0.1f, 0f), new Vector3(size.x * 0.93f, size.y * 1.2f, size.z), mat,
                new PartForm(PartTaper.None.With(PartSoft.Trunk(true, true, 0.3f, 0.7f, 0f, 0.7f, 0.7f)))));
        }

        /// <summary>Gives the plain boxes of a colossus' leg the form of one: a haunch that grows out of the flank, a thigh and a shin
        /// that hand their thickness on, a foot that spreads. Every box stays what a player bumps into: the forms lie inside them, and
        /// the haunch, which stands out a little, has no collider.</summary>
        private void ShapeColossusLeg(LegRig leg, float thick)
        {
            if (LookProbe.AnimalsOff)
            {
                return;
            }

            var thigh = Form(leg.Hip, "Thigh", PartTaper.Bottom(0.9f, 0.9f));
            Form(leg.Knee, "Shin", PartTaper.Bottom(0.86f, 0.86f));
            Form(leg.Foot, "Sole", PartTaper.Top(0.76f, 0.72f, -0.4f));

            bool colliders = _keepColliders;
            _keepColliders = false;
            float high = thigh.transform.localScale.y;
            BakeOnto(thigh, new BakedPart(new Vector3(0f, high * 0.02f, 0f), new Vector3(thick * 1.16f, high * 0.96f, thick * 1.5f), _coat.Mat(CoatPart.Limb),
                new PartForm(PartTaper.Bottom(0.78f, 0.6f).With(PartSoft.Crown(0.5f, 0.55f)))));
            _keepColliders = colliders;

            GameObject Form(Transform joint, string partName, PartTaper form)
            {
                var part = joint.Find(partName).gameObject;
                TileCube(part, PrimitiveType.Cube, part.transform.localScale, part.GetComponent<MeshRenderer>().sharedMaterial, new PartForm(form));
                return part;
            }
        }

        /// <summary>One link of a colossus' neck: each hands its thickness on to the next, so the neck is a cone.</summary>
        private void AddColossusNeckLink(Transform seg, int link, float thick, float length, Material mat)
        {
            float here = 1f - (0.12f * link), next = here - 0.12f;
            AddTaperedPart(seg, "NeckSeg" + link, new Vector3(0f, 0f, length * 0.5f), new Vector3(thick * here, thick * here, length * 1.1f),
                Slim(PartTaper.Front(next / here, next / here)), mat);
        }

        /// <summary>The colossus' tail: five links from the thickness of the rump to a blunt tip.</summary>
        private void AddColossusTail(Transform body, Vector3 at, float length, float thick)
        {
            var mat = _coat.Mat(CoatPart.Tail);
            if (LookProbe.AnimalsOff)
            {
                AddTail(body, at, length, thick, 5, mat);
                return;
            }

            AddTaperedTail(body, at, length, new[] { thick * 1.15f, thick * 0.86f, thick * 0.64f, thick * 0.46f, thick * 0.32f, thick * 0.2f }, mat);
        }
    }
}
