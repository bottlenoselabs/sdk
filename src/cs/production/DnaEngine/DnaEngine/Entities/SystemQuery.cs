// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal enum SystemTermKind
{
    Read,

    Write,

    With,

    Without
}

internal readonly record struct SystemTerm(ComponentType Type, SystemTermKind Kind);

internal sealed class SystemQuery
{
    public SystemQuery(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public List<SystemTerm> Terms { get; } = [];

    public List<SystemQueryTable> Tables { get; } = [];

    public bool HasChanges { get; set; }

    public void AddIfMatches(Table table)
    {
        var columns = new int[Terms.Count];
        for (var i = 0; i < Terms.Count; i++)
        {
            var term = Terms[i];
            columns[i] = -1;
            if (term.Type.Storage != ComponentStorage.Table)
            {
                continue;
            }

            var column = table.FindColumn(term.Type.Id);
            if (term.Kind == SystemTermKind.Without)
            {
                if (column >= 0)
                {
                    return;
                }

                continue;
            }

            if (column < 0)
            {
                return;
            }

            columns[i] = column;
        }

        Tables.Add(new SystemQueryTable(table, columns));
    }
}

internal sealed record SystemQueryTable(Table Table, int[] Columns);

internal static class SystemQueryIndex
{
    private static int _count = -1;

    public static int Next()
    {
        return Interlocked.Increment(ref _count);
    }
}

internal static class SystemQueryIndex<TSystem>
    where TSystem : struct, ISystem
{
    public static readonly int Value = SystemQueryIndex.Next();
}
