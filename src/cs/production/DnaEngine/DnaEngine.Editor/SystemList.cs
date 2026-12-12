// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class SystemList
{
    private const float ShareOfNewFrame = 0.1f;
    private const string SystemSuffix = "System";

    private readonly List<SystemRow> _rows = [];

    public ReadOnlySpan<SystemRow> Rows => CollectionsMarshal.AsSpan(_rows);

    public float ExecuteMilliseconds { get; private set; }

    public float ApplyMilliseconds { get; private set; }

    public int ChunkCount { get; private set; }

    public int ListedCount { get; private set; }

    public static string GetShortName(string systemName)
    {
        var genericStart = systemName.IndexOf('<', StringComparison.Ordinal);
        var end = genericStart < 0 ? systemName.Length : genericStart;
        var name = systemName.AsSpan(0, end);
        return name.Length > SystemSuffix.Length && name.EndsWith(SystemSuffix, StringComparison.Ordinal)
            ? string.Concat(name[..^SystemSuffix.Length], systemName.AsSpan(end))
            : systemName;
    }

    public static SystemRow Update(SystemRow row, SystemMeasurement measurement)
    {
        var executeMilliseconds = (float)measurement.ExecuteTime.TotalMilliseconds;
        var applyMilliseconds = (float)measurement.ApplyTime.TotalMilliseconds;
        var didRun = measurement.ChunkCount > 0;
        if (didRun && !row.IsListed)
        {
            return row with
            {
                ExecuteMilliseconds = executeMilliseconds,
                ApplyMilliseconds = applyMilliseconds,
                ChunkCount = measurement.ChunkCount,
                FramesSinceRun = 0
            };
        }

        return row with
        {
            ExecuteMilliseconds = float.Lerp(row.ExecuteMilliseconds, executeMilliseconds, ShareOfNewFrame),
            ApplyMilliseconds = float.Lerp(row.ApplyMilliseconds, applyMilliseconds, ShareOfNewFrame),
            ChunkCount = didRun ? measurement.ChunkCount : row.ChunkCount,
            FramesSinceRun = didRun ? 0 : Math.Min(row.FramesSinceRun + 1, SystemRow.FramesListedAfterRun)
        };
    }

    public void Update(World world)
    {
        ExecuteMilliseconds = 0;
        ApplyMilliseconds = 0;
        ChunkCount = 0;
        ListedCount = 0;
        for (var i = 0; i < world.SystemCount; i++)
        {
            var measurement = world.GetSystemMeasurement(i);
            if (i == _rows.Count)
            {
                _rows.Add(new SystemRow(measurement.Name, GetShortName(measurement.Name), 0, 0, 0, SystemRow.FramesListedAfterRun));
            }

            var row = Update(_rows[i], measurement);
            _rows[i] = row;
            if (row.IsListed)
            {
                ExecuteMilliseconds += row.ExecuteMilliseconds;
                ApplyMilliseconds += row.ApplyMilliseconds;
                ChunkCount += row.ChunkCount;
                ListedCount++;
            }
        }
    }
}
