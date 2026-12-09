// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Examples;

internal sealed record ExampleInfo<TGame>(
    string Category,
    int Number,
    string Name,
    Func<TGame, Example> Create)
{
    public string Title => Category.Length == 0 ? $"({Number}) {Name}" : $"({Category} {Number}) {Name}";
}
