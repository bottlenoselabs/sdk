// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobQueue : IDisposable
{
    public const int Stop = -1;

    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _entries = new(0);
    private int[] _items = new int[64];
    private int _head;
    private int _count;

    public bool HasEntries => _entries.CurrentCount > 0;

    public void Enqueue(int slot, int copies)
    {
        lock (_lock)
        {
            if (_count + copies > _items.Length)
            {
                Grow(_count + copies);
            }

            for (var i = 0; i < copies; i++)
            {
                _items[(_head + _count) % _items.Length] = slot;
                _count++;
            }
        }

        _entries.Release(copies);
    }

    public void EnqueueFirst(int slot, int copies)
    {
        lock (_lock)
        {
            if (_count + copies > _items.Length)
            {
                Grow(_count + copies);
            }

            for (var i = 0; i < copies; i++)
            {
                _head = (_head + _items.Length - 1) % _items.Length;
                _items[_head] = slot;
                _count++;
            }
        }

        _entries.Release(copies);
    }

    public int Dequeue()
    {
        _entries.Wait();
        return Take();
    }

    public bool TryDequeue(out int slot)
    {
        if (!_entries.Wait(0))
        {
            slot = 0;
            return false;
        }

        slot = Take();
        return true;
    }

    public void Dispose()
    {
        _entries.Dispose();
    }

    private int Take()
    {
        lock (_lock)
        {
            var slot = _items[_head];
            _head = (_head + 1) % _items.Length;
            _count--;
            return slot;
        }
    }

    private void Grow(int minimumLength)
    {
        var length = _items.Length;
        while (length < minimumLength)
        {
            length *= 2;
        }

        var items = new int[length];
        for (var i = 0; i < _count; i++)
        {
            items[i] = _items[(_head + i) % _items.Length];
        }

        _items = items;
        _head = 0;
    }
}
