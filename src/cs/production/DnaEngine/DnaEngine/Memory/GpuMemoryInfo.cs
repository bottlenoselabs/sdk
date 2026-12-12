// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed partial class GpuMemoryInfo
{
    private const long Megabyte = 1024 * 1024;

    private readonly Lock _gate = new();
    private int _isGpuMade;
    private bool _isRead;

    private GpuMemoryInfo()
    {
        IsUnified = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
    }

    public static GpuMemoryInfo Current { get; } = new();

    public bool IsUnified { get; private set; }

    public bool IsKnown
    {
        get
        {
            Read();
            return _isRead && (_metalDevice != 0);
        }
    }

    public long Budget
    {
        get
        {
            Read();
            return field;
        }

        private set;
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

    internal void OnGpuDeviceMade()
    {
        Volatile.Write(ref _isGpuMade, 1);
    }

    private void Read()
    {
        if (_isRead || Volatile.Read(ref _isGpuMade) == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (_isRead)
            {
                return;
            }

            if (OperatingSystem.IsMacOS())
            {
                GetOnMacOS();
            }

            _isRead = true;
        }
    }
}
