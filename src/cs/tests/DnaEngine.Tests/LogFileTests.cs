// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class LogFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-logs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(LogLevel.Trace, "trce")]
    [InlineData(LogLevel.Debug, "dbug")]
    [InlineData(LogLevel.Information, "info")]
    [InlineData(LogLevel.Warning, "warn")]
    [InlineData(LogLevel.Error, "fail")]
    [InlineData(LogLevel.Critical, "crit")]
    public void AMessageHasItsTimeLevelAndCategory(LogLevel level, string levelName)
    {
        using var file = LogFile.Create(_directory, "Game");
        file.Write(level, "Game.Level", "The door is stuck.");

        Assert.Matches(@"^Game_\d{4}-\d\d-\d\d_\d\d-\d\d-\d\dZ_\d+\.log$", Path.GetFileName(file.FilePath));
        Assert.Matches($@"^\d\d:\d\d:\d\d\.\d\d\d {levelName} Game\.Level: The door is stuck\.$", Assert.Single(ReadLines(file)));
    }

    [Fact]
    public void LinesAfterTheFirstAreIndented()
    {
        using var file = LogFile.Create(_directory, "Game");
        file.Write(LogLevel.Error, "Game", "It failed:\r\nfirst\n\nsecond\n", new InvalidOperationException("Why."));

        var lines = ReadLines(file);
        Assert.EndsWith(" fail Game: It failed:", lines[0], StringComparison.Ordinal);
        Assert.Equal(["    first", string.Empty, "    second", "    System.InvalidOperationException: Why."], lines[1..]);
    }

    [Fact]
    public void TheHeaderIsFirstWithoutATime()
    {
        using var file = LogFile.Create(_directory, "Game");
        file.WriteHeader("Application: Game 1.0\nMemory: 1 MB");
        file.Write(LogLevel.Information, "Game", "Started.");

        var lines = ReadLines(file);
        Assert.Equal(["Application: Game 1.0", "Memory: 1 MB", string.Empty], lines[..3]);
        Assert.EndsWith(" info Game: Started.", lines[3], StringComparison.Ordinal);
    }

    [Fact]
    public void TextThatIsNotLatinIsWrittenAsItIs()
    {
        var message = string.Concat(Enumerable.Repeat("Żółć 日本語 🎮.", 1000));
        using var file = LogFile.Create(_directory, "Game");
        file.Write(LogLevel.Information, "Game", message);

        var line = Assert.Single(ReadLines(file));
        Assert.True(line.EndsWith($" info Game: {message}", StringComparison.Ordinal), "The text isn't as it was written.");
    }

    [Fact]
    public void TheFolderKeepsTheNewestFilesOfTheApplication()
    {
        Directory.CreateDirectory(_directory);
        var old = Enumerable.Range(1, 12).Select(day => $"Game_2020-01-{day:D2}_00-00-00Z_1.log").ToArray();

        string[] others = ["Game_notes.log", "Game_Two_2020-01-01_00-00-00Z_1.log", "Other_Game_2020-01-01_00-00-00Z_1.log", "Game.sav"];
        foreach (var name in old.Concat(others))
        {
            File.WriteAllText(Path.Combine(_directory, name), "Old.");
        }

        using var file = LogFile.Create(_directory, "Game");

        var kept = Directory.EnumerateFiles(_directory).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        string?[] expected = [.. old[3..], Path.GetFileName(file.FilePath), .. others];
        Assert.Equal(expected.Order(StringComparer.Ordinal), kept);
    }

    [Fact]
    public void TheFolderKeepsTheNewestCrashReportsOfTheApplication()
    {
        Directory.CreateDirectory(_directory);
        var old = Enumerable.Range(1, 12).Select(day => $"Game_2020-01-{day:D2}_00-00-00Z_1.ips").ToArray();
        foreach (var name in old)
        {
            File.WriteAllText(Path.Combine(_directory, name), "Old.");
        }

        using var file = LogFile.Create(_directory, "Game");

        var kept = Directory.EnumerateFiles(_directory, "*.ips").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(old[3..], kept);
    }

    [Fact]
    public void TheCrashWatcherAddsHowTheApplicationEndedAtTheApplicationsTime()
    {
        var start = Stopwatch.GetTimestamp() - (Stopwatch.Frequency * 3661);
        var file = LogFile.Create(_directory, "Game");
        file.Write(LogLevel.Information, "Game", "Playing.");
        file.Dispose();

        using (var watcherFile = LogFile.OpenToAppend(file.FilePath, start))
        {
            watcherFile.WriteEnding(LogLevel.Critical, "The application crashed. Why.\nHow.");
        }

        var lines = ReadLines(file);
        Assert.Equal(4, lines.Length);
        Assert.EndsWith(" info DnaEngine: The application exited.", lines[1], StringComparison.Ordinal);
        Assert.Matches(@"^01:01:0\d\.\d\d\d crit DnaEngine: The application crashed\. Why\.$", lines[2]);
        Assert.Equal("    How.", lines[3]);
    }

    [Fact]
    public void TwoInOneSecondHaveTheirOwnFiles()
    {
        using var first = LogFile.Create(_directory, "Game");
        using var second = LogFile.Create(_directory, "Game");
        first.Write(LogLevel.Information, "Game", "First.");
        second.Write(LogLevel.Information, "Game", "Second.");

        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.EndsWith("First.", Assert.Single(ReadLines(first)), StringComparison.Ordinal);
        Assert.EndsWith("Second.", Assert.Single(ReadLines(second)), StringComparison.Ordinal);
    }

    [Fact]
    public void AFullFileOnlyGetsAnUnhandledException()
    {
        using var file = LogFile.Create(_directory, "Game", maximumSize: 500);
        for (var i = 0; i < 100; i++)
        {
            file.Write(LogLevel.Warning, "Game", "The same thing in every frame.");
        }

        var lines = ReadLines(file);
        Assert.False(file.IsOpen);
        Assert.InRange(lines.Length, 2, 20);
        Assert.EndsWith(" warn Game: The same thing in every frame.", lines[^2], StringComparison.Ordinal);
        Assert.Contains(" warn DnaEngine: The log file is full.", lines[^1], StringComparison.Ordinal);

        file.WriteUnhandledException(new InvalidOperationException("Why it ended."));
        var linesAfter = ReadLines(file);
        Assert.Equal(lines.Length + 2, linesAfter.Length);
        Assert.EndsWith(" crit DnaEngine: Unhandled exception. The application ends.", linesAfter[^2], StringComparison.Ordinal);
        Assert.Equal("    System.InvalidOperationException: Why it ended.", linesAfter[^1]);
    }

    [Fact]
    public void TheLastLineSaysThatTheApplicationExited()
    {
        var file = LogFile.Create(_directory, "Game");
        file.Write(LogLevel.Information, "Game", "Playing.");
        file.Dispose();

        Assert.EndsWith(" info DnaEngine: The application exited.", ReadLines(file)[^1], StringComparison.Ordinal);

        file.Dispose();
        file.Write(LogLevel.Information, "Game", "Too late.");
        file.WriteUnhandledException(new InvalidOperationException("Too late."));
        Assert.Equal(2, ReadLines(file).Length);
    }

    [Fact]
    public void AnApplicationThatAnExceptionEndedDidNotExit()
    {
        var file = LogFile.Create(_directory, "Game");
        file.WriteUnhandledException(Throw());
        file.Dispose();

        var lines = ReadLines(file);
        Assert.EndsWith(" crit DnaEngine: Unhandled exception. The application ends.", lines[0], StringComparison.Ordinal);
        Assert.Equal("    System.InvalidOperationException: Why it ended.", lines[1]);
        Assert.Contains(lines, line => line.StartsWith("       at ", StringComparison.Ordinal) && line.Contains(nameof(Throw), StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("exited", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("file")]
    [InlineData("Microsoft's")]
    [InlineData("engine's")]
    public void MessagesMakeNoGarbage(string loggerFactory)
    {
        using var file = LogFile.Create(_directory, "Game");
        using var microsoftsFactory = LoggerFactory.Create(static _ => { });
        microsoftsFactory.AddProvider(file);
        using var historyProvider = new LogHistoryProvider(new LogHistory());
        using var enginesFactory = new EngineLoggerFactory([file, historyProvider]);
        var logger = loggerFactory switch
        {
            "Microsoft's" => microsoftsFactory.CreateLogger("Game"),
            "engine's" => enginesFactory.CreateLogger("Game"),
            _ => file.CreateLogger("Game")
        };
        const string Message = "A message of a frame, with more than Latin: 日本語.";

        WriteMany(logger, Message);
        var start = GC.GetAllocatedBytesForCurrentThread();
        WriteMany(logger, Message);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
        Assert.Equal(2000, ReadLines(file).Length);
    }

    [Fact]
    public void ThreadsDontMixTheirMessages()
    {
        using var file = LogFile.Create(_directory, "Game");
        var threads = Enumerable.Range(0, 8).Select(thread => new Thread(() =>
        {
            for (var i = 0; i < 250; i++)
            {
                file.Write(LogLevel.Information, "Game", string.Create(CultureInfo.InvariantCulture, $"Thread {thread} says {i}."));
            }
        })).ToArray();
        Array.ForEach(threads, static thread => thread.Start());
        Array.ForEach(threads, static thread => thread.Join());

        var messages = ReadLines(file).Select(line => MessageOfAThread().Match(line)).ToArray();
        Assert.All(messages, static message => Assert.True(message.Success));
        Assert.Equal(2000, messages.Select(static message => message.Value).Distinct().Count());
    }

    [Fact]
    public void TheLoggerOfMicrosoftsFactoryWritesWhatTheFactoryLetsThrough()
    {
        using var factory = LoggerFactory.Create(static _ => { });
        var before = factory.CreateLogger("Before");
        using var file = LogFile.Create(_directory, "Game");
        factory.AddProvider(file);
        var after = factory.CreateLogger("After");

        Log(before, LogLevel.Information, "From a logger that was there already.");
        Log(after, LogLevel.Debug, "Not this, unless the factory says so.");
        Log(after, LogLevel.Error, "From a new logger.", new InvalidOperationException("Why."));

        var lines = ReadLines(file);
        Assert.Equal(3, lines.Length);
        Assert.EndsWith(" info Before: From a logger that was there already.", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(" fail After: From a new logger.", lines[1], StringComparison.Ordinal);
        Assert.Equal("    System.InvalidOperationException: Why.", lines[2]);

        factory.Dispose();
        Assert.False(file.IsOpen);
    }

    [Fact]
    public void TheEnginesOwnFactoryWritesInformationAndMoreSevere()
    {
        using var file = LogFile.Create(_directory, "Game");
        var history = new LogHistory();
        using var historyProvider = new LogHistoryProvider(history);
        using var factory = new EngineLoggerFactory([file, historyProvider]);
        var logger = factory.CreateLogger("Game");
        Log(logger, LogLevel.Debug, "Not this.");
        Log(logger, LogLevel.Information, "This.");
        Log(logger, LogLevel.None, "Not this either.");
        Log(logger, LogLevel.Error, "And this.", new InvalidOperationException("Why."));

        Assert.False(logger.IsEnabled(LogLevel.Debug));
        var lines = ReadLines(file);
        Assert.EndsWith(" info Game: This.", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(" fail Game: And this.", lines[1], StringComparison.Ordinal);
        Assert.Equal("    System.InvalidOperationException: Why.", lines[2]);
        Assert.Equal(3, lines.Length);
        Assert.Equal(2, history.Count);
        Assert.Equal((LogLevel.Information, "Game", "This."), (history[0].Level, history[0].Category, history[0].Message));
        Assert.Equal("And this. InvalidOperationException: Why.", history[1].Message);
    }

    [Fact]
    public void AnApplicationWritesWhatItRunsOnAndWhatItLogs()
    {
        using var options = new ApplicationOptions { IsEnabledLogFile = true, LogDirectory = _directory };
        var game = new Game(options);
        Log(game.Logger, LogLevel.Warning, "The door is stuck.");
        Log(game.Logger, LogLevel.Debug, "Not this.");
        var path = game.LogFilePath;
        game.Dispose();

        Assert.Equal(_directory, Path.GetDirectoryName(path));
        Assert.StartsWith("DnaEngine.Tests_", Path.GetFileName(path), StringComparison.Ordinal);
        var lines = File.ReadAllLines(path!);
        string[] header = ["Application: DnaEngine.Tests ", "Started: ", "Engine: DNA Engine ", "Operating system: ", "Processor: ", "Memory: "];
        Assert.All(header.Zip(lines), static pair => Assert.StartsWith(pair.First, pair.Second, StringComparison.Ordinal));
        Assert.Equal(string.Empty, lines[header.Length]);
        Assert.Contains(" info DnaEngine: Memory budgets: ", lines[header.Length + 1], StringComparison.Ordinal);
        Assert.Contains(" info DnaEngine: CPU memory: ", lines[header.Length + 2], StringComparison.Ordinal);
        Assert.Contains(" info DnaEngine: GPU memory: ", lines[header.Length + 3], StringComparison.Ordinal);
        Assert.Contains(" info DnaEngine: Jobs: ", lines[header.Length + 4], StringComparison.Ordinal);
        Assert.EndsWith(" warn bottlenoselabs.DnaEngine.Application: The door is stuck.", lines[header.Length + 5], StringComparison.Ordinal);
        Assert.EndsWith(" info DnaEngine: The application exited.", lines[header.Length + 6], StringComparison.Ordinal);
        Assert.Equal(header.Length + 7, lines.Length);
    }

    [Fact]
    public void AnApplicationAddsTheFileAndItsHistoryToItsLoggerFactory()
    {
        using var factory = new ListLoggerFactory();
        using var options = new ApplicationOptions { LoggerFactory = factory, IsEnabledLogFile = true, LogDirectory = _directory };
        using var game = new Game(options);

        Assert.Collection(
            factory.Providers,
            provider => Assert.Equal(game.LogFilePath, Assert.IsType<LogFile>(provider).FilePath),
            provider => Assert.IsType<LogHistoryProvider>(provider));
        Assert.Empty(factory.Messages);
    }

    [Fact]
    public void AnApplicationKeepsWhatItLogsAndTheCommandsThatAreTypedInItsHistory()
    {
        using var options = new ApplicationOptions { IsEnabledLogFile = true, LogDirectory = _directory };
        var game = new Game(options);
        Log(game.Logger, LogLevel.Warning, "The door is stuck.");
        Log(game.Logger, LogLevel.Debug, "Not this.");
        var result = game.RunCommand("open door");
        var path = game.LogFilePath!;
        var history = game.LogHistory;
        game.Dispose();

        Assert.True(result.IsProblem);
        Assert.Equal("There's no command named 'open'. Type help to see them.", result.Problem.Message);
        Assert.Equal(
            [
                (LogLevel.Warning, "bottlenoselabs.DnaEngine.Application", "The door is stuck."),
                (LogLevel.Information, "Command", "> open door"),
                (LogLevel.Warning, "Command", result.Problem.Message)
            ],
            Enumerable.Range(0, history.Count).Select(i => (history[i].Level, history[i].Category, history[i].Message)));

        var lines = File.ReadAllLines(path);
        Assert.Contains(lines, static line => line.EndsWith(" info Command: > open door", StringComparison.Ordinal));
        Assert.Contains(lines, static line => line.EndsWith(" warn Command: There's no command named 'open'. Type help to see them.", StringComparison.Ordinal));
    }

    [Fact]
    public void AnApplicationHasNoFileWhenItsOff()
    {
        using var options = new ApplicationOptions { IsEnabledLogFile = false, LogDirectory = _directory };
        using var game = new Game(options);

        Assert.Null(game.LogFilePath);
        Assert.False(Directory.Exists(_directory));
    }

    [Fact]
    public void AnApplicationGoesOnWithoutAFileThatCantBeCreated()
    {
        Directory.CreateDirectory(_directory);
        var notAFolder = Path.Combine(_directory, "File");
        File.WriteAllText(notAFolder, "Not a folder.");
        using var factory = new ListLoggerFactory();
        using var options = new ApplicationOptions { LoggerFactory = factory, IsEnabledLogFile = true, LogDirectory = Path.Combine(notAFolder, "Logs") };
        using var game = new Game(options);

        Assert.Null(game.LogFilePath);
        Assert.IsType<LogHistoryProvider>(Assert.Single(factory.Providers));
        Assert.StartsWith("The log file couldn't be created.", Assert.Single(factory.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void TheUsersFolderIsWhereTheOperatingSystemHasIt()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string root;
        if (OperatingSystem.IsWindows())
        {
            root = Environment.GetEnvironmentVariable("APPDATA")!;
        }
        else if (OperatingSystem.IsMacOS())
        {
            root = Path.Combine(home, "Library", "Application Support");
        }
        else
        {
            root = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } data ? data : Path.Combine(home, ".local", "share");
        }

        Assert.Equal(Path.Combine(root, "Studio", "Game"), Application.GetUserDirectory("Studio", "Game"));
        Assert.Equal(Path.Combine(root, "Game"), Application.GetUserDirectory(null, "Game"));
    }

    [Theory]
    [InlineData("My Game", "My Game")]
    [InlineData(" Game: Part 2? ", "Game_ Part 2_")]
    [InlineData("A/B\\C", "A_B_C")]
    [InlineData("Studio Inc.", "Studio Inc")]
    [InlineData("...", "Application")]
    public void NamesOfFoldersAndFilesAreTheSameOnEveryOperatingSystem(string name, string fileName)
    {
        Assert.Equal(fileName, Application.ToFileName(name));
    }

    private static string[] ReadLines(LogFile file)
    {
        using var stream = new FileStream(file.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.None)[..^1];
    }

    private static void WriteMany(ILogger logger, string message)
    {
        for (var i = 0; i < 1000; i++)
        {
            logger.Log(LogLevel.Warning, default, message, null, static (state, _) => state);
        }
    }

    private static void Log(
        ILogger logger,
        LogLevel level,
        string message,
        Exception? exception = null)
    {
        logger.Log(level, default, message, exception, static (state, _) => state);
    }

    private static InvalidOperationException Throw()
    {
        try
        {
            throw new InvalidOperationException("Why it ended.");
        }
        catch (InvalidOperationException e)
        {
            return e;
        }
    }

    [GeneratedRegex(@"^\d\d:\d\d:\d\d\.\d\d\d info Game: Thread \d says \d+\.$")]
    private static partial Regex MessageOfAThread();

    private sealed class Game(ApplicationOptions options) : Application(options);
}
