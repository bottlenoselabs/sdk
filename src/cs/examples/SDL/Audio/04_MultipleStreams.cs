// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/audio/04-multiple-streams of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

/// <summary>
///     Plays two sounds at once, over and over. There's nothing to see.
/// </summary>
internal sealed class MultipleStreams(Game game) : RendererExample(game)
{
    private static readonly string[] Paths = ["Sounds/sample.wav", "Sounds/sword.wav"];

    private readonly List<(AudioData Sound, AudioStream Stream)> _sounds = [];
    private AudioDevice? _device;

    public override bool TryStart()
    {
        if (!Game.TryOpenAudioDevice(out _device))
        {
            return false;
        }

        foreach (var path in Paths)
        {
            if (!Game.FileSystem.TryLoadAudio(path, out var sound))
            {
                return false;
            }

            // The sounds are made of different things, and the device mixes them
            _sounds.Add((sound, _device.CreateStream(sound.Spec)));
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
            // All of it again before the last time is over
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
