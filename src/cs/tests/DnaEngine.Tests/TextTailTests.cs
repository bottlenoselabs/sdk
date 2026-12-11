// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class TextTailTests
{
    [Fact]
    public void ItKeepsTheLastLines()
    {
        var tail = new TextTail(maximumLineCount: 2, maximumLineLength: 100);
        tail.Add("first\nsecond\r\nthird\nfourth"u8);

        Assert.Equal(["second", "third", "fourth"], tail.GetLines());

        tail.Add(" and fifth\n"u8);
        Assert.Equal(["third", "fourth and fifth"], tail.GetLines());
    }

    [Fact]
    public void ALongLineIsCut()
    {
        var tail = new TextTail(maximumLineCount: 5, maximumLineLength: 4);
        tail.Add("abcdefgh\nij\n"u8);

        Assert.Equal(["abcd", "ij"], tail.GetLines());
    }

    [Fact]
    public void ALetterSplitAcrossTwoReadsIsKept()
    {
        var tail = new TextTail(maximumLineCount: 5, maximumLineLength: 100);
        var bytes = Encoding.UTF8.GetBytes("Ça plante.\n");
        tail.Add(bytes.AsSpan(0, 1));
        tail.Add(bytes.AsSpan(1));

        Assert.Equal(["Ça plante."], tail.GetLines());
    }

    [Fact]
    public void ManyBytesAtOnceAreAllRead()
    {
        var tail = new TextTail(maximumLineCount: 1, maximumLineLength: 100);
        tail.Add(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("é\n", 5000)) + "the end"));

        Assert.Equal(["é", "the end"], tail.GetLines());
    }
}
