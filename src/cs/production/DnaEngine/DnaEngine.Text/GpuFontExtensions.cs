// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.Text;

[PublicAPI]
public static class GpuFontExtensions
{
    public static bool TryLoadFont(
        this GpuDevice device,
        string path,
        [NotNullWhen(true)] out GpuFont? font)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(path);

        return GpuFont.TryLoad(device, path, out font);
    }
}
