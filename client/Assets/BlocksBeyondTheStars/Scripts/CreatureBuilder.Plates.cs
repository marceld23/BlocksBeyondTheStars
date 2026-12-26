// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flat parts of an animal cut to a shape instead of sawn from a plank: fins, crests, bare wings, a ray's wing, the
    /// blades on a giant. Which shape a species has says <see cref="AnimalOutlines"/>; every method here takes the place and
    /// the size the plank had, so the pivots, the reach and the feathers that grow from a wing's panels stay as they are.
    /// <para>One place decides when it stays a plank after all: with the look switch <c>animals=off</c>, and on a creature
    /// that somebody drew (<see cref="AnimalOutlines.KeepsItsDrawing"/>).</para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>The outlines of this species, or null when its flat parts stay planks.</summary>
        private static AnimalOutlines OutlinesOf(NetCreature c)
            => LookProbe.AnimalsOff || c == null ? null : AnimalOutlines.For(c.SpeciesId, c.VoiceSeed);

        /// <summary>A taper that is not there with the look switch <c>animals=off</c> (the part is then the old box).</summary>
        private static PartTaper Slim(PartTaper taper) => LookProbe.AnimalsOff ? PartTaper.None : taper;

        /// <summary>The taper of one piece of a tube whose next piece is <paramref name="behind"/> thick: the tube runs on in
        /// one line instead of in steps.</summary>
        private static PartTaper TubePiece(float here, float behind)
            => behind <= here ? Slim(PartTaper.Back(behind / here, behind / here)) : PartTaper.None;

        /// <summary>A plate, or the plank it replaces where <paramref name="outline"/> is null or the old bodies are on.</summary>
        private GameObject AddBlade(Transform parent, string partName, Vector3 at, Vector3 size, PlateAxis thin, PartOutline outline, Material mat,
            bool leftSide = false, PartTaper taper = default)
            => outline == null || LookProbe.AnimalsOff
                ? AddPartTo(parent, partName, at, size, mat)
                : AddPlatePart(parent, partName, at, size, thin, outline, mat, leftSide, taper);

        /// <summary>A side fin or a flipper that points outwards; <paramref name="side"/> −1 left, +1 right. It thins out
        /// towards its tip.</summary>
        private void AddSideFinBlade(NetCreature c, Transform pivot, float side, Vector3 at, Vector3 size, Material mat)
            => AddBlade(pivot, "FinBlade", at, size, PlateAxis.Y, OutlinesOf(c)?.SideFin, mat, side < 0f, PartTaper.Right(0.6f, 1f));

        /// <summary>The angle that turns a side fin of <paramref name="side"/> back by <paramref name="degrees"/>. The old
        /// bodies of the whale and of the giants had the sign the wrong way round, so their flippers pointed ahead; the look
        /// switch <c>animals=off</c> still shows that.</summary>
        private static float SweptBack(float side, float degrees) => LookProbe.AnimalsOff ? side * -degrees : side * degrees;

        /// <summary>A side fin on a pivot that is swept back: the turned root would leave a gap at its front corner, so the
        /// blade starts <paramref name="root"/> deeper in the body. Its tip stays where it was.</summary>
        private void AddSweptFinBlade(NetCreature c, Transform pivot, string partName, float side, Vector3 at, Vector3 size, float root, Material mat)
        {
            if (!LookProbe.AnimalsOff)
            {
                at.x -= side * root * 0.5f;
                size.x += root;
            }

            AddBlade(pivot, partName, at, size, PlateAxis.Y, OutlinesOf(c)?.SideFin, mat, side < 0f, PartTaper.Right(0.6f, 1f));
        }

        /// <summary>A fin standing on the back.</summary>
        private void AddBackFinBlade(NetCreature c, Transform pivot, Vector3 at, Vector3 size, Material mat)
            => AddBlade(pivot, "FinDorsalBlade", at, size, PlateAxis.X, OutlinesOf(c)?.BackFin, mat, false, PartTaper.Top(0.6f, 1f));

        /// <summary>One plate of the crest along the back.</summary>
        private void AddCrestPlate(NetCreature c, Transform parent, string partName, Vector3 at, Vector3 size, Material mat)
            => AddBlade(parent, partName, at, size, PlateAxis.X, OutlinesOf(c)?.CrestPlate, mat);

        /// <summary>One half of a fluke (a whale's tail), its root at the body's middle.</summary>
        private void AddFlukeBlade(Transform pivot, float side, Vector3 at, Vector3 size, Material mat)
            => AddBlade(pivot, "FlukeBlade", at, size, PlateAxis.Y, PartOutline.Fluke, mat, side < 0f, PartTaper.Right(0.6f, 1f));

        /// <summary>
        /// One panel of a wing on its joint (the shoulder or the wrist), <paramref name="span"/> long to the
        /// <paramref name="side"/> and <paramref name="chord"/> deep. Without feathers it is the skin itself, cut to the
        /// species' shape, and the outer panel takes over exactly as deep as the inner one ends. On a feathered wing the
        /// panel is only the arm at the leading edge — the feathers (CreatureBuilder.Coat3d.cs) are measured on the panel's
        /// span and chord, not on the arm, so the arm may get slimmer.
        /// </summary>
        private void AddWingPanel(NetCreature c, Transform joint, bool outer, float side, float span, float thick, float chord, int pairs, Material mat)
        {
            string partName = outer ? "WingOuter" : "WingInner";
            float deep = outer ? chord * 0.82f : chord;
            if (_feathered)
            {
                deep *= CoatForms.ArmShare;
            }

            var at = new Vector3(side * span * 0.5f, 0f, _feathered ? CoatForms.ArmCentre * chord : 0f);
            var size = new Vector3(span, outer ? thick * 0.8f : thick, deep);
            var cut = OutlinesOf(c);
            if (cut == null)
            {
                AddPartTo(joint, partName, at, size, mat);
            }
            else if (_feathered)
            {
                var arm = outer ? PartTaper.Right(0.7f, 0.55f, 0f, 1f) : PartTaper.Right(0.9f, 0.82f, 0f, 1f);
                AddTaperedPart(joint, partName, at, size, side < 0f ? arm.Mirrored : arm, mat);
            }
            else
            {
                size.z = chord;
                AddPlatePart(joint, partName, at, size, PlateAxis.Y, cut.WingPanel(outer, pairs), mat, side < 0f, outer ? PartTaper.Right(0.6f, 1f) : PartTaper.None);
            }
        }

        /// <summary>One of the three panels of a ray's wing. Each narrows to the depth the next one starts with and sweeps a
        /// little back, so the three draw one straight edge to a pointed tip; <paramref name="length"/> is the disc's.</summary>
        private void AddRayPanel(Transform pivot, int panel, float side, float width, float thick, float length)
        {
            if (LookProbe.AnimalsOff)
            {
                float chord = length * (panel == 0 ? 0.95f : panel == 1 ? 0.72f : 0.42f);
                AddPartTo(pivot, "Panel", new Vector3(side * width * 0.5f, 0f, -length * 0.02f * panel), new Vector3(width, thick, chord), _bodyMat);
                return;
            }

            float lap = width * AnimalOutlines.RayLap(panel);
            var taper = AnimalOutlines.RayTaper(panel);
            AddTaperedPart(pivot, "Panel", new Vector3(side * (width - lap) * 0.5f, 0f, -length * AnimalOutlines.RaySweep(panel)),
                new Vector3(width + lap, thick * (1f - (0.2f * panel)), length * AnimalOutlines.RaySeam(panel)), side < 0f ? taper.Mirrored : taper, _bodyMat);
        }

        /// <summary>A ray's body: a disc with a broad snout, straight where the wings begin and narrow at the tail, its pale
        /// underside in the same mesh.</summary>
        private void AddRayDisc(Transform body, Vector3 at, Vector3 size, Material bellyMat)
        {
            var bellyAt = at + new Vector3(0f, -size.y * 0.45f, 0f);
            var bellySize = new Vector3(size.x * 0.95f, size.y * 0.3f, size.z * 0.92f);
            if (LookProbe.AnimalsOff)
            {
                AddPartTo(body, "Disc", at, size, _bodyMat);
                AddPartTo(body, "Belly", bellyAt, bellySize, bellyMat);
                return;
            }

            var disc = AddPlatePart(body, "Disc", at, size, PlateAxis.Y, AnimalOutlines.RayDisc, _bodyMat, false, AnimalOutlines.RayDiscTaper);
            BakeOnto(disc, new BakedPart(bellyAt, bellySize, bellyMat, Plate(PlateAxis.Y, AnimalOutlines.RayDisc)));
        }

        /// <summary>A ray's whip: five thin links that run out to a point, in the accent tone like the fins.</summary>
        private void AddRayTail(Transform body, Vector3 at, float unit)
        {
            var mat = _coat.Mat(CoatPart.Ornament);
            if (LookProbe.AnimalsOff)
            {
                AddTail(body, at, unit * 2.2f, unit * 0.14f, 5, mat);
                return;
            }

            AddTaperedTail(body, at + new Vector3(0f, 0f, unit * 0.08f), unit * 2.2f, new[] { unit * 0.2f, unit * 0.14f, unit * 0.1f, unit * 0.075f, unit * 0.055f, unit * 0.03f }, mat);
        }

        /// <summary>How thick a worm is at its joint <paramref name="joint"/>: as thick as its neck for the first third, then
        /// thinner and thinner to a blunt tip.</summary>
        private static float WormGirth(int joint, int links, float girth)
        {
            float along = Mathf.Clamp01(((joint / (float)links) - 0.3f) / 0.7f);
            return girth * Mathf.Lerp(1f, 0.26f, along * along * (1.6f - (0.6f * along)));
        }

        /// <summary>The worm's body: its links in one smooth line from the head to the tip. The old chain took a fixed step
        /// off every link and came out below nothing after the fifth: from there on a long worm grew thick again.</summary>
        private void AddWormBody(Transform body, Vector3 at, float length, float girth, int links, float unit)
        {
            var mat = _coat.Mat(CoatPart.Tail);
            if (LookProbe.AnimalsOff)
            {
                AddTail(body, at, length, girth, links, mat);
                return;
            }

            var thick = new float[links + 1];
            for (int i = 0; i <= links; i++)
            {
                thick[i] = WormGirth(i, links, girth);
            }

            AddTaperedTail(body, at, length, thick, mat);

            // The neck: the head turns on its own joint half a body's thickness ahead of the first link, and nothing filled
            // the space between them; a worm that slept with its head lowered lay there in two pieces. A hair thinner than
            // the link it comes out of (no two faces in one plane), and it ends inside the head.
            float back = at.z - (girth * 0.1f), front = _headPivot.localPosition.z + (unit * 0.16f);
            var ahead = PartTaper.Front(Mathf.Min(1f, unit * 0.56f / girth), Mathf.Min(1f, unit * 0.5f / girth));
            AddTaperedPart(body, "WormNeck", new Vector3(0f, at.y, (back + front) * 0.5f), new Vector3(girth * 0.97f, girth * 0.97f, front - back), ahead, mat);
        }

        /// <summary>A tail whose links run into one another: <paramref name="thick"/> is its thickness at every joint, root to
        /// tip, one more than it has links. A tail may get thicker on the way (a fox's, a tuft); the shared
        /// <see cref="AddTail"/> thins every link by the same step, which on a body of more than four links ends below
        /// nothing and grows again.</summary>
        private void AddTaperedTail(Transform parent, Vector3 basePos, float length, IReadOnlyList<float> thick, Material mat)
        {
            int links = thick.Count - 1;
            float linkLen = length / links;
            for (int i = 0; i < links; i++)
            {
                var seg = NewPivot(parent, "Tail" + i, i == 0 ? basePos : new Vector3(0f, 0f, -linkLen));
                float from = thick[i], to = thick[i + 1], wide = Mathf.Max(from, to);
                var taper = to < from ? PartTaper.Back(to / from, to / from) : PartTaper.Front(from / to, from / to);
                AddTaperedPart(seg, "TailSeg" + i, new Vector3(0f, 0f, -linkLen * 0.46f), new Vector3(wide, wide, linkLen * 1.08f), taper, mat);
                _tailChain.Add(seg);
                parent = seg;
            }
        }

        /// <summary>A part from a <see cref="BodyBox"/> of a layout, already in blocks.</summary>
        private GameObject AddBodyBox(Transform parent, string partName, BodyBox box, Material mat)
            => AddTaperedPart(parent, partName, Blocks(box.At), Blocks(box.Size), box.Taper, mat);

        private static Vector3 Blocks(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
