// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.SDL;

#pragma warning disable CA1815

/// <summary>
///     Parameters for creating an <see cref="Application" />.
/// </summary>
[PublicAPI]
public sealed class ApplicationOptions : BaseOptions
{
    /// <summary>
    ///     Gets or sets the <see cref="ILoggerFactory" /> instance used for creating loggers. If <c>null</c>, nothing is
    ///     logged: pass a factory with a logging provider, such as the console one from the
    ///     <c>Microsoft.Extensions.Logging.Console</c> package, to see SDL's warnings and errors.
    /// </summary>
    public ILoggerFactory? LoggerFactory { get; set; }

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
    ///     and never came back, and where it was leased. It takes a stack trace for each lease, which is garbage in every frame: turn it off to
    ///     measure performance. If <c>null</c>: on in Debug builds of the application, and off otherwise.
    /// </summary>
    public bool? IsEnabledPoolLeakTracking { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether the application runs without showing any window or coming to the front, such as to test
    ///     it or take screenshots while someone uses the computer. Everything else works as usual: it updates, draws, and takes the events
    ///     that are pushed to it. Defaults to <c>true</c> if the <c>BOTTLENOSELABS_SDL_HIDDEN</c> environment variable is <c>1</c>, and
    ///     otherwise to <c>false</c>.
    /// </summary>
    public bool IsHidden { get; set; } = Environment.GetEnvironmentVariable("BOTTLENOSELABS_SDL_HIDDEN") == "1";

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
