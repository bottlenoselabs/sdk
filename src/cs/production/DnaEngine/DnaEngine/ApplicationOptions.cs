// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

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

    /// <inheritdoc />
    protected override void OnReset()
    {
    }
}
