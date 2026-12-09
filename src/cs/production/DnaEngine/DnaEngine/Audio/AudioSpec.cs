// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct AudioSpec(
    AudioFormat Format,
    int ChannelsCount,
    int Frequency)
{
    public int SampleSize => (int)((uint)Format & SDL_AUDIO_MASK_BITSIZE) / 8;

    public int FrameSize => SampleSize * ChannelsCount;

    internal AudioSpec(in SDL_AudioSpec spec)
        : this((AudioFormat)spec.format, spec.channels, spec.freq)
    {
    }

    internal SDL_AudioSpec ToNative()
    {
        return new SDL_AudioSpec { format = (SDL_AudioFormat)Format, channels = ChannelsCount, freq = Frequency };
    }
}
