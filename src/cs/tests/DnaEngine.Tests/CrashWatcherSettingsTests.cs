// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class CrashWatcherSettingsTests
{
    [Theory]
    [InlineData("/logs/My Game|1_2026.log", true)]
    [InlineData(null, false)]
    public void TheWatcherReadsWhatTheGameWrote(string? logFilePath, bool isEnabledDialog)
    {
        var settings = new CrashWatcherSettings(1234, 987654321, isEnabledDialog, logFilePath);

        Assert.True(CrashWatcherSettings.TryParse(settings.Format(), out var parsed));
        Assert.Equal(settings, parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("1234|5|1")]
    [InlineData("game|5|1|/logs/game.log")]
    [InlineData("1234|5|yes|/logs/game.log")]
    public void WrongSettingsAreNotRead(string text)
    {
        Assert.False(CrashWatcherSettings.TryParse(text, out _));
    }
}
