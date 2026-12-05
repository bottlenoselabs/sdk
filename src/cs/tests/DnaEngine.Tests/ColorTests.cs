// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     The colors with a name.
/// </summary>
public sealed class ColorTests
{
    [Fact]
    public void OnlyTransparentColorsAreSeeThrough()
    {
        Assert.Equal(new Rgba8U(0, 0, 0, 0), Rgba8U.Transparent);
        Assert.Equal(new Rgba8U(0, 0, 0, 0), Rgba8U.TransparentBlack);
        Assert.Equal(new Rgba8U(0, 0, 0, 255), Rgba8U.Black);
        Assert.Equal(new Rgba32F(0, 0, 0, 0), Rgba32F.Transparent);
        Assert.Equal(new Rgba32F(0, 0, 0, 0), Rgba32F.TransparentBlack);
        Assert.Equal(new Rgba32F(0, 0, 0, 1), Rgba32F.Black);
    }
}
