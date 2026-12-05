// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What a finger does, for <see cref="TestCommand.Touch" />.
/// </summary>
internal enum TestTouchPhase : byte
{
    Down,
    Move,
    Up,
    Cancel
}
