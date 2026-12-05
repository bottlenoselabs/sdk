// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/audio/01-simple-playback of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

/// <summary>
///     Plays a tone, with a bit more of it in each frame. There's nothing to see.
/// </summary>
internal sealed class SimplePlayback(Game game) : RendererExample(game)
{
    private const int Frequency = 8000;
    private const int ToneFrequency = 440;

    private readonly float[] _samples = new float[512];
    private AudioStream? _stream;
    private int _position;

    public override bool TryStart()
    {
        // The device can want something else. The stream changes the sound into that
        if (!Game.TryOpenAudioStream(new AudioSpec(AudioFormat.Float32, 1, Frequency), out _stream))
        {
            return false;
        }

        _stream.Resume();
        return true;
    }

    public override void OnStop()
    {
        _stream?.Dispose();
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        // Half a second is a lot. For sound that changes with what happens in the game, have less
        var minimumSize = Frequency / 2 * _stream!.Spec.FrameSize;
        if (_stream.QueuedSize >= minimumSize)
        {
            return;
        }

        foreach (ref var sample in _samples.AsSpan())
        {
            var turns = _position * ToneFrequency / (float)Frequency;
            sample = MathF.Sin(turns * MathF.Tau);
            _position++;
        }

        // After a second the tone is where it started. A number that only gets larger would be less and less exact
        _position %= Frequency;
        _stream.Put<float>(_samples);
    }

    public override void OnDraw()
    {
        Renderer.Clear();
        Renderer.Present();
    }
}
