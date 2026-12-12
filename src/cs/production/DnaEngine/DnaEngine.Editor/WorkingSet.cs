// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Text;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class WorkingSet : IDisposable
{
    private const string LinuxFilePath = "/proc/self/statm";
    private const int MostFileBytes = 128;

    private readonly SafeFileHandle? _linuxFile = OperatingSystem.IsLinux() ? TryOpenLinuxFile() : null;

    public static bool TryGetResidentPageCount(ReadOnlySpan<byte> statm, out long pageCount)
    {
        pageCount = 0;
        var separator = statm.IndexOf((byte)' ');
        return separator >= 0 && Utf8Parser.TryParse(statm[(separator + 1)..], out pageCount, out _);
    }

    public long Measure()
    {
        if (_linuxFile == null)
        {
            return Environment.WorkingSet;
        }

        Span<byte> statm = stackalloc byte[MostFileBytes];
        try
        {
            var count = RandomAccess.Read(_linuxFile, statm, fileOffset: 0);
            return TryGetResidentPageCount(statm[..count], out var pageCount) ? pageCount * Environment.SystemPageSize : Environment.WorkingSet;
        }
        catch (IOException)
        {
            return Environment.WorkingSet;
        }
    }

    public void Dispose()
    {
        _linuxFile?.Dispose();
    }

    private static SafeFileHandle? TryOpenLinuxFile()
    {
        try
        {
            return File.OpenHandle(LinuxFilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
