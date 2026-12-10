// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Paddles;

internal record struct Position(Vector2 Value);

internal record struct Velocity(Vector2 Value);

internal readonly record struct Box(Vector2 Size, Rgba8U Color);

internal readonly record struct ComputerPlayer(Entity Ball);

internal struct Hidden;
