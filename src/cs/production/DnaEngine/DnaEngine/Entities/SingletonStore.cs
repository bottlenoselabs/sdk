// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal abstract class SingletonStore
{
    protected SingletonStore(ComponentType type)
    {
        Type = type;
        Use = new JobDataUse(type.Name);
    }

    public ComponentType Type { get; }

    public JobDataUse Use { get; }

    public bool IsSet { get; set; }

    public abstract ref byte Data { get; }
}

internal sealed class SingletonStore<T> : SingletonStore
    where T : unmanaged
{
    private T _value;

    public SingletonStore(ComponentType type)
        : base(type)
    {
    }

    public ref T Value => ref _value;

    public override ref byte Data => ref Unsafe.As<T, byte>(ref _value);
}
