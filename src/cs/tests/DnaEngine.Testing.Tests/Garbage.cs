// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

internal static class Garbage
{
    private const int ListedMeasurementCount = 8;

    private static readonly TimeSpan TimeForTheJitToFinish = TimeSpan.FromSeconds(30);

    public static void AssertFramesMakeNone(GameDriver game, int framesPerMeasurement)
    {
        _ = game.SendCommand("garbage");

        var sizes = new List<string>();
        var start = Stopwatch.GetTimestamp();
        do
        {
            game.Step(framesPerMeasurement);
            sizes.Add(game.SendCommand("garbage"));
        }
        while (sizes[^1] != "0" && Stopwatch.GetElapsedTime(start) < TimeForTheJitToFinish);

        Assert.True(
            sizes[^1] == "0",
            $"Bytes for each {framesPerMeasurement} frames, in the last of {sizes.Count} measurements over {TimeForTheJitToFinish.TotalSeconds:F0} seconds: {string.Join(", ", sizes.TakeLast(ListedMeasurementCount))}");
    }
}
