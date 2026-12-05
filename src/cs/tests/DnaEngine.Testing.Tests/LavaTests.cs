// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using Lava;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Lava, whose shader is in C#.
/// </summary>
public sealed class LavaTests
{
    [Fact]
    public void TheGpuDrawsWhatTheShaderGivesOnTheCpu()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Lava");
        Assert.SkipUnless(
            File.Exists(Path.Combine(Games.RepositoryPath, "src/cs/games/Lava/Assets/Cooked/Shaders/Lava.shader")),
            "Needs Lava's assets: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Lava");

        const int frameCount = 120;
        using var game = GameDriver.Start(path);
        game.Step(frameCount);
        var screenshot = game.TakeScreenshot();

        var size = new Vector2(screenshot.Width, screenshot.Height);
        var shader = new LavaShader(new LavaUniforms((float)(game.FrameTime * frameCount).TotalSeconds, size));
        for (var y = 0; y < screenshot.Height; y += 7)
        {
            for (var x = 0; x < screenshot.Width; x += 7)
            {
                var color = shader.FragmentMain(new LavaShader.Varyings { TexCoord = (new Vector2(x, y) + new Vector2(0.5f)) / size }) * 255;
                var pixel = screenshot.GetPixel(x, y);
                // GPUs round differently
                var difference = Vector4.Abs(color - new Vector4(pixel.R, pixel.G, pixel.B, pixel.A));
                Assert.True(Vector4.LessThanOrEqualAll(difference, new Vector4(2)), $"At {x}, {y}: {pixel} on the GPU, and {color} on the CPU");
            }
        }
    }
}
