// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     A window of a game that a <see cref="GameDriver" /> runs.
/// </summary>
/// <param name="Id">The window's ID in SDL, for <see cref="GameDriver.WindowId" />.</param>
/// <param name="Title">The window's title.</param>
/// <param name="Size">The window's size, in the units of the mouse's position.</param>
/// <param name="SizeInPixels">The window's size in a screenshot. It's larger than <paramref name="Size" /> for some windows on some displays.</param>
[PublicAPI]
public sealed record GameWindow(
    int Id,
    string Title,
    Size Size,
    Size SizeInPixels);
