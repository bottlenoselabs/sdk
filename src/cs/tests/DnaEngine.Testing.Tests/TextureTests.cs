// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Textures in C# shaders: the GPU reads and writes the same colors as the CPU, with each kind of sampler, and in the right slots.
/// </summary>
public sealed class TextureTests
{
    [Fact]
    public void TheGpuReadsTheSameAsTheCpu()
    {
        Compare(
            "textures",
            "Textures",
            new TexturesShader(
                CreateStorageTexture(4),
                CreateTexture(0),
                CreateTexture(1),
                CreateTexture(2, isLinear: true),
                CreateTexture(3, isLinear: true, isClamped: true),
                CreateStorageTexture(5)));
    }

    [Fact]
    public void AComputeShaderReadsAndWritesTheSameAsTheCpu()
    {
        var first = CreateTexture(0);
        var second = CreateTexture(1, isLinear: true);
        var tints = ComputeTextureUniforms.CreateTints();
        var secondPixels = Array.Empty<Vector4>();
        for (var i = 0; i < 2; i++)
        {
            var newFirst = new WritableTexture2D(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height);
            var newSecond = new WritableTexture2D(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height);
            var newTints = new WritableStorageBuffer<Vector4>(new Vector4[tints.Length]);
            var shader = new ComputeTexturesShader(
                ComputeTextureUniforms.Create(),
                newTints,
                CreateStorageTexture(6),
                new StorageBuffer<Vector4>(tints),
                first,
                newFirst,
                second,
                newSecond,
                first,
                newFirst,
                CreateStorageTexture(6));
            // Also the threads that have nothing to do
            for (var y = 0u; y < ComputeTextureUniforms.Height + 1; y++)
            {
                for (var x = 0u; x < ComputeTextureUniforms.Width + 1; x++)
                {
                    shader.ComputeMain(new UInt2(x, y));
                }
            }

            secondPixels = GetPixels(newSecond);
            first = new Texture2D(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height, GetPixels(newFirst));
            second = new Texture2D(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height, secondPixels) { IsLinear = true };
            tints = [.. Enumerable.Range(0, tints.Length).Select(row => newTints[row])];
        }

        var clamped = new Texture2D(ComputeTextureUniforms.Width, ComputeTextureUniforms.Height, secondPixels) { IsLinear = true, IsClamped = true };
        Compare("compute-textures", "ComputeTextures", new TexturesShader(
            CreateStorageTexture(4),
            first,
            first,
            second,
            clamped,
            CreateStorageTexture(5)));
    }

    // Both games draw with Textures.shader.cs
    private static void Compare(
        string argument,
        string shaderName,
        TexturesShader shader)
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        using var game = GameDriver.Start(path, new GameDriverOptions { Arguments = [argument, Games.CookTestShader(shaderName)] });
        game.Step(2);
        var screenshot = game.TakeScreenshot();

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

    private static Vector4[] GetPixels(WritableTexture2D texture)
    {
        var pixels = new Vector4[ComputeTextureUniforms.Width * ComputeTextureUniforms.Height];
        for (var i = 0u; i < pixels.Length; i++)
        {
            pixels[i] = texture.GetPixel(new UInt2(i % ComputeTextureUniforms.Width, i / ComputeTextureUniforms.Width));
        }

        return pixels;
    }

    private static StorageTexture2D CreateStorageTexture(int slot)
    {
        return new StorageTexture2D(TexturePixels.Width, TexturePixels.Height, TexturePixels.GetColors(slot));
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
