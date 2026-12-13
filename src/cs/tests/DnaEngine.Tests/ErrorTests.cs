// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ErrorTests
{
    [Fact]
    public void AnErrorKeepsItsCodeAndText()
    {
        var error = new Error(ErrorCode.FileMissing, "There's no save."u8);

        Assert.Equal(ErrorCode.FileMissing, error.Code);
        Assert.Equal("There's no save.", Format(error));
    }

    [Fact]
    public void AnErrorWritesItsTemplateWithItsValues()
    {
        var error = Error.Create(ErrorCode.OutOfRange, "{0} budgets, at most {1}."u8, 30, 27);

        Assert.Equal("30 budgets, at most 27.", Format(error));
    }

    [Fact]
    public void AnErrorCanHaveAnotherErrorAsAValue()
    {
        var inner = new Error(ErrorCode.FileDamaged, "The header is wrong."u8);

        var error = Error.Create(inner.Code, "The save can't be loaded. {0}"u8, inner);

        Assert.Equal("The save can't be loaded. The header is wrong.", Format(error));
        Assert.Equal("The header is wrong.", Format(inner));
    }

    [Fact]
    public void AnOlderErrorGivesWhatItsCodeMeans()
    {
        var old = new Error(ErrorCode.NotFound, "There's no level 9."u8);
        for (var i = 0; i < 8; i++)
        {
            _ = Error.Create(ErrorCode.OutOfRange, "{0}"u8, i);
        }

        Assert.Equal(ErrorCode.NotFound, old.Code);
        Assert.Equal("It wasn't found.", Format(old));
    }

    [Fact]
    public void AnErrorIsReadOnAnotherThread()
    {
        var error = default(Error);
        var thread = new Thread(() => error = Error.Create(ErrorCode.NotSupported, "Thread {0}"u8, 2));
        thread.Start();
        thread.Join();

        Assert.Equal("Thread 2", Format(error));
    }

    [Fact]
    public void AnErrorMakesNoGarbage()
    {
        Span<byte> text = stackalloc byte[64];
        _ = Error.Create(ErrorCode.OutOfRange, "{0} of {1:0.0}"u8, 1, 2.5).TryFormat(text, out _, default, null);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var error = Error.Create(ErrorCode.OutOfRange, "{0} of {1:0.0}"u8, 1, 2.5);
        _ = error.TryFormat(text, out var length, default, null);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(text[..length].SequenceEqual("1 of 2.5"u8));
    }

    [Fact]
    public void ADefaultErrorHasNoText()
    {
        Assert.Equal(string.Empty, Format(default));
    }

    private static string Format(Error error)
    {
        Span<byte> text = stackalloc byte[512];
        Assert.True(error.TryFormat(text, out var length, default, null));
        return System.Text.Encoding.UTF8.GetString(text[..length]);
    }
}
