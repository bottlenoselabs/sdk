// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class TextureLoadingTests
{
    [Fact]
    public void ATextureLoadsAsAJobAndUploadsOverFrames()
    {
        var result = LoadAsJob("cooked");

        var lines = result.Split('\n');
        Assert.True(lines.Length == 1, result);
        Assert.Matches("^loaded in [0-9]+ frames$", lines[0]);
        var frameCount = int.Parse(lines[0].Split(' ')[2], CultureInfo.InvariantCulture);
        Assert.True(frameCount >= 3, $"It took {frameCount} frames, and a frame only uploads 64 KiB of the 349 KiB.");
    }

    [Fact]
    public void ATextureLoadsRightAwayWhenTheGameWaitsForIt()
    {
        Assert.Equal("loaded", Load("cooked"));
    }

    [Fact]
    public void AMissingTextureGivesAnError()
    {
        foreach (var result in new[] { LoadAsJob("missing"), Load("missing") })
        {
            Assert.StartsWith("failed: ", result, StringComparison.Ordinal);
            Assert.Contains("Cook the assets with Assetyard", result, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ADamagedTextureGivesAnError()
    {
        Assert.Equal("failed: The cooked texture is damaged.", LoadAsJob("damaged"));
        Assert.Equal("failed: The cooked texture is damaged.", Load("damaged"));
    }

    private static string LoadAsJob(string file)
    {
        return Run((game, folder) =>
        {
            game.SendCommand("load-texture-as-job", folder, file);
            var result = "loading";
            game.WaitUntil(() => (result = game.SendCommand("loaded-texture")) != "loading", TimeSpan.FromSeconds(20));
            return result;
        });
    }

    private static string Load(string file)
    {
        return Run((game, folder) => game.SendCommand("load-texture", folder, file));
    }

    private static string Run(Func<GameDriver, string, string> load)
    {
        var folder = Directory.CreateTempSubdirectory("dnaengine-textures-");
        try
        {
            using var game = Games.StartTestGame("gpu");
            game.Step(3);
            var result = load(game, folder.FullName);
            game.Step(3);
            Assert.DoesNotContain(game.Output, line => line.Contains("LoadJob", StringComparison.Ordinal));
            return result;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
