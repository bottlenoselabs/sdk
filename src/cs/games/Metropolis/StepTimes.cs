// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Metropolis;

internal sealed class StepTimes
{
    private static readonly string[] Names = ["drive", "start-driving", "spin-wheels", "walk", "start-walking", "spin-planet", "transforms", "cull", "wait-for-display", "draw"];

    private readonly long[] _timestampSpans = new long[Names.Length];
    private long _stepStartTimestamp;

    public int FrameCount { get; private set; }

    public void BeginFrame()
    {
        _stepStartTimestamp = Stopwatch.GetTimestamp();
    }

    public void End(Step step)
    {
        var timestamp = Stopwatch.GetTimestamp();
        _timestampSpans[(int)step] += timestamp - _stepStartTimestamp;
        _stepStartTimestamp = timestamp;
    }

    public void EndFrame()
    {
        FrameCount++;
    }

    public void Clear()
    {
        Array.Clear(_timestampSpans);
        FrameCount = 0;
    }

    public string Take()
    {
        var text = new StringBuilder();
        var frameCount = Math.Max(FrameCount, 1);
        for (var step = 0; step < Names.Length; step++)
        {
            var milliseconds = _timestampSpans[step] * 1000.0 / Stopwatch.Frequency / frameCount;
            _ = text.Append(CultureInfo.InvariantCulture, $"{Names[step]}={milliseconds:0.000} ");
        }

        _ = text.Append(CultureInfo.InvariantCulture, $"frames={FrameCount}");
        Clear();
        return text.ToString();
    }
}
