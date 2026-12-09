// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

/// <summary>
///     Parameters for creating an <see cref="Application" />.
/// </summary>
[PublicAPI]
public sealed class ApplicationOptions : BaseOptions
{
    /// <summary>
    ///     The environment variable that turns <see cref="IsRecordingInput" /> on, with <c>1</c>.
    /// </summary>
    internal const string RecordInputVariable = "BOTTLENOSELABS_DNAENGINE_RECORD_INPUT";

    /// <summary>
    ///     The environment variable with a recording to replay: <see cref="ReplayInputPath" />.
    /// </summary>
    internal const string ReplayInputVariable = "BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT";

    /// <summary>
    ///     The environment variable with the seed of <see cref="Application.Random" />: <see cref="RandomSeed" />.
    /// </summary>
    internal const string RandomSeedVariable = "BOTTLENOSELABS_DNAENGINE_RANDOM_SEED";

    internal const string JobWorkerThreadsVariable = "BOTTLENOSELABS_DNAENGINE_JOB_WORKER_THREADS";

    internal const string BackgroundJobThreadsVariable = "BOTTLENOSELABS_DNAENGINE_BACKGROUND_JOB_THREADS";

    /// <summary>
    ///     Gets or sets the <see cref="ILoggerFactory" /> instance used for creating loggers. If <c>null</c>, what's logged is only in the
    ///     log file: pass a factory with a logging provider, such as the console one from the
    ///     <c>Microsoft.Extensions.Logging.Console</c> package, to see SDL's warnings and errors while the application runs. The log file
    ///     is added to it, so it has what the factory's own loggers log too. See <see cref="IsEnabledLogFile" />.
    /// </summary>
    public ILoggerFactory? LoggerFactory { get; set; }

    /// <summary>
    ///     Gets or sets whether the application writes what it logs to a file, one for each time it runs, with what it runs on at the start
    ///     and the exception that ends it, if one does. It's for finding out what happened on someone else's computer, such as in a play
    ///     test. If <c>null</c>: on, except while a test runs the application. <see cref="Application.LogFilePath" /> is the file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The file has what <see cref="LoggerFactory" /> lets through, so by default what's <see cref="LogLevel.Information" /> and more
    ///         severe, also without one. The folder keeps the files of the last 10 runs.
    ///     </para>
    /// </remarks>
    public bool? IsEnabledLogFile { get; set; }

    /// <summary>
    ///     Gets or sets whether a dialog tells the player that the application has to close, when an exception that nothing catches ends it,
    ///     with the error and a button that shows the folder of the log file. Defaults to <c>true</c>. It's never shown while the application is
    ///     hidden, as when a test runs it, or with SDL's dummy video driver.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         It's only shown for an exception on the application's own thread, the one that runs it. After the player closes it, the
    ///         application ends with exit code 70, so that the operating system doesn't also say that it crashed. Handlers of
    ///         <see cref="AppDomain.UnhandledException" /> that were added after the application was created don't run then: add them before.
    ///     </para>
    /// </remarks>
    public bool IsEnabledCrashDialog { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether what the player does is recorded, so that the run can be replayed: the events of the player's keyboards, mice,
    ///     touch screens, pens, joysticks and gamepads, and of what the player does to the windows, and the time of each frame. The recording is
    ///     next to the log file, and the folder keeps those of the last 10 runs. A run that replays one, with <see cref="ReplayInputPath" />,
    ///     isn't recorded. Defaults to <c>true</c> if the environment variable <c>BOTTLENOSELABS_DNAENGINE_RECORD_INPUT</c> is <c>1</c>;
    ///     otherwise, <c>false</c>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A recording stops after 15 minutes of the application's time, or at 64 MB, so that it doesn't fill the player's disk. A replay goes
    ///         as the recorded run did if the application only gets its input from the engine, its random numbers from
    ///         <see cref="Application.Random" />, and its time from <see cref="Application.OnUpdate" />. See <see cref="ReplayInputPath" />.
    ///     </para>
    /// </remarks>
    public bool IsRecordingInput { get; set; } = Environment.GetEnvironmentVariable(RecordInputVariable) == "1";

    /// <summary>
    ///     Gets or sets a recording to replay, from <see cref="IsRecordingInput" />: until it ends, the application gets its input and the time
    ///     of each frame from the recording, and not from the computer it runs on. After that, it's of whoever runs it. If <c>null</c>, which
    ///     it is unless the environment variable <c>BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT</c> has one, there's no replay. If it's not a
    ///     recording that can be replayed, <see cref="Application.Run" /> throws.
    /// </summary>
    public string? ReplayInputPath { get; set; } =
        Environment.GetEnvironmentVariable(ReplayInputVariable) is { Length: > 0 } path ? path : null;

    /// <summary>
    ///     Gets or sets the seed of <see cref="Application.Random" />, such as to make a world again that was made of random numbers. If
    ///     <c>null</c>, which it is unless the environment variable <c>BOTTLENOSELABS_DNAENGINE_RANDOM_SEED</c> has one, it's different in each
    ///     run. A replay of input has the recorded run's instead, and a test the one that it starts the application with, which is the same each
    ///     time.
    /// </summary>
    public long? RandomSeed { get; set; } =
        long.TryParse(Environment.GetEnvironmentVariable(RandomSeedVariable), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
            ? seed
            : null;

    public int? JobWorkerThreadCount { get; set; } = GetCount(Environment.GetEnvironmentVariable(JobWorkerThreadsVariable));

    public int? BackgroundJobThreadCount { get; set; } = GetCount(Environment.GetEnvironmentVariable(BackgroundJobThreadsVariable));

    /// <summary>
    ///     Gets or sets the folder for the log files. If <c>null</c>: <c>Logs</c> in the application's folder for the user who runs it, which
    ///     is named after the project's <c>Company</c>, if it has one, and its <c>Product</c>. That's in <c>%APPDATA%</c> on Windows,
    ///     <c>~/Library/Application Support</c> on macOS, and <c>~/.local/share</c> on Linux.
    /// </summary>
    public string? LogDirectory { get; set; }

    /// <summary>
    ///     Gets or sets the folder with the cooked assets. If <c>null</c>: the project's <c>Assets/Cooked</c> folder in Debug
    ///     builds of games made with <c>bottlenoselabs.Sdk.GameApp</c>, and otherwise the <c>Assets</c> folder next to the
    ///     application. See <see cref="Assets" />.
    /// </summary>
    public string? AssetsDirectory { get; set; }

    /// <summary>
    ///     Gets or sets whether assets that change while the application runs are reloaded. If <c>null</c>: on when the assets
    ///     are loaded from the project's <c>Assets/Cooked</c> folder, as in Debug builds of games made with
    ///     <c>bottlenoselabs.Sdk.GameApp</c>, and off otherwise.
    /// </summary>
    public bool? IsEnabledAssetHotReload { get; set; }

    /// <summary>
    ///     Gets or sets whether the application's own pools, such as those of command buffers and render passes, log what was leased from them
    ///     and never came back, and where it was leased. Defaults to <c>false</c>: it takes a stack trace for each lease, which is garbage in
    ///     every frame, so turn it on only to find a leak.
    /// </summary>
    public bool IsEnabledPoolLeakTracking { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether the application runs without showing any window or coming to the front, such as to test
    ///     it or take screenshots while someone uses the computer. Everything else works as usual: it updates, draws, and takes the events
    ///     that are pushed to it. Defaults to <c>true</c> if the <c>BOTTLENOSELABS_DNAENGINE_HIDDEN</c> environment variable is <c>1</c>, and
    ///     otherwise to <c>false</c>.
    /// </summary>
    public bool IsHidden { get; set; } = Environment.GetEnvironmentVariable("BOTTLENOSELABS_DNAENGINE_HIDDEN") == "1";

    /// <summary>
    ///     Gets or sets the commands that the application runs when it starts, after <see cref="Application.OnStart" /> and before its first
    ///     frame, each as a line typed in the developer menu's console, such as <c>speed 0.5</c>: see <see cref="Application.Commands" />.
    ///     Defaults to the one after each <c>--command</c> on the application's command line, such as <c>--command "speed 0.5"</c>. A replay of
    ///     input runs the recorded run's instead, so that it goes as the run did.
    /// </summary>
    public IReadOnlyList<string> StartCommands { get; set; } = GetStartCommands(Environment.GetCommandLineArgs());

    /// <summary>
    ///     Gets or sets the least severe of SDL's own log messages to log, through loggers named <c>SDL.&lt;category&gt;</c>,
    ///     such as <c>SDL.Video</c>. Defaults to <see cref="LogLevel.Warning" />: SDL's warnings and errors.
    ///     <see cref="LogLevel.Debug" /> shows what SDL does as it starts, such as which video and render backends it chose.
    ///     The <c>SDL_LOGGING</c> environment variable, SDL's own setting, wins over this one when it's set.
    /// </summary>
    public LogLevel SdlLogLevel { get; set; } = LogLevel.Warning;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ApplicationOptions" /> class.
    /// </summary>
    /// <param name="allocator">
    ///     The allocator to use for temporary interoperability allocations. If <c>null</c>, a
    ///     <see cref="ArenaNativeAllocator" /> is used with a capacity of 1 KB.
    /// </param>
    public ApplicationOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
        LoggerFactory ??= NullLoggerFactory.Instance;
    }

    /// <summary>
    ///     Gets the commands of a command line: the argument after each <c>--command</c>, or what's after <c>--command=</c>.
    /// </summary>
    /// <param name="arguments">The command line's arguments.</param>
    /// <returns>The commands, in order.</returns>
    internal static ImmutableArray<string> GetStartCommands(ReadOnlySpan<string> arguments)
    {
        const string option = "--command";
        var commands = ImmutableArray.CreateBuilder<string>();
        for (var i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            if (argument == option && i + 1 < arguments.Length)
            {
                commands.Add(arguments[++i]);
            }
            else if (argument.StartsWith(option + "=", StringComparison.Ordinal))
            {
                commands.Add(argument[(option.Length + 1)..]);
            }
        }

        return commands.ToImmutable();
    }

    private static int? GetCount(string? text)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count > 0 ? count : null;
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
    }
}
