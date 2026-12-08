// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     A recording of what a player does in a game, and its replay, as of a play test that went wrong.
/// </summary>
public sealed class InputRecordingTests : IDisposable
{
    private static readonly TimeSpan FrameTime = TimeSpan.FromSeconds(1.0 / 60);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-input-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AReplayDoesWhatThePlayerDid()
    {
        string path;
        string logPath;
        string events;
        string time;
        string random;
        using (var game = Record(randomSeed: 12345))
        {
            path = game.SendCommand("input-recording");
            logPath = game.SendCommand("log-file");
            Play(game);
            events = game.SendCommand("events");
            time = game.SendCommand("time");
            random = game.SendCommand("random");
        }

        // Next to the log file
        Assert.Equal(Path.ChangeExtension(logPath, ".dnainput"), path);
        Assert.Contains(
            ReadLines(logPath),
            line => line.EndsWith($" info DnaEngine: Input is recorded to \"{Path.GetFileName(path)}\", for at most 15 minutes.", StringComparison.Ordinal));

        // With the same times, events, and random numbers, also of what the game asked of the mouse and the clipboard
        using var replay = Replay(path);
        var replayLogPath = replay.SendCommand("log-file");
        Assert.True(replay.IsReplayingInput);
        var frameCount = replay.Replay();
        Assert.False(replay.IsReplayingInput);
        Assert.Equal(time, replay.SendCommand("time"));
        Assert.Equal(int.Parse(time.Split(' ')[0], CultureInfo.InvariantCulture), frameCount);
        Assert.Equal(events, replay.SendCommand("events"));
        Assert.Equal(random, replay.SendCommand("random"));
        Assert.StartsWith("12345 ", random, StringComparison.Ordinal);
        Assert.Contains("polled 10,20 Copied ✓ ", events, StringComparison.Ordinal);

        // Then the game is the test's again
        replay.KeyDown(KeyboardKey.A);
        replay.Step();
        Assert.Contains("key down A", replay.SendCommand("events").Split('\n'));
        var lines = ReadLines(replayLogPath);
        var seconds = (FrameTime * frameCount).TotalSeconds.ToString("0.##", CultureInfo.InvariantCulture);
        Assert.Contains(lines, line => line.Contains($" info DnaEngine: Input is replayed from a recording of {frameCount} frames and {seconds} s, made ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith($" info DnaEngine: The replay ended after {frameCount} frames and {seconds} s.", StringComparison.Ordinal));
    }

    [Fact]
    public void AReplayCanGoFrameByFrame()
    {
        string path;
        using (var game = Record())
        {
            path = game.SendCommand("input-recording");
            game.Step();
            game.Press(KeyboardKey.A);
        }

        // Each step is a frame of the recording, until it ends: then the test's own. The first has what happens as the window opens
        using var replay = Replay(path);
        replay.Step();
        replay.SendCommand("events");
        replay.Step();
        Assert.Equal("key down A", replay.SendCommand("events"));
        Assert.True(replay.IsReplayingInput);
        replay.Step();
        Assert.Equal("key up A", replay.SendCommand("events"));
        Assert.False(replay.IsReplayingInput);
        Assert.Throws<InvalidOperationException>(() => replay.Replay());
        replay.Step();
        Assert.Equal("4 0.067", replay.SendCommand("time"));
    }

    [Fact]
    public async Task AReplayThatSomeoneWatchesGoesAtThePaceOfTheRecording()
    {
        // Of 2 seconds, after which the player closed the game
        string path;
        string recordingLogPath;
        using (var game = Record())
        {
            path = game.SendCommand("input-recording");
            recordingLogPath = game.SendCommand("log-file");
            game.Step(120);
            game.CloseWindow();
            Assert.Equal(0, game.WaitForExit());
        }

        // Without a test, as someone runs the game to watch it. Hidden all the same, as tests run while people work
        var gamePath = Games.GetPath("DnaEngine.Testing.Tests.Game");
        var isAssembly = Path.GetExtension(gamePath) == ".dll";
        var startInfo = new ProcessStartInfo(isAssembly ? "dotnet" : gamePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (isAssembly)
        {
            startInfo.ArgumentList.Add(gamePath);
        }

        startInfo.ArgumentList.Add("renderer");
        startInfo.Environment.Remove("BOTTLENOSELABS_DNAENGINE_RECORD_INPUT");
        startInfo.Environment["BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT"] = path;
        startInfo.Environment["BOTTLENOSELABS_DNAENGINE_HIDDEN"] = "1";
        startInfo.Environment["DNAENGINE_TESTS_LOG_DIRECTORY"] = _directory;
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            timeout.CancelAfter(TimeSpan.FromMinutes(1));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
        }

        Assert.True(process.ExitCode == 0, $"{await output}\n{await errors}");

        // From when it started to replay until the replayed close, by the times in its log file
        var lines = ReadLines(Directory.GetFiles(_directory, "*.log").Single(logPath => logPath != recordingLogPath));
        var replayTime = GetTime(lines, " info DnaEngine: The application exited.") - GetTime(lines, " info DnaEngine: Input is replayed from ");
        Assert.True(replayTime >= FrameTime * 119, $"The replay took {replayTime.TotalSeconds} s:\n{string.Join('\n', lines)}");
    }

    [Fact]
    public void AReplayHasTheExceptionThatEndedThePlayTest()
    {
        string path;
        using (var game = Record())
        {
            path = game.SendCommand("input-recording");
            game.Step();
            game.KeyDown(KeyboardKey.Delete);
            var exception = Assert.Throws<InvalidOperationException>(() => game.Step());
            Assert.Contains("exit code 70", exception.Message, StringComparison.Ordinal);
        }

        using var replay = Replay(path);
        var logPath = replay.SendCommand("log-file");
        var replayException = Assert.Throws<InvalidOperationException>(() => replay.Replay());

        // The test game's own, after the engine wrote the exception
        Assert.Contains("exit code 70", replayException.Message, StringComparison.Ordinal);
        var lines = ReadLines(logPath);
        var index = Array.FindIndex(lines, static line => line.EndsWith(" crit DnaEngine: Unhandled exception. The application ends.", StringComparison.Ordinal));
        Assert.True(index >= 0, string.Join('\n', lines));
        Assert.Equal("    System.NotSupportedException: This game throws.", lines[index + 1]);
    }

    [Fact]
    public void ARecordingStopsAfter15MinutesOfTheGamesTime()
    {
        string path;
        string logPath;
        using (var game = Record(TimeSpan.FromMinutes(1)))
        {
            path = game.SendCommand("input-recording");
            logPath = game.SendCommand("log-file");
            game.Step(20);
            Assert.False(game.HasExited);
        }

        Assert.Contains(ReadLines(logPath), static line => line.EndsWith(" info DnaEngine: The input recording stopped after 15 minutes.", StringComparison.Ordinal));
        using var replay = Replay(path);
        Assert.Equal(15, replay.Replay());
        Assert.Equal("15 900", replay.SendCommand("time"));
    }

    [Fact]
    public void RecordingAndReplayingMakeNoGarbage()
    {
        // As a player plays: a frame with the mouse moving, and a frame without
        string path;
        using (var game = Record())
        {
            path = game.SendCommand("input-recording");
            game.WindowId = game.GetWindows()[0].Id;
            game.SendCommand("without-mouse-moves");

            // With enough frames for the replay to stop making .NET's own garbage too
            var sizes = new List<long>();
            do
            {
                var start = long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
                for (var i = 0; i < 50; i++)
                {
                    game.MoveMouse(i, i);
                    game.Step(2);
                }

                sizes.Add(long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture) - start);
            }
            while ((sizes[^1] >= 100 || sizes.Count < 15) && sizes.Count < 30);

            // Less than a byte a frame: what's left is of the commands that ask for it
            Assert.True(sizes[^1] < 100, $"Bytes for each 100 frames that are recorded: {string.Join(", ", sizes)}");
        }

        // Not to its end, which makes garbage of its own
        using var replay = Replay(path);
        replay.SendCommand("without-mouse-moves");
        var replayedSizes = new List<long>();
        do
        {
            var start = long.Parse(replay.SendCommand("allocated"), CultureInfo.InvariantCulture);
            replay.Step(100);
            replayedSizes.Add(long.Parse(replay.SendCommand("allocated"), CultureInfo.InvariantCulture) - start);
        }
        while (replayedSizes[^1] >= 100 && replayedSizes.Count < 12);

        Assert.True(replayedSizes[^1] < 100, $"Bytes for each 100 frames that are replayed: {string.Join(", ", replayedSizes)}");
    }

    [Fact]
    public void CommandsOfTheCommandLineRunAfterTheGameStartsAndAReplayRunsThoseOfTheRecording()
    {
        // As a play test that starts where it's needed: before the first frame, and logged with what they say
        string path;
        string logPath;
        using (var game = Record(commands: ["without-mouse-moves", "echo \"Grüße ✓\""]))
        {
            path = game.SendCommand("input-recording");
            logPath = game.SendCommand("log-file");
            game.WindowId = game.GetWindows()[0].Id;
            game.MoveMouse(10, 20);
            game.Step();
            Assert.DoesNotContain("mouse move", game.SendCommand("events"), StringComparison.Ordinal);
        }

        var lines = ReadLines(logPath);
        Assert.Contains(lines, static line => line.EndsWith(" info Command: > without-mouse-moves", StringComparison.Ordinal));
        Assert.Contains(lines, static line => line.EndsWith(" info Command: > echo \"Grüße ✓\"", StringComparison.Ordinal));
        Assert.Contains(lines, static line => line.EndsWith(" info Command: Grüße ✓", StringComparison.Ordinal));

        // Those of the recording, not its own, so that it goes as the run did: the mouse moves of the recording aren't written down
        using var replay = Replay(path, commands: ["echo \"Not this one.\""]);
        var replayLogPath = replay.SendCommand("log-file");
        replay.Replay();
        Assert.DoesNotContain("mouse move", replay.SendCommand("events"), StringComparison.Ordinal);
        var replayLines = ReadLines(replayLogPath);
        Assert.Contains(replayLines, static line => line.EndsWith(" info Command: > without-mouse-moves", StringComparison.Ordinal));
        Assert.DoesNotContain(replayLines, static line => line.Contains("Not this one.", StringComparison.Ordinal));
    }

    // Of all that's recorded, each in its own frame
    private static void Play(GameDriver game)
    {
        game.Step();
        game.MoveMouse(10, 20);
        game.Step();
        game.SetClipboardText("Copied ✓");
        game.Press(KeyboardKey.P);
        game.Click(30, 40);
        game.Scroll(2);
        game.Step();
        game.Press(KeyboardKey.LeftShift, KeyboardKey.A);
        Assert.StartsWith("False True", game.SendCommand("start-text"), StringComparison.Ordinal);
        game.Step();
        game.TypeText("Grüße, 日本");
        game.Tap(50, 60);
        game.MovePen(5, 6);
        game.SetPenAxis(PenAxis.Pressure, 0.5f);
        game.Step();

        var gamepad = game.ConnectGamepad();
        var joystick = game.ConnectJoystick(axesCount: 2, buttonsCount: 3, hatsCount: 1);
        game.Step();
        gamepad.Press(GamepadButton.South);
        gamepad.MoveLeftStick(0.5f, -1);
        gamepad.PullLeftTrigger(0.5f);
        joystick.ButtonDown(1);
        joystick.MoveAxis(0, -0.5f);
        joystick.MoveHat(0, JoystickHat.Up);
        game.Step();
        joystick.Disconnect();
        gamepad.Disconnect();
        game.Step();

        game.ResizeWindow(400, 300);
        game.Step();
        game.Press(KeyboardKey.P);
        game.Step(10);
    }

    // Since the game started, at the start of the line with the text
    private static TimeSpan GetTime(string[] lines, string text)
    {
        var line = lines.First(line => line.Contains(text, StringComparison.Ordinal));
        return TimeSpan.ParseExact(line[..12], @"hh\:mm\:ss\.fff", CultureInfo.InvariantCulture);
    }

    // While the game runs
    private static string[] ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n');
    }

    // Each command after --command
    private static string[] GetArguments(string[]? commands)
    {
        return ["renderer", .. (commands ?? []).SelectMany(static command => new[] { "--command", command })];
    }

    private GameDriver Record(
        TimeSpan? frameTime = null,
        long randomSeed = 0,
        string[]? commands = null)
    {
        var options = new GameDriverOptions
        {
            Arguments = GetArguments(commands),
            Environment =
            {
                ["BOTTLENOSELABS_DNAENGINE_RECORD_INPUT"] = "1",
                ["DNAENGINE_TESTS_LOG_DIRECTORY"] = _directory
            },
            FrameTime = frameTime ?? FrameTime,
            RandomSeed = randomSeed
        };
        return GameDriver.Start(Games.GetPath("DnaEngine.Testing.Tests.Game"), options);
    }

    private GameDriver Replay(string path, string[]? commands = null)
    {
        var options = new GameDriverOptions
        {
            Arguments = GetArguments(commands),
            Environment = { ["DNAENGINE_TESTS_LOG_DIRECTORY"] = _directory },
            ReplayInputPath = path
        };
        return GameDriver.Start(Games.GetPath("DnaEngine.Testing.Tests.Game"), options);
    }
}
