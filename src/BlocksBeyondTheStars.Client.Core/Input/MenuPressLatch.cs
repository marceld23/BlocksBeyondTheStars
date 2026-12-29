// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Whom a press of one control belongs to (#4564). On a pad a menu reacts to the PRESS of A or B and is gone at once,
    /// with the button still down in the next frame — where the same button means "jump" or "crouch". So a press that begins
    /// while a menu owns the input stays the menu's until the button comes up. A control that was already held before the
    /// menu opened keeps its meaning: whoever sneaks at an edge with the key held does not stand up when a panel closes.
    /// </summary>
    public sealed class MenuPressLatch
    {
        /// <summary>The control's current press began in a menu — gameplay reads the control as not pressed.</summary>
        public bool Owned { get; private set; }

        /// <summary>One frame, before anything reads the control. <paramref name="held"/>: the control is down;
        /// <paramref name="pressed"/>: it went down this frame (it may be up again already — a very short tap);
        /// <paramref name="menuOwnsInput"/>: a menu owned the input when the frame began, also when it closes later in it.</summary>
        public void Tick(bool held, bool pressed, bool menuOwnsInput)
            => Owned = pressed ? menuOwnsInput : held && Owned;

        /// <summary>The press that is down now has done something else already: it means nothing more until it comes up.</summary>
        public void Take() => Owned = true;

        /// <summary>Forgets the press (the world is torn down).</summary>
        public void Clear() => Owned = false;
    }

    /// <summary>The held gameplay controls a menu's press could leak into, one <see cref="MenuPressLatch"/> each.</summary>
    public sealed class MenuPressLatches
    {
        /// <summary>Jump — up in the water, in flight and on a spacewalk too (pad A, Space).</summary>
        public MenuPressLatch Jump { get; } = new MenuPressLatch();

        /// <summary>Crouch — down in the water, in flight and on a spacewalk too (pad B, Ctrl/C).</summary>
        public MenuPressLatch Descend { get; } = new MenuPressLatch();

        /// <summary>Mine / attack (pad RB, the left mouse button).</summary>
        public MenuPressLatch Primary { get; } = new MenuPressLatch();

        /// <summary>Place / use (pad LB, the right mouse button).</summary>
        public MenuPressLatch Secondary { get; } = new MenuPressLatch();

        /// <summary>Forgets every press.</summary>
        public void Clear()
        {
            Jump.Clear();
            Descend.Clear();
            Primary.Clear();
            Secondary.Clear();
        }
    }
}
