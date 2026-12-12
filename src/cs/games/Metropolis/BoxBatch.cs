// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Metropolis;

internal sealed class BoxBatch(int capacity)
{
    public const int LargestCapacity = 1 << 19;

    private readonly BoxInstance[] _instances = new BoxInstance[Math.Clamp(capacity, 1, LargestCapacity)];

    public int Capacity => _instances.Length;

    public int Count { get; private set; }

    public int LeftOutCount { get; private set; }

    public ReadOnlySpan<BoxInstance> Instances => _instances.AsSpan(0, Count);

    public void Clear()
    {
        Count = 0;
        LeftOutCount = 0;
    }

    public void Add(in Matrix4x4 world, Vector3 color)
    {
        if (Count == _instances.Length)
        {
            LeftOutCount++;
            return;
        }

        _instances[Count++] = new BoxInstance(world, new Vector4(color, 1));
    }
}
