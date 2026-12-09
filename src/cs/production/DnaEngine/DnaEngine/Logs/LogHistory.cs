// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class LogHistory
{
    public const int Capacity = 512;

    private readonly Lock _lock = new();
    private readonly LogHistoryEntry[] _entries = new LogHistoryEntry[Capacity];
    private readonly long _startTimestamp = Stopwatch.GetTimestamp();
    private long _addedCount;

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return (int)Math.Min(_addedCount, Capacity);
            }
        }
    }

    public long AddedCount
    {
        get
        {
            lock (_lock)
            {
                return _addedCount;
            }
        }
    }

    public LogHistoryEntry this[int index]
    {
        get
        {
            lock (_lock)
            {
                var count = (int)Math.Min(_addedCount, Capacity);
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
                return _entries[(int)((_addedCount - count + index) % Capacity)];
            }
        }
    }

    public bool TryGet(long number, out LogHistoryEntry entry)
    {
        lock (_lock)
        {
            if (number < 0 || number >= _addedCount || number < _addedCount - Capacity)
            {
                entry = default;
                return false;
            }

            entry = _entries[number % Capacity];
            return true;
        }
    }

    public void Add(
        LogLevel level,
        string category,
        string message)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(message);
        var time = Stopwatch.GetElapsedTime(_startTimestamp);
        lock (_lock)
        {
            _entries[_addedCount % Capacity] = new LogHistoryEntry(time, level, category, message);
            _addedCount++;
        }
    }
}

[PublicAPI]
public readonly record struct LogHistoryEntry(
    TimeSpan Time,
    LogLevel Level,
    string Category,
    string Message);
