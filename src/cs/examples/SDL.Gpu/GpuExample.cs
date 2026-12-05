// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

/// <summary>
///     An example that draws with the GPU device.
/// </summary>
internal abstract class GpuExample(Game game) : Example
{
    protected Game Game { get; } = game;

    protected Window Window => Game.Window;

    protected GpuDevice Device => Game.Device;
}
