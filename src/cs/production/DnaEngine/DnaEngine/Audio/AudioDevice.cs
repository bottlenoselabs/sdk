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
                Error.NativeFunctionFailed(value ? nameof(SDL_PauseAudioDevice) : nameof(SDL_ResumeAudioDevice), isExceptionThrown: true);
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
                Error.NativeFunctionFailed(nameof(SDL_SetAudioDeviceGain), isExceptionThrown: true);
            }
        }
    }

    internal AudioDevice(SDL_AudioDeviceID id)
    {
        _id = id;
    }

    public AudioStream CreateStream(AudioSpec spec, AudioStreamCallback? callback = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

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

    protected override void Dispose(bool isDisposing)
    {
        SDL_CloseAudioDevice(_id);
    }
}
