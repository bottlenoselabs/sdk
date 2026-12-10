// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

internal sealed class SimplePlayback(Game game) : RendererExample(game)
{
    private const int Frequency = 8000;
    private const int ToneFrequency = 440;

    private readonly float[] _samples = new float[512];
    private AudioStream? _stream;
    private int _position;

    public override bool TryStart()
    {
        if (!Game.OpenAudioStream(new AudioSpec(AudioFormat.Float32, 1, Frequency)).TryGetValue(out _stream))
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

        _position %= Frequency;
        _stream.Put<float>(_samples);
    }

    public override void OnDraw()
    {
        Renderer.Clear();
        Renderer.Present();
    }
}
