// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     Loads fonts with <see cref="GpuDevice" />, to draw text with the GPU.
/// </summary>
[PublicAPI]
public static class GpuFontExtensions
{
    /// <summary>
    ///     Attempts to load a font from the cooked assets: a <c>.font</c> file, which Assetyard cooks from a <c>.ttf</c> or <c>.otf</c> file.
    ///     With hot reload, the font is reloaded when its asset is cooked again.
    /// </summary>
    /// <param name="device">The device to put the font's glyphs on.</param>
    /// <param name="path">The font's path relative to <see cref="Assets.Directory" />, such as <c>Fonts/Title.font</c>.</param>
    /// <param name="font">If successful, the font; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the font was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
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
