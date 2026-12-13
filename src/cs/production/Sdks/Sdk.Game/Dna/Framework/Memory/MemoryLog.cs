// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

internal static class MemoryLog
{
    public static void SizeRaised(long size, long minimum)
    {
        Log.Write(
            LogLevel.Warning,
            LogEventId.MemorySizeRaised,
            "The memory size asked for, {0} MB, is less than the game needs: it has {1} MB"u8,
            size,
            minimum);
    }

    public static void SizeLowered(long size, long ram)
    {
        Log.Write(
            LogLevel.Warning,
            LogEventId.MemorySizeLowered,
            "The memory size asked for, {0} MB, is more than this computer's {1} MB: it has {1} MB"u8,
            size,
            ram);
    }

    public static void OverBudget(
        in Name name,
        long committed,
        long limit)
    {
        Log.Write(
            LogLevel.Warning,
            LogEventId.MemoryOverBudget,
            "The memory budget '{0}' went over its {1} MB: {2} MB are in use"u8,
            name,
            limit,
            committed);
    }
}
