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
                Error.NativeFunctionFailed(nameof(SDL_GetAudioStreamQueued));
                return 0;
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
                Error.NativeFunctionFailed(nameof(SDL_SetAudioStreamGain));
            }
        }
    }

    private AudioStream(
        SDL_AudioStream* handle,
        AudioSpec spec,
        AudioStreamCallback? callback)
        : base(handle)
    {
        Spec = spec;
        _callback = callback;
    }

    internal static Result<AudioStream> Create(
        SDL_AudioStream* handle,
        AudioSpec spec,
        AudioStreamCallback? callback)
    {
        var stream = new AudioStream(handle, spec, callback);
        if (callback == null)
        {
            return stream;
        }

        stream._callbackHandle = GCHandle.Alloc(stream);
        var isSuccess = SDL_SetAudioStreamGetCallback(
            handle, new SDL_AudioStreamCallback(&OnNeeded), (void*)GCHandle.ToIntPtr(stream._callbackHandle));
        if (!isSuccess)
        {
            var error = Error.NativeFunctionFailed(nameof(SDL_SetAudioStreamGetCallback));
            stream.Dispose();
            return error;
        }

        return stream;
    }

    public void Resume()
    {
        if (!SDL_ResumeAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ResumeAudioStreamDevice));
        }
    }

    public void Pause()
    {
        if (!SDL_PauseAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_PauseAudioStreamDevice));
        }
    }

    public void Put<T>(ReadOnlySpan<T> samples)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(samples);
        if (Checks.IsEnabled && bytes.Length % Spec.FrameSize != 0)
        {
            Checks.Fail($"AudioStream.Put takes whole frames, of {Spec.FrameSize} bytes, not {bytes.Length} bytes.");
            return;
        }

        fixed (byte* bytesPointer = bytes)
        {
            if (!SDL_PutAudioStreamData(HandleTyped, bytesPointer, bytes.Length))
            {
                Error.NativeFunctionFailed(nameof(SDL_PutAudioStreamData));
            }
        }
    }

    public void PutChannels(params ReadOnlySpan<ReadOnlyMemory<byte>> channels)
    {
        if (Checks.IsEnabled && channels.Length != Spec.ChannelsCount)
        {
            Checks.Fail($"AudioStream.PutChannels takes the stream's {Spec.ChannelsCount} channels, not {channels.Length}.");
            return;
        }

        var size = 0;
        foreach (var channel in channels)
        {
            if (channel.IsEmpty)
            {
                continue;
            }

            if (Checks.IsEnabled && (channel.Length % Spec.SampleSize != 0 || (size != 0 && channel.Length != size)))
            {
                Checks.Fail($"AudioStream.PutChannels takes channels of whole samples, of {Spec.SampleSize} bytes, that are all as long, and one has {channel.Length} bytes.");
                return;
            }

            size = channel.Length;
        }

        if (size == 0)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("AudioStream.PutChannels takes samples in at least one channel, and all are empty.");
            }

            return;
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
                Error.NativeFunctionFailed(nameof(SDL_PutAudioStreamPlanarData));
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
            Error.NativeFunctionFailed(nameof(SDL_FlushAudioStream));
        }
    }

    public void Clear()
    {
        if (!SDL_ClearAudioStream(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ClearAudioStream));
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
