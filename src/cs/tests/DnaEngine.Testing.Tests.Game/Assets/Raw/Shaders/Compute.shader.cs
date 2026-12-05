// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changes storage buffers, for Storage.shader.cs to show. StorageTests compares them with the CPU
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../ComputeUniforms.cs
#:include ../../../StorageItem.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

// The unused one is here to test that those after it still have the right slots
#pragma warning disable CS9113
internal sealed class ComputeShader(
    [ComputeUniforms] ComputeUniforms uniforms,
    StorageBuffer<StorageItem> items,
    StorageBuffer<Vector3> colors,
    WritableStorageBuffer<StorageItem> newItems,
    WritableStorageBuffer<Vector3> unused,
    WritableStorageBuffer<Vector3> newColors) : Shader
#pragma warning restore CS9113
{
    public const int ColorCount = 8;

    [ThreadsPerGroup(ComputeUniforms.ThreadsPerGroup)]
    public void ComputeMain([ThreadId] uint id)
    {
        // There are more threads than colors, as groups are whole
        if (id >= ColorCount)
        {
            return;
        }

        var lastColor = ColorCount - 1u;
        newColors[id] = colors[lastColor - id];
        newColors[id] *= uniforms.Tint;
        Brighten(newColors, id);

        if (id < uniforms.ItemCount)
        {
            var lastItem = uniforms.ItemCount - 1;
            newItems[lastItem - id] = GetNewItem(items[id]);
        }
    }

    private static void Brighten(WritableStorageBuffer<Vector3> buffer, uint index)
    {
        for (var i = 0; i < 2; i++)
        {
            buffer[(int)index] += new Vector3(0.05f);
        }
    }

    private StorageItem GetNewItem(StorageItem item)
    {
        var details = item.Details;
        details.Index -= 3;
        details.Signed++;
        details.Offset *= 0.8f;
        details.Tint *= uniforms.Tint;

        var newItem = item;
        newItem.Scale *= 0.5f;
        newItem.Color = new Vector3(item.Color.Z, item.Color.X, item.Color.Y);
        newItem.Details = details;
        newItem.Transform *= uniforms.Transform;
        newItem.Vector = Vector4.Transform(item.Vector, uniforms.Transform);
        return newItem;
    }
}
