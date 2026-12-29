// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>How a figure's elbows are coloured.</summary>
    public enum ElbowLook : byte
    {
        /// <summary>The sleeve's own colour, a touch darker.</summary>
        Sleeve,

        /// <summary>A dark band of cloth, the same on everybody.</summary>
        Band,

        /// <summary>A machine's servo metal.</summary>
        Servo,
    }

    /// <summary>
    /// Which figures wear the newer clothes (#4777): seams and panels in the outfit's own colour, a dark band round the elbows, boots
    /// darker than the trousers. The rule for the others: <b>somebody who painted a skin painted it next to the plain parts as they
    /// were</b>, so a figure with a painting anywhere on its body keeps cloth, joints and boots as they are, and its darker tones
    /// (#4773). A uniform that is a piece of gear keeps the look of the gear, a machine wears no clothes, and the visitors from other
    /// worlds have bare arms and feet. A drawn face is no painting of the body.
    /// </summary>
    public readonly struct FigureClothes
    {
        public FigureClothes(bool painted, bool uniform = false, bool machine = false, bool visitor = false)
        {
            Painted = painted;
            Uniform = uniform;
            Machine = machine;
            Visitor = visitor;
        }

        /// <summary>A painting anywhere on the body.</summary>
        public bool Painted { get; }

        /// <summary>The whole figure is a closed suit (a DISTRU worker).</summary>
        public bool Uniform { get; }

        public bool Machine { get; }

        /// <summary>A visitor from another world, with its own skin on arms and feet.</summary>
        public bool Visitor { get; }

        /// <summary>The plain parts keep the darker tones from before #4773.</summary>
        public bool Dark => Painted || Uniform;

        /// <summary>Panels and seams on body, arms and legs, and boots darker than the trousers.</summary>
        public bool Sewn => !Painted && !Uniform && !Machine && !Visitor;

        /// <summary>A machine has knee blocks; a person's knee is the end of the thigh over the shin.</summary>
        public bool KneeBlocks => Machine;

        public ElbowLook Elbow => Machine ? ElbowLook.Servo : Sewn ? ElbowLook.Band : ElbowLook.Sleeve;

        public FigureClothes With(bool painted) => new FigureClothes(painted, Uniform, Machine, Visitor);

        public FigureClothes AsUniform() => new FigureClothes(Painted, true, Machine, Visitor);

        public FigureClothes AsMachine(bool machine) => new FigureClothes(Painted, Uniform, machine, Visitor);

        public FigureClothes AsVisitor() => new FigureClothes(Painted, Uniform, Machine, true);
    }
}
