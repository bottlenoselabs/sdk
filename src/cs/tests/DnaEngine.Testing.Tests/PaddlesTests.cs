// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class PaddlesTests
{
    private static readonly TimeSpan AWholeGame = TimeSpan.FromMinutes(10);

    [Fact]
    public void KeysMoveThePaddle()
    {
        using var game = Start();
        var start = GetLeftPaddle(game);

        game.KeyDown(KeyboardKey.W);
        game.Step(6);
        game.KeyUp(KeyboardKey.W);
        game.Step();
        Assert.Equal(start - 52, GetLeftPaddle(game), tolerance: 0.1f);

        game.KeyDown(KeyboardKey.S);
        game.Step(TimeSpan.FromSeconds(3));
        Assert.True(GetLeftPaddle(game) > start, "The paddle should be at the bottom.");
    }

    [Fact]
    public void TheComputerWinsWhenNobodyPlays()
    {
        using var game = Start();
        game.KeyDown(KeyboardKey.S);
        game.StepUntil(() => game.SendCommand("score") == "0-7", AWholeGame);

        game.Press(KeyboardKey.Space);
        Assert.Equal("0-0", game.SendCommand("score"));
    }

    [Fact]
    public void APersonCanWin()
    {
        using var game = Start();
        game.StepUntil(
            () =>
            {
                var ball = game.SendCommand("ball").Split(' ').Select(Parse).ToArray();
                var target = ball[1] - 45 + (40 * MathF.Sin(ball[1]));
                var distance = target - GetLeftPaddle(game);
                SetKey(game, KeyboardKey.W, distance < -9);
                SetKey(game, KeyboardKey.S, distance > 9);
                return game.SendCommand("score").StartsWith("7-", StringComparison.Ordinal);
            },
            AWholeGame);
    }

    [Fact]
    public void TheSameKeysGiveTheSameGame()
    {
        using var first = Start();
        using var second = Start();
        foreach (var game in (GameDriver[])[first, second])
        {
            game.Press(KeyboardKey.Space);
            game.KeyDown(KeyboardKey.W);
            game.Step(200);
        }

        Assert.Equal(first.SendCommand("ball"), second.SendCommand("ball"));
        Assert.Equal(0, first.TakeScreenshot().CountDifferentPixels(second.TakeScreenshot()));
    }

    [Fact]
    public void TypingInTheEditorDoesntMoveThePaddle()
    {
        var path = Games.GetPath("Paddles");
        Assert.SkipUnless(Games.HasNativeLibrary(path, "dcimgui"), "Needs the native ImGui library: run ext/build-imgui.sh");
        using var game = GameDriver.Start(path);
        var start = GetLeftPaddle(game);
        game.Press(KeyboardKey.F1);
        game.Step(2);

        game.Click(700, 246);
        game.Step(2);
        game.KeyDown(KeyboardKey.W);
        game.Step(6);
        game.KeyUp(KeyboardKey.W);
        game.Step();
        Assert.Equal(start, GetLeftPaddle(game));

        game.Click(200, 500);
        game.Step(2);
        game.KeyDown(KeyboardKey.W);
        game.Step(6);
        game.KeyUp(KeyboardKey.W);
        game.Step();
        Assert.True(GetLeftPaddle(game) < start, "W should move the paddle once the editor has no focus.");
    }

    [Fact]
    public void EscapeQuits()
    {
        using var game = Start();
        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    private static GameDriver Start()
    {
        return GameDriver.Start(Games.GetPath("Paddles"));
    }

    private static float GetLeftPaddle(GameDriver game)
    {
        return Parse(game.SendCommand("paddles").Split(' ')[0]);
    }

    private static float Parse(string text)
    {
        return float.Parse(text, CultureInfo.InvariantCulture);
    }

    private static void SetKey(
        GameDriver game,
        KeyboardKey key,
        bool isDown)
    {
        if (isDown)
        {
            game.KeyDown(key);
        }
        else
        {
            game.KeyUp(key);
        }
    }
}
