// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Unicode;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine;

internal sealed class LogFile : ILoggerProvider
{
    public const int DefaultMaximumFileCount = 10;

    public const long DefaultMaximumSize = 16 * 1024 * 1024;

    public const string Category = "DnaEngine";

    private const string TimePattern = "0000-00-00_00-00-00Z_";
    private const string Extension = ".log";
    private const string CrashReportExtension = ".ips";

    private const string Indent = "    ";

    private readonly Lock _lock = new();
    private readonly SafeFileHandle _handle;
    private readonly long _maximumSize;
    private readonly long _startTimestamp;
    private readonly bool _isAppending;
    private readonly byte[] _bytes = new byte[4096];
    private int _byteCount;
    private long _size;
    private bool _hasUnhandledException;
    private volatile bool _isFull;
    private volatile bool _isClosed;

    public string FilePath { get; }

    public bool IsOpen => !_isClosed && !_isFull;

    public long StartTimestamp => _startTimestamp;

    private LogFile(
        string filePath,
        SafeFileHandle handle,
        long maximumSize,
        long startTimestamp,
        bool isAppending = false)
    {
        FilePath = filePath;
        _handle = handle;
        _maximumSize = maximumSize;
        _startTimestamp = startTimestamp;
        _isAppending = isAppending;
    }

    public static LogFile Create(
        string directory,
        string name,
        int maximumFileCount = DefaultMaximumFileCount,
        long maximumSize = DefaultMaximumSize)
    {
        var handle = CreateRunFile(directory, name, Extension, maximumFileCount, out var path);
        DeleteOldest(Path.GetDirectoryName(path)!, name + "_", CrashReportExtension, maximumFileCount - 1);
        return new LogFile(path, handle, maximumSize, Stopwatch.GetTimestamp());
    }

    public static LogFile OpenToAppend(string filePath, long startTimestamp)
    {
        var handle = File.OpenHandle(filePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        return new LogFile(filePath, handle, DefaultMaximumSize, startTimestamp, isAppending: true) { _size = RandomAccess.GetLength(handle) };
    }

    public static SafeFileHandle CreateRunFile(
        string directory,
        string name,
        string extension,
        int maximumFileCount,
        out string path)
    {
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        var prefix = name + "_";
        DeleteOldest(directory, prefix, extension, maximumFileCount - 1);

        var time = DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        var stem = string.Create(CultureInfo.InvariantCulture, $"{prefix}{time}Z_{Environment.ProcessId}");
        for (var i = 1; ; i++)
        {
            path = Path.Combine(directory, i == 1 ? stem + extension : string.Create(CultureInfo.InvariantCulture, $"{stem}_{i}{extension}"));
            try
            {
                return File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            }
            catch (IOException) when (i < 100 && File.Exists(path))
            {
            }
        }
    }

    public static void DeleteOldest(
        string directory,
        string prefix,
        string extension,
        int keptCount)
    {
        var paths = new List<string>();
        foreach (var path in Directory.EnumerateFiles(directory, $"{prefix}*{extension}"))
        {
            if (IsOwnFileName(Path.GetFileName(path.AsSpan()), prefix))
            {
                paths.Add(path);
            }
        }

        paths.Sort(StringComparer.Ordinal);
        for (var i = 0; i < paths.Count - keptCount; i++)
        {
            try
            {
                File.Delete(paths[i]);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public void WriteHeader(ReadOnlySpan<char> text)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            Append(text.TrimEnd("\r\n"));
            Append("\n\n");
            Flush();
        }
    }

    public void Write(
        LogLevel level,
        string category,
        ReadOnlySpan<char> message,
        Exception? exception = null)
    {
        lock (_lock)
        {
            if (!IsOpen)
            {
                return;
            }

            WriteMessage(level, category, message, exception);
            if (_size >= _maximumSize)
            {
                _isFull = true;
                WriteMessage(LogLevel.Warning, Category, "The log file is full. Nothing more is written to it, except an unhandled exception.", null);
            }
        }
    }

    public void WriteUnhandledException(Exception exception)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            _hasUnhandledException = true;
            WriteMessage(LogLevel.Critical, Category, "Unhandled exception. The application ends.", exception);
        }
    }

    public void WriteEnding(LogLevel level, ReadOnlySpan<char> message)
    {
        lock (_lock)
        {
            if (!_isClosed)
            {
                WriteMessage(level, Category, message, null);
            }
        }
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new LogFileLogger(this, categoryName, LogLevel.Trace);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            if (!_hasUnhandledException && !_isAppending)
            {
                WriteMessage(LogLevel.Information, Category, "The application exited.", null);
            }

            Close();
        }
    }

    private static bool IsOwnFileName(ReadOnlySpan<char> fileName, string prefix)
    {
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || fileName.Length < prefix.Length + TimePattern.Length)
        {
            return false;
        }

        var time = fileName.Slice(prefix.Length, TimePattern.Length);
        for (var i = 0; i < time.Length; i++)
        {
            var isAsInPattern = TimePattern[i] == '0' ? char.IsAsciiDigit(time[i]) : time[i] == TimePattern[i];
            if (!isAsInPattern)
            {
                return false;
            }
        }

        return true;
    }

    private static string GetLevelName(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => " trce ",
            LogLevel.Debug => " dbug ",
            LogLevel.Information => " info ",
            LogLevel.Warning => " warn ",
            LogLevel.Error => " fail ",
            _ => " crit "
        };
    }

    private void WriteMessage(
        LogLevel level,
        string category,
        ReadOnlySpan<char> message,
        Exception? exception)
    {
        AppendTime(Stopwatch.GetElapsedTime(_startTimestamp));
        Append(GetLevelName(level));
        Append(category);
        Append(": ");
        AppendIndented(message);
        if (exception != null)
        {
            Append("\n");
            Append(Indent);
            AppendIndented(exception.ToString());
        }

        Append("\n");
        Flush();
    }

    private void AppendTime(TimeSpan time)
    {
        Span<char> text = stackalloc char[32];
        var index = text.Length;
        index = PrependNumber(text, index, time.Milliseconds, digitCount: 3);
        text[--index] = '.';
        index = PrependNumber(text, index, time.Seconds, digitCount: 2);
        text[--index] = ':';
        index = PrependNumber(text, index, time.Minutes, digitCount: 2);
        text[--index] = ':';
        index = PrependNumber(text, index, (long)time.TotalHours, digitCount: 2);
        Append(text[index..]);
    }

    private static int PrependNumber(
        Span<char> text,
        int index,
        long number,
        int digitCount)
    {
        for (var i = 0; i < digitCount || number > 0; i++)
        {
            text[--index] = (char)('0' + (number % 10));
            number /= 10;
        }

        return index;
    }

    private void AppendIndented(ReadOnlySpan<char> text)
    {
        text = text.TrimEnd("\r\n");
        while (true)
        {
            var index = text.IndexOf('\n');
            if (index < 0)
            {
                Append(text);
                return;
            }

            Append(text[..index].TrimEnd('\r'));
            Append("\n");
            text = text[(index + 1)..];

            if (text[0] is not ('\r' or '\n'))
            {
                Append(Indent);
            }
        }
    }

    private void Append(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            var status = Utf8.FromUtf16(text, _bytes.AsSpan(_byteCount), out var readCount, out var writtenCount);
            _byteCount += writtenCount;
            text = text[readCount..];
            if (status == OperationStatus.DestinationTooSmall)
            {
                Flush();
            }
        }
    }

    private void Flush()
    {
        if (_byteCount == 0 || _isClosed)
        {
            _byteCount = 0;
            return;
        }

        try
        {
            RandomAccess.Write(_handle, _bytes.AsSpan(0, _byteCount), _size);
            _size += _byteCount;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Close();
        }

        _byteCount = 0;
    }

    private void Close()
    {
        _isClosed = true;
        _handle.Dispose();
    }
}
