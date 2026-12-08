// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Security.Cryptography;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Random numbers for a game, such as for what enemies do or for a world that's made from a seed. The numbers come from a seed: the same
///     seed gives the same numbers, on every platform. <see cref="Application.Random" /> has the application's own.
/// </summary>
/// <remarks>
///     <para>
///         They aren't for security, such as for keys or passwords, as someone can work out the numbers that follow: those are from
///         <see cref="RandomNumberGenerator" />. One thread at a time can use an instance. It makes no garbage.
///     </para>
/// </remarks>
public sealed class RandomNumbers
{
    // The state of xoshiro256**, from David Blackman and Sebastiano Vigna: fast, with a period of 2^256 - 1. It's never all 0
    private ulong _state0;
    private ulong _state1;
    private ulong _state2;
    private ulong _state3;

    /// <summary>
    ///     Gets the seed that the numbers come from.
    /// </summary>
    public long Seed { get; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="RandomNumbers" /> class, with a seed that's different each time.
    /// </summary>
    public RandomNumbers()
        : this(CreateSeed())
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="RandomNumbers" /> class, with a seed.
    /// </summary>
    /// <param name="seed">The seed. Any value is fine, such as 0.</param>
    public RandomNumbers(long seed)
    {
        Seed = seed;

        // As the authors of xoshiro advise: seeds that are alike, such as 1 and 2, give states that aren't
        var seedState = (ulong)seed;
        _state0 = NextSplitMix64(ref seedState);
        _state1 = NextSplitMix64(ref seedState);
        _state2 = NextSplitMix64(ref seedState);
        _state3 = NextSplitMix64(ref seedState);
    }

    /// <summary>
    ///     Gets a number from 0 to less than <see cref="int.MaxValue" />.
    /// </summary>
    /// <returns>The number.</returns>
    public int Next()
    {
        return (int)NextUInt32((uint)int.MaxValue);
    }

    /// <summary>
    ///     Gets a number from 0 to less than a maximum.
    /// </summary>
    /// <param name="maxValue">The maximum, which the number is less than. If it's 0, the number is 0.</param>
    /// <returns>The number.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxValue" /> is less than 0.</exception>
    public int Next(int maxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxValue);
        return (int)NextUInt32((uint)maxValue);
    }

    /// <summary>
    ///     Gets a number from a minimum to less than a maximum.
    /// </summary>
    /// <param name="minValue">The minimum, which the number can be.</param>
    /// <param name="maxValue">The maximum, which the number is less than. If it's <paramref name="minValue" />, the number is too.</param>
    /// <returns>The number.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minValue" /> is more than <paramref name="maxValue" />.</exception>
    public int Next(int minValue, int maxValue)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minValue, maxValue);

        // As a uint, the range of all ints fits too
        var range = (uint)(maxValue - minValue);
        return minValue + (int)NextUInt32(range);
    }

    /// <summary>
    ///     Gets a number from 0 to less than 1.
    /// </summary>
    /// <returns>The number, one of 2^24 that are as far apart.</returns>
    public float NextSingle()
    {
        // As many bits as a float has for its digits
        const float stepSize = 1.0f / (1 << 24);
        return (NextUInt64() >> 40) * stepSize;
    }

    /// <summary>
    ///     Gets a number from 0 to less than 1.
    /// </summary>
    /// <returns>The number, one of 2^53 that are as far apart.</returns>
    public double NextDouble()
    {
        // As many bits as a double has for its digits
        const double stepSize = 1.0 / (1UL << 53);
        return (NextUInt64() >> 11) * stepSize;
    }

    /// <summary>
    ///     Fills bytes with random values.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    public void NextBytes(Span<byte> bytes)
    {
        while (bytes.Length >= sizeof(ulong))
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, NextUInt64());
            bytes = bytes[sizeof(ulong)..];
        }

        if (bytes.IsEmpty)
        {
            return;
        }

        Span<byte> lastBytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(lastBytes, NextUInt64());
        lastBytes[..bytes.Length].CopyTo(bytes);
    }

    /// <summary>
    ///     Puts values in a random order, in which each order is as likely.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <typeparam name="T">The type of the values.</typeparam>
    public void Shuffle<T>(Span<T> values)
    {
        // From the last value to the second, each changes places with one before it or with itself
        for (var i = values.Length - 1; i > 0; i--)
        {
            var j = (int)NextUInt32((uint)i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    private static long CreateSeed()
    {
        Span<byte> seedBytes = stackalloc byte[sizeof(long)];
        RandomNumberGenerator.Fill(seedBytes);
        return BinaryPrimitives.ReadInt64LittleEndian(seedBytes);
    }

    // SplitMix64, from Sebastiano Vigna, which spreads a seed's bits through a state
    private static ulong NextSplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15;
        var mixed = state;
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
        return mixed ^ (mixed >> 31);
    }

    private ulong NextUInt64()
    {
        var result = BitOperations.RotateLeft(_state1 * 5, 7) * 9;
        var shiftedState1 = _state1 << 17;
        _state2 ^= _state0;
        _state3 ^= _state1;
        _state1 ^= _state2;
        _state0 ^= _state3;
        _state2 ^= shiftedState1;
        _state3 = BitOperations.RotateLeft(_state3, 45);
        return result;
    }

    // From 0 to less than the range, each as likely, with the method from Daniel Lemire: a number times the range is a fraction of 2^32 of
    // it. The fractions that would make some numbers more likely than others are skipped
    private uint NextUInt32(uint range)
    {
        var product = (NextUInt64() >> 32) * range;
        var fraction = (uint)product;
        if (fraction < range)
        {
            var skippedFractionCount = (0u - range) % range;
            while (fraction < skippedFractionCount)
            {
                product = (NextUInt64() >> 32) * range;
                fraction = (uint)product;
            }
        }

        return (uint)(product >> 32);
    }
}
