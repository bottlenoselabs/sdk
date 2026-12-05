// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.GameEngine.Editor;

/// <summary>
///     Options for <see cref="GameEditor.TryCreate" />.
/// </summary>
[PublicAPI]
public sealed class GameEditorOptions
{
    /// <summary>
    ///     Gets or sets the file to save the positions of the editor's windows in, for the next time the game runs. If <c>null</c>, the default,
    ///     they aren't saved.
    /// </summary>
    public string? SettingsPath { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether the model viewer is collapsed at first, until the user opens it. It doesn't load or draw
    ///     anything then. Default is <c>false</c>. When <see cref="SettingsPath" /> has how the user left it, it's like that instead.
    /// </summary>
    public bool IsModelViewerCollapsed { get; set; }

    /// <summary>
    ///     Gets or sets the command that runs Assetyard, without its arguments. If <c>null</c>, the default: <c>dotnet assetyard</c> if the
    ///     game's repository pins a version in its tool manifest, and otherwise <c>assetyard</c>, the one installed on the computer.
    /// </summary>
    public IReadOnlyList<string>? AssetyardCommand { get; set; }
}
