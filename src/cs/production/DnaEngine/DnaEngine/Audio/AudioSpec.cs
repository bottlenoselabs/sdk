// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What sound is made of.
/// </summary>
/// <param name="Format">How a sample is stored.</param>
/// <param name="ChannelsCount">The number of channels, such as 1 for mono, and 2 for stereo, where the left one comes first.</param>
/// <param name="Frequency">The number of samples in a second, for each channel.</param>
[PublicAPI]
public readonly record struct AudioSpec(
    AudioFormat Format,
    int ChannelsCount,
    int Frequency)
{
    /// <summary>
    ///     Gets the number of bytes of a sample.
    /// </summary>
    public int SampleSize => (int)((uint)Format & SDL_AUDIO_MASK_BITSIZE) / 8;

    /// <summary>
    ///     Gets the number of bytes of a frame, which is a sample for each channel.
    /// </summary>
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
