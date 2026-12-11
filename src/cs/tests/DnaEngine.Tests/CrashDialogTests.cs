// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class CrashDialogTests
{
    [Fact]
    public void ItSaysWhatHappenedAndWhereTheLogFileIs()
    {
        var message = CrashDialog.GetMessage("My Game", CrashDialog.GetError(new InvalidOperationException("The level has no exit.")), "/logs/My Game_1.log");

        Assert.Equal(
            "My Game has to close because of an error.\n\nInvalidOperationException: The level has no exit.\n\nIts log file has what happened:\n/logs/My Game_1.log",
            message);
    }

    [Fact]
    public void WhenTheGameHasClosedItSaysSo()
    {
        var message = CrashDialog.GetMessage("My Game", "Segmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).", "/logs/My Game_1.log", isClosed: true);

        Assert.StartsWith("My Game closed because of an error.\n\nSegmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).\n\n", message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutALogFileItOnlySaysWhatHappened()
    {
        var message = CrashDialog.GetMessage("My Game", CrashDialog.GetError(new InvalidOperationException("The level has no exit.")), logFilePath: null);

        Assert.Equal("My Game has to close because of an error.\n\nInvalidOperationException: The level has no exit.", message);
    }

    [Fact]
    public void ALongErrorIsCut()
    {
        var message = CrashDialog.GetMessage("My Game", CrashDialog.GetError(new InvalidOperationException(new string('a', 1000))), "/logs/My Game_1.log");

        Assert.Contains($"InvalidOperationException: {new string('a', 400 - 27)}…\n\n", message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('a', 400), message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void ItsShownUnlessItsOffOrTheApplicationIsHidden(
        bool isEnabled,
        bool isHidden,
        bool isShown)
    {
        using var options = new ApplicationOptions { IsEnabledCrashDialog = isEnabled, IsHidden = isHidden, IsEnabledLogFile = false };
        using var game = new Game(options);

        Assert.Equal(isShown, game.IsEnabledCrashDialog);
    }

    private sealed class Game(ApplicationOptions options) : Application(options);
}
