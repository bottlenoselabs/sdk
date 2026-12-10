// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly ref struct SystemQueryBuilder
{
    private readonly SystemQuery _query;

    internal SystemQueryBuilder(SystemQuery query)
    {
        _query = query;
    }

    public void Read<T>()
        where T : unmanaged
    {
        _query.Terms.Add(new SystemTerm(ComponentType.Of<T>(), SystemTermKind.Read));
    }

    public void Write<T>()
        where T : unmanaged
    {
        _query.Terms.Add(new SystemTerm(ComponentType.Of<T>(), SystemTermKind.Write));
    }

    public void With<T>()
        where T : unmanaged
    {
        _query.Terms.Add(new SystemTerm(ComponentType.Of<T>(), SystemTermKind.With));
    }

    public void Without<T>()
        where T : unmanaged
    {
        _query.Terms.Add(new SystemTerm(ComponentType.Of<T>(), SystemTermKind.Without));
    }

    public void UseChanges()
    {
        _query.HasChanges = true;
    }
}
