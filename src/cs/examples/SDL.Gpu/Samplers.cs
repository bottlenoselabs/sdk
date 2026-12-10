// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

internal sealed class Samplers
{
    private static readonly string[] Names =
    [
        "nearest, clamped",
        "nearest, repeated",
        "linear, clamped",
        "linear, repeated",
        "anisotropic, clamped",
        "anisotropic, repeated"
    ];

    private readonly GpuSampler?[] _samplers = new GpuSampler?[Names.Length];
    private int _index;

    public GpuSampler Current => _samplers[_index]!;

    public string Status => $"{Names[_index]} (Left and Right)";

    public bool TryCreate(GpuDevice device)
    {
        for (var i = 0; i < _samplers.Length; i++)
        {
            var isLinear = i >= 2;
            var isAnisotropic = i >= 4;
            var filter = isLinear ? GpuSamplerFilterMode.Linear : GpuSamplerFilterMode.Nearest;

            var isRepeated = i % 2 == 1;
            var addressMode = isRepeated ? GpuSamplerAddressMode.Repeat : GpuSamplerAddressMode.ClampToEdge;

            using var samplerOptions = new GpuSamplerOptions
            {
                MinificationFilterMode = filter,
                MagnificationFilterMode = filter,
                MipMapMode = isLinear ? GpuSamplerMipmapMode.Linear : GpuSamplerMipmapMode.Nearest,
                AddressModeU = addressMode,
                AddressModeV = addressMode,
                AddressModeW = addressMode,
                IsEnabledAnisotropy = isAnisotropic,
                MaximumAnisotropy = isAnisotropic ? 4 : 1
            };
            if (!device.CreateSampler(samplerOptions).TryGetValue(out _samplers[i]))
            {
                return false;
            }
        }

        return true;
    }

    public void OnKeyDown(KeyboardKey key)
    {
        if (key == KeyboardKey.Left)
        {
            _index = (_index + Names.Length - 1) % Names.Length;
        }
        else if (key == KeyboardKey.Right)
        {
            _index = (_index + 1) % Names.Length;
        }
    }

    public void Dispose()
    {
        foreach (var sampler in _samplers)
        {
            sampler?.Dispose();
        }
    }
}
