// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Storage buffers in C# shaders: the GPU reads and writes the same values as the CPU, where C# has them in memory.
/// </summary>
public sealed class StorageTests
{
    [Fact]
    public void TheGpuReadsTheSameAsTheCpu()
    {
        Compare("storage", "Storage", StorageItems.CreateItems(), StorageItems.CreateColors());
    }

    [Fact]
    public void AComputeShaderWritesTheSameAsTheCpu()
    {
        var items = StorageItems.CreateItems();
        var colors = StorageItems.CreateColors();
        var newItems = new WritableStorageBuffer<StorageItem>(new StorageItem[items.Length]);
        var newColors = new WritableStorageBuffer<Vector3>(new Vector3[colors.Length]);
        var shader = new ComputeShader(
            ComputeUniforms.Create(),
            new StorageBuffer<StorageItem>(items),
            new StorageBuffer<Vector3>(colors),
            newItems,
            newColors,
            newColors);
        // Also the threads that have nothing to do
        for (var id = 0u; id < ComputeShader.ColorCount + 1; id++)
        {
            shader.ComputeMain(id);
        }

        Compare(
            "compute",
            "Compute",
            [.. Enumerable.Range(0, items.Length).Select(i => newItems[i])],
            [.. Enumerable.Range(0, colors.Length).Select(i => newColors[i])]);
    }

    // Both games draw storage buffers with Storage.shader.cs
    private static void Compare(
        string argument,
        string shaderName,
        StorageItem[] items,
        Vector3[] colors)
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        using var game = GameDriver.Start(path, new GameDriverOptions { Arguments = [argument, Games.CookTestShader(shaderName)] });
        game.Step(2);
        var screenshot = game.TakeScreenshot();

        var shader = new StorageShader(
            new StorageBuffer<StorageItem>(items),
            new StorageBuffer<StorageItem>(items),
            new StorageBuffer<Vector3>(colors));
        var wrong = new List<string>();
        for (var column = 0; column < StorageShader.ColumnCount; column++)
        {
            var color = shader.FragmentMain(shader.VertexMain((uint)(column * StorageShader.VerticesPerColumn))) * 255;
            // Other colors can't be seen, so the test wouldn't find a difference
            Assert.True(Vector4.GreaterThanOrEqualAll(color, Vector4.Zero) && Vector4.LessThanOrEqualAll(color, new Vector4(255)), $"Column {column}: {color}");

            var x = (int)((column + 0.5f) * screenshot.Width / StorageShader.ColumnCount);
            var pixel = screenshot.GetPixel(x, screenshot.Height / 2);
            var difference = Vector4.Abs(color - new Vector4(pixel.R, pixel.G, pixel.B, pixel.A));
            if (!Vector4.LessThanOrEqualAll(difference, new Vector4(2)))
            {
                wrong.Add($"Column {column}: {pixel} on the GPU, and {color} on the CPU");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
}
