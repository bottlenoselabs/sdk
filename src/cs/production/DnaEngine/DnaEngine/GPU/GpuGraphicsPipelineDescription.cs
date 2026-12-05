// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A copy of how a <see cref="GpuGraphicsPipeline" /> was created, including the arrays it points to, so the pipeline can be
///     created again with new shaders when they're hot reloaded. The options it was created from may have been reused or disposed
///     since.
/// </summary>
internal sealed unsafe class GpuGraphicsPipelineDescription : IDisposable
{
    private SDL_GPUGraphicsPipelineCreateInfo _info;

    public GpuGraphicsPipelineDescription(in SDL_GPUGraphicsPipelineCreateInfo info)
    {
        _info = info;
        ref var vertexInput = ref _info.vertex_input_state;
        vertexInput.vertex_buffer_descriptions = Copy(info.vertex_input_state.vertex_buffer_descriptions, vertexInput.num_vertex_buffers);
        vertexInput.vertex_attributes = Copy(info.vertex_input_state.vertex_attributes, vertexInput.num_vertex_attributes);
        _info.target_info.color_target_descriptions = Copy(info.target_info.color_target_descriptions, _info.target_info.num_color_targets);
    }

    /// <summary>
    ///     Gets the creation info with <paramref name="vertexShader" /> and <paramref name="fragmentShader" />.
    /// </summary>
    public SDL_GPUGraphicsPipelineCreateInfo WithShaders(SDL_GPUShader* vertexShader, SDL_GPUShader* fragmentShader)
    {
        var info = _info;
        info.vertex_shader = vertexShader;
        info.fragment_shader = fragmentShader;
        return info;
    }

    public void Dispose()
    {
        NativeMemory.Free(_info.vertex_input_state.vertex_buffer_descriptions);
        NativeMemory.Free(_info.vertex_input_state.vertex_attributes);
        NativeMemory.Free(_info.target_info.color_target_descriptions);
        _info = default;
    }

    private static T* Copy<T>(T* source, uint count)
        where T : unmanaged
    {
        if (source == null || count == 0)
        {
            return null;
        }

        var size = (nuint)(count * (uint)sizeof(T));
        var copy = (T*)NativeMemory.Alloc(size);
        NativeMemory.Copy(source, copy, size);
        return copy;
    }
}
