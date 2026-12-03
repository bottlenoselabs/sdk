// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace Diorama;

/// <summary>
///     How long the last frames took, in real time.
/// </summary>
internal sealed class FrameTimes
{
    private readonly float[] _frames = new float[240];
    private readonly float[] _drawing = new float[240];
    private long _frameStart;
    private long _waitStart;
    private TimeSpan _waited;
    private int _count;

    /// <summary>
    ///     Gets the time from each frame to the next in milliseconds, with the oldest at <see cref="FirstIndex" />. 0 is for frames that haven't
    ///     been yet.
    /// </summary>
    public ReadOnlySpan<float> Frames => _frames;

    public int FirstIndex { get; private set; }

    public float Average => GetAverage(_frames);

    public float Slowest => _frames.Max();

    /// <summary>
    ///     Gets the average time in milliseconds that the CPU needed to draw a frame, without waiting for the GPU or the screen.
    /// </summary>
    public float AverageDrawing => GetAverage(_drawing);

    /// <summary>
    ///     Forgets the frames so far, such as when loading a model held one up.
    /// </summary>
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
        // Reset during this frame
        if (_frameStart == 0)
        {
            return;
        }

        // The frame's own time is put in the same place when the next one begins
        _drawing[FirstIndex] = (float)(Stopwatch.GetElapsedTime(_frameStart) - _waited).TotalMilliseconds;
    }

    private float GetAverage(float[] times)
    {
        return _count == 0 ? 0 : times.Sum() / _count;
    }
}
