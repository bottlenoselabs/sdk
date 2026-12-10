// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly ref struct Children
{
    private readonly World? _world;
    private readonly int _firstIndex;

    internal Children(
        World world,
        int firstIndex,
        int count)
    {
        _world = world;
        _firstIndex = firstIndex;
        Count = count;
    }

    public int Count { get; }

    public ChildEnumerator GetEnumerator()
    {
        return new ChildEnumerator(_world, Count == 0 ? World.NoIndex : _firstIndex);
    }
}

[PublicAPI]
public ref struct ChildEnumerator
{
    private readonly World? _world;
    private int _nextIndex;

    internal ChildEnumerator(World? world, int firstIndex)
    {
        _world = world;
        _nextIndex = firstIndex;
    }

    public Entity Current { get; private set; }

    public bool MoveNext()
    {
        if (_world == null || _nextIndex == World.NoIndex)
        {
            return false;
        }

        Current = _world.GetEntityAt(_nextIndex);
        _nextIndex = _world.GetNextSiblingIndex(_nextIndex);
        return true;
    }
}
