// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/audio/02-simple-playback-callback of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

/// <summary>
///     Plays the same tone as <see cref="SimplePlayback" />, but makes it at the moment that it's needed. There's nothing to see.
/// </summary>
internal sealed class SimplePlaybackCallback(Game game) : RendererExample(game)
{
    private const int Frequency = 8000;
    private const int ToneFrequency = 440;

    private AudioStream? _stream;

    // Only for the thread that makes the sound
    private int _position;

    public override bool TryStart()
    {
        if (!Game.TryOpenAudioStream(new AudioSpec(AudioFormat.Float32, 1, Frequency), out _stream, PutMore))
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

    // On another thread. It puts just as much as is needed, so that the sound could change right after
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
