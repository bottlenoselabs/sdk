// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Numbers that look random, and are the same for the same seed each time: for images without a pattern, whose tests always see
///     the same pixels. With SplitMix64, from Sebastiano Vigna. Not for security.
/// </summary>
/// <param name="seed">The seed.</param>
internal sealed class TestRandom(ulong seed)
{
    private ulong _state = seed;

    /// <summary>
    ///     Gets a number from 0 to less than a maximum. Some are a little more likely than others, which tests don't mind.
    /// </summary>
    public int Next(int maxValue)
    {
        return (int)(NextUInt64() % (ulong)maxValue);
    }

    /// <summary>
    ///     Fills bytes with random values.
    /// </summary>
    public void NextBytes(Span<byte> bytes)
    {
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(NextUInt64() >> 56);
        }
    }

    private ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15;
        var mixed = _state;
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
        return mixed ^ (mixed >> 31);
    }
}
