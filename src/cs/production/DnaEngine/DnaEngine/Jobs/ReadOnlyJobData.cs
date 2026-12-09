// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly struct ReadOnlyJobData<T> : IEquatable<ReadOnlyJobData<T>>
    where T : unmanaged
{
    public ReadOnlyJobData(JobData<T> data)
    {
        Data = data;
    }

    public int Length => Data?.Length ?? 0;

    internal JobData<T>? Data { get; }

    public ref readonly T this[int index] => ref Data!.GetToRead(index);

    public static bool operator ==(ReadOnlyJobData<T> left, ReadOnlyJobData<T> right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ReadOnlyJobData<T> left, ReadOnlyJobData<T> right)
    {
        return !left.Equals(right);
    }

    public ReadOnlySpan<T> AsSpan()
    {
        return Data == null ? default : Data.AsReadOnlySpan();
    }

    public bool Equals(ReadOnlyJobData<T> other)
    {
        return ReferenceEquals(Data, other.Data);
    }

    public override bool Equals(object? obj)
    {
        return obj is ReadOnlyJobData<T> other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Data == null ? 0 : RuntimeHelpers.GetHashCode(Data);
    }
}
