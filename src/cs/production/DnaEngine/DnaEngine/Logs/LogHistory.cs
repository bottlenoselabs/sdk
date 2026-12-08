// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The newest messages that the application logged, to show them in the game, such as in the developer menu's console: what its loggers
///     let through, which is what's <see cref="LogLevel.Information" /> and more severe without a logger factory of its own, and the commands
///     that were typed and what they said. It keeps the newest <see cref="Capacity" />. See <see cref="Application.LogHistory" />.
/// </summary>
/// <remarks>
///     <para>
///         Messages can be added from any thread, as SDL logs from any. Adding one makes no garbage, so a message that's logged in a frame
///         only costs its own string.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class LogHistory
{
    /// <summary>
    ///     How many messages it keeps.
    /// </summary>
    public const int Capacity = 512;

    private readonly Lock _lock = new();
    private readonly LogHistoryEntry[] _entries = new LogHistoryEntry[Capacity];
    private readonly long _startTimestamp = Stopwatch.GetTimestamp();
    private long _addedCount;

    /// <summary>
    ///     Gets the number of messages it keeps now.
    /// </summary>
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

    /// <summary>
    ///     Gets the number of messages that were ever added, also those it doesn't keep anymore. It changes with each message, so that what
    ///     shows them knows when to look again. See <see cref="TryGet" />.
    /// </summary>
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

    /// <summary>
    ///     Gets a message that it keeps, from the oldest.
    /// </summary>
    /// <param name="index">From 0, the oldest, to <see cref="Count" /> - 1, the newest.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There's no message at the index.</exception>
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

    /// <summary>
    ///     Gets a message by its number, counted from the first that was ever added, so that its number stays the same while others are
    ///     added: from <see cref="AddedCount" /> - <see cref="Count" /> to <see cref="AddedCount" /> - 1.
    /// </summary>
    /// <param name="number">The message's number.</param>
    /// <param name="entry">The message, if it keeps it.</param>
    /// <returns><c>true</c> if it keeps it; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Adds a message, with the time since the history was made, which is when the application was.
    /// </summary>
    /// <param name="level">How severe it is.</param>
    /// <param name="category">The name of the logger, or what else it's of.</param>
    /// <param name="message">The message.</param>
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

/// <summary>
///     A message of a <see cref="LogHistory" />.
/// </summary>
/// <param name="Time">When it was logged, since the application was made.</param>
/// <param name="Level">How severe it is.</param>
/// <param name="Category">The name of the logger, or what else it's of.</param>
/// <param name="Message">The message.</param>
[PublicAPI]
public readonly record struct LogHistoryEntry(
    TimeSpan Time,
    LogLevel Level,
    string Category,
    string Message);
