// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Sound that's loaded, from <see cref="NativeFileSystem.TryLoadAudio" />. Put it into an <see cref="AudioStream" /> to play it.
/// </summary>
[PublicAPI]
public sealed unsafe class AudioData : NativeHandle
{
    private readonly int _size;

    /// <summary>
    ///     Gets what the sound is made of.
    /// </summary>
    public AudioSpec Spec { get; }

    /// <summary>
    ///     Gets the samples, frame by frame. Don't use them after the sound is disposed.
    /// </summary>
    public ReadOnlySpan<byte> Bytes => Handle == IntPtr.Zero ? default : new ReadOnlySpan<byte>((void*)Handle, _size);

    internal AudioData(
        AudioSpec spec,
        byte* data,
        int size)
        : base((IntPtr)data)
    {
        Spec = spec;
        _size = size;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        SDL_free((void*)Handle);
        base.Dispose(isDisposing);
    }
}
