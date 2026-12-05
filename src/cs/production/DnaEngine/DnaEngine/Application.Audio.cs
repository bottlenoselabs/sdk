// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

// Sound
public abstract unsafe partial class Application
{
    private bool _isAudioInitialized;

    /// <summary>
    ///     Opens what the system plays sound with now, such as speakers or headphones.
    /// </summary>
    /// <param name="device">The device, which isn't paused, or <c>null</c> if it can't be opened.</param>
    /// <returns><c>true</c> if it's open; otherwise, <c>false</c>, such as on a computer without sound.</returns>
    /// <remarks>
    ///     <para>When a test runs the application, the device is one that nobody hears.</para>
    /// </remarks>
    public bool TryOpenAudioDevice([NotNullWhen(true)] out AudioDevice? device)
    {
        device = null;
        if (!TryInitializeAudio())
        {
            return false;
        }

        var id = SDL_OpenAudioDevice(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, null);
        if (id.Data == 0)
        {
            Error.NativeFunctionFailed(nameof(SDL_OpenAudioDevice));
            return false;
        }

        device = new AudioDevice(id);
        return true;
    }

    /// <summary>
    ///     Opens what the system plays sound with now, for a single stream. For several, use <see cref="TryOpenAudioDevice" />.
    /// </summary>
    /// <param name="spec">What the sound that's put in is made of.</param>
    /// <param name="stream">
    ///     The stream, or <c>null</c> if it can't be opened. It's paused until <see cref="AudioStream.Resume" />, and closes the device when it's
    ///     disposed.
    /// </param>
    /// <param name="callback">Puts sound in when it's needed. Use <c>null</c> to only put it in from elsewhere.</param>
    /// <returns><c>true</c> if it's open; otherwise, <c>false</c>, such as on a computer without sound.</returns>
    /// <remarks>
    ///     <para>When a test runs the application, the device is one that nobody hears.</para>
    /// </remarks>
    public bool TryOpenAudioStream(
        AudioSpec spec,
        [NotNullWhen(true)] out AudioStream? stream,
        AudioStreamCallback? callback = null)
    {
        stream = null;
        if (!TryInitializeAudio())
        {
            return false;
        }

        var specNative = spec.ToNative();
        var handle = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &specNative, default, null);
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_OpenAudioDeviceStream));
            return false;
        }

        // The device is paused, so the callback isn't needed before it's set
        stream = new AudioStream(handle, spec, callback);
        return true;
    }

    // Only for games that use it, as a computer can have none
    private bool TryInitializeAudio()
    {
        if (_isAudioInitialized)
        {
            return true;
        }

        // Nobody should hear a test, unless the environment says what to use. An empty variable doesn't, but SDL would take it as an answer
        if (IsTesting && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SDL_AUDIO_DRIVER")))
        {
            _ = SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, (CString)"dummy"u8, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }

        if (!SDL_InitSubSystem(SDL_INIT_AUDIO))
        {
            Error.NativeFunctionFailed(nameof(SDL_InitSubSystem));
            return false;
        }

        _isAudioInitialized = true;
        return true;
    }
}
