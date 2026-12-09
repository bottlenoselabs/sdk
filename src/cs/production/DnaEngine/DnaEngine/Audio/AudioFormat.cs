// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum AudioFormat
{
    Unknown = SDL_AudioFormat.SDL_AUDIO_UNKNOWN,

    Unsigned8 = SDL_AudioFormat.SDL_AUDIO_U8,

    Signed8 = SDL_AudioFormat.SDL_AUDIO_S8,

    Signed16 = SDL_AudioFormat.SDL_AUDIO_S16,

    Signed32 = SDL_AudioFormat.SDL_AUDIO_S32,

    Float32 = SDL_AudioFormat.SDL_AUDIO_F32
}
