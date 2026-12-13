// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Gpu;

[PublicAPI]
public readonly partial record struct GpuMemoryInfo
{
    private const long Megabyte = 1024 * 1024;

    private static GpuMemoryState _state = new()
    {
        IsUnified = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 1 : 0
    };

    public static GpuMemoryInfo Current => default;

    public bool IsUnified
    {
        get
        {
            Read();
            return Volatile.Read(ref _state.IsUnified) != 0;
        }
    }

    public bool IsKnown
    {
        get
        {
            Read();
            return Volatile.Read(ref _state.IsRead) != 0 && _state.MetalDevice != 0;
        }
    }

    public long Budget
    {
        get
        {
            Read();
            return _state.Budget;
        }
    }

    public long GetUsed()
    {
        Read();
        return OperatingSystem.IsMacOS() ? GetUsedOnMacOS() : 0;
    }

    public override string ToString()
    {
        if (!IsKnown)
        {
            return string.Create(CultureInfo.InvariantCulture, $"GPU memory: {(IsUnified ? "unified with RAM" : "unknown")}, and its budget is read once the game has a GPU device");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"GPU memory: {(IsUnified ? "unified with RAM" : "its own")}, a budget of {Budget / Megabyte} MB, {GetUsed() / Megabyte} MB used");
    }

    internal static void OnGpuDeviceMade()
    {
        Volatile.Write(ref _state.IsGpuMade, 1);
    }

    private static void Read()
    {
        if (Volatile.Read(ref _state.IsRead) != 0 || Volatile.Read(ref _state.IsGpuMade) == 0)
        {
            return;
        }

        _state.Lock.Enter();
        if (_state.IsRead == 0)
        {
            if (OperatingSystem.IsMacOS())
            {
                ReadOnMacOS(ref _state);
            }

            Volatile.Write(ref _state.IsRead, 1);
        }

        _state.Lock.Exit();
    }
}
