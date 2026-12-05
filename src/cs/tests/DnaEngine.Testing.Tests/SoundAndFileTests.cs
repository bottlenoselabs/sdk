// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class SoundAndFileTests
{
    [Fact]
    public void StreamsHaveWhatIsPutIn()
    {
        using var game = Games.StartTestGame();
        Assert.Equal(
            [
                // Nobody hears a test
                "dummy",
                "frame 4",
                "put 8",
                "put channels 20",
                "clear 0",
                "gain 0.5",
                "ArgumentException",
                "ArgumentException",
                "ArgumentException",
                "ArgumentException",
                "NativeFunctionFailedException"
            ],
            game.SendCommand("sound").Split('\n'));
    }

    [Fact]
    public void FilesAreLoadedInTheBackground()
    {
        using var game = Games.StartTestGame();
        Assert.Equal(
            ["missing False 0", "loading True True 2", "loaded True True 1 False", "loaded True True 0 False"],
            game.SendCommand("files").Split('\n'));
    }
}
