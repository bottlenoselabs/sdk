// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.ImGui;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The shader that draws ImGui, on the CPU.
/// </summary>
public sealed class ImGuiShaderTests
{
    [Theory]
    [InlineData(0, 0, -1, 1)]
    [InlineData(400, 300, 0, 0)]
    [InlineData(800, 600, 1, -1)]
    public void ImGuisCoordinatesStartAtTheTopLeft(
        float x,
        float y,
        float expectedX,
        float expectedY)
    {
        // As ImGuiRenderer makes them, for a window of 800 by 600
        var uniforms = new ImGuiVertexUniforms(new Vector2(2) / new Vector2(800, 600), -Vector2.One);
        var shader = new ImGuiShader(uniforms, default, new Texture2D(1, 1, [Vector4.One]));

        var output = shader.VertexMain(new ImGuiShader.Vertex(new Vector2(x, y), Vector2.Zero, Vector4.One));

        Assert.Equal(expectedX, output.Position.X, 0.0001f);
        Assert.Equal(expectedY, output.Position.Y, 0.0001f);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.002f, 0.02584f)]
    [InlineData(0.214041f, 0.5f)]
    [InlineData(1, 1)]
    public void LinearTexturesAreShownWithTheColorsTheyWereMadeFrom(float linear, float srgb)
    {
        Assert.Equal(srgb, Draw(linear, isLinear: 1), 0.0001f);
        Assert.Equal(linear, Draw(linear, isLinear: 0));
    }

    // Half see-through, which isn't a color, so it stays
    private static float Draw(float gray, uint isLinear)
    {
        var texture = new Texture2D(1, 1, [new Vector4(gray, gray, gray, 0.5f)]);
        var shader = new ImGuiShader(default, new ImGuiFragmentUniforms(isLinear), texture);
        var color = shader.FragmentMain(new ImGuiShader.Varyings { Color = Vector4.One });
        Assert.Equal(new Vector4(color.X, color.X, color.X, 0.5f), color);
        return color.X;
    }
}
