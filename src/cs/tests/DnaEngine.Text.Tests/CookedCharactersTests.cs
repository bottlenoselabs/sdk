// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.Text.Tests;

public sealed class CookedCharactersTests
{
    private readonly CookedCharacters _characters = new([new(0x20, 0x7E), new(0xA0, 0xFF), new(0x20AC, 0x20AC)]);

    [Theory]
    [InlineData(' ', true)]
    [InlineData('A', true)]
    [InlineData('~', true)]
    [InlineData('ÿ', true)]
    [InlineData('€', true)]
    [InlineData(0x7F, false)]
    [InlineData('Ł', false)]
    [InlineData(0x1F600, false)]
    [InlineData('\n', true)]
    [InlineData('\r', true)]
    [InlineData('\t', false)]
    public void ACharacterCanBeDrawnIfItWasCookedOrIfItBreaksTheLine(int character, bool canDraw)
    {
        Assert.Equal(canDraw, _characters.Contains(new Rune(character)));
    }

    [Theory]
    [InlineData("Lukasz", true)]
    [InlineData("Łukasz", false)]
    [InlineData("10 €\r\nor more", true)]
    [InlineData("Hi 😀", false)]
    [InlineData("", true)]
    public void AStringCanBeDrawnIfAllItsCharactersCan(string text, bool canDraw)
    {
        Assert.Equal(canDraw, _characters.ContainsAll(text));
    }

    [Fact]
    public void AFontWithNoCookedCharactersCanOnlyBreakLines()
    {
        var characters = new CookedCharacters([]);

        Assert.False(characters.Contains(new Rune('A')));
        Assert.True(characters.ContainsAll("\n"));
    }

    [Fact]
    public void AskingMakesNoGarbage()
    {
        _ = _characters.ContainsAll("Łukasz");
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 100; i++)
        {
            _ = _characters.ContainsAll("Łukasz");
            _ = _characters.Contains(new Rune('A'));
        }

        Assert.Equal(allocatedBytes, GC.GetAllocatedBytesForCurrentThread());
    }
}
