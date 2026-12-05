// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Puts more sound into a stream, at the moment that it's needed.
/// </summary>
/// <param name="stream">The stream.</param>
/// <param name="neededSize">The number of bytes to put. With less, the rest is silent, and what's too much is played later.</param>
/// <param name="totalSize">The number of bytes that are about to be played, with those that the stream already has.</param>
/// <remarks>
///     <para>
///         It's called on another thread than the rest of the game, so be careful with what both use. Be quick too: the sound stops for a moment
///         if it isn't there in time.
///     </para>
/// </remarks>
public delegate void AudioStreamCallback(
    AudioStream stream,
    int neededSize,
    int totalSize);
