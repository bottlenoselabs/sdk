// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     What only the fragment stage of C# shaders can do, and whole numbers in vertices.
/// </summary>
public sealed class FragmentTests
{
    [Fact]
    public void TheGpuGivesWhatItShould()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        using var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["fragments", Games.CookTestShader("Fragments")] });
        game.Step(2);
        var screenshot = game.TakeScreenshot();

        // The shader's scaled coordinates go from 0 to 100 and 20 in the window
        var change = new Vector2(100, 20) / new Vector2(screenshot.Width, screenshot.Height);
        Vector3[] expected =
        [
            new(100 / 200f, 60000 / 65535f, 30000 / 65535f),
            new(90107 / 100000f),
            new(change, 0),
            new(change, 0),
            new(0, change.Y, change.Y),
            new(0, change.X * 2, change.X),
            Vector3.One,
            Vector3.One
        ];
        for (var column = 0; column < FragmentsShader.ColumnCount; column++)
        {
            var x = (int)((column + 0.5f) * screenshot.Width / FragmentsShader.ColumnCount);
            AssertColor(expected[column], screenshot.GetPixel(x, screenshot.Height / 2), column);
        }

        // Near the top, the pixels of one column are discarded: there's what was behind it
        var discardedX = (int)(6.5f * screenshot.Width / FragmentsShader.ColumnCount);
        AssertColor(Vector3.Zero, screenshot.GetPixel(discardedX, 2), 6);
        AssertColor(Vector3.One, screenshot.GetPixel(discardedX + (screenshot.Width / FragmentsShader.ColumnCount), 2), 7);
    }

    [Fact]
    public void OnTheCpuTheySayWhatHappens()
    {
        var shader = new FragmentsShader();
        var varyings = shader.VertexMain(new FragmentsShader.Vertex(Vector2.Zero, new UInt4(100, 65535, 0, 0), 0));
        Assert.Equal(new Vector4(0.5f, 1, 0, 1), shader.FragmentMain(varyings));
        Assert.Throws<PixelDiscardedException>(() => shader.FragmentMain(new FragmentsShader.Varyings { Column = 6 }));
        Assert.Throws<NotSupportedException>(() => shader.FragmentMain(new FragmentsShader.Varyings { Column = 2 }));
    }

    private static void AssertColor(
        Vector3 expected,
        Rgba8U pixel,
        int column)
    {
        var difference = Vector3.Abs((expected * 255) - new Vector3(pixel.R, pixel.G, pixel.B));
        Assert.True(Vector3.LessThanOrEqualAll(difference, new Vector3(2)), $"Column {column}: {pixel} instead of {expected * 255}");
    }
}
