// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

internal enum SystemTermKind
{
    Read,

    Write,

    With,

    Without,

    Changed,

    ChangedIfHas
}

internal readonly record struct SystemTerm(ComponentType Type, SystemTermKind Kind);

internal sealed class SystemQuery
{
    private long _executeTimestampSpan;
    private long _applyTimestampSpan;

    public SystemQuery(string name)
    {
        Name = name;
        LastFrame = new SystemMeasurement(name, TimeSpan.Zero, TimeSpan.Zero, 0);
    }

    public string Name { get; }

    public List<SystemTerm> Terms { get; } = [];

    public List<SystemQueryTable> Tables { get; } = [];

    public bool HasChanges { get; set; }

    public bool HasChangedTerms { get; set; }

    public long LastRunTick { get; set; }

    public int MeasuredChunkCount { get; set; }

    public SystemMeasurement LastFrame { get; private set; }

    public void AddExecuteTime(long timestampSpan)
    {
        _ = Interlocked.Add(ref _executeTimestampSpan, timestampSpan);
    }

    public void AddApplyTime(long timestampSpan)
    {
        _ = Interlocked.Add(ref _applyTimestampSpan, timestampSpan);
    }

    public void EndMeasuredFrame()
    {
        var executeTime = Stopwatch.GetElapsedTime(0, Interlocked.Exchange(ref _executeTimestampSpan, 0));
        var applyTime = Stopwatch.GetElapsedTime(0, Interlocked.Exchange(ref _applyTimestampSpan, 0));
        LastFrame = new SystemMeasurement(Name, executeTime, applyTime, MeasuredChunkCount);
        MeasuredChunkCount = 0;
    }

    public bool IsChanged(SystemQueryTable queryTable, int chunk)
    {
        foreach (var column in queryTable.ChangedColumns)
        {
            if (queryTable.Table.GetChangeTick(chunk, column) > LastRunTick)
            {
                return true;
            }
        }

        return false;
    }

    public void MarkWritten(SystemQueryTable queryTable, long tick)
    {
        foreach (var column in queryTable.WrittenColumns)
        {
            queryTable.Table.SetColumnChangeTick(column, tick);
        }
    }

    public void MarkWritten(
        SystemQueryTable queryTable,
        int chunk,
        long tick)
    {
        foreach (var column in queryTable.WrittenColumns)
        {
            queryTable.Table.SetChangeTick(chunk, column, tick);
        }
    }

    public void AddIfMatches(Table table)
    {
        var columns = new int[Terms.Count];
        for (var i = 0; i < Terms.Count; i++)
        {
            var term = Terms[i];
            columns[i] = -1;
            if (term.Type.Storage != ComponentStorage.Table)
            {
                continue;
            }

            var column = table.FindColumn(term.Type.Id);
            if (term.Kind == SystemTermKind.Without)
            {
                if (column >= 0)
                {
                    return;
                }

                continue;
            }

            if (column < 0 && term.Kind != SystemTermKind.ChangedIfHas)
            {
                return;
            }

            columns[i] = column;
        }

        Tables.Add(new SystemQueryTable(
            table,
            columns,
            FindColumns(columns, [SystemTermKind.Write]),
            FindColumns(columns, [SystemTermKind.Changed, SystemTermKind.ChangedIfHas])));
    }

    private int[] FindColumns(int[] columns, ReadOnlySpan<SystemTermKind> kinds)
    {
        var found = new List<int>();
        for (var i = 0; i < Terms.Count; i++)
        {
            if (columns[i] >= 0 && kinds.Contains(Terms[i].Kind))
            {
                found.Add(columns[i]);
            }
        }

        return [.. found];
    }
}

internal sealed record SystemQueryTable(
    Table Table,
    int[] Columns,
    int[] WrittenColumns,
    int[] ChangedColumns);

internal static class SystemQueryIndex
{
    private static int _count = -1;

    public static int Next()
    {
        return Interlocked.Increment(ref _count);
    }
}

internal static class SystemQueryIndex<TSystem>
    where TSystem : struct, ISystem
{
    public static readonly int Value = SystemQueryIndex.Next();
}
