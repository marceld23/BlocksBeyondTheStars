// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What one frame of a <see cref="DrawTrigger"/> asks the client to do.</summary>
    public readonly struct DrawStep
    {
        public DrawStep(bool started, bool full, bool released, bool cancelled, float charge)
        {
            Started = started;
            Full = full;
            Released = released;
            Cancelled = cancelled;
            Charge = charge;
        }

        /// <summary>The draw began this frame.</summary>
        public bool Started { get; }

        /// <summary>The draw became full this frame (once per draw).</summary>
        public bool Full { get; }

        /// <summary>The control was let go this frame: shoot now, with <see cref="Charge"/>.</summary>
        public bool Released { get; }

        /// <summary>The draw ended without a shot this frame (the item left the hand, a menu, a seat …).</summary>
        public bool Cancelled { get; }

        /// <summary>The draw, 0..1 — on <see cref="Released"/> the draw the shot goes out with.</summary>
        public float Charge { get; }
    }

    /// <summary>
    /// The fire control of a draw weapon (#4183, the energy bow), Unity-free: the control is held to draw and the weapon
    /// shoots when it is let go. The Unity side feeds it the control's state once a frame and does what the returned
    /// <see cref="DrawStep"/> says.
    /// <para><b>Nothing fires on the press.</b> The press starts the draw; the draw fills over the weapon's
    /// <see cref="ToolProperties.DrawSeconds"/> and then stays full for as long as the control is held. The release is
    /// the shot, with the draw reached by then — a quick tap is a weak shot.</para>
    /// <para><b>It needs its own press.</b> A control that was already down when the bow came into the hand (the drill's
    /// hold, then a scroll to the bow) starts nothing until it is released and pressed again.</para>
    /// <para><b>A press that cannot draw yet waits.</b> Pressed while the weapon is not ready (<c>ready</c>: the suit
    /// can pay for an arrow), the draw starts on the frame it becomes ready — the player does not have to press again;
    /// letting go before that shoots nothing. The time between two arrows is not part of it: the next draw may begin
    /// the moment an arrow has left, and the caller holds back an arrow let go too soon.</para>
    /// <para><b>It ends without a shot</b> when the hand can no longer shoot (<c>inHand</c>: the item changed, a menu, a
    /// seat, a carried block …) and when the on-foot input did not run (<see cref="Cancel"/>). A control still down
    /// after that starts nothing until it was released.</para>
    /// </summary>
    public sealed class DrawTrigger
    {
        /// <summary>Where the control is in a press.</summary>
        public enum Phase
        {
            /// <summary>Not pressed (or pressed without a draw weapon in the hand).</summary>
            Idle,

            /// <summary>Pressed, but the weapon is not ready yet: the draw starts as soon as it is.</summary>
            Waiting,

            /// <summary>The weapon is being drawn (or held at full draw).</summary>
            Drawing,

            /// <summary>The draw was cancelled while the control is still down.</summary>
            Blocked,
        }

        private bool _wasHeld;
        private float _heldFor;
        private bool _toldFull;

        /// <summary>The current phase.</summary>
        public Phase State { get; private set; } = Phase.Idle;

        /// <summary>The weapon is being drawn.</summary>
        public bool Drawing => State == Phase.Drawing;

        /// <summary>The draw right now, 0..1 (0 while not drawing).</summary>
        public float Charge { get; private set; }

        /// <summary>
        /// One frame. <paramref name="held"/>: the fire control is down. <paramref name="inHand"/>: a draw weapon is in
        /// the hand and the body may shoot. <paramref name="ready"/>: the weapon may start a draw now (the suit can
        /// pay for an arrow). <paramref name="drawSeconds"/>: the weapon's seconds for a full draw.
        /// </summary>
        public DrawStep Update(float dt, bool held, bool inHand, bool ready, float drawSeconds)
        {
            bool pressed = held && !_wasHeld;
            _wasHeld = held;
            switch (State)
            {
                case Phase.Waiting:
                    if (!held || !inHand)
                    {
                        State = Phase.Idle;
                        return default;
                    }

                    return ready ? Begin() : default;

                case Phase.Drawing:
                    return WhileDrawing(dt, held, inHand, drawSeconds);

                case Phase.Blocked:
                    if (!held)
                    {
                        State = Phase.Idle;
                    }

                    return default;

                default:
                    if (!pressed || !inHand)
                    {
                        return default;
                    }

                    if (ready)
                    {
                        return Begin();
                    }

                    State = Phase.Waiting;
                    return default;
            }
        }

        private DrawStep Begin()
        {
            State = Phase.Drawing;
            _heldFor = 0f;
            _toldFull = false;
            Charge = 0f;
            return new DrawStep(started: true, full: false, released: false, cancelled: false, charge: 0f);
        }

        private DrawStep WhileDrawing(float dt, bool held, bool inHand, float drawSeconds)
        {
            if (!inHand)
            {
                State = held ? Phase.Blocked : Phase.Idle;
                Charge = 0f;
                return new DrawStep(started: false, full: false, released: false, cancelled: true, charge: 0f);
            }

            if (!held)
            {
                float shot = Charge;
                State = Phase.Idle;
                Charge = 0f;
                return new DrawStep(started: false, full: false, released: true, cancelled: false, charge: shot);
            }

            _heldFor += dt > 0f ? dt : 0f;
            Charge = drawSeconds > 0f ? (_heldFor >= drawSeconds ? 1f : _heldFor / drawSeconds) : 1f;
            bool full = Charge >= DrawWeaponRules.FullCharge && !_toldFull;
            _toldFull |= full;
            return new DrawStep(started: false, full: full, released: false, cancelled: false, charge: Charge);
        }

        /// <summary>The on-foot input did not run this frame (a menu, a vehicle, the ship's view): whatever was going on
        /// is over and nothing is shot. True when a draw was on — the caller then takes the drawn bow away.</summary>
        public bool Cancel()
        {
            bool wasDrawing = State == Phase.Drawing;
            State = Phase.Idle;
            Charge = 0f;
            _wasHeld = true; // a control still down when the input comes back is no new press
            return wasDrawing;
        }
    }
}
