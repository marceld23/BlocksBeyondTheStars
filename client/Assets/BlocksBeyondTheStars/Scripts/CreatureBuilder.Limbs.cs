// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Legs, feet, tail and everything on the back of a rolled standard animal. A leg has a thick thigh whose top sinks into the
    /// flank, a slim shin and a foot that goes with the animal (<see cref="CreatureFootKind"/>); the joints lie inside the
    /// overlap, so a bent knee shows no gap. A tail runs out to a blunt tip.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>The legs, row 0 in front, on the same rig as every body plan's (<see cref="AddLeg"/>).</summary>
        private void AddBuiltLegs(Built b)
        {
            var shape = b.Shape;
            int rows = b.Traits.Legs / 2;
            var foot = CreatureStance.FootFor(b.Traits, b.Plan.Build);
            for (int row = 0; row < rows; row++)
            {
                bool hind = row == rows - 1; // the only pair counts as the hind pair: it carries everything
                float thigh = shape.LegThick * (hind ? shape.ThighBack : shape.ThighFront), z = b.Plan.HipZ(row, rows);
                float x = b.Plan.HipX(z, thigh);
                for (int side = 0; side < 2; side++)
                {
                    var hip = new Vector3(side == 0 ? -x : x, b.Plan.LegLength, z) * b.Unit;
                    _legs.Add(AddBuiltLeg(b, row, side, rows, hip, thigh * b.Unit, foot));
                }
            }
        }

        private LegRig AddBuiltLeg(Built b, int row, int side, int rows, Vector3 hipPos, float thigh, CreatureFootKind footKind)
        {
            float length = b.Plan.LegLength * b.Unit, thick = b.Shape.LegThick * b.Unit;
            float upper = length * UpperLegShare, lower = length - upper;
            bool hind = row == rows - 1;
            float depth = thigh * CreatureBodyLayout.ThighDepth(hind), into = Mathf.Min(thigh * 0.7f, length * 0.2f), lap = Mathf.Min(thick * 0.35f, lower * 0.2f);

            var hip = NewPivot(b.Body, (side == 0 ? "LegL" : "LegR") + row, hipPos);
            AddTaperedPart(hip, "Thigh", new Vector3(0f, (into - upper - lap) * 0.5f, 0f), new Vector3(thigh, upper + into + lap, depth),
                PartTaper.Bottom(Mathf.Min(1f, thick * 1.08f / thigh), Mathf.Min(1f, thick * 1.12f / depth), hind ? -0.25f : 0f).With(PartSoft.Crown(0.45f, 0.5f)), _coat.Mat(CoatPart.Limb));

            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            float sunk = thick * 0.12f; // the shin ends inside the foot
            AddTaperedPart(knee, "Shin", new Vector3(0f, (lap - lower + sunk) * 0.5f, 0f), new Vector3(thick * 0.98f, lower + lap - sunk, thick * 0.98f),
                PartTaper.Bottom(0.8f, 0.8f), _coat.Mat(CoatPart.LowerLimb));

            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            bool shortFoot = b.Plan.Build == CreatureBuild.Hopper && !hind; // a hare's long feet are the hind ones
            AddBuiltFoot(b, foot, footKind, thick, thick * (shortFoot ? 1.6f : b.Shape.FootLength));
            return LegRigOf(hip, knee, foot, row, side, rows, upper, lower);
        }

        /// <summary>A foot, standing on the ground at its joint (the old soles hung below it and were buried in the floor).
        /// Toes, the second hoof and a bird's side toes are in the foot's own mesh.</summary>
        private void AddBuiltFoot(Built b, Transform foot, CreatureFootKind kind, float thick, float length)
        {
            float ground = -thick * 0.04f; // a hair into the floor, never a gap
            switch (kind)
            {
                case CreatureFootKind.Hoof:
                    AddTaperedPart(foot, "Hoof", new Vector3(0f, ground + (thick * 0.34f), thick * 0.14f), new Vector3(thick * 1.34f, thick * 0.68f, thick * 1.56f),
                        PartTaper.Top(0.76f, 0.7f, -0.5f), DarkHornMaterial(b.C));
                    break;
                case CreatureFootKind.SplitHoof:
                    AddSplitHoof(foot, thick, ground, DarkHornMaterial(b.C));
                    break;
                case CreatureFootKind.Bird:
                    AddBirdFoot(foot, thick, length, ground, HornMaterial(b.C));
                    break;
                case CreatureFootKind.Web:
                    AddTaperedPart(foot, "Web", new Vector3(0f, ground + (thick * 0.15f), length * 0.32f), new Vector3(thick * 2.1f, thick * 0.3f, length),
                        PartTaper.Back(0.4f, 1f), HornMaterial(b.C));
                    break;
                default:
                    AddPaw(b, foot, thick, length, ground);
                    break;
            }
        }

        private void AddPaw(Built b, Transform foot, float thick, float length, float ground)
        {
            float high = thick * 0.56f, z = (length * 0.5f) - (thick * 0.72f), front = z + (length * 0.5f);
            var sole = AddTaperedPart(foot, "Sole", new Vector3(0f, ground + (high * 0.5f), z), new Vector3(thick * 1.42f, high, length),
                PartTaper.Front(1f, 0.72f, -1f), _coat.Mat(CoatPart.LowerLimb));
            if (!GameLook.Toes)
            {
                return;
            }

            var toes = new BakedPart[3];
            var size = new Vector3(thick * 0.4f, thick * 0.3f, thick * 0.5f);
            var mat = DarkHornMaterial(b.C);
            for (int k = 0; k < toes.Length; k++)
            {
                toes[k] = new BakedPart(new Vector3((k - 1) * thick * 0.47f, ground + (size.y * 0.5f), front + (thick * 0.02f)), size, mat, new PartForm(PartTaper.Front(0.8f, 0.75f, -1f)));
            }

            BakeOnto(sole, toes);
        }

        private void AddSplitHoof(Transform foot, float thick, float ground, Material mat)
        {
            var size = new Vector3(thick * 0.62f, thick * 0.66f, thick * 1.5f);
            var at = new Vector3(thick * 0.35f, ground + (size.y * 0.5f), thick * 0.14f);
            var taper = PartTaper.Top(0.86f, 0.72f, -0.5f, -0.5f); // the gap between the two halves opens downwards
            var left = AddTaperedPart(foot, "Hoof", new Vector3(-at.x, at.y, at.z), size, taper.Mirrored, mat);
            BakeOnto(left, new BakedPart(at, size, mat, new PartForm(taper)));
        }

        private void AddBirdFoot(Transform foot, float thick, float length, float ground, Material mat)
        {
            var size = new Vector3(thick * 0.42f, thick * 0.4f, length);
            var taper = PartTaper.Front(0.6f, 0.5f, -1f);
            float y = ground + (size.y * 0.5f), heel = thick * 0.3f;
            var middle = AddTaperedPart(foot, "BirdToe", new Vector3(0f, y, (length * 0.5f) - heel), size, taper, mat);
            var toes = new BakedPart[3];
            for (int k = 0; k < 2; k++)
            {
                var turn = Quaternion.Euler(0f, k == 0 ? -34f : 34f, 0f);
                toes[k] = new BakedPart(new Vector3(0f, y, -heel * 0.5f) + (turn * new Vector3(0f, 0f, length * 0.42f)), new Vector3(size.x, size.y, length * 0.84f), mat, new PartForm(taper), turn);
            }

            toes[2] = new BakedPart(new Vector3(0f, y, -heel - (length * 0.16f)), new Vector3(size.x, size.y, length * 0.44f), mat, new PartForm(PartTaper.Back(0.6f, 0.5f, -1f)));
            BakeOnto(middle, toes);
        }

        /// <summary>The way of one tail link from the rump (<see cref="BuildShape.TailSlope"/>).</summary>
        private static Vector3 TailWay(in BuildShape shape, int link)
        {
            float slope = shape.TailSlope(link) * Mathf.Deg2Rad;
            return new Vector3(0f, Mathf.Sin(slope), -Mathf.Cos(slope));
        }

        /// <summary>The tail. Its slope is in where the joints sit and how the links lie on them, never in the joints'
        /// rotation: the animator sets that anew every frame. Every link lies on a pivot turned its way, so that what grows on
        /// from the last one — the fan of feathers takes that pivot and goes straight back (<c>AddTailFan</c>) — starts at the
        /// tail's end and follows it.</summary>
        private void AddBuiltTail(Built b)
        {
            if (!b.Traits.Tail)
            {
                return;
            }

            var shape = b.Shape;
            var mat = _coat.Mat(CoatPart.Tail);
            float link = shape.TailLength * b.Unit / shape.TailLinks, thick = shape.TailThick * b.Unit;
            float tip = b.Plan.Build is CreatureBuild.Hopper ? 0.86f : 0.42f; // a hare's is a ball
            var parent = b.Body;
            var at = new Vector3(0f, b.Plan.TailY, b.Plan.TailZ) * b.Unit;
            for (int i = 0; i < shape.TailLinks; i++)
            {
                var way = TailWay(shape, i);
                float root = thick * Mathf.Lerp(1f, tip, i / (float)shape.TailLinks), end = thick * Mathf.Lerp(1f, tip, (i + 1f) / shape.TailLinks);
                var joint = NewPivot(parent, "Tail" + i, at);
                var lie = NewPivot(joint, "TailLie" + i, Vector3.zero);
                lie.localRotation = Quaternion.LookRotation(-way, Vector3.up);
                var part = AddTaperedPart(lie, "TailSeg" + i, new Vector3(0f, 0f, link * -0.47f), new Vector3(root, root, link * 1.12f), PartTaper.Back(end / root, end / root), mat);
                _tailChain.Add(joint);
                parent = joint;
                at = way * link;
                if (i == shape.TailLinks - 1)
                {
                    EndTail(b, part, link, end, mat);
                }
            }
        }

        /// <summary>What the last link ends in, in its own mesh and the tail's own hide: a cow's tassel, or the fan of a bird whose
        /// feathers are not drawn. Its stump is short because the fan is the tail one sees, so small devices get the fan as
        /// one plate.</summary>
        private void EndTail(Built b, GameObject part, float link, float end, Material mat)
        {
            if (b.Traits.IsBird)
            {
                if (!_feathered)
                {
                    float length = 0.88f * b.Unit; // as long as the middle feather
                    BakeOnto(part, new BakedPart(new Vector3(0f, end * 0.2f, (link * -0.84f) - (length * 0.5f)), new Vector3(0.74f * b.Unit, length, 0.07f * b.Unit), mat,
                        Plate(PlateAxis.Z, PartOutline.Fan), Quaternion.Euler(-90f, 0f, 0f)));
                }
            }
            else if (b.Plan.Build == CreatureBuild.Grazer && !b.Traits.Fins)
            {
                BakeOnto(part, new BakedPart(new Vector3(0f, 0f, -link), new Vector3(end * 2.1f, end * 2.1f, link * 0.8f), mat, new PartForm(PartTaper.Back(0.5f, 0.5f))));
            }
        }

        /// <summary>What grows from the back and the flanks: wings, fins and the crest.</summary>
        private void AddBuiltBack(Built b)
        {
            var plan = b.Plan;
            float u = b.Unit, length = plan.Front - plan.Rear;
            if (b.C.HasWings)
            {
                int pairs = b.Traits.WingPairs;
                float z = plan.Rear + (length * (pairs == 1 ? 0.60f : 0.52f)), span = pairs == 1 ? 0f : length * 0.36f;
                float narrow = float.MaxValue, low = float.MaxValue;
                for (int row = 0; row < pairs; row++)
                {
                    // The shoulders of all pairs lie inside the flank, also where the body is slimmest.
                    plan.Across(z + (pairs == 1 ? 0f : Mathf.Lerp(span, -span, row / (float)(pairs - 1))), out float half, out float bottom, out float top);
                    narrow = Mathf.Min(narrow, half);
                    low = Mathf.Min(low, Mathf.Lerp(bottom, top, 0.8f));
                }

                AddWings(b.C, b.Body, u * 0.9f * (_feathered ? 1.45f : 1f), u * 1.2f * (_feathered ? 0.92f : 1f), u * 0.08f,
                    new Vector3(narrow - 0.05f, low, z) * u, _coat.Mat(CoatPart.Wing), pairs, span * u);
            }

            if (b.C.HasFins)
            {
                AddBuiltFins(b, _coat.Mat(CoatPart.Ornament));
            }

            if (b.C.HasCrest && !_feathered)
            {
                AddBuiltCrest(b);
            }
        }

        /// <summary>The side fins (one to three pairs along the flank), the tail fin on the tail's end, and the back fin where
        /// no crest stands.</summary>
        private void AddBuiltFins(Built b, Material mat)
        {
            var plan = b.Plan;
            float u = b.Unit, finLen = u * 0.75f, length = plan.Front - plan.Rear;
            int pairs = Mathf.Clamp(b.C.FinPairs, 1, 3);
            for (int row = 0; row < pairs; row++)
            {
                float z = plan.Front - (length * (pairs == 1 ? 0.24f : Mathf.Lerp(0.16f, 0.82f, row / (float)(pairs - 1)))), rowLen = finLen * (1f - (0.12f * row));
                plan.Across(z, out float half, out float bottom, out float top);
                for (int side = 0; side < 2; side++)
                {
                    float sx = side == 0 ? -1f : 1f;
                    var pec = NewPivot(b.Body, (side == 0 ? "FinL" : "FinR") + (row == 0 ? string.Empty : row.ToString()), new Vector3(sx * (half - 0.03f), Mathf.Lerp(bottom, top, 0.42f), z) * u);
                    AddSideFinBlade(b.C, pec, sx, new Vector3(sx * rowLen * 0.5f, 0f, -rowLen * 0.15f), new Vector3(rowLen, u * 0.07f, rowLen * 0.8f), mat);
                    _fins.Add(new FinRig { Pivot = pec, Kind = FinKind.Pectoral, Side = side, Row = row, Rows = pairs });
                }
            }

            int links = _tailChain.Count;
            var end = links > 0 ? TailWay(b.Shape, links - 1) * (b.Shape.TailLength * 0.94f / links) : new Vector3(0f, plan.TailY, plan.Rear + 0.04f);
            var caudal = NewPivot(links > 0 ? _tailChain[links - 1] : b.Body, "FinTail", end * u);
            _fins.Add(new FinRig { Pivot = caudal, Kind = AddCaudalBlade(b.C, caudal, u, finLen, mat) });
            if (b.C.HasCrest)
            {
                return;
            }

            AddBuiltBackFin(b, "FinDorsal", plan.Rear + (length * 0.55f), 1f, finLen, mat);
            if (pairs >= 3)
            {
                AddBuiltBackFin(b, "FinDorsal2", plan.Rear + (length * 0.16f), 0.68f, finLen, mat); // a second, smaller one toward the tail
            }
        }

        private void AddBuiltBackFin(Built b, string partName, float z, float share, float finLen, Material mat)
        {
            b.Plan.Across(z, out _, out _, out float top);
            var pivot = NewPivot(b.Body, partName, new Vector3(0f, top - 0.05f, z) * b.Unit);
            float high = finLen * 0.8f * share;
            AddBackFinBlade(b.C, pivot, new Vector3(0f, high * 0.5f, -finLen * 0.1f * share), new Vector3(b.Unit * 0.07f, high, finLen * share), mat);
            _fins.Add(new FinRig { Pivot = pivot, Kind = FinKind.Dorsal });
        }

        /// <summary>The crest: plates along the spine, highest over the shoulders, all in ONE renderer (the old row cost up to
        /// eight). They stand on the back's real line.</summary>
        private void AddBuiltCrest(Built b)
        {
            var plan = b.Plan;
            var mat = _coat.Pattern == CoatPattern.CrestBand || _coat.Glow == GlowPattern.Tips
                ? _coat.Mat(CoatPart.Ornament)
                : Lit(b.C.Glows ? b.BaseColor * 1.4f : b.BaseColor * 0.7f, null);
            var form = Plate(PlateAxis.X, OutlinesOf(b.C)?.CrestPlate ?? PartOutline.Spike);
            int plates = Mathf.Max(3, b.Traits.Segments * 2);
            // The first and the last plate end with the back, none stands out over the rump.
            float length = plan.Front - plan.Rear, deep = Mathf.Min(0.44f, length * 1.15f / (plates + 0.15f)), step = (length - deep) / (plates - 1);
            GameObject first = null;
            var more = new BakedPart[plates - 1];
            for (int i = 0; i < plates; i++)
            {
                float t = i / (float)(plates - 1), z = plan.Rear + (deep * 0.5f) + (step * i);
                float high = Mathf.Max(0.2f, 0.42f - (0.3f * Mathf.Abs(t - 0.68f)));
                plan.Across(z, out _, out _, out float top);
                plan.Across(z - (deep * 0.5f), out _, out _, out float behind);
                plan.Across(z + (deep * 0.5f), out _, out _, out float before);
                float foot = Mathf.Min(top, Mathf.Min(behind, before)) - 0.06f; // both corners in the back, also where it slopes
                high += top - 0.06f - foot;
                var at = new Vector3(0f, foot + (high * 0.5f), z) * b.Unit;
                var size = new Vector3(0.10f, high, deep) * b.Unit;
                if (i == 0)
                {
                    first = AddFormTo(b.Body, "Crest0", at, size, mat, PrimitiveType.Cube, form);
                }
                else
                {
                    more[i - 1] = new BakedPart(at, size, mat, form);
                }
            }

            BakeOnto(first, more);
        }

        /// <summary>What hangs under and floats over the body — tentacles and the gas sac — and its lights.</summary>
        private void AddBuiltExtras(Built b)
        {
            var c = b.C;
            var plan = b.Plan;
            float u = b.Unit, mid = (plan.Front + plan.Rear) * 0.5f;
            int tentacles = Mathf.Clamp(c.Tentacles, 0, 8);
            for (int tn = 0; tn < tentacles; tn++)
            {
                float z = Mathf.Max(plan.Rear + 0.12f, plan.Front - 0.3f - (0.45f * (tn % 2))); // two staggered rows up front
                plan.Across(z, out float half, out float bottom, out _);
                float x = tentacles == 1 ? 0f : Mathf.Lerp(-half * 0.8f, half * 0.8f, tn / (float)(tentacles - 1));

                // The three links are 2.25 of the first one long; on legs they must not reach the ground.
                float link = c.Legs > 0 ? Mathf.Min(0.32f, (bottom + 0.03f) / 2.25f) : 0.44f;
                _tentacleChains.Add(AddChain(b.Body, $"Tent{tn}_", new Vector3(x, bottom + 0.05f, z) * u, u * 0.06f, 3, u * 0.16f, u * link, 0.25f, _coat.Mat(CoatPart.Ornament)));
            }

            plan.Across(mid, out float halfWidth, out float under, out float back);
            if (c.HasGasSac)
            {
                // Under the name's line even on a long-legged animal.
                float size = Mathf.Clamp(halfWidth * 2.1f, 0.6f, Mathf.Max(0.6f, Mathf.Min(1.5f, 2.95f - back)));
                AddPartTo(b.Body, "GasSac", new Vector3(0f, back + 0.04f + (size * 0.5f), mid - 0.1f) * u, Vector3.one * (size * u),
                    Jelly(Color.Lerp(b.BaseColor, Color.white, 0.55f)), PrimitiveType.Sphere);
            }

            float centre = (under + back) * 0.5f;
            AddBodyGlow(c, b.Body, centre * u, u);
            AddSparkles(c, b.Body, new Vector3(0f, centre + 0.1f, mid) * u, new Vector3(halfWidth + 0.3f, 0.8f, ((plan.Front - plan.Rear) * 0.5f) + 0.5f) * u, u);
        }

        /// <summary>The identity the gait needs of a finished leg: side, row, the two lengths and which way the knee
        /// folds.</summary>
        private static LegRig LegRigOf(Transform hip, Transform knee, Transform foot, int row, int side, int rows, float upper, float lower)
            => new LegRig
            {
                Hip = hip,
                Knee = knee,
                Foot = foot,
                Side = side,
                Row = row,
                Rows = rows,
                UpperLen = upper,
                LowerLen = lower,
                // Positive folds the shin BACKWARDS (a +X rotation swings a downward-hanging segment toward
                // -Z). Fore-limbs fold back like our elbow, hind-limbs forward like a stifle — a quadruped
                // whose knees all bend the same way reads as a table, not an animal. Many-legged bodies fold
                // uniformly back and stand splayed instead.
                KneeSign = rows >= 3 ? 1 : row == 0 && rows >= 2 ? 1 : -1,
                HipRest = hip.localRotation,
                HipRestPos = hip.localPosition,
            };
    }
}
