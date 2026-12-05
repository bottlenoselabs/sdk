// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class PaletteTests
{
    [Fact]
    public void TexturesHaveThePalettesColors()
    {
        using var game = Games.StartTestGame();
        string[] expected =
        [
            "2 True Linear",
            "True Nearest FF0000FF0000FFFF",
            "FF0000FFFFFFFFFF",
            "ArgumentOutOfRangeException",
            "ArgumentOutOfRangeException",
            "ArgumentException",
            "FF0000FFFFFFFFFF"
        ];
        Assert.Equal(string.Join('\n', expected), game.SendCommand("palette"));
    }
}
