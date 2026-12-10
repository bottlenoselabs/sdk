// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Fireworks;

internal static class Sky
{
    public const int Width = 960;
    public const int Height = 600;
    public const float GroundY = Height - 28;

    public static readonly Vector4 TopColor = new(0.01f, 0.02f, 0.06f, 1);
    public static readonly Vector4 HorizonColor = new(0.08f, 0.05f, 0.16f, 1);
    public static readonly Vector4 GroundColor = new(0.02f, 0.02f, 0.03f, 1);
}
