// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobSlot
{
    public int State;

    public int PendingDependencies;

    public int RemainingBatches;

    public int Users;

    public JobSlot(Jobs jobs, int index)
    {
        Jobs = jobs;
        Index = index;
    }

    public Jobs Jobs { get; }

    public int Index { get; }

    public int Version { get; set; } = 1;

    public JobHandle Handle => new(Jobs, Index, Version);

    public long Number { get; set; }

    public bool IsObserved { get; set; }

    public JobPoolKind Pool { get; set; }

    public JobKind Kind { get; set; }

    public JobStore? Store { get; set; }

    public int StoreIndex { get; set; }

    public int ResultIndex { get; set; }

    public int Count { get; set; }

    public int BatchSize { get; set; }

    public int BatchCount { get; set; }

    public JobBatchRun[] Runs { get; set; } = [];

    public int RunCount { get; set; }

    public JobHandle[] Dependencies { get; private set; } = new JobHandle[2];

    public int DependencyCount { get; set; }

    public JobSlot[] Dependents { get; private set; } = new JobSlot[2];

    public int DependentCount { get; set; }

    public long Visit { get; set; }

    public IJobList?[] Lists { get; private set; } = new IJobList?[1];

    public int[] ListSegments { get; private set; } = new int[1];

    public int ListCount { get; private set; }

    public void AddList(IJobList list, int firstSegment)
    {
        if (ListCount == Lists.Length)
        {
            var lists = Lists;
            var segments = ListSegments;
            Array.Resize(ref lists, lists.Length * 2);
            Array.Resize(ref segments, segments.Length * 2);
            Lists = lists;
            ListSegments = segments;
        }

        Lists[ListCount] = list;
        ListSegments[ListCount++] = firstSegment;
    }

    public bool HasList(IJobList list)
    {
        return Lists.AsSpan(0, ListCount).Contains(list);
    }

    public void ClearLists()
    {
        Lists.AsSpan(0, ListCount).Clear();
        ListCount = 0;
    }

    public bool HasDependency(JobHandle handle)
    {
        return Dependencies.AsSpan(0, DependencyCount).Contains(handle);
    }

    public void AddDependency(JobHandle handle)
    {
        if (DependencyCount == Dependencies.Length)
        {
            var dependencies = Dependencies;
            Array.Resize(ref dependencies, dependencies.Length * 2);
            Dependencies = dependencies;
        }

        Dependencies[DependencyCount++] = handle;
    }

    public void AddDependent(JobSlot slot)
    {
        if (DependentCount == Dependents.Length)
        {
            var dependents = Dependents;
            Array.Resize(ref dependents, dependents.Length * 2);
            Dependents = dependents;
        }

        Dependents[DependentCount++] = slot;
    }
}
