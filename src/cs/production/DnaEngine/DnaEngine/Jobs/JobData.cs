// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class JobData<T>
    where T : unmanaged
{
    private const int Alignment = 128;

    private readonly byte[] _bytes;
    private readonly T* _items;

    public JobData(int length, string? name = null)
    {
        Use = new JobDataUse(name ?? typeof(T).Name);
        var size = (long)Math.Max(length, 0) * sizeof(T);
        if (Checks.IsEnabled && (length < 0 || size > Array.MaxLength - Alignment))
        {
            Checks.Fail(Checks.Logger, string.Create(
                CultureInfo.InvariantCulture,
                $"JobData '{Use.Name}' can't have {length} items. It has none instead."));
            size = 0;
        }

        Length = size == 0 ? 0 : length;

        _bytes = GC.AllocateArray<byte>((int)size + Alignment, pinned: true);
        var address = (nint)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(_bytes));
        _items = (T*)((address + Alignment - 1) & ~(nint)(Alignment - 1));
    }

    public int Length { get; }

    public string Name => Use.Name;

    internal JobDataUse Use { get; }

    public ref T this[int index]
    {
        get
        {
            if (Checks.IsEnabled)
            {
                Use.CheckMainThread(isWrite: true);
            }

            return ref new Span<T>(_items, Length)[index];
        }
    }

    public static implicit operator ReadOnlyJobData<T>(JobData<T> data)
    {
        return new ReadOnlyJobData<T>(data);
    }

    public Span<T> AsSpan()
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: true);
        }

        return new Span<T>(_items, Length);
    }

    public ReadOnlyJobData<T> ToReadOnlyJobData()
    {
        return new ReadOnlyJobData<T>(this);
    }

    internal ref readonly T GetToRead(int index)
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: false);
        }

        return ref new ReadOnlySpan<T>(_items, Length)[index];
    }

    internal ReadOnlySpan<T> AsReadOnlySpan()
    {
        if (Checks.IsEnabled)
        {
            Use.CheckMainThread(isWrite: false);
        }

        return new ReadOnlySpan<T>(_items, Length);
    }
}
