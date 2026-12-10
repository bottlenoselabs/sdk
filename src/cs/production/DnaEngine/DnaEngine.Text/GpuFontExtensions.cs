// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.Text;

[PublicAPI]
public static class GpuFontExtensions
{
    public static Result<GpuFont> LoadFont(this GpuDevice device, string path)
    {
        return GpuFont.Load(device, path);
    }
}
