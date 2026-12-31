// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4891: the engine blocks of a ship that stands in the world as blocks (parked in a giant wreck, crashed on a planet) say which side
/// their exhaust leaves through, as the stored front of a cube (<see cref="CubeFacing"/>). The client puts one round bell on each group
/// of touching engine blocks that carry it; an engine block without it (whatever a player builds) stays the plain block it always was.
/// The cell is still a cube to every rule, and it drops the plain item.
/// </summary>
public static class StandingShipEngines
{
    /// <summary>The key a crashed ship's record carries when its engines were stamped with their side. A record without it is a wreck
    /// from before and is rebuilt without.</summary>
    public const string Pin = "engines";

    /// <summary>A ship's stern looks toward −Z in its layout.</summary>
    private const int SternFace = 5;

    /// <summary>The engine block's id, 0 when the content has none.</summary>
    public static ushort BlockOf(GameContent content) => content.GetBlock("engine_nozzle")?.NumericId.Value ?? 0;

    /// <summary>The stored front of an engine block of a ship that lies turned by <paramref name="turns"/> quarter turns.</summary>
    public static int MarkFor(int turns = 0)
    {
        int face = SternFace;
        for (int i = 0; i < (turns & 3); i++)
        {
            face = TemplateTransform.TurnUpFace(face);
        }

        return CubeFacing.Pack(face);
    }
}
