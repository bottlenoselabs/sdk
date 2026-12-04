// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     2 whole numbers, such as the position of a pixel.
/// </summary>
/// <param name="X">The first one.</param>
/// <param name="Y">The second one.</param>
public record struct UInt2(uint X, uint Y)
{
    /// <summary>
    ///     Gets one of them.
    /// </summary>
    /// <param name="index">0 for <see cref="X" /> or 1 for <see cref="Y" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">There are only 2. A GPU doesn't check this.</exception>
    public readonly uint this[int index] => index switch
    {
        0 => X,
        1 => Y,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "It's 0 or 1.")
    };
}
