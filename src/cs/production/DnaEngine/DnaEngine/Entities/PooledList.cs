// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;

namespace bottlenoselabs.DnaEngine;

internal struct PooledList<T>
{
    private T[]? _items;

    public int Count { get; private set; }

    public readonly Span<T> AsSpan()
    {
        return _items == null ? default : _items.AsSpan(0, Count);
    }

    public void Add(T item)
    {
        if (_items == null || Count == _items.Length)
        {
            Grow();
        }

        _items![Count++] = item;
    }

    public void RemoveAt(int index)
    {
        var items = _items!;
        Array.Copy(items, index + 1, items, index, Count - index - 1);
        Count--;
        items[Count] = default!;
    }

    public void Clear()
    {
        if (_items != null)
        {
            ArrayPool<T>.Shared.Return(_items);
            _items = null;
        }

        Count = 0;
    }

    private void Grow()
    {
        var items = ArrayPool<T>.Shared.Rent(Math.Max(4, Count * 2));
        if (_items != null)
        {
            _items.AsSpan(0, Count).CopyTo(items);
            ArrayPool<T>.Shared.Return(_items);
        }

        _items = items;
    }
}
