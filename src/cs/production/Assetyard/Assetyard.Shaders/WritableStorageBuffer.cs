// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class WritableStorageBuffer<T>(ReadOnlySpan<T> items)
    where T : unmanaged
{
    private readonly T[] _items = items.ToArray();

    public T this[int index]
    {
        get => _items[index];
        set => _items[index] = value;
    }

    public T this[uint index]
    {
        get => _items[index];
        set => _items[index] = value;
    }
}
