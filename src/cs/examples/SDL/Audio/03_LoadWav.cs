// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/audio/03-load-wav of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

/// <summary>
///     Plays a sound from a file, over and over. There's nothing to see.
/// </summary>
internal sealed class LoadWav(Game game) : RendererExample(game)
{
    private AudioData? _sound;
    private AudioStream? _stream;

    public override bool TryStart()
    {
        if (!Game.FileSystem.TryLoadAudio("Sounds/sample.wav", out _sound) ||
            !Game.TryOpenAudioStream(_sound.Spec, out _stream))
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
        // All of it again before the last time is over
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
