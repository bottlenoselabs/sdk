// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

[assembly: AssemblyFixture(typeof(bottlenoselabs.DnaEngine.Tests.TestMemory))]

namespace bottlenoselabs.DnaEngine.Tests;

internal sealed class TestMemory : IDisposable
{
    private const long Megabyte = MemoryOptions.Megabyte;

    private readonly bool _isShared;

    public TestMemory()
    {
        _isShared = true;
        InitializeShared();
    }

    private TestMemory(in MemoryOptions options)
    {
        Memory.Shutdown();
        var result = Memory.Initialize(options);
        Assert.False(result.IsError, result.Error.Message);
    }

    public static TestMemory Use(in MemoryOptions options)
    {
        return new TestMemory(options);
    }

    public static void InitializeShared()
    {
        if (Memory.IsInitialized)
        {
            return;
        }

        var options = new MemoryOptions
        {
            Size = null,
            EngineBudget = 256 * Megabyte,
            EntitiesBudget = 1024 * Megabyte,
            JobsBudget = 256 * Megabyte,
            FramesBudget = 64 * Megabyte
        };
        var result = Memory.Initialize(options);
        Assert.False(result.IsError, result.Error.Message);
    }

    public void Dispose()
    {
        Memory.Shutdown();
        if (!_isShared)
        {
            InitializeShared();
        }
    }
}
