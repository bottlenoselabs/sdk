// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace Diorama;

internal sealed class FrameTimes
{
    private readonly float[] _frames = new float[240];
    private readonly float[] _drawing = new float[240];
    private long _frameStart;
    private long _waitStart;
    private TimeSpan _waited;
    private int _count;

    public ReadOnlySpan<float> Frames => _frames;

    public int FirstIndex { get; private set; }

    public float Average => GetAverage(_frames);

    public float Slowest => _frames.Max();

    public float AverageDrawing => GetAverage(_drawing);

    public void Reset()
    {
        Array.Clear(_frames);
        Array.Clear(_drawing);
        FirstIndex = 0;
        _count = 0;
        _frameStart = 0;
    }

    public void BeginFrame()
    {
        var now = Stopwatch.GetTimestamp();
        if (_frameStart != 0)
        {
            _frames[FirstIndex] = (float)Stopwatch.GetElapsedTime(_frameStart, now).TotalMilliseconds;
            FirstIndex = (FirstIndex + 1) % _frames.Length;
            _count = Math.Min(_count + 1, _frames.Length);
        }

        _frameStart = now;
        _waited = TimeSpan.Zero;
    }

    public void BeginWait()
    {
        _waitStart = Stopwatch.GetTimestamp();
    }

    public void EndWait()
    {
        _waited += Stopwatch.GetElapsedTime(_waitStart);
    }

    public void EndDrawing()
    {
        if (_frameStart == 0)
        {
            return;
        }

        _drawing[FirstIndex] = (float)(Stopwatch.GetElapsedTime(_frameStart) - _waited).TotalMilliseconds;
    }

    private float GetAverage(float[] times)
    {
        return _count == 0 ? 0 : times.Sum() / _count;
    }
}
