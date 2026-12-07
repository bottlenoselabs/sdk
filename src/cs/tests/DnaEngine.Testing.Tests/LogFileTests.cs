// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The file that a game writes what it logs to, with what it runs on and the exception that ends it.
/// </summary>
public sealed class LogFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-logs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AGameWritesWhatItRunsOnWhatItLogsAndThatItExited()
    {
        string path;
        using (var game = Start("renderer"))
        {
            path = game.SendCommand("log file");
            game.SendCommand("log", "Warning");
            game.SendCommand("log", "Debug");
            game.SendCommand("exit", "0");
            SpinWait.SpinUntil(() => game.HasExited, TimeSpan.FromSeconds(10));
            Assert.Equal(0, game.WaitForExit());
        }

        Assert.Equal(_directory, Path.GetDirectoryName(path));
        var lines = File.ReadAllLines(path);
        Assert.StartsWith("Application: DnaEngine.Testing.Tests.Game ", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, static line => line.StartsWith("Operating system: ", StringComparison.Ordinal));

        // After the header, each with the time since the game started
        Assert.Single(lines, static line => IsMessage(line, @"info DnaEngine: SDL \d+\.\d+\.\d+, with the video driver "".+"""));
        Assert.Contains(lines, static line => IsMessage(line, @"info DnaEngine: Display 1: .*\d+ by \d+ at [\d.]+ Hz"));
        Assert.Single(lines, static line => IsMessage(line, @"info DnaEngine: 2D renderer: "".+"""));
        Assert.Single(lines, static line => IsMessage(line, @"warn bottlenoselabs\.DnaEngine\.Application: A message that's Warning\."));

        // Not what's less severe than Information. SDL's own warnings are there too, such as one on Windows about debugging
        Assert.DoesNotContain(lines, static line => line.Contains("A message that's Debug.", StringComparison.Ordinal));
        Assert.True(IsMessage(lines[^1], @"info DnaEngine: The application exited\."), lines[^1]);
    }

    [Fact]
    public void TheExceptionThatEndsAGameIsInItsLogFile()
    {
        using var game = Start("renderer");
        var path = game.SendCommand("log file");
        game.SendCommand("throw");
        var exception = Assert.Throws<InvalidOperationException>(() => game.Step());

        // The test game's own, after the engine wrote the exception
        Assert.Contains("exit code 70", exception.Message, StringComparison.Ordinal);

        // Of the frame that threw, with where
        var lines = File.ReadAllLines(path);
        var index = Array.FindIndex(lines, static line => IsMessage(line, @"crit DnaEngine: Unhandled exception\. The application ends\."));
        Assert.True(index >= 0, string.Join('\n', lines));
        Assert.Equal("    System.NotSupportedException: This game throws.", lines[index + 1]);
        Assert.Contains(lines[(index + 2)..], static line => line.Contains("TestGame.OnUpdate", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, static line => line.Contains("The application exited.", StringComparison.Ordinal));
    }

    [Fact]
    public void TheGpuIsInTheLogFile()
    {
        Games.SkipWithoutGpu();
        using var game = Start("gpu");
        var path = game.SendCommand("log file");

        Assert.Single(ReadLines(path), static line => IsMessage(line, "info DnaEngine: GPU device: .+, with (Metal|Vulkan|DirectX12)"));
    }

    [Fact]
    public void FramesMakeNoGarbageWithALogFile()
    {
        // As a player runs a game: with its log file, here with a message in each frame
        using var game = Start("renderer");
        var path = game.SendCommand("log file");
        game.SendCommand("log each frame");

        // With .NET's own once, such as for what it compiles while the game runs: that's over at some point, and garbage of each frame isn't
        var sizes = new List<long>();
        do
        {
            var start = long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
            game.Step(100);
            sizes.Add(long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture) - start);
        }
        while (sizes[^1] >= 100 && sizes.Count < 60);

        // Less than a byte a frame: what's left is of the commands that ask for it
        Assert.True(sizes[^1] < 100, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
        Assert.True(ReadLines(path).Count(static line => line.EndsWith(" info bottlenoselabs.DnaEngine.Application: A message of a frame.", StringComparison.Ordinal)) >= 100 * sizes.Count);
    }

    [Fact]
    public void AGameThatATestRunsHasNoLogFileUnlessItAsks()
    {
        // The folder of whoever runs the tests is left alone
        using var game = Games.StartTestGame();
        Assert.Equal("none", game.SendCommand("log file"));
    }

    // While the game runs
    private static string[] ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n');
    }

    private static bool IsMessage(string line, string pattern)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(line, $@"^\d\d:\d\d:\d\d\.\d\d\d {pattern}");
    }

    private GameDriver Start(string drawing)
    {
        var options = new GameDriverOptions
        {
            Arguments = [drawing],
            Environment = { ["DNAENGINE_TESTS_LOG_DIRECTORY"] = _directory }
        };
        return GameDriver.Start(Games.GetPath("DnaEngine.Testing.Tests.Game"), options);
    }
}
