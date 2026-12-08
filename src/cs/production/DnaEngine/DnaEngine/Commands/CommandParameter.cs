// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What an argument of a <see cref="Command" /> is, for its help and for completing it in the developer menu's console.
/// </summary>
/// <param name="name">The name, such as <c>path</c>.</param>
/// <param name="type">The type, as in C#, such as <c>string</c>, <c>float</c> or an enum's name.</param>
[PublicAPI]
public sealed class CommandParameter(string name, string type)
{
    /// <summary>
    ///     Gets the name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    ///     Gets the type, as in C#, such as <c>string</c>, <c>float</c> or an enum's name.
    /// </summary>
    public string Type { get; } = type;

    /// <summary>
    ///     Gets a value indicating whether the argument can be left out.
    /// </summary>
    public bool IsOptional { get; init; }

    /// <summary>
    ///     Gets what the argument is when it's left out, as text, or <c>null</c> if that's not known.
    /// </summary>
    public string? DefaultValue { get; init; }

    /// <summary>
    ///     Gets what the argument can be, if there are only a few, such as the names of an enum, or <c>true</c> and <c>false</c>.
    /// </summary>
    public ImmutableArray<string> Choices { get; init; } = [];

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Name}: {Type}";
    }
}
