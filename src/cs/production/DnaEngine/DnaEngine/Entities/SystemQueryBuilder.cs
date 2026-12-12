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

    public void Changed<T>()
        where T : unmanaged
    {
        AddChanged<T>(SystemTermKind.Changed, "SystemQueryBuilder.Changed");
    }

    public void UseChanges()
    {
        _query.HasChanges = true;
    }

    internal void ChangedIfHas<T>()
        where T : unmanaged
    {
        AddChanged<T>(SystemTermKind.ChangedIfHas, "SystemQueryBuilder.ChangedIfHas");
    }

    private void AddChanged<T>(SystemTermKind kind, string function)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        if (type.Storage != ComponentStorage.Table)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"{function}<{type.Name}> is for components that entities have in tables, and {type.Name} is a singleton, a relationship, or has [DontFragment]. The system {_query.Name} runs as if it wasn't asked for.");
            }

            return;
        }

        _query.Terms.Add(new SystemTerm(type, kind));
        _query.HasChangedTerms = true;
    }
}
