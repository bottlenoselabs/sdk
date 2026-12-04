// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.Assetyard.Shaders.Shader;

/// <summary>
///     The lava's colors. Change them while the game runs, with `assetyard watch` running, to see hot reload: Lava.shader.cs includes this
///     file, so it's cooked again too.
/// </summary>
internal static class Palette
{
    private static readonly Vector3 Background = new(0.08f, 0.02f, 0.06f);
    private static readonly Vector3 Red = new(0.80f, 0.12f, 0.05f);
    private static readonly Vector3 Yellow = new(1.00f, 0.82f, 0.30f);

    /// <summary>
    ///     Gets the color for a heat from 0 (the background) to 1 (the hottest).
    /// </summary>
    public static Vector3 GetColor(float heat)
    {
        if (heat < 0.5f)
        {
            var redAmount = heat * 2;
            return Lerp(Background, Red, redAmount);
        }

        var yellowAmount = (heat - 0.5f) * 2;
        return Lerp(Red, Yellow, yellowAmount);
    }
}
