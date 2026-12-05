// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What a test and the game it runs agree on. The test makes a named pipe and starts the game with its name in an environment variable.
///     The game connects, sends <see cref="Version" /> once it has started, and then answers one command at a time: a
///     <see cref="TestCommand" /> and its values, written by a <see cref="BinaryWriter" />. An answer starts with whether it worked, and is
///     an error message if it didn't. The game exits when the pipe closes.
/// </summary>
internal static class TestProtocol
{
    /// <summary>
    ///     Changes with every change to the commands, because a game can use another version of SDL than its tests.
    /// </summary>
    public const int Version = 2;

    /// <summary>
    ///     The environment variable with the pipe's name.
    /// </summary>
    public const string PipeNameVariable = "BOTTLENOSELABS_DNAENGINE_TEST_PIPE";
}
