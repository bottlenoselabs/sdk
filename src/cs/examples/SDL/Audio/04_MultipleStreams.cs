// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

internal sealed class MultipleStreams(Game game) : RendererExample(game)
{
    private static readonly string[] Paths = ["Sounds/sample.wav", "Sounds/sword.wav"];

    private readonly List<(AudioData Sound, AudioStream Stream)> _sounds = [];
    private AudioDevice? _device;

    public override bool TryStart()
    {
        if (!Game.OpenAudioDevice().TryGetValue(out _device))
        {
            return false;
        }

        foreach (var path in Paths)
        {
            if (!Game.FileSystem.LoadAudio(path).TryGetValue(out var sound))
            {
                return false;
            }

            if (!_device.CreateStream(sound.Spec).TryGetValue(out var stream))
            {
                sound.Dispose();
                return false;
            }

            _sounds.Add((sound, stream));
        }

        return true;
    }

    public override void OnStop()
    {
        foreach (var (sound, stream) in _sounds)
        {
            stream.Dispose();
            sound.Dispose();
        }

        _device?.Dispose();
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        foreach (var (sound, stream) in _sounds)
        {
            if (stream.QueuedSize < sound.Bytes.Length)
            {
                stream.Put(sound.Bytes);
            }
        }
    }

    public override void OnDraw()
    {
        Renderer.Clear();
        Renderer.Present();
    }
}
