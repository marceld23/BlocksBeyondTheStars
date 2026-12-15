// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4409: the powers of the alien visitors (the server's <c>WorldFx</c> kinds of <see cref="IncidentWire"/>). The server
    /// takes the figure out of the world while it moves or hides — NPCs only walk — and these effects show what happens
    /// meanwhile: a <b>pop</b> of green sparkles where a visitor appears or vanishes (a faint one is the hint of one hiding
    /// invisible), a <b>dash</b> — a green streak along the ground from one spot to another —, and a <b>flight</b> — a small
    /// green figure of cube parts flying an arc and landing, or shrinking away into the sky when the target lies far above.
    /// Friendly and quiet: no shake, no push; the sounds come as their own <c>SoundFx</c>.
    /// </summary>
    public static class VisitorFx
    {
        private static readonly Color Green = new Color(0.49f, 0.87f, 0.24f);
        private static readonly Color Pale = new Color(0.86f, 1f, 0.62f);
        private static readonly Color Eye = new Color(0.60f, 0.60f, 0.64f);

        /// <summary>A target this far above the start is the flight away into the sky.</summary>
        private const float SkyRise = 20f;

        /// <summary>Plays one visitor effect; <paramref name="at"/> is its start in scene space. Any other kind is ignored.</summary>
        public static void Play(GameBootstrap game, WorldFx fx, Vector3 at)
        {
            if (game == null || fx == null)
            {
                return;
            }

            switch (fx.Kind)
            {
                case IncidentWire.VisitorPopFx:
                    Pop(at, fx.Strength <= 0f ? 1f : Mathf.Clamp01(fx.Strength));
                    break;
                case IncidentWire.VisitorDashFx:
                    Dash(at, game.ScenePos(fx.ToX, fx.ToY, fx.ToZ), Mathf.Clamp(fx.Strength, 0.2f, 3f));
                    break;
                case IncidentWire.VisitorFlyFx:
                    Fly(at, game.ScenePos(fx.ToX, fx.ToY, fx.ToZ), Mathf.Clamp(fx.Strength, 0.4f, 6f));
                    break;
            }
        }

        /// <summary>Green sparkles at a figure's height; the full pop adds a glow and a ring on the ground.</summary>
        private static void Pop(Vector3 feet, float strength)
        {
            var at = feet + (Vector3.up * 0.6f);
            bool full = strength >= 0.9f;
            FxKit.Burst(FxKit.Kind.Motes, at, full ? 26 : 9, Vector3.up, 180f, 0.5f, full ? 2.6f : 1.2f, 0.05f, 0.11f, 0.5f, 1.1f, Green, Pale);
            if (!full)
            {
                return;
            }

            FxKit.Flash(at, Green, FxKit.ReduceFlashes ? 0.8f : 1.5f, 0.2f);
            FxKit.Ring(feet + (Vector3.up * 0.08f), Vector3.up, Green, 0.2f, 1.5f, 0.45f);
        }

        /// <summary>A streak along the ground: a glowing head running the line and leaving sparkles, a pop where it stops.</summary>
        private static void Dash(Vector3 from, Vector3 to, float seconds)
        {
            FxKit.Burst(FxKit.Kind.Dust, from + (Vector3.up * 0.2f), 6, Vector3.up, 70f, 0.4f, 1.4f, 0.2f, 0.4f, 0.5f, 0.9f, new Color(0.8f, 0.8f, 0.7f, 0.6f));
            FxKit.Animate(seconds, t =>
            {
                var p = Vector3.Lerp(from, to, t) + (Vector3.up * 0.5f);
                FxKit.Emit(FxKit.Kind.Glow, p, Vector3.zero, 0.7f, 0.16f, Green);
                FxKit.Burst(FxKit.Kind.Motes, p, 2, Vector3.up, 180f, 0.1f, 0.7f, 0.04f, 0.08f, 0.4f, 0.8f, Green, Pale);
            }, () => Pop(to, 1f));
        }

        /// <summary>A small green figure of cube parts flies from one spot to another, head first, leaving sparkles: an arc
        /// that ends in a pop where it lands — or, to a target far above, a straight climb in which it shrinks away.</summary>
        private static void Fly(Vector3 from, Vector3 to, float seconds)
        {
            bool away = to.y - from.y > SkyRise;
            float rise = away ? 0f : Mathf.Clamp(Vector3.Distance(from, to) * 0.35f, 3f, 9f);
            var root = new GameObject("VisitorFlight");
            root.transform.SetParent(FxKit.Ensure().transform, false);
            root.transform.position = from + (Vector3.up * 0.6f); // where it starts — never one frame at the scene origin
            HeldItem.SolidPart(root.transform, new Vector3(0f, 0f, 0.26f), new Vector3(0.46f, 0.36f, 0.34f), Green);   // the head, leading
            HeldItem.SolidPart(root.transform, new Vector3(0f, 0f, -0.12f), new Vector3(0.24f, 0.2f, 0.44f), Green);   // the body
            HeldItem.SolidPart(root.transform, new Vector3(-0.12f, 0.05f, 0.44f), new Vector3(0.12f, 0.12f, 0.03f), Eye);
            HeldItem.SolidPart(root.transform, new Vector3(0.12f, 0.05f, 0.44f), new Vector3(0.12f, 0.12f, 0.03f), Eye);
            HeldItem.SolidPart(root.transform, new Vector3(0f, 0.26f, 0.26f), new Vector3(0.05f, 0.16f, 0.05f), Pale); // the antenna
            Pop(from, 1f);

            var last = from + (Vector3.up * 0.6f);
            FxKit.Animate(seconds, t =>
            {
                float e = away ? t * t : t; // the climb into the sky speeds up
                var p = Vector3.Lerp(from, to, e) + (Vector3.up * (0.6f + (rise * 4f * t * (1f - t))));
                var dir = p - last;
                root.transform.position = p;
                if (dir.sqrMagnitude > 1e-6f)
                {
                    root.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }

                root.transform.localScale = Vector3.one * (away ? Mathf.Lerp(1f, 0.15f, t) : 1f);
                last = p;
                FxKit.Burst(FxKit.Kind.Motes, p, 2, Vector3.up, 180f, 0.1f, 0.6f, 0.04f, 0.08f, 0.5f, 0.9f, Green, Pale);
            },
            () =>
            {
                Object.Destroy(root);
                if (!away)
                {
                    Pop(to, 1f);
                }
            },
            root);
        }
    }
}
