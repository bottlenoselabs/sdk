// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     An object with commands. A source generator implements it for each <c>partial</c> class with <see cref="DeveloperCommandAttribute" /> or
///     <see cref="GameCommandAttribute" />, so it's rarely implemented by hand. Give one to <see cref="Commands.Add(ICommandProvider)" />, and
///     to <see cref="Commands.Remove(ICommandProvider)" /> when it's gone.
/// </summary>
[PublicAPI]
public interface ICommandProvider
{
    /// <summary>
    ///     Adds the object's commands.
    /// </summary>
    /// <param name="commands">Where to add them, with <see cref="Commands.Add(Command)" />.</param>
    void AddCommands(Commands commands);
}
