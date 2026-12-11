// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace Diorama;

internal record struct Animator(
    GpuModelAnimation Animation,
    TimeSpan Time,
    float Speed);
