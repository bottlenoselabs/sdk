// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Metropolis;

internal record struct Wheel(
    Vector3 Offset,
    float Radius,
    float Angle);
