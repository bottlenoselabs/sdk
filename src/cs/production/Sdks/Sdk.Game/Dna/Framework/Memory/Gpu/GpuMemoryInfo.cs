// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Gpu;

[PublicAPI]
public readonly partial struct GpuMemoryInfo : IEquatable<GpuMemoryInfo>, IUtf8SpanFormattable
{
    private const long Megabyte = 1024 * 1024;

    private static GpuMemoryState _state = new()
    {
        IsUnified = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 1 : 0
    };

    public static GpuMemoryInfo Current => default;

    public bool IsUnified
    {
        get
        {
            Read();
            return Volatile.Read(ref _state.IsUnified) != 0;
        }
    }

    public bool IsKnown
    {
        get
        {
            Read();
            return Volatile.Read(ref _state.IsRead) != 0 && _state.MetalDevice != 0;
        }
    }

    public long Budget
    {
        get
        {
            Read();
            return _state.Budget;
        }
    }

    public long GetUsed()
    {
        Read();
        return OperatingSystem.IsMacOS() ? GetUsedOnMacOS() : 0;
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        if (!IsKnown)
        {
            var kind = IsUnified ? "unified with RAM"u8 : "unknown"u8;
            bytesWritten = MemoryUtf8.Format(
                utf8Destination,
                "GPU memory: {0}, and its budget is read once the game has a GPU device"u8,
                1,
                new MemoryUtf8Text(kind),
                default(MemoryUtf8NoValue),
                default(MemoryUtf8NoValue),
                default(MemoryUtf8NoValue),
                out var isWhole);
            return isWhole;
        }

        bytesWritten = MemoryUtf8.Format(
            utf8Destination,
            "GPU memory: {0}, a budget of {1} MB, {2} MB used"u8,
            3,
            new MemoryUtf8Text(IsUnified ? "unified with RAM"u8 : "its own"u8),
            Budget / Megabyte,
            GetUsed() / Megabyte,
            default(MemoryUtf8NoValue),
            out var isFormatted);
        return isFormatted;
    }

    internal static void OnGpuDeviceMade()
    {
        Volatile.Write(ref _state.IsGpuMade, 1);
    }

    private static void Read()
    {
        if (Volatile.Read(ref _state.IsRead) != 0 || Volatile.Read(ref _state.IsGpuMade) == 0)
        {
            return;
        }

        _state.Lock.Enter();
        if (_state.IsRead == 0)
        {
            if (OperatingSystem.IsMacOS())
            {
                ReadOnMacOS(ref _state);
            }

            Volatile.Write(ref _state.IsRead, 1);
        }

        _state.Lock.Exit();
    }

    public static bool operator ==(GpuMemoryInfo left, GpuMemoryInfo right)
    {
        return left.IsEqualTo(right);
    }

    public static bool operator !=(GpuMemoryInfo left, GpuMemoryInfo right)
    {
        return !left.IsEqualTo(right);
    }

    public bool Equals(GpuMemoryInfo other)
    {
        return IsEqualTo(other);
    }

    public override bool Equals(object? obj)
    {
        return obj is GpuMemoryInfo other && IsEqualTo(other);
    }

    public override int GetHashCode()
    {
        return 0;
    }

    private bool IsEqualTo(GpuMemoryInfo other)
    {
        return true;
    }
}
