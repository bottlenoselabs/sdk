// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public sealed class GpuModelPose : Disposable
{
    private GltfModel _source;
    private GltfPose _pose;
    private GltfModel? _uploadedSource;
    private GpuDataBuffer? _jointBuffer;
    private GpuDataBuffer? _morphBuffer;
    private GpuTransferBuffer? _transferBuffer;

    internal GpuModelPose(GpuModel model)
    {
        Model = model;
        _source = model.Source;
        _pose = new GltfPose(_source);
    }

    public GpuModel Model { get; }

    public void Reset()
    {
        Update();
        _pose.Reset();
    }

    public bool TrySetAnimation(
        string name,
        TimeSpan time,
        bool isLooping = true)
    {
        return TryBlendAnimation(name, time, 1, isLooping);
    }

    public bool TryBlendAnimation(
        string name,
        TimeSpan time,
        float weight,
        bool isLooping = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        Update();
        return _pose.TryBlend(name, time, weight, isLooping);
    }

    public bool TrySetMorphTarget(string name, float weight)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!float.IsFinite(weight))
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "A weight is a finite number");
        }

        Update();
        return _pose.TrySetMorphTarget(name, weight);
    }

    public bool TryUpload(GpuCommandBuffer commandBuffer)
    {
        ArgumentNullException.ThrowIfNull(commandBuffer);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        Update();

        var jointSize = checked(_source.Joints.Length * Unsafe.SizeOf<GpuModelJoint>());
        var morphSize = checked(_source.MorphOffsetCount * Unsafe.SizeOf<GpuModelMorphOffset>());
        if (_jointBuffer == null || _morphBuffer == null || _transferBuffer == null)
        {
            DisposeBuffers();
            if (!Model.Device.TryCreateDataBuffer<GpuModelJoint>(
                    _source.Joints.Length, out _jointBuffer, Path.GetFileName(Model.AssetPath), GpuDataBufferUsages.GraphicsStorageRead) ||
                !Model.Device.TryCreateDataBuffer<GpuModelMorphOffset>(
                    _source.MorphOffsetCount, out _morphBuffer, Path.GetFileName(Model.AssetPath), GpuDataBufferUsages.GraphicsStorageRead) ||
                !Model.Device.TryCreateUploadTransferBuffer(checked(jointSize + morphSize), out _transferBuffer))
            {
                return false;
            }
        }

        var destination = _transferBuffer.MapAsSpan(true);
        if (destination.IsEmpty)
        {
            return false;
        }

        _pose.GetJoints(MemoryMarshal.Cast<byte, GpuModelJoint>(destination[..jointSize]));
        _pose.GetMorphOffsets(MemoryMarshal.Cast<byte, GpuModelMorphOffset>(destination.Slice(jointSize, morphSize)));
        _transferBuffer.Unmap();
        using (var copyPass = commandBuffer.BeginCopyPass())
        {
            copyPass.UploadToDataBuffer(_transferBuffer, 0, _jointBuffer, 0, jointSize, true);
            copyPass.UploadToDataBuffer(_transferBuffer, jointSize, _morphBuffer, 0, morphSize, true);
            copyPass.End();
        }

        _uploadedSource = _source;
        return true;
    }

    internal GpuDataBuffer GetJointBuffer()
    {
        return GetUploaded(_jointBuffer);
    }

    internal GpuDataBuffer GetMorphBuffer()
    {
        return GetUploaded(_morphBuffer);
    }

    private GpuDataBuffer GetUploaded(GpuDataBuffer? buffer)
    {
        return buffer != null && _uploadedSource == Model.Source
            ? buffer
            : throw new InvalidOperationException("The pose isn't on the GPU: call TryUpload each frame, before the render pass.");
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            DisposeBuffers();
        }
    }

    private void Update()
    {
        if (_source == Model.Source)
        {
            return;
        }

        _source = Model.Source;
        _pose = new GltfPose(_source);
        DisposeBuffers();
    }

    private void DisposeBuffers()
    {
        _jointBuffer?.Dispose();
        _morphBuffer?.Dispose();
        _transferBuffer?.Dispose();
        _jointBuffer = null;
        _morphBuffer = null;
        _transferBuffer = null;
    }
}
