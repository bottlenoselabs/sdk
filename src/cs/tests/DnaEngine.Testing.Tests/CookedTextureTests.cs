// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Textures that Assetyard cooked: the GPU reads what the CPU decompresses, of every format and level, also when they're decompressed for
///     GPUs that can't read them. CookedTextureCheck in the test game compares them.
/// </summary>
public sealed class CookedTextureTests
{
    [Fact]
    public void TheGpuReadsWhatTheCpuDecompresses()
    {
        using var game = Games.StartTestGame("gpu");

        var wrong = game.SendCommand("cooked textures");
        Assert.True(wrong.Length == 0, wrong);
    }
}
