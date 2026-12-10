// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

internal sealed class LoadWav(Game game) : RendererExample(game)
{
    private AudioData? _sound;
    private AudioStream? _stream;

    public override bool TryStart()
    {
        if (!Game.FileSystem.LoadAudio("Sounds/sample.wav").TryGetValue(out _sound) ||
            !Game.OpenAudioStream(_sound.Spec).TryGetValue(out _stream))
        {
            return false;
        }

        _stream.Resume();
        return true;
    }

    public override void OnStop()
    {
        _stream?.Dispose();
        _sound?.Dispose();
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        if (_stream!.QueuedSize < _sound!.Bytes.Length)
        {
            _stream.Put(_sound.Bytes);
        }
    }

    public override void OnDraw()
    {
        Renderer.Clear();
        Renderer.Present();
    }
}
