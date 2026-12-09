// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private bool _isAudioInitialized;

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

        stream = new AudioStream(handle, spec, callback);
        return true;
    }

    private bool TryInitializeAudio()
    {
        if (_isAudioInitialized)
        {
            return true;
        }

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
