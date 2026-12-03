// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Diorama;

/// <summary>
///     How much memory the game used in the last minute, in megabytes. The oldest is at <see cref="FirstIndex" />, and 0 is for when the game
///     didn't run yet.
/// </summary>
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

    /// <summary>
    ///     Gets the memory of the whole process that's in RAM.
    /// </summary>
    public ReadOnlyMemory<float> Total => _total;

    /// <summary>
    ///     Gets the memory of C# objects. Also of those that the garbage collector hasn't freed yet.
    /// </summary>
    public ReadOnlyMemory<float> Objects => _objects;

    /// <summary>
    ///     Gets the memory in RAM that isn't for C# objects: that of SDL, the GPU's driver, and .NET itself.
    /// </summary>
    public ReadOnlyMemory<float> Native => _native;

    /// <summary>
    ///     Gets the memory on the GPU, or 0 if it can't be measured.
    /// </summary>
    public ReadOnlyMemory<float> Gpu => _gpu;

    /// <summary>
    ///     Gets when there were garbage collections: a number higher than any size, and otherwise 0.
    /// </summary>
    public ReadOnlyMemory<float> Collections => _collections;

    public int FirstIndex { get; private set; }

    /// <summary>
    ///     Gets the index of the last measurement.
    /// </summary>
    public int LastIndex => (FirstIndex + Count - 1) % Count;

    /// <summary>
    ///     Gets the number of garbage collections since the game started.
    /// </summary>
    public int CollectionCount { get; private set; }

    /// <summary>
    ///     Measures it when it's time to.
    /// </summary>
    public void Update(TimeSpan deltaTime)
    {
        _sinceLast += deltaTime;
        if (_sinceLast >= Interval)
        {
            Measure();
        }
    }

    /// <summary>
    ///     Measures it now.
    /// </summary>
    public void Measure()
    {
        _sinceLast = TimeSpan.Zero;
        var total = Environment.WorkingSet;
        var objects = GC.GetTotalMemory(false);
        // The garbage collector keeps the memory of what it freed, for new objects. That isn't native, or native would go up with each
        // collection, and down as the game makes objects. How much it keeps is only known as of the last collection
        // So it's only asked for then, because asking makes garbage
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

        // Of any generation: those of an older one count for the younger ones too
        _collections[FirstIndex] = collectionCount > CollectionCount ? float.MaxValue : 0;
        CollectionCount = collectionCount;
        FirstIndex = (FirstIndex + 1) % Count;
    }

    private static float ToMegabytes(long bytes)
    {
        return bytes / 1_000_000f;
    }
}
