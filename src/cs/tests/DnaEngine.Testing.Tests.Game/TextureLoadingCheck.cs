// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class TextureLoadingCheck(GpuDevice device)
{
    public const int UploadBytesPerFrame = 64 * 1024;

    private const int Size = 256;

    private readonly TextureFile _file = CreateFile();
    private LoadJob<GpuTexture> _loadTextureJob;
    private int _frameCount;

    public string Result { get; private set; } = "not started";

    public void LoadAsJob(string folder, TextureLoadingFile kind)
    {
        _frameCount = 0;
        Result = "loading";
        _loadTextureJob = device.LoadTextureAsJob(WriteFile(folder, kind));
    }

    public string Load(string folder, TextureLoadingFile kind)
    {
        return Describe(device.LoadTexture(WriteFile(folder, kind)), "loaded");
    }

    public void Update()
    {
        _frameCount++;
        if (!_loadTextureJob.IsDone)
        {
            return;
        }

        var textureResult = _loadTextureJob.TakeResult();
        _loadTextureJob = default;
        Result = Describe(textureResult, $"loaded in {_frameCount} frames");
    }

    private static TextureFile CreateFile()
    {
        var levelCount = TextureFile.GetLevelCount(Size, Size);
        var levels = new byte[TextureFile.GetLevelsLength(TextureFileFormat.Rgba8, Size, Size, levelCount)];
        new RandomNumbers(1).NextBytes(levels);
        return new TextureFile(TextureFileFormat.Rgba8, Size, Size, levelCount, levels);
    }

    private string WriteFile(string folder, TextureLoadingFile kind)
    {
        var name = Path.Combine(folder, kind.ToString());
        if (kind != TextureLoadingFile.Missing)
        {
            using var stream = File.Create(name + TextureFile.Extension);
            _file.Write(stream);
            if (kind == TextureLoadingFile.Damaged)
            {
                stream.SetLength(stream.Length / 2);
            }
        }

        return name;
    }

    private string Describe(Result<GpuTexture> textureResult, string loaded)
    {
        if (!textureResult.TryGetValue(out var texture))
        {
            return $"failed: {textureResult.Error.Message}";
        }

        using (texture)
        {
            var lines = new List<string> { loaded };
            lines.AddRange(FindWrongLevels(texture).Take(10));
            return string.Join('\n', lines);
        }
    }

    private IEnumerable<string> FindWrongLevels(GpuTexture texture)
    {
        for (var level = 0; level < _file.LevelCount; level++)
        {
            var (width, height) = _file.GetLevelSize(level);
            var pixels = CookedTextureCheck.Download(device, texture, level, width, height);
            if (!pixels.AsSpan().SequenceEqual(_file.GetLevel(level).Span))
            {
                yield return $"level {level} isn't what was cooked";
            }
        }
    }
}
