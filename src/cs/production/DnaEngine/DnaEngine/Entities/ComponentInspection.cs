// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public abstract class ComponentInspection
{
    private protected ComponentInspection()
    {
    }

    public abstract Type ComponentType { get; }

    internal abstract void Inspect(ref byte component, IComponentInspector inspector);
}

[PublicAPI]
public abstract class ComponentInspection<T> : ComponentInspection
    where T : unmanaged
{
    public sealed override Type ComponentType => typeof(T);

    public abstract void Inspect(ref T component, IComponentInspector inspector);

    internal sealed override void Inspect(ref byte component, IComponentInspector inspector)
    {
        Inspect(ref Unsafe.As<byte, T>(ref component), inspector);
    }
}
