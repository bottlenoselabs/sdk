// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class CommandParserTests
{
    [Fact]
    public void NumbersAreAsInEnglishOnEveryComputer()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal(0.5f, GetValue(CommandParser.ParseNumber<float>("0.5", "factor", "float")));
            Assert.Equal(-1e3, GetValue(CommandParser.ParseNumber<double>(" -1E3 ", "factor", "double")));

            var error = GetError(CommandParser.ParseNumber<float>("0,5", "factor", "float"));
            Assert.Equal(ErrorCode.NotParsed, error.Code);
            Assert.Equal("factor can't be '0,5': it's of type float.", error.Message);
            Assert.Equal(ErrorCode.NotParsed, GetError(CommandParser.ParseNumber<int>("1,000", "count", "int")).Code);
            Assert.Equal(TimeSpan.FromSeconds(90), GetValue(CommandParser.Parse<TimeSpan>("00:01:30", "time", "TimeSpan")));
            Assert.Equal("0.5", CommandParser.Format(0.5f));
            Assert.Equal("1000000", CommandParser.Format(1_000_000));
            Span<char> text = stackalloc char[8];
            Assert.True(CommandParser.TryFormat(0.25, text, out var length));
            Assert.Equal("0.25", text[..length].ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(-1, 0, 4, "count can't be -1: it's from 0 to 4.")]
    [InlineData(5, 0, 4, "count can't be 5: it's from 0 to 4.")]
    [InlineData(-1, 0, double.NaN, "count can't be -1: it's at least 0.")]
    [InlineData(5, double.NaN, 4, "count can't be 5: it's at most 4.")]
    public void ANumberOutsideItsRangeIsAnError(
        int number,
        double minimum,
        double maximum,
        string message)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);

        var error = GetError(CommandParser.ParseNumber<int>(text, "count", "int", minimum, maximum));
        Assert.Equal(ErrorCode.OutOfRange, error.Code);
        Assert.Equal(message, error.Message);
        Assert.Equal(4, GetValue(CommandParser.ParseNumber<int>("4", "count", "int", minimum: 0, maximum: 4)));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("On", true)]
    [InlineData("YES", true)]
    [InlineData("1", true)]
    [InlineData(" false ", false)]
    [InlineData("off", false)]
    [InlineData("no", false)]
    [InlineData("0", false)]
    public void BooleansAreAlsoOnAndOffOrYesAndNo(string text, bool value)
    {
        Assert.Equal(value, GetValue(CommandParser.ParseBoolean(text, "is-on")));
    }

    [Theory]
    [InlineData("Wednesday", DayOfWeek.Wednesday)]
    [InlineData("friday", DayOfWeek.Friday)]
    public void EnumsAreTheirNamesInAnyCase(string text, DayOfWeek value)
    {
        Assert.Equal(value, GetValue(CommandParser.ParseEnum<DayOfWeek>(text, "day")));
    }

    [Theory]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData("Someday")]
    public void AnEnumsNumberIsntOneOfItsNames(string text)
    {
        var error = GetError(CommandParser.ParseEnum<DayOfWeek>(text, "day"));
        Assert.Equal(ErrorCode.NotParsed, error.Code);
        Assert.Equal($"day can't be '{text}': it's one of Sunday, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday.", error.Message);
    }

    [Fact]
    public void OutputIsAsInCSharp()
    {
        Assert.Equal("true", CommandParser.Format(true));
        Assert.Equal(string.Empty, CommandParser.Format((string?)null));
        Assert.Equal(string.Empty, CommandParser.Format((object?)null));
        Assert.Equal("Friday", CommandParser.Format(DayOfWeek.Friday));
        Assert.Equal("false", CommandParser.Format((object)false));
        Assert.Equal("0.5", CommandParser.Format((object)0.5));
    }

    [Fact]
    public void WhatDoesntFitIsCutOff()
    {
        Span<char> text = stackalloc char[4];

        Assert.False(CommandParser.TryFormat("Hello", text, out var length));
        Assert.Equal("Hell", text[..length].ToString());
        Assert.False(CommandParser.TryFormat(false, text, out _));
        Assert.True(CommandParser.TryFormat(true, text, out length));
        Assert.Equal("true", text[..length].ToString());
    }

    private static T GetValue<T>(Result<T> result)
    {
        Assert.False(result.IsError, result.Error.Message);
        return result.Value;
    }

    private static Error GetError<T>(Result<T> result)
    {
        Assert.True(result.IsError);
        return result.Error;
    }
}
