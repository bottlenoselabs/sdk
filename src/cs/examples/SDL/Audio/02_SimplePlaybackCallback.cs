// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

internal sealed class SimplePlaybackCallback(Game game) : RendererExample(game)
{
    private const int Frequency = 8000;
    private const int ToneFrequency = 440;

    private AudioStream? _stream;

    private int _position;

    public override bool TryStart()
    {
        if (!Game.OpenAudioStream(new AudioSpec(AudioFormat.Float32, 1, Frequency), PutMore).TryGetValue(out _stream))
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

    public override void OnDraw()
    {
        Renderer.Clear();
        Renderer.Present();
    }

    private void PutMore(
        AudioStream stream,
        int neededSize,
        int totalSize)
    {
        Span<float> buffer = stackalloc float[128];
        var neededCount = neededSize / stream.Spec.FrameSize;
        while (neededCount > 0)
        {
            var samples = buffer[..Math.Min(neededCount, buffer.Length)];
            foreach (ref var sample in samples)
            {
                var turns = _position * ToneFrequency / (float)Frequency;
                sample = MathF.Sin(turns * MathF.Tau);
                _position++;
            }

            _position %= Frequency;
            stream.Put<float>(samples);
            neededCount -= samples.Length;
        }
    }
}
