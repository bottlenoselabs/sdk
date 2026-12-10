// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public class GpuGraphicsShaderOptions : GpuBaseShaderOptions
{
    public GpuGraphicsShaderStage Stage { get; set; }

    public int SamplerCount { get; set; }

    public int UniformBufferCount { get; set; }

    public int StorageBufferCount { get; set; }

    public int StorageTextureCount { get; set; }

    public GpuGraphicsShaderOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    public override Result SetFromFile(NativeFile file)
    {
        var result = base.SetFromFile(file);
        if (result.IsError)
        {
            return result;
        }

        var fileName = Path.GetFileName(file.FilePath!);
        var stage = TryGetShaderStageFromFileName(fileName);
        if (stage == null)
        {
            return new Error(ErrorCode.NotSupported, $"{fileName} isn't a vertex or fragment shader: its name has .vert. or .frag. in it.");
        }

        Stage = stage.Value;

        return Result.Success;
    }

    protected override void OnReset()
    {
        base.OnReset();

        Stage = GpuGraphicsShaderStage.Fragment;
        SamplerCount = 0;
        UniformBufferCount = 0;
        StorageBufferCount = 0;
        StorageTextureCount = 0;
    }

    private static GpuGraphicsShaderStage? TryGetShaderStageFromFileName(string fileName)
    {
        if (fileName.Contains(".vert.", StringComparison.CurrentCultureIgnoreCase))
        {
            return GpuGraphicsShaderStage.Vertex;
        }

        if (fileName.Contains(".frag.", StringComparison.CurrentCultureIgnoreCase))
        {
            return GpuGraphicsShaderStage.Fragment;
        }

        return null;
    }
}
