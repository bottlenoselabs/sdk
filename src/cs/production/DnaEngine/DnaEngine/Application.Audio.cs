// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private bool _isAudioInitialized;

    public Result<AudioDevice> OpenAudioDevice()
    {
        var initializeResult = InitializeAudio();
        if (initializeResult.IsError)
        {
            return initializeResult.Error;
        }

        var id = SDL_OpenAudioDevice(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, null);
        if (id.Data == 0)
        {
            return Error.NativeFunctionFailed(nameof(SDL_OpenAudioDevice));
        }

        return new AudioDevice(id);
    }

    public Result<AudioStream> OpenAudioStream(
        AudioSpec spec,
        AudioStreamCallback? callback = null)
    {
        var initializeResult = InitializeAudio();
        if (initializeResult.IsError)
        {
            return initializeResult.Error;
        }

        var specNative = spec.ToNative();
        var handle = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &specNative, default, null);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_OpenAudioDeviceStream));
        }

        return AudioStream.Create(handle, spec, callback);
    }

    private Result InitializeAudio()
    {
        if (_isAudioInitialized)
        {
            return Result.Success;
        }

        if (IsTesting && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SDL_AUDIO_DRIVER")))
        {
            _ = SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, (CString)"dummy"u8, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }

        if (!SDL_InitSubSystem(SDL_INIT_AUDIO))
        {
            return Error.NativeFunctionFailed(nameof(SDL_InitSubSystem));
        }

        _isAudioInitialized = true;
        return Result.Success;
    }
}
