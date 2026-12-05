// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Examples;

/// <summary>
///     An example in a game's list.
/// </summary>
/// <param name="Category">The folder that it's in, in C. Empty if there are no folders.</param>
/// <param name="Number">Its number in C, within the category.</param>
/// <param name="Name">Its name.</param>
/// <param name="Create">Creates it, for the game that shows it.</param>
/// <typeparam name="TGame">The game that shows it.</typeparam>
internal sealed record ExampleInfo<TGame>(
    string Category,
    int Number,
    string Name,
    Func<TGame, Example> Create)
{
    /// <summary>
    ///     Gets the number and the name, for the window's title.
    /// </summary>
    public string Title => Category.Length == 0 ? $"({Number}) {Name}" : $"({Category} {Number}) {Name}";
}
