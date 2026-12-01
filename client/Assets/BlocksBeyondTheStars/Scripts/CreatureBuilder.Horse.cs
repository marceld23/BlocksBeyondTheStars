// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The school club's horses (#4123 the Fünfbeinpferd, #4124 the Glitzerpferd): a horse on the standard jointed rig, so
    /// <see cref="CreatureAnimator"/> walks, trots, gallops, breathes, grazes and flicks its ears like any quadruped. Long legs on
    /// dark hooves, a deep chest, a barrel and a rump (the box torso the back overlays fit on), a long neck carried fairly
    /// upright with a <b>mane</b> of hair blocks along its top and a forelock, a long head with a muzzle, nostrils and a hinged
    /// jaw, two upright ears, and a long hanging <b>hair tail</b>. Unlike Rudolpho it wears the server's colours and coat like
    /// the standard body (<see cref="NewCoat"/>); mane and tail are a darker shade of its body colour, the hooves the species'
    /// dark horn. With <c>Legs = 5</c> a fifth leg stands alone under the middle of the belly (<see cref="HorseLegLayout"/>
    /// says where each leg goes and how the gait reads it). Built on the standard plan's unit, the size the server measures
    /// the body by.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>Hip height in units: a horse stands taller than the reindeer's 1.3.</summary>
        private const float HorseLegUnits = 1.55f;

        /// <summary>How dark the mane and the tail are against the body colour.</summary>
        private const float HorseHairShade = 0.55f;

        /// <summary>The nostrils: a soft dark, never pure black.</summary>
        private static readonly Color HorseNostrilColor = new Color(0.1f, 0.08f, 0.08f);

        /// <summary>The materials of one horse build that are not coat parts.</summary>
        private sealed class HorseMats
        {
            public Material Hair, Hoof, Nose, Nostril;
        }

        /// <summary>Builds a horse: body, four or five legs, neck with mane, head, hair tail, the glow light and the sparks, then
        /// hands the rig to the animator as a standard body.</summary>
        private void BuildHorse(GameObject root, NetCreature c)
        {
            float u = 0.5f * Mathf.Clamp(c.Size, 0.4f, 3f); // the standard plan's unit — the server's footprint uses it too
            var mood = MoodOf(c, 0.25f, true, true);         // the hostile red, the sleep dim and the companions' cast
            Color baseColor = mood.Tint(Rgb(c.ColorRgb)) * mood.Dim;
            NewCoat(c, mood, 1.6f, 1.4f);
            _bodyMat = _coat.Mat(CoatPart.Torso);
            BeginCoat(c); // the felt and strands are the standard body's (a no-op here today); kept paired with FinishCoat
            var m = new HorseMats
            {
                Hair = Lit(baseColor * HorseHairShade, HideOr("shaggy")),
                Hoof = DarkHornMaterial(c),
                Nose = Lit(baseColor * 0.72f, HideOr("skin")),
                Nostril = Lit(HorseNostrilColor, null),
            };

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);
            float legLen = HorseLegUnits * u;
            float bodyY = legLen + 0.32f * u;
            AddHorseBody(body.transform, bodyY, u);
            var legs = HorseLegLayout.For(c.Legs);
            for (int i = 0; i < legs.Count; i++)
            {
                var slot = legs[i];
                var hip = new Vector3(slot.X * 0.25f * u, legLen, Mathf.Lerp(0.62f, -0.68f, slot.Z) * u);
                _legs.Add(AddHorseLeg(body.transform, slot, hip, legLen, 0.15f * u, m));
            }

            var face = AddHorseNeckAndHead(body.transform, bodyY, u, m);
            AddHorseFace(c, face, u, m);
            AddHorseTail(body.transform, new Vector3(0f, bodyY + 0.3f * u, -0.95f * u), u, m.Hair);
            AddBodyGlow(c, body.transform, bodyY, u);
            AddSparkles(c, body.transform, new Vector3(0f, bodyY + 0.25f * u, 0.05f * u), new Vector3(0.75f, 0.8f, 1.25f) * u, u);
            FinishCoat(root, c, body.transform, u);

            int idh = CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed);
            var anim = root.AddComponent<CreatureAnimator>();
            anim.Init(Describe(c, body.transform, u, legLen, idh));
        }

        /// <summary>The horse's body: a deep chest, a barrel and a rump (the box torso parts the back overlays lie on — the
        /// saddle on the barrel, the middle one) and a belly slab in the belly colour.</summary>
        private void AddHorseBody(Transform body, float bodyY, float u)
        {
            var torso = _coat.Mat(CoatPart.Torso);
            AddHorseTorsoBox(body, "Chest", new Vector3(0f, bodyY + 0.05f * u, 0.55f * u), new Vector3(0.78f, 0.9f, 0.72f) * u, torso);
            AddHorseTorsoBox(body, "Barrel", new Vector3(0f, bodyY + 0.01f * u, -0.02f * u), new Vector3(0.8f, 0.84f, 0.62f) * u, torso);
            AddHorseTorsoBox(body, "Rump", new Vector3(0f, bodyY + 0.04f * u, -0.6f * u), new Vector3(0.82f, 0.82f, 0.76f) * u, torso);
            AddPartTo(body, "Belly", new Vector3(0f, bodyY - 0.39f * u, -0.04f * u), new Vector3(0.66f, 0.14f, 1.5f) * u, _coat.Mat(CoatPart.Belly));
            AddCoatOverlays(body);
        }

        private void AddHorseTorsoBox(Transform body, string name, Vector3 pos, Vector3 size, Material mat)
        {
            AddPartTo(body, name, pos, size, mat);
            _torsoBoxes.Add((pos, size));
        }

        /// <summary>One long jointed leg — the hip → knee → foot pivots the gait and the foot planner drive: a muscled coat thigh,
        /// a slim cannon (the lower-limb coat, so a socks coat gives a horse its white socks), a fetlock and a dark hoof. Row,
        /// side, rows and the knee's fold come from the layout slot.</summary>
        private LegRig AddHorseLeg(Transform parent, HorseLegLayout.Slot slot, Vector3 hipPos, float legLen, float thick, HorseMats m)
        {
            float upper = legLen * UpperLegShare;
            float lower = legLen - upper;
            string name = slot.X == 0f ? "LegC" : slot.Side == 0 ? "LegL" : "LegR";
            var hip = NewPivot(parent, name + slot.Row, hipPos);
            AddPartTo(hip, "Thigh", new Vector3(0f, -upper * 0.45f, 0f), new Vector3(thick * 1.35f, upper * 1.1f, thick * 1.5f), _coat.Mat(CoatPart.Limb));
            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            var lowerMat = _coat.Mat(CoatPart.LowerLimb);
            AddPartTo(knee, "Cannon", new Vector3(0f, -lower * 0.5f, 0f), new Vector3(thick * 0.72f, lower, thick * 0.72f), lowerMat);
            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            AddPartTo(foot, "Fetlock", new Vector3(0f, thick * 0.3f, 0f), new Vector3(thick * 0.92f, thick * 0.4f, thick * 0.92f), lowerMat);
            AddPartTo(foot, "Hoof", new Vector3(0f, -thick * 0.2f, thick * 0.12f), new Vector3(thick * 1.1f, thick * 0.5f, thick * 1.25f), m.Hoof);
            return new LegRig
            {
                Hip = hip,
                Knee = knee,
                Foot = foot,
                Side = slot.Side,
                Row = slot.Row,
                Rows = slot.Rows,
                UpperLen = upper,
                LowerLen = lower,
                KneeSign = slot.KneeSign,
                HipRest = hip.localRotation,
                HipRestPos = hip.localPosition,
            };
        }

        /// <summary>The long neck on a fixed forward lean (the animator owns the neck joint's rotation), a mane of hair blocks
        /// along its top from the withers to the poll, and the head joint on top. Returns the head's face frame — the animator
        /// turns the head joint, the long face hangs under it pointing forward and down.</summary>
        private Transform AddHorseNeckAndHead(Transform body, float bodyY, float u, HorseMats m)
        {
            var neck = NewPivot(body, "Neck0", new Vector3(0f, bodyY + 0.3f * u, 0.78f * u));
            _neckChain.Add(neck);
            var lean = NewPivot(neck, "NeckLean", Vector3.zero);
            lean.localRotation = Quaternion.Euler(26f, 0f, 0f);
            AddPartTo(lean, "NeckSeg0", new Vector3(0f, 0.45f * u, 0.02f * u), new Vector3(0.32f, 1f, 0.44f) * u, _coat.Mat(CoatPart.Neck));

            const int ManeTufts = 6;
            for (int i = 0; i < ManeTufts; i++)
            {
                // The mane: a ridge of hair blocks standing a little proud of the neck's crest, each a touch off the last.
                float y = Mathf.Lerp(0.05f, 0.92f, i / (float)(ManeTufts - 1)) * u;
                float x = (i % 2 == 0 ? 0.02f : -0.02f) * u;
                float depth = (i % 2 == 0 ? 0.17f : 0.13f) * u;
                AddPartTo(lean, "Mane" + i, new Vector3(x, y, -0.2f * u - depth * 0.3f), new Vector3(0.11f * u, 0.19f * u, depth), m.Hair);
            }

            var head = NewPivot(lean, "Head", new Vector3(0f, 0.95f * u, 0.04f * u));
            _heads.Add(head);
            var face = NewPivot(head, "Face", Vector3.zero);
            face.localRotation = Quaternion.Euler(9f, 0f, 0f); // with the neck's lean the long face points about 35° down
            _headPivot = face;
            return face;
        }

        /// <summary>The long head: skull, muzzle with a darker nose pad and two nostrils, a hinged jaw, two eyes on the sides of
        /// the skull (none on an eyeless species) with lids, two upright ears on pivots the animator flicks, and a forelock
        /// between them.</summary>
        private void AddHorseFace(NetCreature c, Transform face, float u, HorseMats m)
        {
            var skin = _coat.Mat(CoatPart.Jaw);
            AddPartTo(face, "Skull", new Vector3(0f, 0.04f * u, 0.14f * u), new Vector3(0.36f, 0.36f, 0.46f) * u, _coat.Mat(CoatPart.Head));
            AddPartTo(face, "Muzzle", new Vector3(0f, -0.05f * u, 0.52f * u), new Vector3(0.28f, 0.27f, 0.42f) * u, _coat.Mat(CoatPart.Head));
            AddPartTo(face, "NosePad", new Vector3(0f, -0.06f * u, 0.75f * u), new Vector3(0.3f, 0.29f, 0.08f) * u, m.Nose);
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                AddPartTo(face, "Nostril" + side, new Vector3(sx * 0.08f * u, -0.02f * u, 0.795f * u), new Vector3(0.06f, 0.08f, 0.02f) * u, m.Nostril);
            }

            _jawPivot = AddPivotPart(face, "Jaw", new Vector3(0f, -0.16f * u, 0.24f * u), new Vector3(0f, -0.03f * u, 0.22f * u),
                new Vector3(0.24f, 0.09f, 0.46f) * u, skin);
            _jaws.Add(_jawPivot);

            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                if (c.Eyes > 0)
                {
                    var eye = new Vector3(sx * 0.185f * u, 0.09f * u, 0.2f * u);
                    AddEye(face, "Eye" + side, eye, 0.12f * u, new Vector3(sx * 0.8f, 0.05f, 0.6f).normalized, EyeFaceMaterial(c));
                    AddEyelid(eye, 0.12f * u, skin);
                }

                // Upright ears: tilted back against the face's downward angle, a little out to the side.
                var ear = AddPivotPart(face, side == 0 ? "EarL" : "EarR", new Vector3(sx * 0.11f * u, 0.2f * u, 0.01f * u),
                    new Vector3(0f, 0.11f * u, 0f), new Vector3(0.08f, 0.22f, 0.1f) * u, _coat.Mat(CoatPart.Wing));
                ear.localRotation = Quaternion.Euler(-28f, 0f, -sx * 12f);
                _ears.Add(ear);
            }

            // The forelock: hair lying on the skull between the ears and falling over the brow.
            AddPartTo(face, "Forelock0", new Vector3(0f, 0.245f * u, 0.12f * u), new Vector3(0.14f, 0.07f, 0.16f) * u, m.Hair);
            AddPartTo(face, "Forelock1", new Vector3(0f, 0.235f * u, 0.27f * u), new Vector3(0.12f, 0.05f, 0.15f) * u, m.Hair);
        }

        /// <summary>The long hair tail: from the top of the rump it falls down and back, a chain of hair links (registered as the
        /// rig's tail, so it swishes and curls while lying down) that widen a little toward the end like a horse's tail. The
        /// fixed downward tilt sits on a root pivot of its own, because the animator owns every link's rotation.</summary>
        private void AddHorseTail(Transform body, Vector3 basePos, float u, Material hair)
        {
            var tailRoot = NewPivot(body, "TailRoot", basePos);
            tailRoot.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            const int Links = 5;
            float linkLen = 0.26f * u;
            var parent = tailRoot;
            for (int i = 0; i < Links; i++)
            {
                float w = (0.15f + 0.03f * i) * u;
                var seg = NewPivot(parent, "Tail" + i, i == 0 ? Vector3.zero : new Vector3(0f, 0f, -linkLen));
                AddPartTo(seg, "TailHair" + i, new Vector3(0f, 0f, -linkLen * 0.5f), new Vector3(w, w * 0.7f, linkLen * 1.06f), hair);
                _tailChain.Add(seg);
                parent = seg;
            }
        }
    }
}
