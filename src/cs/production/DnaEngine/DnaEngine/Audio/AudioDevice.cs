// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Something that plays sound, such as speakers, from <see cref="Application.TryOpenAudioDevice" />. It plays all of its streams at once.
///     When someone plugs in headphones, it goes on with those if the system does.
/// </summary>
/// <remarks>
///     <para>It can be used on any thread.</para>
/// </remarks>
[PublicAPI]
public sealed unsafe class AudioDevice : Disposable
{
    private readonly SDL_AudioDeviceID _id;

    /// <summary>
    ///     Gets or sets a value indicating whether the device is paused. Its streams stay as they are then.
    /// </summary>
    public bool IsPaused
    {
        get => SDL_AudioDevicePaused(_id);
        set
        {
            if (!(value ? SDL_PauseAudioDevice(_id) : SDL_ResumeAudioDevice(_id)))
            {
                Error.NativeFunctionFailed(value ? nameof(SDL_PauseAudioDevice) : nameof(SDL_ResumeAudioDevice), isExceptionThrown: true);
            }
        }
    }

    /// <summary>
    ///     Gets or sets how loud all streams are together. 1 doesn't change it, and 0 is silent.
    /// </summary>
    public float Gain
    {
        get => SDL_GetAudioDeviceGain(_id);
        set
        {
            if (!SDL_SetAudioDeviceGain(_id, value))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetAudioDeviceGain), isExceptionThrown: true);
            }
        }
    }

    internal AudioDevice(SDL_AudioDeviceID id)
    {
        _id = id;
    }

    /// <summary>
    ///     Creates a stream that the device plays. Sound is heard as soon as it's put in, unless the device is paused.
    /// </summary>
    /// <param name="spec">What the sound that's put in is made of.</param>
    /// <param name="callback">Puts sound in when it's needed. Use <c>null</c> to only put it in from elsewhere.</param>
    /// <returns>The stream. Dispose it before the device.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public AudioStream CreateStream(AudioSpec spec, AudioStreamCallback? callback = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        // The device sets what it wants itself
        var specNative = spec.ToNative();
        var handle = SDL_CreateAudioStream(&specNative, null);
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateAudioStream), isExceptionThrown: true);
        }

        var stream = new AudioStream(handle, spec, callback);
        if (!SDL_BindAudioStream(_id, handle))
        {
            stream.Dispose();
            Error.NativeFunctionFailed(nameof(SDL_BindAudioStream), isExceptionThrown: true);
        }

        return stream;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        SDL_CloseAudioDevice(_id);
    }
}
