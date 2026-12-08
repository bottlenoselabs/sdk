// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Unicode;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The file that an application writes what it logs to: one for each time it runs, in a folder that keeps the newest ones.
/// </summary>
/// <remarks>
///     <para>
///         Each message goes to the operating system as it's logged, so the file has everything up to the moment that the application
///         crashes, also in native code. That's slower than writing many at once, which doesn't matter for what an application logs.
///     </para>
///     <para>
///         Writing a message makes no garbage, so one that's logged in a frame only costs the message's own string.
///     </para>
/// </remarks>
internal sealed class LogFile : ILoggerProvider
{
    /// <summary>
    ///     The files that a folder keeps for one application, with the one of this run.
    /// </summary>
    public const int DefaultMaximumFileCount = 10;

    /// <summary>
    ///     The size at which a file is full, in bytes. An application that logs in every frame would otherwise fill the disk.
    /// </summary>
    public const long DefaultMaximumSize = 16 * 1024 * 1024;

    /// <summary>
    ///     The category of what the engine writes itself, instead of a logger.
    /// </summary>
    public const string Category = "DnaEngine";

    // Of a file's name, after the application's: when it started in UTC, so the names are in the order of time whatever the time zone. A 0
    // is any digit. The number of the process comes after it
    private const string TimePattern = "0000-00-00_00-00-00Z_";
    private const string Extension = ".log";

    // Of the lines after the first one of a message, such as those of an exception's stack trace: only a message starts with a time
    private const string Indent = "    ";

    private readonly Lock _lock = new();
    private readonly SafeFileHandle _handle;
    private readonly long _maximumSize;
    private readonly long _startTimestamp = Stopwatch.GetTimestamp();
    private readonly byte[] _bytes = new byte[4096];
    private int _byteCount;
    private long _size;
    private bool _hasUnhandledException;
    private volatile bool _isFull;
    private volatile bool _isClosed;

    /// <summary>
    ///     Gets the full path of the file.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    ///     Gets the loggers of an application that has no logger factory of its own. They write what's <see cref="LogLevel.Information" />
    ///     and more severe to the file, as Microsoft's logger factory does when it's not told otherwise.
    /// </summary>
    public ILoggerFactory LoggerFactory { get; }

    /// <summary>
    ///     Gets a value indicating whether messages are still written: until the file is full, closed, or can't be written to.
    /// </summary>
    public bool IsOpen => !_isClosed && !_isFull;

    private LogFile(
        string filePath,
        SafeFileHandle handle,
        long maximumSize)
    {
        FilePath = filePath;
        LoggerFactory = new LogFileLoggerFactory(this);
        _handle = handle;
        _maximumSize = maximumSize;
    }

    /// <summary>
    ///     Creates the file for this run, and deletes the oldest ones of earlier runs.
    /// </summary>
    /// <param name="directory">The folder. It's created if it's not there.</param>
    /// <param name="name">The application's name, which the files' names start with. Only its own files are deleted.</param>
    /// <param name="maximumFileCount">The files that the folder keeps for the application, with the new one.</param>
    /// <param name="maximumSize">The size at which the file is full, in bytes.</param>
    /// <returns>The file.</returns>
    /// <exception cref="IOException">The folder or the file can't be created.</exception>
    /// <exception cref="UnauthorizedAccessException">The application isn't allowed to create the folder or the file.</exception>
    public static LogFile Create(
        string directory,
        string name,
        int maximumFileCount = DefaultMaximumFileCount,
        long maximumSize = DefaultMaximumSize)
    {
        var handle = CreateRunFile(directory, name, Extension, maximumFileCount, out var path);
        return new LogFile(path, handle, maximumSize);
    }

    /// <summary>
    ///     Creates a file for this run of the application, named as a log file is, and deletes the oldest ones of earlier runs with the same
    ///     extension.
    /// </summary>
    /// <param name="directory">The folder. It's created if it's not there.</param>
    /// <param name="name">The application's name, which the files' names start with. Only its own files are deleted.</param>
    /// <param name="extension">The files' extension, with its dot.</param>
    /// <param name="maximumFileCount">The files that the folder keeps for the application, with the new one.</param>
    /// <param name="path">The file's full path.</param>
    /// <returns>The file, open for writing, which others can read.</returns>
    /// <exception cref="IOException">The folder or the file can't be created.</exception>
    /// <exception cref="UnauthorizedAccessException">The application isn't allowed to create the folder or the file.</exception>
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
                // Others can read it while the application runs
                return File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            }
            catch (IOException) when (i < 100 && File.Exists(path))
            {
                // Of an application that this process ran earlier in this second
            }
        }
    }

    /// <summary>
    ///     Deletes the oldest files of earlier runs of the application, with an extension, so that the folder keeps a number of them.
    /// </summary>
    /// <param name="directory">The folder.</param>
    /// <param name="prefix">What the files' names start with: the application's name, and <c>_</c>.</param>
    /// <param name="extension">The files' extension, with its dot.</param>
    /// <param name="keptCount">The number of files that are kept.</param>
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
                // Of the same application that still runs, on Windows. It's deleted another time
            }
        }
    }

    /// <summary>
    ///     Writes lines at the start of the file that say what runs and where, without a time.
    /// </summary>
    /// <param name="text">The lines.</param>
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

    /// <summary>
    ///     Writes a message, with the time since the application started.
    /// </summary>
    /// <param name="level">How severe it is.</param>
    /// <param name="category">The name of the logger, or <see cref="Category" />.</param>
    /// <param name="message">The message. Lines after its first one are indented.</param>
    /// <param name="exception">The exception to write after it, or <c>null</c>.</param>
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

    /// <summary>
    ///     Writes the exception that ends the application, also to a file that's full.
    /// </summary>
    /// <param name="exception">The exception.</param>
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

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        // The logger factory that this is added to leaves out the levels that the application doesn't want
        return new LogFileLogger(this, categoryName, LogLevel.Trace);
    }

    /// <summary>
    ///     Writes that the application exited, unless an exception ended it, and closes the file. A file without either is of an application
    ///     that crashed in native code, or was stopped.
    /// </summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            if (!_hasUnhandledException)
            {
                WriteMessage(LogLevel.Information, Category, "The application exited.", null);
            }

            Close();
        }
    }

    // Not a file of another application whose name starts with this one's, in a folder for both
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
        // As Microsoft's console logger has them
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

    // Since the application started, as 00:00:00.000. Digit by digit: .NET's own formatting can make garbage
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

    // Returns where the number starts in the text. It has more digits if it needs them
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

            // Not an empty line, which would only have spaces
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
            // What's not text, such as half of a character, becomes the character for that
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
            // Such as a disk that's full. The application goes on without its log
            Close();
        }

        _byteCount = 0;
    }

    private void Close()
    {
        _isClosed = true;
        _handle.Dispose();
        LoggerFactory.Dispose();
    }
}
