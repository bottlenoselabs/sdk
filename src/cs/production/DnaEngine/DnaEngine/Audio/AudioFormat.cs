// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     How a sample of sound is stored. A sample is one number for one channel, and the numbers have the byte order of the computer.
/// </summary>
[PublicAPI]
public enum AudioFormat
{
    /// <summary>It isn't known.</summary>
    Unknown = SDL_AudioFormat.SDL_AUDIO_UNKNOWN,

    /// <summary>A <see cref="byte" />, where 128 is silence.</summary>
    Unsigned8 = SDL_AudioFormat.SDL_AUDIO_U8,

    /// <summary>An <see cref="sbyte" />.</summary>
    Signed8 = SDL_AudioFormat.SDL_AUDIO_S8,

    /// <summary>A <see cref="short" />.</summary>
    Signed16 = SDL_AudioFormat.SDL_AUDIO_S16,

    /// <summary>An <see cref="int" />.</summary>
    Signed32 = SDL_AudioFormat.SDL_AUDIO_S32,

    /// <summary>A <see cref="float" /> from -1 to 1.</summary>
    Float32 = SDL_AudioFormat.SDL_AUDIO_F32
}
