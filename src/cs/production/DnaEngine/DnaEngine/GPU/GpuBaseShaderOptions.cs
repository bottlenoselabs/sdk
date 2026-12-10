// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public abstract class GpuBaseShaderOptions : BaseOptions
{
    public IntPtr DataPointer { get; set; }

    public int DataSize { get; set; }

    public GpuShaderFormats Format { get; set; }

    public string? EntryPoint { get; set; }

    protected GpuBaseShaderOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    public virtual bool TrySetFromFile(NativeFile file)
    {
        if (Checks.IsEnabled && !file.HasData)
        {
            Checks.Fail($"{GetType().Name}.TrySetFromFile takes a file that has its data, and {file.FilePath} has none.");
            return false;
        }

        var fileName = Path.GetFileName(file.FilePath!);
        var format = TryGetFormatSingleFromFileName(fileName);
        if (format == null)
        {
            return false;
        }

        var entryPoint = TryGetEntryPoint(format.Value);
        if (entryPoint == null)
        {
            return false;
        }

        Format = format.Value;
        EntryPoint = entryPoint;
        DataPointer = file.Data;
        DataSize = file.Size;

        return true;
    }

    protected override void OnReset()
    {
        DataPointer = IntPtr.Zero;
        DataSize = 0;
        EntryPoint = null;
        Format = GpuShaderFormats.None;
    }

    private static string? TryGetEntryPoint(GpuShaderFormats formatSingle)
    {
        switch (formatSingle)
        {
            case GpuShaderFormats.SPIRV:
            case GpuShaderFormats.DXIL:
            case GpuShaderFormats.DXBC:
                return "main";
            case GpuShaderFormats.MSL:
            case GpuShaderFormats.MetalLib:
                return "main0";
            default:
                return null;
        }
    }

    private static GpuShaderFormats? TryGetFormatSingleFromFileName(string fileName)
    {
        if (fileName.EndsWith(".spv", StringComparison.InvariantCultureIgnoreCase))
        {
            return GpuShaderFormats.SPIRV;
        }

        if (fileName.EndsWith(".dxil", StringComparison.InvariantCultureIgnoreCase))
        {
            return GpuShaderFormats.DXIL;
        }

        if (fileName.EndsWith(".msl", StringComparison.InvariantCultureIgnoreCase))
        {
            return GpuShaderFormats.MSL;
        }

        return null;
    }

    private static GpuShaderFormats? TryGetFormatSingle(GpuShaderFormats format)
    {
        if (format == GpuShaderFormats.None)
        {
            return null;
        }

        if ((format & GpuShaderFormats.SPIRV) != 0)
        {
            return GpuShaderFormats.SPIRV;
        }

        if ((format & GpuShaderFormats.MetalLib) != 0)
        {
            return GpuShaderFormats.MetalLib;
        }

        if ((format & GpuShaderFormats.MSL) != 0)
        {
            return GpuShaderFormats.MSL;
        }

        if ((format & GpuShaderFormats.DXIL) != 0)
        {
            return GpuShaderFormats.DXIL;
        }

        if ((format & GpuShaderFormats.DXBC) != 0)
        {
            return GpuShaderFormats.DXBC;
        }

        return null;
    }
}
