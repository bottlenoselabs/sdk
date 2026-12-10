// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal abstract class JobStore
{
    protected JobStore(string jobName)
    {
        JobName = jobName;
    }

    public string JobName { get; }

    public abstract void Run(
        Jobs jobs,
        JobSlot slot,
        int participant);

    public abstract void ListJobData(int index, ref JobDataList list);

    public abstract void Remove(int index);
}

internal abstract class JobStore<TJob> : JobStore
    where TJob : struct
{
    private TJob[] _items = new TJob[4];
    private int[] _free = new int[4];
    private int _freeCount;
    private int _count;

    protected JobStore()
        : base(typeof(TJob).Name)
    {
    }

    protected JobStore(string jobName)
        : base(jobName)
    {
    }

    protected TJob[] Items => Volatile.Read(ref _items);

    public int Add(in TJob job)
    {
        int index;
        if (_freeCount > 0)
        {
            index = _free[--_freeCount];
        }
        else
        {
            index = _count++;
            if (index == _items.Length)
            {
                var items = new TJob[_items.Length * 2];
                _items.AsSpan().CopyTo(items);
                Volatile.Write(ref _items, items);
            }
        }

        _items[index] = job;
        return index;
    }

    public override void Remove(int index)
    {
        _items[index] = default;
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _free.Length * 2);
        }

        _free[_freeCount++] = index;
    }
}
