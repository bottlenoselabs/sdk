// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class FrameCaptureTests : IDisposable
{
    private const string Captured = "The next frame that the game draws is captured to ";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "DnaEngine.FrameCaptureTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void TheNextFrameIsCapturedForXcode()
    {
        using var game = StartOnMacOS();
        var path = Path.Combine(_folder, "Frame.gputrace");

        var output = game.SendCommand("capture-frame", path);

        Assert.Equal(Captured + path, output);
        Assert.False(Directory.Exists(path));

        game.Step();

        Assert.True(Directory.Exists(path), string.Join('\n', game.Output));
        Assert.NotEmpty(Directory.EnumerateFiles(path));
    }

    [Fact]
    public void WithoutAPathTheCaptureHasTheGamesNameAndTheTime()
    {
        using var game = StartOnMacOS();

        var output = game.SendCommand("capture-frame");

        Assert.StartsWith(Captured, output, StringComparison.Ordinal);
        var path = output[Captured.Length..];
        try
        {
            Assert.Matches(@"[/\\]FrameCaptures[/\\]DnaEngine\.Testing\.Tests\.Game_\d{4}-\d\d-\d\d_\d\d-\d\d-\d\dZ\.gputrace$", path);
            game.Step();
            Assert.True(Directory.Exists(path), string.Join('\n', game.Output));
        }
        finally
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }

    [Fact]
    public void OnlyOneFrameIsCapturedAtATime()
    {
        using var game = StartOnMacOS();
        var first = Path.Combine(_folder, "First.gputrace");
        var second = Path.Combine(_folder, "Second.gputrace");
        _ = game.SendCommand("capture-frame", first);

        var problem = Assert.Throws<InvalidOperationException>(() => game.SendCommand("capture-frame", second));

        Assert.Equal("A frame is being captured already.", problem.Message);
        game.Step();
        Assert.Equal(Captured + second, game.SendCommand("capture-frame", second));
        game.Step();
        Assert.True(Directory.Exists(first));
        Assert.True(Directory.Exists(second));
    }

    [Fact]
    public void ACaptureDoesNotReplaceOne()
    {
        using var game = StartOnMacOS();
        var path = Path.Combine(_folder, "Frame.gputrace");
        _ = game.SendCommand("capture-frame", path);
        game.Step();

        var problem = Assert.Throws<InvalidOperationException>(() => game.SendCommand("capture-frame", path));

        Assert.Equal($"'{path}' is there already, and a capture doesn't replace one.", problem.Message);
    }

    [Fact]
    public void ADisposedDeviceEndsItsCapture()
    {
        using var game = StartOnMacOS();
        var path = Path.Combine(_folder, "Frame.gputrace");

        var output = game.SendCommand("capture-frame-of-disposed-device", path);

        Assert.Equal("done: The GPU device was disposed before the game drew a frame.", output);
        game.Step();
        Assert.False(Directory.Exists(path));
    }

    [Fact]
    public void ACaptureIsAGpuTrace()
    {
        using var game = StartOnMacOS();
        var path = Path.Combine(_folder, "Frame.trace");

        var problem = Assert.Throws<InvalidOperationException>(() => game.SendCommand("capture-frame", path));

        Assert.Equal($"'{path}' doesn't end with .gputrace, and Metal only writes a capture to a path that does.", problem.Message);
    }

    [Fact]
    public void AGameWithoutAGpuDeviceHasNoFrameToCapture()
    {
        using var game = Games.StartTestGame();

        var problem = Assert.Throws<InvalidOperationException>(() => game.SendCommand("capture-frame"));

        Assert.Equal("The game has no GPU device, so there's no frame of one to capture.", problem.Message);
    }

    private static GameDriver StartOnMacOS()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Frames are only captured with Metal on macOS for now");
        return Games.StartTestGame("gpu");
    }
}
