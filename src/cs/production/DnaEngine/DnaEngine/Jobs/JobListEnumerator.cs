// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public ref struct JobListEnumerator<T>
    where T : unmanaged
{
    private readonly JobList<T> _list;
    private ReadOnlySpan<T> _items;
    private JobListSegment _rest;
    private int _nextSegment;
    private int _index;

    internal JobListEnumerator(JobList<T> list)
    {
        _list = list;
        _index = -1;
    }

    public readonly ref readonly T Current => ref _items[_index];

    public bool MoveNext()
    {
        if (++_index < _items.Length)
        {
            return true;
        }

        while (_rest.Count == 0 && _nextSegment < _list.SegmentCount)
        {
            _rest = _list.GetSegment(_nextSegment++);
        }

        if (_rest.Count == 0)
        {
            _items = default;
            _index = 0;
            return false;
        }

        _items = _list.TakeItems(ref _rest);
        _index = 0;
        return true;
    }
}
