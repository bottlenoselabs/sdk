// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    private readonly List<SystemQuery> _queries = [];
    private readonly List<SystemEntry>[] _phases = [[], []];
    private readonly List<JobHandle> _trackedJobs = [];
    private readonly List<SystemRunData> _pendingRuns = [];
    private readonly Stack<SystemRunData> _freeRunData = new();
    private readonly Stack<WorldChangeBuffer> _freeBuffers = new();
    private readonly List<Entity> _created = [];
    private SystemQuery?[] _queriesByIndex = new SystemQuery?[16];
    private Func<WorldChangeBuffer>? _rentBuffer;
    private Action<WorldChangeBuffer>? _returnBuffer;
    private bool _isApplying;

    public void AddSystem<TSystem>(in TSystem system, SystemPhase phase = SystemPhase.Update)
        where TSystem : struct, ISystem
    {
        if (CheckUsable("World.AddSystem"))
        {
            _phases[(int)phase].Add(new SystemEntry<TSystem>(system));
        }
    }

    public JobHandle Schedule<TSystem>(in TSystem system, JobHandle after = default)
        where TSystem : struct, ISystem
    {
        if (!CheckUsable("World.Schedule"))
        {
            return default;
        }

        var query = GetQuery(system);
        if (!CheckSingletons<TSystem>(query))
        {
            return default;
        }

        var data = _freeRunData.Count > 0 ? _freeRunData.Pop() : new SystemRunData(this);
        _rentBuffer ??= RentBuffer;
        data.Begin(query, _rentBuffer, NextChangeTick());
        var handle = _jobs.ScheduleBatches<SystemStore<TSystem>, SystemRun<TSystem>>(new SystemRun<TSystem>(system, data), data.BatchCount, after);
        if (!handle.IsValid)
        {
            EndRun(data);
            return default;
        }

        query.LastRunTick = data.ChangeTick;
        if (IsMeasuringSystems)
        {
            query.MeasuredChunkCount += data.BatchCount;
        }

        data.Handle = handle;
        _pendingRuns.Add(data);
        return handle;
    }

    public void Run<TSystem>(in TSystem system)
        where TSystem : struct, ISystem
    {
        if (!CheckUsable("World.Run"))
        {
            return;
        }

        var query = GetQuery(system);
        if (!CheckSingletons<TSystem>(query))
        {
            return;
        }

        foreach (var term in query.Terms)
        {
            if (term.Kind is SystemTermKind.Read or SystemTermKind.Write or SystemTermKind.Changed or SystemTermKind.ChangedIfHas)
            {
                _jobs.WaitForUse(GetUse(term.Type), term.Kind == SystemTermKind.Write);
            }
        }

        var buffer = query.HasChanges ? RentBuffer() : null;
        var copy = system;
        var changeTick = NextChangeTick();
        var changedSince = query.LastRunTick;
        var measureStart = IsMeasuringSystems ? Stopwatch.GetTimestamp() : 0;
        var measuredChunkCount = 0;
        _iterationDepth++;
        try
        {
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

                    measuredChunkCount++;
                    copy.ExecuteChunk(new SystemChunk(
                        this,
                        queryTable,
                        chunk,
                        buffer,
                        changeTick,
                        changedSince));
                }
            }
        }
        finally
        {
            _iterationDepth--;
            query.LastRunTick = changeTick;
            if (measureStart != 0)
            {
                query.AddExecuteTime(Stopwatch.GetTimestamp() - measureStart);
                query.MeasuredChunkCount += measuredChunkCount;
            }
        }

        if (buffer == null)
        {
            return;
        }

        Sync();
        var applyStart = IsMeasuringSystems ? Stopwatch.GetTimestamp() : 0;
        Apply(buffer);
        if (applyStart != 0)
        {
            query.AddApplyTime(Stopwatch.GetTimestamp() - applyStart);
        }

        ReturnBuffer(buffer);
    }

    internal void BeginFrame(TimeSpan deltaTime)
    {
        ApplyFinishedRuns();
        RemoveDoneJobs();
        if (IsMeasuringSystems)
        {
            foreach (var query in _queries)
            {
                query.EndMeasuredFrame();
            }
        }

        SetSingleton(new FrameTime(deltaTime));
    }

    internal void RunSystems()
    {
        foreach (var phase in _phases)
        {
            if (phase.Count == 0)
            {
                continue;
            }

            foreach (var entry in phase)
            {
                entry.Schedule(this);
            }

            Sync();
        }

        UpdateTransforms();
    }

    internal void TrackJob(JobHandle handle)
    {
        _trackedJobs.Add(handle);
    }

    internal void Sync()
    {
        if (_isApplying)
        {
            return;
        }

        WaitForJobs();
        foreach (var data in _pendingRuns)
        {
            ApplyRun(data);
        }

        _pendingRuns.Clear();
    }

    private void WaitForJobs()
    {
        foreach (var handle in _trackedJobs)
        {
            _jobs.Wait(handle);
        }

        _trackedJobs.Clear();
    }

    private void RemoveDoneJobs()
    {
        var count = 0;
        foreach (var handle in _trackedJobs)
        {
            if (!_jobs.IsDone(handle))
            {
                _trackedJobs[count++] = handle;
            }
        }

        _trackedJobs.RemoveRange(count, _trackedJobs.Count - count);
    }

    private void ApplyFinishedRuns()
    {
        var count = 0;
        while (count < _pendingRuns.Count && _jobs.IsDone(_pendingRuns[count].Handle))
        {
            ApplyRun(_pendingRuns[count]);
            count++;
        }

        _pendingRuns.RemoveRange(0, count);
    }

    private void ApplyRun(SystemRunData data)
    {
        var measureStart = IsMeasuringSystems && data.Query.HasChanges ? Stopwatch.GetTimestamp() : 0;
        for (var batch = 0; batch < data.BatchCount; batch++)
        {
            if (data.GetBuffer(batch) is { } buffer)
            {
                Apply(buffer);
            }
        }

        if (measureStart != 0)
        {
            data.Query.AddApplyTime(Stopwatch.GetTimestamp() - measureStart);
        }

        EndRun(data);
    }

    private void EndRun(SystemRunData data)
    {
        _returnBuffer ??= ReturnBuffer;
        data.End(_returnBuffer);
        _freeRunData.Push(data);
    }

    private unsafe void Apply(WorldChangeBuffer buffer)
    {
        if (buffer.Changes.Count == 0)
        {
            return;
        }

        _isApplying = true;
        _created.Clear();
        fixed (byte* values = buffer.Values)
        {
            foreach (var change in buffer.Changes)
            {
                var entity = Resolve(change.Entity);
                var other = Resolve(change.Other);
                var value = change.ValueOffset >= 0 ? values + change.ValueOffset : null;
                switch (change.Kind)
                {
                    case WorldChangeKind.Create:
                        _created.Add(CreateIn(_emptyTable));
                        break;
                    case WorldChangeKind.Destroy:
                        DestroyNow(entity);
                        break;
                    case WorldChangeKind.Set when IsAlive(entity) && CheckComponent(change.Type!, "WorldChanges.Set"):
                        SetRaw(entity, change.Type!, value);
                        break;
                    case WorldChangeKind.Remove when IsAlive(entity):
                        RemoveNow(entity, change.Type!);
                        break;
                    case WorldChangeKind.SetParent when IsAlive(entity) && IsAlive(other):
                        if (CheckParent(entity, other))
                        {
                            SetParentNow(entity, other);
                        }

                        break;
                    case WorldChangeKind.RemoveParent:
                        RemoveParentNow(entity);
                        break;
                    case WorldChangeKind.SetRelationship when IsAlive(entity) && IsAlive(other):
                        GetRelationshipStore(change.Type!).SetRaw(entity, other, value);
                        break;
                    case WorldChangeKind.RemoveRelationship when IsAlive(entity):
                        _ = GetRelationshipStore(change.Type!).Remove(entity, other);
                        break;
                    default:
                        break;
                }
            }
        }

        _created.Clear();
        _isApplying = false;
    }

    private Entity Resolve(Entity entity)
    {
        if (!entity.IsPlaceholder)
        {
            return entity;
        }

        return entity.Index < _created.Count ? _created[entity.Index] : default;
    }

    private WorldChangeBuffer RentBuffer()
    {
        return _freeBuffers.Count > 0 ? _freeBuffers.Pop() : new WorldChangeBuffer();
    }

    private void ReturnBuffer(WorldChangeBuffer buffer)
    {
        buffer.Clear();
        _freeBuffers.Push(buffer);
    }

    private SystemQuery GetQuery<TSystem>(in TSystem system)
        where TSystem : struct, ISystem
    {
        var index = SystemQueryIndex<TSystem>.Value;
        if (index >= _queriesByIndex.Length)
        {
            Array.Resize(ref _queriesByIndex, Math.Max(_queriesByIndex.Length * 2, index + 1));
        }

        if (_queriesByIndex[index] is { } query)
        {
            return query;
        }

        query = new SystemQuery(GetSystemName(typeof(TSystem)));
        var builder = new SystemQueryBuilder(query);
        var copy = system;
        copy.DescribeQuery(ref builder);
        foreach (var term in query.Terms)
        {
            _ = GetUse(term.Type);
        }

        foreach (var table in _tables)
        {
            query.AddIfMatches(table);
        }

        _queriesByIndex[index] = query;
        _queries.Add(query);
        return query;
    }

    private static string GetSystemName(Type type)
    {
        var name = type.Name;
        var genericMark = name.IndexOf('`', StringComparison.Ordinal);
        return type.IsGenericType && genericMark > 0
            ? $"{name[..genericMark]}<{type.GetGenericArguments()[0].Name}>"
            : name;
    }

    private void MatchQueries(Table table)
    {
        foreach (var query in _queries)
        {
            query.AddIfMatches(table);
        }
    }

    private bool CheckSingletons<TSystem>(SystemQuery query)
        where TSystem : struct, ISystem
    {
        foreach (var term in query.Terms)
        {
            if (term.Type.Storage != ComponentStorage.Singleton || GetSingletonStore(term.Type).IsSet)
            {
                continue;
            }

            if (Checks.IsEnabled)
            {
                Checks.Fail(_logger, $"The system {typeof(TSystem).Name} uses the singleton {term.Type.Name}, which isn't set. Set it with World.SetSingleton first.");
            }

            return false;
        }

        return true;
    }

    private abstract class SystemEntry
    {
        public abstract void Schedule(World world);
    }

    private sealed class SystemEntry<TSystem>(TSystem system) : SystemEntry
        where TSystem : struct, ISystem
    {
        public override void Schedule(World world)
        {
            _ = world.Schedule(system);
        }
    }
}
