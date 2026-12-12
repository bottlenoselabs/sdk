// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class MemoryHistory : IDisposable
{
    private const int Capacity = 240;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.25);
    private static readonly TimeSpan AllocationInterval = TimeSpan.FromSeconds(1);

    private readonly GpuDevice? _device;
    private readonly MemoryManager _memory;
    private readonly WorkingSet _workingSet = new();
    private readonly float[] _total = new float[Capacity];
    private readonly float[] _objects = new float[Capacity];
    private readonly float[] _native = new float[Capacity];
    private readonly float[] _gpu = new float[Capacity];
    private readonly float[] _collections = new float[Capacity];
    private readonly float[] _budgeted = new float[Capacity];
    private TimeSpan _sinceLast;
    private TimeSpan _sinceAllocationsCounted;
    private long _allocatedBytes;
    private long _committed;
    private bool _isCountingAllocations;

    public MemoryHistory(GpuDevice? device, MemoryManager memory)
    {
        _device = device;
        _memory = memory;
    }

    public ReadOnlyMemory<float> Total => _total;

    public ReadOnlyMemory<float> Objects => _objects;

    public ReadOnlyMemory<float> Native => _native;

    public ReadOnlyMemory<float> Gpu => _gpu;

    public ReadOnlyMemory<float> Collections => _collections;

    public ReadOnlyMemory<float> Budgeted => _budgeted;

    public bool IsGpuMeasured => _device is { CanMeasureMemory: true };

    public int FirstIndex { get; private set; }

    public int LastIndex => (FirstIndex + Capacity - 1) % Capacity;

    public int CollectionCount { get; private set; }

    public double AllocatedBytesPerSecond { get; private set; }

    public void Pause()
    {
        _isCountingAllocations = false;
    }

    public void Dispose()
    {
        _workingSet.Dispose();
    }

    public void Update(TimeSpan deltaTime)
    {
        if (!_isCountingAllocations)
        {
            _isCountingAllocations = true;
            _allocatedBytes = GC.GetTotalAllocatedBytes();
            _sinceAllocationsCounted = TimeSpan.Zero;
        }

        _sinceLast += deltaTime;
        _sinceAllocationsCounted += deltaTime;
        if (_sinceLast >= Interval)
        {
            Measure();
        }

        if (_sinceAllocationsCounted >= AllocationInterval)
        {
            var allocatedBytes = GC.GetTotalAllocatedBytes();
            AllocatedBytesPerSecond = (allocatedBytes - _allocatedBytes) / _sinceAllocationsCounted.TotalSeconds;
            _allocatedBytes = allocatedBytes;
            _sinceAllocationsCounted = TimeSpan.Zero;
        }
    }

    private void Measure()
    {
        _sinceLast = TimeSpan.Zero;
        var total = _workingSet.Measure();
        var objects = GC.GetTotalMemory(false);
        var collectionCount = GC.CollectionCount(0);
        if (collectionCount > CollectionCount)
        {
            _committed = GC.GetGCMemoryInfo(GCKind.Any).TotalCommittedBytes;
        }

        var kept = Math.Max(_committed, objects);
        _total[FirstIndex] = ToMegabytes(total);
        _objects[FirstIndex] = ToMegabytes(objects);
        _native[FirstIndex] = ToMegabytes(Math.Max(total - kept, 0));
        _gpu[FirstIndex] = ToMegabytes(_device?.MeasureMemory() ?? 0);
        _budgeted[FirstIndex] = ToMegabytes(GetBudgeted());

        _collections[FirstIndex] = collectionCount > CollectionCount ? float.MaxValue : 0;
        CollectionCount = collectionCount;
        FirstIndex = (FirstIndex + 1) % Capacity;
    }

    private long GetBudgeted()
    {
        long committed = 0;
        foreach (var budget in _memory.Budgets)
        {
            committed += budget.IsMeasured ? 0 : budget.Committed;
        }

        return committed;
    }

    private static float ToMegabytes(long bytes)
    {
        return bytes / 1_000_000f;
    }
}
