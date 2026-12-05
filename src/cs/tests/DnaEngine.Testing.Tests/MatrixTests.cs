// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Matrices in C# shaders: the GPU calculates the same as System.Numerics, for each thing that a shader can do with them.
/// </summary>
public sealed class MatrixTests
{
    [Fact]
    public void TheGpuCalculatesTheSameAsTheCpu()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        using var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["matrices", Games.CookTestShader("Matrices")] });
        game.Step(2);
        var screenshot = game.TakeScreenshot();

        var uniforms = MatrixUniforms.Create();
        var shader = new MatricesShader(uniforms, uniforms);
        var fromVertexStage = shader.VertexMain(0).FromVertexStage;
        var wrong = new List<string>();
        for (var column = 0; column < MatricesShader.ColumnCount; column++)
        {
            var texCoord = new Vector2((column + 0.5f) / MatricesShader.ColumnCount, 0.5f);
            var color = shader.FragmentMain(new MatricesShader.Varyings { TexCoord = texCoord, FromVertexStage = fromVertexStage }) * 255;
            // Other colors can't be seen, so the test wouldn't find a difference
            Assert.True(Vector4.GreaterThanOrEqualAll(color, Vector4.Zero) && Vector4.LessThanOrEqualAll(color, new Vector4(255)), $"Column {column}: {color}");

            var pixel = screenshot.GetPixel((int)(texCoord.X * screenshot.Width), screenshot.Height / 2);
            var difference = Vector4.Abs(color - new Vector4(pixel.R, pixel.G, pixel.B, pixel.A));
            if (!Vector4.LessThanOrEqualAll(difference, new Vector4(2)))
            {
                wrong.Add($"Column {column}: {pixel} on the GPU, and {color} on the CPU");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
}
