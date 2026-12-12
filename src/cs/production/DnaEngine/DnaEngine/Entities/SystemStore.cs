// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

internal readonly record struct SystemRun<TSystem>(TSystem System, SystemRunData Data)
    where TSystem : struct, ISystem;

internal sealed class SystemRunData
{
    private readonly List<WorldChangeBuffer> _buffers = [];

    public SystemRunData(World world)
    {
        World = world;
    }

    public World World { get; }

    public SystemQuery Query { get; private set; } = null!;

    public List<SystemQueryTable> BatchTables { get; } = [];

    public List<int> BatchChunks { get; } = [];

    public int BatchCount => BatchChunks.Count;

    public JobHandle Handle { get; set; }

    public long ChangeTick { get; private set; }

    public long ChangedSince { get; private set; }

    public void Begin(
        SystemQuery query,
        Func<WorldChangeBuffer> rentBuffer,
        long changeTick)
    {
        Query = query;
        ChangeTick = changeTick;
        ChangedSince = query.LastRunTick;
        foreach (var queryTable in query.Tables)
        {
            if (!query.HasChangedTerms)
            {
                query.MarkWritten(queryTable, changeTick);
            }

            for (var chunk = 0; chunk < queryTable.Table.ChunkCount; chunk++)
            {
                if (query.HasChangedTerms)
                {
                    if (!query.IsChanged(queryTable, chunk))
                    {
                        continue;
                    }

                    query.MarkWritten(queryTable, chunk, changeTick);
                }

                BatchTables.Add(queryTable);
                BatchChunks.Add(chunk);
            }
        }

        if (!query.HasChanges)
        {
            return;
        }

        for (var i = 0; i < BatchCount; i++)
        {
            _buffers.Add(rentBuffer());
        }
    }

    public WorldChangeBuffer? GetBuffer(int batch)
    {
        return Query.HasChanges ? _buffers[batch] : null;
    }

    public void ListUses(ref JobDataList list)
    {
        foreach (var term in Query.Terms)
        {
            if (term.Kind is SystemTermKind.Read or SystemTermKind.Write or SystemTermKind.Changed or SystemTermKind.ChangedIfHas)
            {
                list.Use(World.GetUse(term.Type), term.Kind == SystemTermKind.Write);
            }
        }

        World.TrackJob(list.Handle);
    }

    public void End(Action<WorldChangeBuffer> returnBuffer)
    {
        foreach (var buffer in _buffers)
        {
            returnBuffer(buffer);
        }

        _buffers.Clear();
        BatchTables.Clear();
        BatchChunks.Clear();
        Query = null!;
        Handle = default;
    }
}

internal sealed class SystemStore<TSystem> : JobStore<SystemRun<TSystem>>
    where TSystem : struct, ISystem
{
    public SystemStore()
        : base(typeof(TSystem).Name)
    {
    }

    public override void Run(
        Jobs jobs,
        JobSlot slot,
        int participant)
    {
        var run = Items[slot.StoreIndex];
        var system = run.System;
        var data = run.Data;
        var runs = slot.Runs;
        var runCount = slot.RunCount;
        var isMeasuring = data.World.IsMeasuringSystems;
        var participantCount = jobs.WorkerThreadCount + jobs.BackgroundThreadCount + 1;
        SystemQuery? measuredQuery = null;
        long measureStart = 0;

        var firstRun = participant % runCount;
        for (var i = 0; i < runCount; i++)
        {
            ref var batchRun = ref runs[(firstRun + i) % runCount];
            while (true)
            {
                var batch = Interlocked.Increment(ref batchRun.Next) - 1;
                if (batch >= batchRun.End)
                {
                    break;
                }

                if (isMeasuring && measureStart == 0)
                {
                    measuredQuery = data.Query;
                    measureStart = Stopwatch.GetTimestamp();
                }

                if (slot.ListCount != 0)
                {
                    jobs.BeginBatch(slot, participant);
                }

                try
                {
                    system.ExecuteChunk(new SystemChunk(
                        data.World,
                        data.BatchTables[batch],
                        data.BatchChunks[batch],
                        data.GetBuffer(batch),
                        data.ChangeTick,
                        data.ChangedSince));
                }
                catch (Exception exception) when (jobs.Fail(slot, exception))
                {
                }

                if (slot.ListCount != 0)
                {
                    jobs.EndBatch(slot, participant, batch);
                }

                var isAmongTheLast = Volatile.Read(ref slot.RemainingBatches) <= participantCount;
                if (measureStart != 0 && isAmongTheLast)
                {
                    measuredQuery!.AddExecuteTime(Stopwatch.GetTimestamp() - measureStart);
                    measureStart = 0;
                }

                if (Interlocked.Decrement(ref slot.RemainingBatches) == 0)
                {
                    jobs.Complete(slot);
                }
            }
        }

        if (measureStart != 0)
        {
            measuredQuery!.AddExecuteTime(Stopwatch.GetTimestamp() - measureStart);
        }
    }

    public override void ListJobData(int index, ref JobDataList list)
    {
        var run = Items[index];
        run.System.ListJobData(ref list);
        run.Data.ListUses(ref list);
    }
}
