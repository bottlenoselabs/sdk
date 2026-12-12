// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class WindowsCrashTests
{
    [Fact]
    public void TheWatcherReadsTheCrashThatTheGameWrote()
    {
        Span<byte> text = stackalloc byte[1024];
        var writer = new WindowsCrash.Writer(text);
        writer.WriteHeader(0xC0000005, address: 0x8, hasAccess: true, accessKind: 8, accessAddress: 0x8);
        writer.WriteFrame(0x8, moduleBase: 0, moduleName: string.Empty);
        writer.WriteFrame(0x7FF6A1B31234, moduleBase: 0x7FF6A1B20000, "My Game.exe");
        writer.WriteFrame(0x7FFB5A017374, moduleBase: 0x7FFB5A000000, "KERNEL32.DLL");

        Assert.True(WindowsCrash.TryRead(Encoding.UTF8.GetString(text[..writer.Length]), out var crash));

        Assert.NotNull(crash);
        Assert.Equal(0xC0000005u, crash.Code);
        Assert.Equal(0x8u, crash.Address);
        Assert.Equal(8u, crash.AccessKind);
        Assert.Equal(0x8u, crash.AccessAddress);
        Assert.Equal(["0x0000000000000008", "My Game.exe+0x11234", "KERNEL32.DLL+0x17374"], crash.Frames.Select(static frame => frame.Describe()));
    }

    [Fact]
    public void ACrashThatIsNotAboutMemoryHasNoAddressThatItUsed()
    {
        Span<byte> text = stackalloc byte[1024];
        var writer = new WindowsCrash.Writer(text);
        writer.WriteHeader(0xC000001D, address: 0x7FF6A1B31234, hasAccess: false, accessKind: 5, accessAddress: 6);

        Assert.True(WindowsCrash.TryRead(Encoding.UTF8.GetString(text[..writer.Length]), out var crash));

        Assert.NotNull(crash);
        Assert.Null(crash.AccessKind);
        Assert.Null(crash.AccessAddress);
        Assert.Empty(crash.Frames);
    }

    [Fact]
    public void WhatDoesNotFitIsLeftOutAndTheRestIsRead()
    {
        Span<byte> text = stackalloc byte[70];
        var writer = new WindowsCrash.Writer(text);
        writer.WriteHeader(0xC0000005, address: 0x7FF6A1B31234, hasAccess: true, accessKind: 0, accessAddress: 0x10);
        writer.WriteFrame(0x7FF6A1B31234, moduleBase: 0x7FF6A1B20000, "Game.exe");
        writer.WriteFrame(0x7FF6A1B35678, moduleBase: 0x7FF6A1B20000, "Game.exe");
        writer.WriteFrame(0x7FF6A1B39ABC, moduleBase: 0x7FF6A1B20000, "Game.exe");

        Assert.InRange(writer.Length, 1, text.Length);
        Assert.True(WindowsCrash.TryRead(Encoding.UTF8.GetString(text[..writer.Length]), out var crash));

        Assert.NotNull(crash);
        Assert.Equal("Game.exe+0x11234", crash.Frames[0].Describe());
        Assert.InRange(crash.Frames.Length, 1, 2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("exited")]
    [InlineData("exception\nInvalidOperationException: Why.")]
    [InlineData("crash")]
    [InlineData("crash\nC0000005 8")]
    [InlineData("crash\nan access violation 1 8 8")]
    public void OtherTextIsNoCrash(string text)
    {
        Assert.False(WindowsCrash.TryRead(text, out var crash));
        Assert.Null(crash);
    }

    [Theory]
    [InlineData(0xC0000005u, 0ul, 0x10ul, "An access violation (0xC0000005), reading address 0x0000000000000010.")]
    [InlineData(0xC0000005u, 1ul, 0x7FF6A1B31234ul, "An access violation (0xC0000005), writing address 0x00007FF6A1B31234.")]
    [InlineData(0xC0000005u, 8ul, 0x8ul, "An access violation (0xC0000005), executing address 0x0000000000000008.")]
    [InlineData(0xC0000006u, 0ul, 0x10ul, "A page of memory that couldn't be loaded (0xC0000006), reading address 0x0000000000000010.")]
    public void ACrashAboutMemorySaysWhichAddressItUsedAndHow(
        uint code,
        ulong accessKind,
        ulong accessAddress,
        string description)
    {
        var crash = new WindowsCrash(code, 0x7FF6A1B31234, accessKind, accessAddress, []);

        Assert.Equal(description, CrashEvidence.DescribeWindowsCrash(crash));
    }

    [Theory]
    [InlineData(0xC000001Du, "An illegal instruction (0xC000001D).")]
    [InlineData(0xE06D7363u, "A C++ exception (0xE06D7363).")]
    [InlineData(0x40010006u, "An exception (0x40010006).")]
    public void OtherCrashesSayWhichExceptionItWas(uint code, string description)
    {
        var crash = new WindowsCrash(code, 0x7FF6A1B31234, AccessKind: null, AccessAddress: null, []);

        Assert.Equal(description, CrashEvidence.DescribeWindowsCrash(crash));
    }

    [Theory]
    [InlineData(0xC0000005u, 2u, true)]
    [InlineData(0xC0000006u, 3u, true)]
    [InlineData(0xC0000005u, 1u, false)]
    [InlineData(0xC000001Du, 2u, false)]
    public void OnlyCrashesAboutMemoryHaveAnAddressThatTheyUsed(
        uint code,
        uint parameterCount,
        bool hasAccess)
    {
        Assert.Equal(hasAccess, WindowsCrash.HasAccess(code, parameterCount));
    }
}
