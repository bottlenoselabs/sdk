// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Text;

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

    public GpuDevice Device { get; }

    public string AssetPath { get; }

    public float Ascent => Resources.Measures.Ascent;

    public float Descent => Resources.Measures.Descent;

    public float LineHeight => Resources.Measures.LineHeight;

    public float CapHeight => Resources.Measures.CapHeight;

    public float XHeight => Resources.Measures.XHeight;

    internal GpuFontResources Resources { get; private set; }

    internal static Result<GpuFont> Load(GpuDevice device, string path)
    {
        var application = Application.Current;
        var resourcesResult = GpuFontResources.Load(device, application.Assets, path);
        if (!resourcesResult.TryGetValue(out var resources))
        {
            return resourcesResult.Error;
        }

        return new GpuFont(device, application.Assets, application.Logger, path, resources);
    }

    public Result<GpuText> CreateText(ReadOnlySpan<char> value = default)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("GpuFont.CreateText creates a text with a font that isn't disposed, and this one is.");
            }

            return new Error(ErrorCode.Disposed, $"The font {AssetPath} is disposed.");
        }

        var textResult = GpuText.Create(this, value);
        if (!textResult.TryGetValue(out var text))
        {
            return textResult.Error;
        }

        _texts.Add(text);
        return text;
    }

    public bool CanDraw(Rune character)
    {
        return Resources.Characters.Contains(character);
    }

    public bool CanDraw(ReadOnlySpan<char> text)
    {
        return Resources.Characters.ContainsAll(text);
    }

    internal void Remove(GpuText text)
    {
        _texts.Remove(text);
    }

    internal void WarnGlyphNotCooked(MissingGlyph glyph)
    {
        if (!_missingGlyphs.Add(glyph.Index))
        {
            return;
        }

        var character = Describe(glyph.Character);
        if (CanDraw(glyph.Character))
        {
            LogStandInGlyphNotCooked(_logger, AssetPath, glyph.Index, character);
        }
        else
        {
            LogGlyphNotCooked(_logger, AssetPath, character);
        }
    }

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
        if (e.Path != AssetPath || IsDisposed || Device.IsDisposed)
        {
            return;
        }

        var resourcesResult = GpuFontResources.Load(Device, _assets, AssetPath);
        if (!resourcesResult.TryGetValue(out var resources))
        {
            LogReloadFailed(_logger, AssetPath, resourcesResult.Error.Message);
            return;
        }

        foreach (var text in _texts)
        {
            text.SetFont(resources);
        }

        var previous = Resources;
        Resources = resources;
        previous.Dispose();
        _missingGlyphs.Clear();
        LogReloaded(_logger, AssetPath);
    }

    private static string Describe(Rune character)
    {
        var code = "U+" + character.Value.ToString("X4", CultureInfo.InvariantCulture);
        return Rune.IsControl(character) || Rune.IsWhiteSpace(character) ? code : $"{code} ({character})";
    }

    [LoggerMessage(LogEventId.FontReloaded, LogLevel.Information, "Hot reload: reloaded the font {Path}")]
    private static partial void LogReloaded(ILogger logger, string path);

    [LoggerMessage(LogEventId.FontReloadFailed, LogLevel.Error, "Hot reload: reloading the font {Path} failed; the previous one stays in use: {Reason}")]
    private static partial void LogReloadFailed(
        ILogger logger,
        string path,
        string reason);

    [LoggerMessage(
        LogEventId.GlyphNotCooked,
        LogLevel.Warning,
        "The font {Path} has no glyph for {Character} in its atlas, so texts draw the font's box for missing characters in its place. Add the character to the font's settings: the .json file next to the raw font")]
    private static partial void LogGlyphNotCooked(
        ILogger logger,
        string path,
        string character);

    [LoggerMessage(
        LogEventId.StandInGlyphNotCooked,
        LogLevel.Warning,
        "The font {Path} puts its glyph {Index} in place of text that starts with {Character}, such as for a ligature, and the glyph isn't in its atlas, so texts draw the font's box for missing characters there. Add the characters that follow {Character} there to the font's settings: the .json file next to the raw font")]
    private static partial void LogStandInGlyphNotCooked(
        ILogger logger,
        string path,
        int index,
        string character);
}
