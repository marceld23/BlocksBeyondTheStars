// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a part of the Guardian helmet is made of.</summary>
    public enum GuardianHelmetMaterial
    {
        /// <summary>The dark robot plate.</summary>
        Plate,

        /// <summary>The lighter trim.</summary>
        Trim,

        /// <summary>The glowing blue of the set (<see cref="EscortGuardLook.LightRgb"/>).</summary>
        Light,
    }

    /// <summary>One box of the Guardian helmet, in the head's own units.</summary>
    public readonly struct GuardianHelmetPart
    {
        public GuardianHelmetPart(string name, AvatarBox box, GuardianHelmetMaterial material)
        {
            Name = name;
            Box = box;
            Material = material;
        }

        public string Name { get; }

        public AvatarBox Box { get; }

        public GuardianHelmetMaterial Material { get; }
    }

    /// <summary>
    /// The helmet of the Guardian armour (#3290), closed at the front since #4679 (Justus: "closed like the DISTRU armour, with
    /// a small slit, but bluish"). The head is 1 wide, its front at z = 0.5 and its eyes at y = 0.075; the suit helmet and
    /// its visor band reach out to z = 0.58, a beard to 0.545. The face plate stands in front of all of that in two halves,
    /// and the gap between them, right before the eyes, is the slit: a blue light bar behind the plates, so it is a real
    /// recess. The cheek guards stand on the lower half and leave the slit and the suit lamp (right side, y 0.05–0.27) free.
    /// <para>Plain data, so a test can hold it: nobody sees a face past it from the front or the side, and no two parts share
    /// a plane (they would flicker). It hangs on the head, so it fits every figure, a child's bigger head too.</para>
    /// </summary>
    public static class GuardianHelmet
    {
        /// <summary>The slit's lower edge: the top of the lower half of the face plate.</summary>
        public const float SlitBottom = 0.04f;

        /// <summary>The slit's upper edge: the bottom of the upper half.</summary>
        public const float SlitTop = 0.115f;

        /// <summary>The slit reaches this far to each side.</summary>
        public const float SlitHalfWidth = 0.46f;

        /// <summary>The front of the face plate.</summary>
        public const float PlateFront = 0.69f;

        /// <summary>Every box of the helmet.</summary>
        public static readonly IReadOnlyList<GuardianHelmetPart> Parts = Build();

        private static GuardianHelmetPart[] Build()
        {
            var parts = new List<GuardianHelmetPart>();
            void Add(string name, GuardianHelmetMaterial material, float x, float y, float z, float width, float height, float depth)
                => parts.Add(new GuardianHelmetPart(name, new AvatarBox(x, y, z, width, height, depth), material));

            // The shell round the head.
            Add("Top", GuardianHelmetMaterial.Plate, 0f, 0.68f, 0.01f, 1.34f, 0.16f, 1.38f);
            Add("Back", GuardianHelmetMaterial.Plate, 0f, 0.075f, -0.66f, 1.30f, 1.33f, 0.14f);
            Add("SideL", GuardianHelmetMaterial.Plate, -0.665f, 0.06f, 0f, 0.13f, 1.32f, 1.24f);
            Add("SideR", GuardianHelmetMaterial.Plate, 0.665f, 0.06f, 0f, 0.13f, 1.32f, 1.24f);

            // The face plate: forehead and jaw, and between them the slit with its light.
            Add("Forehead", GuardianHelmetMaterial.Plate, 0f, 0.4225f, 0.64f, 1.40f, 0.615f, 0.10f);
            Add("Jaw", GuardianHelmetMaterial.Plate, 0f, -0.29f, 0.64f, 1.40f, 0.66f, 0.10f);
            Add("Slit", GuardianHelmetMaterial.Light, 0f, 0.0775f, 0.64f, 1.00f, 0.125f, 0.04f);
            foreach (float side in new[] { -1f, 1f })
            {
                Add("SlitEnd", GuardianHelmetMaterial.Plate, side * 0.575f, 0.0775f, 0.63f, 0.23f, 0.105f, 0.10f);
                Add("Cheek", GuardianHelmetMaterial.Plate, side * 0.60f, -0.26f, 0.62f, 0.32f, 0.48f, 0.24f);
                Add("Ear", GuardianHelmetMaterial.Trim, side * 0.76f, 0.22f, -0.05f, 0.08f, 0.26f, 0.26f);
            }

            Add("Brow", GuardianHelmetMaterial.Trim, 0f, 0.20f, 0.69f, 1.12f, 0.10f, 0.12f);
            Add("Muzzle", GuardianHelmetMaterial.Trim, 0f, -0.34f, 0.70f, 0.18f, 0.36f, 0.06f);

            // Three short fins over the crown, front to back (#3861).
            for (int i = -1; i <= 1; i++)
            {
                Add("Fin", GuardianHelmetMaterial.Trim, 0f, 0.82f, i * 0.34f, 0.10f, 0.14f, 0.22f);
            }

            return parts.ToArray();
        }
    }
}
