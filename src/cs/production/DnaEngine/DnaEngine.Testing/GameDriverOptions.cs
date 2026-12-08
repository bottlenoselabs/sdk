// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     Parameters for starting a game with a <see cref="GameDriver" />.
/// </summary>
[PublicAPI]
public sealed class GameDriverOptions
{
    /// <summary>
    ///     Gets the game's command line arguments.
    /// </summary>
    public IList<string> Arguments { get; init; } = [];

    /// <summary>
    ///     Gets environment variables for the game, on top of this process's own. <c>null</c> removes one.
    /// </summary>
    public IDictionary<string, string?> Environment { get; init; } = new Dictionary<string, string?>();

    /// <summary>
    ///     Gets the folder the game starts in. If <c>null</c>, this process's own.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    ///     Gets the seed of the game's <c>Application.Random</c>, so that a test that uses it goes the same way each time. Defaults to 0. A
    ///     replay of input has the recorded run's instead: see <see cref="ReplayInputPath" />.
    /// </summary>
    public long RandomSeed { get; init; }

    /// <summary>
    ///     Gets a recording of input for the game to replay, from a run with <c>ApplicationOptions.IsRecordingInput</c>, such as a play test
    ///     that went wrong. Until it ends, each frame that steps has the time and the input of a frame of the recording: see
    ///     <see cref="GameDriver.Replay" />. If <c>null</c>, which it is at first, the game replays nothing.
    /// </summary>
    public string? ReplayInputPath { get; init; }

    /// <summary>
    ///     Gets the time that passes in the game with each frame, however long the frame really takes. Defaults to 1/60 of a second.
    /// </summary>
    public TimeSpan FrameTime { get; init; } = TimeSpan.FromSeconds(1.0 / 60);

    /// <summary>
    ///     Gets how long the game can take to start, or to do one thing, before it's stopped and a <see cref="TimeoutException" /> is thrown.
    ///     Defaults to a minute. Use <see cref="Timeout.InfiniteTimeSpan" /> to debug the game.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);
}
