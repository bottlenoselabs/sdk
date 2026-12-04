// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     Says how many threads of <c>ComputeMain</c> are in a group. The game starts groups, so the number of threads is a multiple of it.
///     64 is right for most shaders.
/// </summary>
/// <param name="count">How many threads, from 1 to 1024.</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ThreadsPerGroupAttribute(int count) : Attribute
{
    /// <summary>
    ///     Gets how many threads are in a group.
    /// </summary>
    public int Count { get; } = count;
}
