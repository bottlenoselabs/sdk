// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.Bindings.Runtime;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     A font loaded from a cooked <c>.font</c> file with <see cref="GpuFontExtensions.TryLoadFont" />: its glyphs on the GPU, and the font itself, for SDL_ttf to
///     lay text out with. Make texts with it with <see cref="CreateText" />, and draw them with a <see cref="TextRenderer" />.
/// </summary>
/// <remarks>
///     With hot reload, the font changes when its asset is cooked again, and so do its texts.
/// </remarks>
[PublicAPI]
public sealed partial class GpuFont : Disposable
{
    private readonly Assets _assets;
    private readonly ILogger _logger;
    private readonly HashSet<GpuText> _texts = [];
    private readonly HashSet<int> _missingGlyphs = [];

    private GpuFont(
        GpuDevice device,
        Assets assets,
        ILogger logger,
        string assetPath,
        GpuFontResources resources)
    {
        Device = device;
        _assets = assets;
        _logger = logger;
        AssetPath = assetPath;
        Resources = resources;
        _assets.Changed += OnAssetChanged;
    }

    /// <summary>
    ///     Gets the device the font's glyphs are on.
    /// </summary>
    public GpuDevice Device { get; }

    /// <summary>
    ///     Gets the path the font was loaded from, relative to <see cref="Assets.Directory" />.
    /// </summary>
    public string AssetPath { get; }

    internal GpuFontResources Resources { get; private set; }

    internal static bool TryLoad(
        GpuDevice device,
        string path,
        [NotNullWhen(true)] out GpuFont? font)
    {
        var application = Application.Current;
        GpuFontResources? resources = null;
        try
        {
            if (!GpuFontResources.TryLoad(device, application.Assets, application.Logger, path, out resources))
            {
                font = null;
                return false;
            }

            font = new GpuFont(device, application.Assets, application.Logger, path, resources);
            // The font has them now
            resources = null;
            return true;
        }
        finally
        {
            resources?.Dispose();
        }
    }

    /// <summary>
    ///     Creates a text with the font. Make a text once and keep it, changing what it says with
    ///     <see cref="GpuText.SetString(ref System.Runtime.CompilerServices.DefaultInterpolatedStringHandler)" />: a new text each frame
    ///     makes garbage.
    /// </summary>
    /// <param name="value">What it says. Lines end with <c>\n</c>.</param>
    /// <returns>The text. Disposing the font disposes it too.</returns>
    public GpuText CreateText(ReadOnlySpan<char> value = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        var text = new GpuText(this, value);
        _texts.Add(text);
        return text;
    }

    internal void Remove(GpuText text)
    {
        _texts.Remove(text);
    }

    // Once for each glyph, so a text that changes every frame doesn't fill the log
    internal void WarnGlyphNotCooked(int index)
    {
        if (_missingGlyphs.Add(index))
        {
            LogGlyphNotCooked(_logger, AssetPath, index);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        _assets.Changed -= OnAssetChanged;
        foreach (var text in _texts.ToArray())
        {
            text.Dispose();
        }

        Resources.Dispose();
    }

    private void OnAssetChanged(object? sender, AssetChangedEventArgs e)
    {
        // Another handler of the same change can have disposed the font
        if (e.Path != AssetPath || IsDisposed || Device.IsDisposed)
        {
            return;
        }

        GpuFontResources? resources = null;
        try
        {
            if (!GpuFontResources.TryLoad(Device, _assets, _logger, AssetPath, out resources))
            {
                LogReloadFailed(_logger, AssetPath);
                return;
            }

            // The texts first, so none of them has the old font when it closes
            foreach (var text in _texts)
            {
                text.SetFont(resources);
            }

            var previous = Resources;
            Resources = resources;
            resources = null;
            previous.Dispose();
            _missingGlyphs.Clear();
            LogReloaded(_logger, AssetPath);
        }
        finally
        {
            resources?.Dispose();
        }
    }

    [LoggerMessage(LogEventId.FontReloaded, LogLevel.Information, "Hot reload: reloaded the font {Path}")]
    private static partial void LogReloaded(ILogger logger, string path);

    [LoggerMessage(LogEventId.FontReloadFailed, LogLevel.Error, "Hot reload: reloading the font {Path} failed; the previous one stays in use")]
    private static partial void LogReloadFailed(ILogger logger, string path);

    [LoggerMessage(
        LogEventId.GlyphNotCooked,
        LogLevel.Warning,
        "The font {Path} has no glyph {Index} in its atlas, so texts leave it out. Add its character to the font's settings: the .json file next to the raw font")]
    private static partial void LogGlyphNotCooked(
        ILogger logger,
        string path,
        int index);
}
