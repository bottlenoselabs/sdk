// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class CommandParameter(string name, string type)
{
    public string Name { get; } = name;

    public string Type { get; } = type;

    public bool IsOptional { get; init; }

    public string? DefaultValue { get; init; }

    public ImmutableArray<string> Choices { get; init; } = [];

    public override string ToString()
    {
        return $"{Name}: {Type}";
    }
}
