// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a rifle is held with two hands (#4920), in both views. A rifle is a gun whose item data names the stance
    /// <see cref="Shared.Definitions.HeldStanceKeys.Rifle"/>; its grip is in the right hand like every gun's, and the left hand
    /// holds the fore-end. Where that is follows from the model's parts, so it also works for a model a player painted:
    /// <list type="bullet">
    /// <item><see cref="ForeEnd"/> — under the parts a fixed way in front of the palm;</item>
    /// <item><see cref="Magazine"/> — where the left hand goes while the gun is reloaded: the lowest part in front of the grip.</item>
    /// </list>
    /// <para>First person: <see cref="ViewHand"/> places the left hand in the gun's own frame, so it follows every bob, kick and
    /// switch by itself. Third person: <see cref="Figure"/> says where the gun is in front of the body — carried low across it,
    /// or at the shoulder — and <see cref="RightArm"/> and <see cref="LeftArm"/> bend the arms to it
    /// (<see cref="ClimbFigurePose.Reach"/>).</para>
    /// <para>Frames: a held model's +Z is its barrel, +Y up, the palm at the origin; the figure's +Z is its front. Angles as Unity
    /// has them (roll, then pitch, then yaw; a positive pitch points down). Unity-free, so the suite can measure it.</para>
    /// </summary>
    public static class RiflePose
    {
        /// <summary>How far in front of the palm the left hand holds in first person: clear of every magazine.</summary>
        public const float ViewHold = 0.28f;

        /// <summary>… and on the figure, whose left arm has to reach across the body.</summary>
        public const float FigureHold = 0.27f;

        /// <summary>A rifle sits calmer than a pistol: this share of the pistol's kick.</summary>
        public const float KickShare = 0.75f;

        /// <summary>Seconds the left hand takes to let go or to come back.</summary>
        public const float LetGoSeconds = 0.15f;

        /// <summary>Seconds the figure keeps the rifle at the shoulder after a shot.</summary>
        public const float AimSeconds = 3f;

        /// <summary>The figure's kick: how long it takes, and how far the muzzle climbs (degrees).</summary>
        public const float FigureKickSeconds = 0.18f, FigureKickLift = 8f;

        /// <summary>How far the left hand pulls the magazine down while reloading.</summary>
        public const float ReloadPull = 0.05f;

        private const float LowestHold = -0.10f, HighestHold = 0.02f, DefaultHold = -0.05f;
        private const float MagazineFront = 0.10f;     // a part in front of this is no grip (HeldHands.PistolGripReach)
        private const float HighestLook = 45f;         // degrees up or down the rifle follows the look

        /// <summary>The place under the fore-end at <paramref name="z"/>: the underside of the parts there. Without one (a short
        /// model a player painted) the hand stays just under the barrel's line.</summary>
        public static Vector3 ForeEnd(IReadOnlyList<HeldItemShapes.Part>? parts, float z)
        {
            float low = float.MaxValue;
            if (parts != null)
            {
                foreach (var p in parts)
                {
                    if (Math.Abs(p.Position.Z - z) <= p.Size.Z * 0.5f && Math.Abs(p.Position.X) <= p.Size.X * 0.5f)
                    {
                        low = Math.Min(low, p.Position.Y - (p.Size.Y * 0.5f));
                    }
                }
            }

            return new Vector3(0f, low == float.MaxValue ? DefaultHold : Math.Clamp(low, LowestHold, HighestHold), z);
        }

        /// <summary>The underside of the magazine: the lowest part in front of the grip and behind the left hand's place.</summary>
        public static Vector3 Magazine(IReadOnlyList<HeldItemShapes.Part>? parts)
        {
            var at = new Vector3(0f, -0.09f, 0.13f);
            bool found = false;
            if (parts != null)
            {
                foreach (var p in parts)
                {
                    float bottom = p.Position.Y - (p.Size.Y * 0.5f);
                    if (p.Position.Z > MagazineFront && p.Position.Z < ViewHold && (!found || bottom < at.Y))
                    {
                        at = new Vector3(0f, Math.Max(-0.20f, bottom), p.Position.Z);
                        found = true;
                    }
                }
            }

            return at;
        }

        /// <summary>The middle of the stock's end, the part that stands furthest back.</summary>
        public static Vector3 Butt(IReadOnlyList<HeldItemShapes.Part>? parts)
        {
            var butt = new Vector3(0f, 0f, -0.1f);
            if (parts != null)
            {
                foreach (var p in parts)
                {
                    float back = p.Position.Z - (p.Size.Z * 0.5f);
                    if (back < butt.Z)
                    {
                        butt = new Vector3(0f, p.Position.Y, back);
                    }
                }
            }

            return butt;
        }

        // --- First person. ---

        /// <summary>The left hand's own angles in the view: the knuckles tipped up, so the forearm runs down out of the view, and
        /// turned in toward the gun.</summary>
        public static readonly Vector3 ViewHandEuler = new Vector3(-52f, 30f, 0f);

        /// <summary>How far under the fore-end the middle of the fist is: the gun lies in it.</summary>
        public const float ViewFistUnder = 0.025f;

        /// <summary>Where the hand goes when it lets go, in the gun's frame: down and back, out of the view.</summary>
        public static readonly Vector3 ViewHandAway = new Vector3(-0.16f, -0.50f, -0.10f);

        /// <summary>The left hand under the gun in first person, in the held model's frame: where its holder goes and how it is
        /// turned. <paramref name="viewTurn"/> is the gun's rest turn in the view (degrees), <paramref name="reload"/> 0..1 how far
        /// the hand is at the magazine, <paramref name="pull"/> 0..1 how far that is pulled, and <paramref name="away"/> 0..1 how
        /// far the hand has let go.</summary>
        public static (Vector3 Position, Quaternion Turn) ViewHand(Vector3 foreEnd, Vector3 magazine, Vector3 viewTurn, float reload,
            float pull, float away)
        {
            var fist = Vector3.Lerp(foreEnd, magazine, Ease(reload)) + new Vector3(0f, -ViewFistUnder - (ReloadPull * pull), 0f);
            fist += ViewHandAway * Ease(away);
            var turn = Quaternion.Normalize(Quaternion.Inverse(Euler(viewTurn)) * Euler(ViewHandEuler));
            return (fist - Vector3.Transform(ClimbHandPose.FistAt, turn), turn);
        }

        // --- Third person. ---

        /// <summary>Where the gun is in front of the figure: its palm point and its turn, in the upper body's frame.</summary>
        public readonly struct Hold
        {
            public Hold(Vector3 palm, Quaternion turn)
            {
                Palm = palm;
                Turn = turn;
            }

            public Vector3 Palm { get; }

            public Quaternion Turn { get; }

            /// <summary>A point of the held model in the upper body's frame.</summary>
            public Vector3 At(Vector3 model) => Palm + Vector3.Transform(model, Turn);
        }

        /// <summary>Carried: the gun low across the body, the muzzle down to the left.</summary>
        public static Hold Carried => new Hold(new Vector3(0.15f, 1.14f, 0.38f), Euler(new Vector3(10f, -45f, 0f)));

        /// <summary>At the shoulder: the stock's end (<paramref name="butt"/>, <see cref="Butt"/>) in front of it and the barrel along
        /// the look (<paramref name="look"/> degrees, positive = down). Looking down the stock comes forward, or it would go into the
        /// chest; looking up it sinks.</summary>
        public static Hold Aimed(Vector3 butt, float look)
        {
            look = Math.Clamp(look, -HighestLook, HighestLook);
            float down = Math.Max(0f, look) / HighestLook, up = Math.Min(1f, Math.Max(0f, -look) / 30f);
            var shoulder = new Vector3(0.07f, 1.45f - (0.12f * up), 0.235f + (0.075f * down) + (0.03f * up));
            var turn = Euler(new Vector3(look, 0f, 0f));
            return new Hold(shoulder - Vector3.Transform(butt, turn), turn);
        }

        /// <summary>The gun in front of the figure: <paramref name="aim"/> 0 carried … 1 at the shoulder, <paramref name="kick"/>
        /// 0..1 the shot's kick.</summary>
        public static Hold Figure(Vector3 butt, float aim, float look, float kick)
        {
            Hold low = Carried, high = Aimed(butt, look);
            float k = Ease(aim);
            var turn = Quaternion.Slerp(low.Turn, high.Turn, k) * Euler(new Vector3(-FigureKickLift * kick, 0f, 0f));
            var palm = Vector3.Lerp(low.Palm, high.Palm, k) - (Vector3.Transform(Vector3.UnitZ, turn) * (0.02f * kick));
            palm.Z += 0.09f * (float)Math.Sin(k * Math.PI); // on its way up the stock swings round in front of the chest
            return new Hold(palm, Quaternion.Normalize(turn));
        }

        /// <summary>A held model's origin in the forearm's frame of the figure, from the middle of the hand: the hand pivot at −0.44,
        /// the model at (0, −0.1, 0.06) under it (<c>PlayerAvatar.BuildHeld</c>).</summary>
        public static readonly Vector3 PalmInHand = new Vector3(0f, -0.04f, 0.06f);

        /// <summary>How far under the fore-end the middle of the figure's left hand is.</summary>
        public const float FigureFistUnder = 0.05f;

        /// <summary>The right arm with the gun's grip in its hand. The palm sits beside the middle of the hand, and where depends on
        /// the forearm's turn: a few rounds settle it.</summary>
        public static ClimbFigurePose.Arm RightArm(Hold hold)
        {
            var shoulder = new Vector3(AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
            var hand = hold.Palm;
            var arm = ClimbFigurePose.Reach(hand - shoulder, RightElbow);
            for (int i = 0; i < 4; i++)
            {
                hand = hold.Palm - Vector3.Transform(PalmInHand, Forearm(arm));
                arm = ClimbFigurePose.Reach(hand - shoulder, RightElbow);
            }

            return arm;
        }

        /// <summary>The left arm with its hand under the fore-end (<paramref name="foreEnd"/>, in the model's frame).</summary>
        public static ClimbFigurePose.Arm LeftArm(Hold hold, Vector3 foreEnd)
        {
            var shoulder = new Vector3(-AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
            return ClimbFigurePose.Reach(hold.At(foreEnd - new Vector3(0f, FigureFistUnder, 0f)) - shoulder, LeftElbow);
        }

        /// <summary>The forearm's turn in the upper body's frame.</summary>
        public static Quaternion Forearm(ClimbFigurePose.Arm arm) => arm.Shoulder * Euler(new Vector3(arm.Elbow, 0f, 0f));

        // Where the elbows point: down and out.
        private static readonly Vector3 RightElbow = new Vector3(1f, -0.9f, 0f);
        private static readonly Vector3 LeftElbow = new Vector3(-1f, -0.9f, 0.2f);

        /// <summary>Unity's <c>Quaternion.Euler</c>.</summary>
        public static Quaternion Euler(Vector3 degrees)
        {
            const float rad = (float)(Math.PI / 180.0);
            return Quaternion.CreateFromYawPitchRoll(degrees.Y * rad, degrees.X * rad, degrees.Z * rad);
        }

        private static float Ease(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - (2f * x));
        }
    }
}
