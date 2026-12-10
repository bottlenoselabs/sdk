// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct Entity
{
    internal Entity(int index, int version)
    {
        Index = index;
        Version = version;
    }

    public int Index { get; }

    public int Version { get; }

    public bool IsValid => Version > 0;

    internal bool IsPlaceholder => Version < 0;

    public override string ToString()
    {
        if (IsPlaceholder)
        {
            return string.Create(CultureInfo.InvariantCulture, $"New entity {Index}");
        }

        return IsValid ? string.Create(CultureInfo.InvariantCulture, $"Entity {Index} v{Version}") : "No entity";
    }
}
