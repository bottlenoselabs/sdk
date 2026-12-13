// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

internal static partial class MemoryLog
{
    [LoggerMessage(LogEventId.MemorySizeRaised, LogLevel.Warning, "The memory size asked for, {Size} MB, is less than the game needs: it has {Minimum} MB")]
    public static partial void SizeRaised(
        ILogger logger,
        long size,
        long minimum);

    [LoggerMessage(LogEventId.MemorySizeLowered, LogLevel.Warning, "The memory size asked for, {Size} MB, is more than this computer's {Ram} MB: it has {Ram} MB")]
    public static partial void SizeLowered(
        ILogger logger,
        long size,
        long ram);

    [LoggerMessage(LogEventId.MemoryOverBudget, LogLevel.Warning, "The memory budget '{Name}' went over its {Limit} MB: {Committed} MB are in use")]
    public static partial void OverBudget(
        ILogger logger,
        string name,
        long committed,
        long limit);
}
