// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class JobList<T> : IJobList, IDisposable
    where T : unmanaged
{
    private const int SegmentBlockSize = 1024;
    private const int BlockSizeInBytes = 16 * 1024;
    private const int SmallestBlockItemCount = 16;
    private const int NoSegment = -1;
    private const int NoBlock = -1;

    private static readonly int BlockItemCount = Math.Max(BlockSizeInBytes / Unsafe.SizeOf<T>(), SmallestBlockItemCount);

    private readonly Lock _blocksLock = new();
    private readonly NativeHeap _heap;
    private JobListThread[] _threads = new JobListThread[1];
    private JobListBlock<T>[] _blocks = [];
    private int _usedBlockCount;
    private JobListSegment[][] _segmentBlocks = [];
    private int _segmentCount;
    private int _mainThreadSegment = NoSegment;

    public JobList(Jobs jobs, string? name = null)
    {
        _heap = jobs.ListHeap;
        Use = new JobDataUse(name ?? typeof(T).Name, "JobList");
    }

    public string Name => Use.Name;

    public int Count
    {
        get
        {
            if (Checks.IsEnabled)
            {
                Use.CheckMainThread(isWrite: false);
            }

            var count = 0;
            foreach (ref readonly var thread in _threads.AsSpan())
            {
                count += thread.Count;
            }

            return count;
        }
    }

    internal JobDataUse Use { get; }

    internal int SegmentCount => _segmentCount;

    public void Add(in T item)
    {
        var index = Jobs.CurrentThreadIndex;
        var threads = _threads;
        if ((uint)index < (uint)threads.Length && threads[index].IsInBatch)
        {
            Add(ref threads[index], item);
            return;
        }

        AddOutsideBatch(item);
    }

    public void Clear()
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: true);
        }

        ReserveBlocks(_usedBlockCount + _threads.Length);
        _threads.AsSpan().Clear();
        _usedBlockCount = 0;
        _segmentCount = 0;
        _mainThreadSegment = NoSegment;
    }

    public int CopyTo(Span<T> destination)
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: false);
        }

        var copiedCount = 0;
        for (var i = 0; i < _segmentCount; i++)
        {
            var rest = GetSegment(i);
            while (rest.Count > 0)
            {
                var items = TakeItems(ref rest);
                var count = Math.Min(items.Length, destination.Length - copiedCount);
                items[..count].CopyTo(destination[copiedCount..]);
                copiedCount += count;
                if (copiedCount == destination.Length)
                {
                    return copiedCount;
                }
            }
        }

        return copiedCount;
    }

    public void Dispose()
    {
        lock (_blocksLock)
        {
            foreach (var block in _blocks)
            {
                block.Free(_heap);
            }

            _blocks = [];
            _usedBlockCount = 0;
            _threads.AsSpan().Clear();
            _segmentCount = 0;
        }
    }

    public JobListEnumerator<T> GetEnumerator()
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: false);
        }

        return new JobListEnumerator<T>(this);
    }

    int IJobList.Reserve(int threadCount, int batchCount)
    {
        if (threadCount > _threads.Length)
        {
            Use.Jobs?.WaitForUse(Use, isWrite: true);
            Array.Resize(ref _threads, threadCount);
        }

        _mainThreadSegment = NoSegment;
        return ReserveSegments(batchCount);
    }

    void IJobList.BeginBatch(int thread)
    {
        ref var state = ref _threads[thread];
        state.BatchCount = 0;
        state.IsInBatch = true;
    }

    void IJobList.EndBatch(int thread, int segment)
    {
        ref var state = ref _threads[thread];
        GetSegment(segment) = new JobListSegment(state.BatchBlock, state.BatchStart, state.BatchCount);
        state.IsInBatch = false;
    }

    internal ref JobListSegment GetSegment(int index)
    {
        return ref Volatile.Read(ref _segmentBlocks)[index / SegmentBlockSize][index % SegmentBlockSize];
    }

    internal ReadOnlySpan<T> TakeItems(scoped ref JobListSegment rest)
    {
        var block = _blocks[rest.Block];
        var count = Math.Min(rest.Count, BlockItemCount - rest.Start);
        ReadOnlySpan<T> items = block.Items.Slice(rest.Start, count);
        rest = new JobListSegment(block.Next, 0, rest.Count - count);
        return items;
    }

    private void Add(ref JobListThread thread, in T item)
    {
        if (!thread.HasBlock || thread.BlockCount == BlockItemCount)
        {
            TakeBlock(ref thread);
        }

        if (thread.BatchCount == 0)
        {
            thread.BatchBlock = thread.Block;
            thread.BatchStart = thread.BlockCount;
        }

        Volatile.Read(ref _blocks)[thread.Block].Items[thread.BlockCount++] = item;
        thread.BatchCount++;
        thread.Count++;
    }

    private void AddOutsideBatch(in T item)
    {
        if (Jobs.IsCurrentThreadInJob)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail(
                    Checks.Logger,
                    $"The JobList '{Name}' is added to by a job or a system that doesn't have it as a field, so its items would have no order. Make the list a field of the job or the system. The item is left out.");
            }

            return;
        }

        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: true);
        }

        ref var thread = ref _threads[0];
        if (_mainThreadSegment == NoSegment)
        {
            thread.BatchCount = 0;
            Add(ref thread, item);
            _mainThreadSegment = ReserveSegments(1);
            GetSegment(_mainThreadSegment) = new JobListSegment(thread.BatchBlock, thread.BatchStart, 1);
            return;
        }

        Add(ref thread, item);
        ref var segment = ref GetSegment(_mainThreadSegment);
        segment = segment with { Count = segment.Count + 1 };
    }

    private void TakeBlock(ref JobListThread thread)
    {
        var index = Interlocked.Increment(ref _usedBlockCount) - 1;
        if (index >= Volatile.Read(ref _blocks).Length)
        {
            ReserveBlocks(index + 1);
        }

        var blocks = Volatile.Read(ref _blocks);
        blocks[index].Next = NoBlock;
        if (thread.HasBlock)
        {
            blocks[thread.Block].Next = index;
        }

        thread.Block = index;
        thread.BlockCount = 0;
        thread.HasBlock = true;
    }

    private void ReserveBlocks(int count)
    {
        if (count <= Volatile.Read(ref _blocks).Length)
        {
            return;
        }

        lock (_blocksLock)
        {
            var blocks = _blocks;
            if (count <= blocks.Length)
            {
                return;
            }

            var grown = new JobListBlock<T>[Math.Max(count, blocks.Length * 2)];
            blocks.CopyTo(grown, 0);
            for (var i = blocks.Length; i < grown.Length; i++)
            {
                grown[i] = new JobListBlock<T>(_heap, BlockItemCount);
            }

            Volatile.Write(ref _blocks, grown);
        }
    }

    private int ReserveSegments(int count)
    {
        var first = _segmentCount;
        var blockCount = (first + count + SegmentBlockSize - 1) / SegmentBlockSize;
        if (blockCount > _segmentBlocks.Length)
        {
            var blocks = new JobListSegment[blockCount][];
            _segmentBlocks.CopyTo(blocks, 0);
            for (var i = _segmentBlocks.Length; i < blockCount; i++)
            {
                blocks[i] = new JobListSegment[SegmentBlockSize];
            }

            Volatile.Write(ref _segmentBlocks, blocks);
        }

        for (var i = first; i < first + count; i++)
        {
            GetSegment(i) = default;
        }

        _segmentCount = first + count;
        return first;
    }
}
