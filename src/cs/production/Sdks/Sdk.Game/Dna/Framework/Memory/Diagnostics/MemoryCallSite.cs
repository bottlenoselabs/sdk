// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.ComponentModel;
using System.Globalization;

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly struct MemoryCallSite : IEquatable<MemoryCallSite>, IUtf8SpanFormattable
{
    internal MemoryCallSite(int id)
    {
        Id = id;
    }

    public int Id { get; }

    public bool IsKnown => MemoryRegistryFunctions.TryFindCallSite(Id, out _, out _);

    public ReadOnlySpan<byte> File => MemoryRegistryFunctions.TryFindCallSite(Id, out var file, out _) ? file : default;

    public int Line => MemoryRegistryFunctions.TryFindCallSite(Id, out _, out var line) ? line : 0;

    public static bool operator ==(MemoryCallSite left, MemoryCallSite right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryCallSite left, MemoryCallSite right)
    {
        return !left.Equals(right);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public static MemoryCallSite Get(
        ref int id,
        ReadOnlySpan<byte> file,
        int line)
    {
        var known = Volatile.Read(ref id);
        if (known == 0)
        {
            known = MemoryRegistryFunctions.GetCallSite(file, line);
            Volatile.Write(ref id, known);
        }

        return new MemoryCallSite(known);
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        if (!MemoryRegistryFunctions.TryFindCallSite(Id, out var file, out var line))
        {
            var unknown = "an unknown place"u8;
            bytesWritten = unknown.TryCopyTo(utf8Destination) ? unknown.Length : 0;
            return bytesWritten == unknown.Length;
        }

        bytesWritten = 0;
        if (!file.TryCopyTo(utf8Destination) || file.Length >= utf8Destination.Length)
        {
            return false;
        }

        utf8Destination[file.Length] = (byte)':';
        var isWritten = line.TryFormat(utf8Destination[(file.Length + 1)..], out var lineLength, default, CultureInfo.InvariantCulture);
        bytesWritten = isWritten ? file.Length + 1 + lineLength : 0;
        return isWritten;
    }

    public bool Equals(MemoryCallSite other)
    {
        return Id == other.Id;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryCallSite other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Id;
    }
}
