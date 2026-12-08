// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     The random numbers of a game, which come from a seed.
/// </summary>
public sealed class RandomNumbersTests
{
    [Fact]
    public void ASeedHasTheSameNumbersOnEveryPlatform()
    {
        // From a reference of xoshiro256** and SplitMix64 apart from the engine's. Games make worlds from seeds, so these don't change
        Assert.Equal([1291202458, 1605832635, 221233742], Take(new RandomNumbers(0), 3, static random => random.Next()));
        Assert.Equal([0, 2, 4, 5, 5, 4, 4, 5, 4, 3], Take(new RandomNumbers(42), 10, static random => random.Next(6)));
        Assert.Equal([-9, -3, 3, 8, 9], Take(new RandomNumbers(42), 5, static random => random.Next(-10, 10)));
        Assert.Equal(
            [257237204, 1148624919, 31338943],
            Take(new RandomNumbers(-1), 3, static random => random.Next(int.MinValue, int.MaxValue)));
        Assert.Equal([0.7005764245986938f, 0.2787511944770813f, 0.8396274447441101f], Take(new RandomNumbers(7), 3, static random => random.NextSingle()));
        Assert.Equal([0.7005764821796896, 0.2787512294737843, 0.8396274618764198], Take(new RandomNumbers(7), 3, static random => random.NextDouble()));

        var bytes = new byte[13];
        new RandomNumbers(3).NextBytes(bytes);
        Assert.Equal("C08C66E5DAABCDB0EE64185EEA", Convert.ToHexString(bytes));

        int[] values = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
        new RandomNumbers(5).Shuffle(values);
        Assert.Equal([1, 0, 4, 9, 6, 3, 7, 8, 5, 2], values);
    }

    [Fact]
    public void ASeedIsDifferentEachTimeUnlessItsGiven()
    {
        Assert.Equal(-7, new RandomNumbers(-7).Seed);
        Assert.NotEqual(new RandomNumbers().Seed, new RandomNumbers().Seed);

        var random = new RandomNumbers();
        var sameRandom = new RandomNumbers(random.Seed);
        Assert.Equal(Take(random, 100, static random => random.Next()), Take(sameRandom, 100, static random => random.Next()));
    }

    [Fact]
    public void NumbersAreInTheirRange()
    {
        var random = new RandomNumbers(11);
        for (var i = 0; i < 10_000; i++)
        {
            Assert.InRange(random.Next(), 0, int.MaxValue - 1);
            Assert.InRange(random.Next(3), 0, 2);
            Assert.InRange(random.Next(-2, 2), -2, 1);
            Assert.True(random.NextSingle() is >= 0 and < 1);
            Assert.True(random.NextDouble() is >= 0 and < 1);
        }

        // As with .NET's Random
        Assert.Equal(0, random.Next(0));
        Assert.Equal(5, random.Next(5, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(2, 1));
    }

    [Fact]
    public void EachNumberIsAsLikely()
    {
        // The same numbers each time, so this can't fail by chance
        var random = new RandomNumbers(13);
        var counts = new int[10];
        for (var i = 0; i < 100_000; i++)
        {
            counts[random.Next(10)]++;
        }

        Assert.All(counts, static count => Assert.InRange(count, 9_500, 10_500));
    }

    [Fact]
    public void AShuffleKeepsTheValues()
    {
        var random = new RandomNumbers(17);
        var values = Enumerable.Range(0, 50).ToArray();
        random.Shuffle(values);

        Assert.NotEqual(Enumerable.Range(0, 50), values);
        Assert.Equal(Enumerable.Range(0, 50), values.Order());

        // With one value or none, there's nothing to do
        random.Shuffle<int>([]);
        int[] single = [1];
        random.Shuffle(single);
        Assert.Equal([1], single);
    }

    [Fact]
    public void RandomNumbersMakeNoGarbage()
    {
        var random = new RandomNumbers(19);
        var bytes = new byte[13];
        var values = new int[8];

        // Once for what .NET makes the first times
        TakeMany(random, bytes, values);
        var start = GC.GetAllocatedBytesForCurrentThread();
        TakeMany(random, bytes, values);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }

    private static void TakeMany(
        RandomNumbers random,
        byte[] bytes,
        int[] values)
    {
        for (var i = 0; i < 1000; i++)
        {
            _ = random.Next();
            _ = random.Next(10);
            _ = random.Next(-10, 10);
            _ = random.NextSingle();
            _ = random.NextDouble();
            random.NextBytes(bytes);
            random.Shuffle(values);
        }
    }

    private static T[] Take<T>(
        RandomNumbers random,
        int count,
        Func<RandomNumbers, T> next)
    {
        var values = new T[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = next(random);
        }

        return values;
    }
}
