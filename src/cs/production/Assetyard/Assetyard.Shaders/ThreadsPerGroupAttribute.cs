// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ThreadsPerGroupAttribute(int x, int y = 1) : Attribute
{
    public int X { get; } = x;

    public int Y { get; } = y;
}
