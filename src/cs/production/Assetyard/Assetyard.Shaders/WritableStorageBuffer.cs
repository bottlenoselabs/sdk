// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A list of items that a compute shader reads and changes, as a parameter of its constructor. The first one is in slot 0 of those that
///     it can change, the next one in slot 1, and so on: the game gives a buffer for each when it begins the compute pass.
/// </summary>
/// <remarks>
///     <para>
///         The items have the same bytes as in the game, so both can use the same struct. The constructor is for running a shader on the
///         CPU, such as in a test.
///     </para>
///     <para>
///         The threads of a shader run at the same time, in any order. Each should only change items of its own, and not read those that
///         others change.
///     </para>
/// </remarks>
/// <typeparam name="T">The type of the items: a number, a vector, a matrix, or a struct of those.</typeparam>
/// <param name="items">The items, to run a shader on the CPU. They're copied.</param>
public sealed class WritableStorageBuffer<T>(ReadOnlySpan<T> items)
    where T : unmanaged
{
    private readonly T[] _items = items.ToArray();

    /// <summary>
    ///     Gets or sets an item. On the GPU, what an index outside of the buffer does isn't defined. On the CPU, it's an exception.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    public T this[int index]
    {
        get => _items[index];
        set => _items[index] = value;
    }

    /// <summary>
    ///     Gets or sets an item. On the GPU, what an index outside of the buffer does isn't defined. On the CPU, it's an exception.
    /// </summary>
    /// <param name="index">The index of the item.</param>
    public T this[uint index]
    {
        get => _items[index];
        set => _items[index] = value;
    }
}
