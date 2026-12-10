// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class AudioDevice : Disposable
{
    private readonly SDL_AudioDeviceID _id;

    public bool IsPaused
    {
        get => SDL_AudioDevicePaused(_id);
        set
        {
            if (!(value ? SDL_PauseAudioDevice(_id) : SDL_ResumeAudioDevice(_id)))
            {
                Error.NativeFunctionFailed(value ? nameof(SDL_PauseAudioDevice) : nameof(SDL_ResumeAudioDevice));
            }
        }
    }

    public float Gain
    {
        get => SDL_GetAudioDeviceGain(_id);
        set
        {
            if (!SDL_SetAudioDeviceGain(_id, value))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetAudioDeviceGain));
            }
        }
    }

    internal AudioDevice(SDL_AudioDeviceID id)
    {
        _id = id;
    }

    public Result<AudioStream> CreateStream(AudioSpec spec, AudioStreamCallback? callback = null)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("AudioDevice.CreateStream creates a stream on a device that isn't disposed, and this one is.");
            }

            return new Error(ErrorCode.Disposed, "The audio device is disposed.");
        }

        var specNative = spec.ToNative();
        var handle = SDL_CreateAudioStream(&specNative, null);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateAudioStream));
        }

        var streamResult = AudioStream.Create(handle, spec, callback);
        if (!streamResult.TryGetValue(out var stream))
        {
            return streamResult.Error;
        }

        if (!SDL_BindAudioStream(_id, handle))
        {
            stream.Dispose();
            return Error.NativeFunctionFailed(nameof(SDL_BindAudioStream));
        }

        return stream;
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_CloseAudioDevice(_id);
    }
}
