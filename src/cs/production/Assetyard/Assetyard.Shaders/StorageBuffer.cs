// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A list of items that a shader reads, as a parameter of its constructor. The first one is in slot 0 of the vertex or compute
///     stage, the next one in slot 1, and so on: the game binds a buffer to each.
/// </summary>
/// <remarks>
///     The items have the same bytes as in the game, so both can use the same struct. The constructor is for running a shader on the CPU,
///     such as in a test.
/// </remarks>
/// <typeparam name="T">The type of the items: a number, a vector, a matrix, or a struct of those.</typeparam>
/// <param name="items">The items, to run a shader on the CPU.</param>
public sealed class StorageBuffer<T>(ReadOnlySpan<T> items)
    where T : unmanaged
{
    private readonly T[] _items = items.ToArray();

    /// <summary>
    ///     Gets an item. On the GPU, what an index outside of the buffer gives isn't defined. On the CPU, it's an exception.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    public T this[int index] => _items[index];

    /// <summary>
    ///     Gets an item. On the GPU, what an index outside of the buffer gives isn't defined. On the CPU, it's an exception.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    public T this[uint index] => _items[index];
}
