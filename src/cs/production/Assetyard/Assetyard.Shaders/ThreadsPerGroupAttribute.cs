// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     Says how many threads of <c>ComputeMain</c> are in a group. The game starts groups, so the number of threads is a multiple of it.
///     64 is right for most shaders, and 8 by 8 for those with a thread for each pixel.
/// </summary>
/// <param name="x">How many threads, or how many columns of them. X times Y is from 1 to 1024.</param>
/// <param name="y">How many rows of threads: with more than 1, <see cref="ThreadIdAttribute" /> is for a <see cref="UInt2" />.</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ThreadsPerGroupAttribute(int x, int y = 1) : Attribute
{
    /// <summary>
    ///     Gets how many threads are in a group, or how many columns of them.
    /// </summary>
    public int X { get; } = x;

    /// <summary>
    ///     Gets how many rows of threads are in a group.
    /// </summary>
    public int Y { get; } = y;
}
