// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.SDL.Testing.Tests.Game;

namespace bottlenoselabs.SDL.Testing.Tests;

/// <summary>
///     Textures in C# shaders: the GPU reads the same colors as the CPU, with each kind of sampler, and from the right slots.
/// </summary>
public sealed class TextureTests
{
    [Fact]
    public void TheGpuReadsTheSameAsTheCpu()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("SDL.Testing.Tests.Game");
        using var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["textures", Games.CookTestShader("Textures")] });
        game.Step(2);
        var screenshot = game.TakeScreenshot();

        var shader = new TexturesShader(
            CreateTexture(0),
            CreateTexture(1),
            CreateTexture(2, isLinear: true),
            CreateTexture(3, isLinear: true, isClamped: true));
        var size = new Vector2(screenshot.Width, screenshot.Height);
        var wrong = new List<string>();
        for (var y = 0; y < screenshot.Height; y++)
        {
            for (var x = 0; x < screenshot.Width; x += 3)
            {
                var texCoord = (new Vector2(x, y) + new Vector2(0.5f)) / size;
                var color = shader.FragmentMain(new TexturesShader.Varyings { TexCoord = texCoord }) * 255;
                var pixel = screenshot.GetPixel(x, y);
                // GPUs mix colors with less precision
                var difference = Vector4.Abs(color - new Vector4(pixel.R, pixel.G, pixel.B, pixel.A));
                if (!Vector4.LessThanOrEqualAll(difference, new Vector4(2)))
                {
                    wrong.Add($"At {x}, {y}: {pixel} on the GPU, and {color} on the CPU");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} pixels are wrong:{Environment.NewLine}{string.Join(Environment.NewLine, wrong.Take(20))}");
    }

    private static Texture2D CreateTexture(
        int slot,
        bool isLinear = false,
        bool isClamped = false)
    {
        return new Texture2D(TexturePixels.Width, TexturePixels.Height, TexturePixels.GetColors(slot))
        {
            IsLinear = isLinear,
            IsClamped = isClamped
        };
    }
}
