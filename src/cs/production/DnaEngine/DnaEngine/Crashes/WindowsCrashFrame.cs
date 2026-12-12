// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

internal readonly record struct WindowsCrashFrame(
    ulong Address,
    ulong ModuleBase,
    string ModuleName)
{
    public string Describe()
    {
        return ModuleName.Length == 0
            ? string.Create(CultureInfo.InvariantCulture, $"0x{Address:X16}")
            : string.Create(CultureInfo.InvariantCulture, $"{ModuleName}+0x{Address - ModuleBase:X}");
    }
}
