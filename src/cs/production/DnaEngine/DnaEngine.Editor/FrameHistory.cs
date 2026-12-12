// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class FrameHistory
{
    public const int Capacity = 240;

    private readonly float[] _frames = new float[Capacity];
    private readonly float[] _withoutWait = new float[Capacity];
    private long _frameStart;
    private int _count;

    public ReadOnlySpan<float> Frames => _frames;

    public int FirstIndex { get; private set; }

    public float Average => GetAverage(_frames);

    public float AverageWithoutWait => GetAverage(_withoutWait);

    public float Slowest
    {
        get
        {
            var slowest = 0f;
            foreach (var frame in _frames)
            {
                slowest = Math.Max(slowest, frame);
            }

            return slowest;
        }
    }

    public void BeginFrame(long timestamp, TimeSpan waited)
    {
        if (_frameStart != 0)
        {
            var frame = Stopwatch.GetElapsedTime(_frameStart, timestamp);
            _frames[FirstIndex] = (float)frame.TotalMilliseconds;
            _withoutWait[FirstIndex] = (float)Math.Max((frame - waited).TotalMilliseconds, 0);
            FirstIndex = (FirstIndex + 1) % Capacity;
            _count = Math.Min(_count + 1, Capacity);
        }

        _frameStart = timestamp;
    }

    public void Pause()
    {
        _frameStart = 0;
    }

    public void Clear()
    {
        Array.Clear(_frames);
        Array.Clear(_withoutWait);
        FirstIndex = 0;
        _count = 0;
        _frameStart = 0;
    }

    private float GetAverage(float[] times)
    {
        var sum = 0f;
        foreach (var time in times)
        {
            sum += time;
        }

        return _count == 0 ? 0 : sum / _count;
    }
}
