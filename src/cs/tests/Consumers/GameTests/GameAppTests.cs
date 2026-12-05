// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Reflection;
using bottlenoselabs.DnaEngine.Testing;

namespace GameTests;

public sealed class GameAppTests
{
    [Fact]
    public void PlaysTheGame()
    {
        var path = typeof(GameAppTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "GamePath").Value!;
        using var game = GameDriver.Start(path);
        game.Step(5);
        Assert.Equal("5", game.SendCommand("frames"));

        // The frame it exits in
        game.Step(5);
        Assert.Equal(0, game.WaitForExit());
    }
}
