// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class AudioStream : NativeHandleTyped<SDL_AudioStream>
{
    private readonly AudioStreamCallback? _callback;
    private GCHandle _callbackHandle;

    public AudioSpec Spec { get; }

    public int QueuedSize
    {
        get
        {
            var size = SDL_GetAudioStreamQueued(HandleTyped);
            if (size < 0)
            {
                Error.NativeFunctionFailed(nameof(SDL_GetAudioStreamQueued), isExceptionThrown: true);
            }

            return size;
        }
    }

    public float Gain
    {
        get => SDL_GetAudioStreamGain(HandleTyped);
        set
        {
            if (!SDL_SetAudioStreamGain(HandleTyped, value))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetAudioStreamGain), isExceptionThrown: true);
            }
        }
    }

    internal AudioStream(
        SDL_AudioStream* handle,
        AudioSpec spec,
        AudioStreamCallback? callback)
        : base(handle)
    {
        Spec = spec;
        _callback = callback;
        if (callback == null)
        {
            return;
        }

        _callbackHandle = GCHandle.Alloc(this);
        var isSuccess = SDL_SetAudioStreamGetCallback(
            handle, new SDL_AudioStreamCallback(&OnNeeded), (void*)GCHandle.ToIntPtr(_callbackHandle));
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetAudioStreamGetCallback), isExceptionThrown: true);
        }
    }

    public void Resume()
    {
        if (!SDL_ResumeAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ResumeAudioStreamDevice), isExceptionThrown: true);
        }
    }

    public void Pause()
    {
        if (!SDL_PauseAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_PauseAudioStreamDevice), isExceptionThrown: true);
        }
    }

    public void Put<T>(ReadOnlySpan<T> samples)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(samples);
        fixed (byte* bytesPointer = bytes)
        {
            if (!SDL_PutAudioStreamData(HandleTyped, bytesPointer, bytes.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_PutAudioStreamData), isExceptionThrown: true);
            }
        }
    }

    public void PutChannels(params ReadOnlySpan<ReadOnlyMemory<byte>> channels)
    {
        if (channels.Length != Spec.ChannelsCount)
        {
            throw new ArgumentException($"There are {channels.Length} channels, but the stream has {Spec.ChannelsCount}.", nameof(channels));
        }

        var size = 0;
        foreach (var channel in channels)
        {
            if (channel.IsEmpty)
            {
                continue;
            }

            if (channel.Length % Spec.SampleSize != 0 || (size != 0 && channel.Length != size))
            {
                throw new ArgumentException("A channel has a part of a sample, or another size than the others.", nameof(channels));
            }

            size = channel.Length;
        }

        if (size == 0)
        {
            throw new ArgumentException("All channels are empty.", nameof(channels));
        }

        var pins = new MemoryHandle[channels.Length];
        var pointers = stackalloc void*[channels.Length];
        try
        {
            for (var i = 0; i < channels.Length; i++)
            {
                pins[i] = channels[i].IsEmpty ? default : channels[i].Pin();
                pointers[i] = pins[i].Pointer;
            }

            if (!SDL_PutAudioStreamPlanarData(HandleTyped, pointers, channels.Length, size / Spec.SampleSize))
            {
                Error.NativeFunctionFailed(nameof(SDL_PutAudioStreamPlanarData), isExceptionThrown: true);
            }
        }
        finally
        {
            foreach (var pin in pins)
            {
                pin.Dispose();
            }
        }
    }

    public void Flush()
    {
        if (!SDL_FlushAudioStream(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_FlushAudioStream), isExceptionThrown: true);
        }
    }

    public void Clear()
    {
        if (!SDL_ClearAudioStream(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ClearAudioStream), isExceptionThrown: true);
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyAudioStream(HandleTyped);
        if (_callbackHandle.IsAllocated)
        {
            _callbackHandle.Free();
        }

        base.Dispose(isDisposing);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnNeeded(
        void* userData,
        SDL_AudioStream* handle,
        int neededSize,
        int totalSize)
    {
        var stream = (AudioStream)GCHandle.FromIntPtr((IntPtr)userData).Target!;
        stream._callback!(stream, neededSize, totalSize);
    }
}
