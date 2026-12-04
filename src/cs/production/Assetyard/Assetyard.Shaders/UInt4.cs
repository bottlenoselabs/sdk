// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     4 whole numbers, such as the joints that move a vertex. In a vertex, the game can have them as 4 bytes, <see cref="ushort" />s or
///     <see cref="uint" />s.
/// </summary>
/// <param name="X">The first one.</param>
/// <param name="Y">The second one.</param>
/// <param name="Z">The third one.</param>
/// <param name="W">The last one.</param>
public record struct UInt4(
    uint X,
    uint Y,
    uint Z,
    uint W)
{
    /// <summary>
    ///     Gets one of them.
    /// </summary>
    /// <param name="index">From 0 for <see cref="X" /> to 3 for <see cref="W" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">There are only 4. A GPU doesn't check this.</exception>
    public readonly uint this[int index] => index switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        3 => W,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "It's from 0 to 3.")
    };
}
