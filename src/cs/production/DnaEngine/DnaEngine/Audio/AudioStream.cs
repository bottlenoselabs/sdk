// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Sound that's played as it's put in, one after the other. It's changed into what the device wants, so it can be made of anything.
///     Get one from <see cref="Application.TryOpenAudioStream" />, or several for one device from <see cref="AudioDevice.CreateStream" />.
/// </summary>
/// <remarks>
///     <para>It can be used on any thread. It stops when it's disposed.</para>
/// </remarks>
[PublicAPI]
public sealed unsafe class AudioStream : NativeHandleTyped<SDL_AudioStream>
{
    private readonly AudioStreamCallback? _callback;
    private GCHandle _callbackHandle;

    /// <summary>
    ///     Gets what the sound that's put in is made of.
    /// </summary>
    public AudioSpec Spec { get; }

    /// <summary>
    ///     Gets the number of bytes that were put in and aren't played yet. It's 0 when everything was sent to the device, which is a moment
    ///     before it's heard.
    /// </summary>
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

    /// <summary>
    ///     Gets or sets how loud it is. 1 doesn't change it, and 0 is silent.
    /// </summary>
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

        // It also keeps the stream from the garbage collector while SDL can call it
        _callbackHandle = GCHandle.Alloc(this);
        var isSuccess = SDL_SetAudioStreamGetCallback(
            handle, new SDL_AudioStreamCallback(&OnNeeded), (void*)GCHandle.ToIntPtr(_callbackHandle));
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetAudioStreamGetCallback), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Plays the device that the stream is for. One from <see cref="Application.TryOpenAudioStream" /> is paused until then.
    /// </summary>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public void Resume()
    {
        if (!SDL_ResumeAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ResumeAudioStreamDevice), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Pauses the device that the stream is for, with its other streams if it has any.
    /// </summary>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public void Pause()
    {
        if (!SDL_PauseAudioStreamDevice(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_PauseAudioStreamDevice), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Puts sound at the end of what the stream has. It's copied.
    /// </summary>
    /// <param name="samples">The samples, in the format of <see cref="Spec" />, with one for each channel after the other.</param>
    /// <typeparam name="T">The type of a sample, such as <see cref="float" />, or <see cref="byte" /> for the bytes of any format.</typeparam>
    /// <exception cref="NativeFunctionFailedException">Native function failed, such as when a channel has fewer samples than another.</exception>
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

    /// <summary>
    ///     Puts sound at the end of what the stream has, from channels that are apart. It's copied.
    /// </summary>
    /// <param name="channels">
    ///     The bytes of each channel's samples, in the format of <see cref="Spec" />. A channel that's empty is silent, and the others have the
    ///     same size.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     There's another number of channels than the stream has, all are empty, or they have other sizes.
    /// </exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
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
                // Without data the pointer is null, which is silence for SDL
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

    /// <summary>
    ///     Says that nothing comes after what was put in, at least for a moment. Without it, the stream can keep the last few samples until
    ///     there are more, to get from one frequency to another.
    /// </summary>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public void Flush()
    {
        if (!SDL_FlushAudioStream(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_FlushAudioStream), isExceptionThrown: true);
        }
    }

    /// <summary>
    ///     Removes what was put in and isn't played yet.
    /// </summary>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public void Clear()
    {
        if (!SDL_ClearAudioStream(HandleTyped))
        {
            Error.NativeFunctionFailed(nameof(SDL_ClearAudioStream), isExceptionThrown: true);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // After this SDL doesn't call the callback anymore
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
