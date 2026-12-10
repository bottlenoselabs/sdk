// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Security.Cryptography;

namespace bottlenoselabs.DnaEngine;

public sealed class RandomNumbers
{
    private ulong _state0;
    private ulong _state1;
    private ulong _state2;
    private ulong _state3;

    public long Seed { get; }

    public RandomNumbers()
        : this(CreateSeed())
    {
    }

    public RandomNumbers(long seed)
    {
        Seed = seed;

        var seedState = (ulong)seed;
        _state0 = NextSplitMix64(ref seedState);
        _state1 = NextSplitMix64(ref seedState);
        _state2 = NextSplitMix64(ref seedState);
        _state3 = NextSplitMix64(ref seedState);
    }

    public int Next()
    {
        return (int)NextUInt32((uint)int.MaxValue);
    }

    public int Next(int maxValue)
    {
        if (Checks.IsEnabled && maxValue < 0)
        {
            Checks.Fail($"RandomNumbers.Next gives a number from 0 to a maximum of at least 0, not {maxValue}.");
            return 0;
        }

        return (int)NextUInt32((uint)maxValue);
    }

    public int Next(int minValue, int maxValue)
    {
        if (Checks.IsEnabled && minValue > maxValue)
        {
            Checks.Fail($"RandomNumbers.Next gives a number from a minimum to a maximum that isn't less, not from {minValue} to {maxValue}.");
            return minValue;
        }

        var range = (uint)(maxValue - minValue);
        return minValue + (int)NextUInt32(range);
    }

    public float NextSingle()
    {
        const float stepSize = 1.0f / (1 << 24);
        return (NextUInt64() >> 40) * stepSize;
    }

    public double NextDouble()
    {
        const double stepSize = 1.0 / (1UL << 53);
        return (NextUInt64() >> 11) * stepSize;
    }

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

    public void Shuffle<T>(Span<T> values)
    {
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
