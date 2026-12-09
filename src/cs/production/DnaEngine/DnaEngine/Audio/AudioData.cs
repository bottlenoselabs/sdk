// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class AudioData : NativeHandle
{
    private readonly int _size;

    public AudioSpec Spec { get; }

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

    protected override void Dispose(bool isDisposing)
    {
        SDL_free((void*)Handle);
        base.Dispose(isDisposing);
    }
}
