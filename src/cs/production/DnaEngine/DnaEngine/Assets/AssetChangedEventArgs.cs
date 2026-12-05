// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The data of <see cref="Assets.Changed" />.
/// </summary>
/// <param name="path">The path of the file that changed, relative to <see cref="Assets.Directory" />, with forward slashes.</param>
[PublicAPI]
public sealed class AssetChangedEventArgs(string path) : EventArgs
{
    /// <summary>
    ///     Gets the path of the file that changed, relative to <see cref="Assets.Directory" />, with forward slashes.
    /// </summary>
    public string Path { get; } = path;
}
