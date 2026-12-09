// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Diorama;

internal sealed class MemoryHistory
{
    private const int Count = 240;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.25);

    private readonly float[] _total = new float[Count];
    private readonly float[] _objects = new float[Count];
    private readonly float[] _native = new float[Count];
    private readonly float[] _gpu = new float[Count];
    private readonly float[] _collections = new float[Count];
    private TimeSpan _sinceLast;
    private long _committed;

    public ReadOnlyMemory<float> Total => _total;

    public ReadOnlyMemory<float> Objects => _objects;

    public ReadOnlyMemory<float> Native => _native;

    public ReadOnlyMemory<float> Gpu => _gpu;

    public ReadOnlyMemory<float> Collections => _collections;

    public int FirstIndex { get; private set; }

    public int LastIndex => (FirstIndex + Count - 1) % Count;

    public int CollectionCount { get; private set; }

    public void Update(TimeSpan deltaTime)
    {
        _sinceLast += deltaTime;
        if (_sinceLast >= Interval)
        {
            Measure();
        }
    }

    public void Measure()
    {
        _sinceLast = TimeSpan.Zero;
        var total = Environment.WorkingSet;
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
        _gpu[FirstIndex] = ToMegabytes(GpuMemory.Measure());

        _collections[FirstIndex] = collectionCount > CollectionCount ? float.MaxValue : 0;
        CollectionCount = collectionCount;
        FirstIndex = (FirstIndex + 1) % Count;
    }

    private static float ToMegabytes(long bytes)
    {
        return bytes / 1_000_000f;
    }
}
