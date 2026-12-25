// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using static BlocksBeyondTheStars.Client.StationDecorForms;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The consoles and the heal capsule in a room: their housing's plates are drawn by the model shader, and on High the picture of
/// the room lights them. Everything else that shares the shader — animals, tools, ships — must stay out of both. The classes need
/// Unity and cannot load here, so the wiring is read from the source; the faces the plates are laid out on are checked for real.
/// </summary>
public sealed class FurnitureRoomLightTests
{
    private static readonly string Client = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars");

    private static string Shader => File.ReadAllText(Path.Combine(Client, "Shaders", "LitColor.shader"));

    [Fact]
    public void BothAreOffByDefault_AndOnlyTheStationFurnitureSwitchesThemOn()
    {
        Assert.Contains("_Room (\"Light of the room\", Range(0, 1)) = 0", Shader);
        Assert.Contains("_PlateTone (\"Drawn plates (a = on)\", Vector) = (1, 1, 1, 0)", Shader);

        var users = Directory.GetFiles(Path.Combine(Client, "Scripts"), "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f) is var text && (text.Contains("\"_Room\"", StringComparison.Ordinal) || text.Contains("\"_PlateTone\"", StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .ToArray();
        Assert.Equal(new[] { "StationDecorView.Forms.cs" }, users);
    }

    [Fact]
    public void ATexturePacksHousing_KeepsItsPicture()
        => Assert.Contains("GameTextures.LayerOf(MetalTileKey) == TextureLayer.Official", ClientTestPaths.ScriptPartsText("StationDecorView"));

    /// <summary>A new picture of the room every few seconds must not make the furniture jump: it takes over bit by bit, and the
    /// cube that is being drawn is never the one that is read.</summary>
    [Fact]
    public void ANewPictureOfTheRoom_TakesOverGradually()
    {
        string room = ClientTestPaths.ScriptPartsText("RoomReflections");
        Assert.Contains("_fresh = _frontValid ? 0f : 1f;", room);
        Assert.Contains("_fresh = Mathf.MoveTowards(_fresh, 1f, Time.unscaledDeltaTime / FreshSeconds);", room);

        int drawn = room.IndexOf("_probe.RenderProbe(_back)", StringComparison.Ordinal);
        int freed = room.LastIndexOf("Shader.SetGlobalTexture(LastCubeId, _front);", drawn, StringComparison.Ordinal);
        Assert.True(freed >= 0 && drawn - freed < 300, "the back cube is still bound while the probe draws into it");
        Assert.Contains("if (_Sc_RoomFresh < 1.0)", Shader);
    }

    /// <summary>The mesh builder takes a face's largest texture coordinates for its size, so every face of a drawn box starts at 0
    /// and is laid on in metres.</summary>
    [Theory]
    [InlineData(Kind.Cockpit)]
    [InlineData(Kind.Terminal)]
    [InlineData(Kind.Medbay)]
    [InlineData(Kind.MedbayPosts)]
    public void EveryPlatedFace_StartsAtZeroAndRunsInMetres(Kind kind)
    {
        foreach (var box in BoxesOf(kind).Where(b => b.Surface == Surface.Housing && b.TiltX == 0f))
        {
            var cube = FlatCube(box);
            for (int face = 0; face < 6; face++)
            {
                var u = Enumerable.Range(face * 4, 4).Select(i => cube.Uvs[i * 2]).ToArray();
                var v = Enumerable.Range(face * 4, 4).Select(i => cube.Uvs[(i * 2) + 1]).ToArray();
                Assert.Equal(0f, u.Min(), 5);
                Assert.Equal(0f, v.Min(), 5);

                float x = Math.Abs(cube.Normals[face * 12]), y = Math.Abs(cube.Normals[(face * 12) + 1]);
                Assert.Equal(x > 0.5f ? box.Size.Z : box.Size.X, u.Max(), 5);
                Assert.Equal(y > 0.5f ? box.Size.Z : box.Size.Y, v.Max(), 5);
            }
        }
    }
}
