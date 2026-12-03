// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     Where a model's nodes are at a moment: the part of <see cref="GpuModelPose" /> that doesn't need a GPU.
/// </summary>
internal sealed class GltfPose
{
    private readonly GltfModel _model;
    private readonly GltfTransform[] _transforms;
    private readonly GltfTransform[] _animated;
    private readonly Matrix4x4[] _matrices;

    public GltfPose(GltfModel model)
    {
        _model = model;
        _transforms = new GltfTransform[model.Nodes.Length];
        _animated = new GltfTransform[model.Nodes.Length];
        _matrices = new Matrix4x4[model.Nodes.Length];
        Reset();
    }

    /// <summary>
    ///     Gets the matrix of each node in the model, from where each is relative to its parent.
    /// </summary>
    public static void GetMatrices(GltfNode[] nodes, int[] order, ReadOnlySpan<GltfTransform> transforms, Span<Matrix4x4> matrices)
    {
        foreach (var i in order)
        {
            var matrix = nodes[i].Matrix ?? transforms[i].ToMatrix();
            matrices[i] = nodes[i].Parent >= 0 ? matrix * matrices[nodes[i].Parent] : matrix;
        }
    }

    public void Reset()
    {
        SetToRest(_transforms);
    }

    public bool TryBlend(string name, TimeSpan time, float weight, bool isLooping)
    {
        var animation = _model.Animations.FirstOrDefault(animation => animation.Name == name);
        if (animation == null)
        {
            return false;
        }

        var ticks = time.Ticks;
        if (isLooping)
        {
            var duration = animation.Duration.Ticks;
            ticks = duration > 0 ? ((ticks % duration) + duration) % duration : 0;
        }

        // What the animation doesn't move is at rest in it, so that nothing is left over from another animation
        SetToRest(_animated);
        var seconds = (float)TimeSpan.FromTicks(ticks).TotalSeconds;
        foreach (var channel in animation.Channels)
        {
            var value = channel.Sample(seconds);
            ref var transform = ref _animated[channel.Node];
            switch (channel.Property)
            {
                case GltfProperty.Translation:
                    transform.Translation = value.AsVector3();
                    break;
                case GltfProperty.Rotation:
                    transform.Rotation = value.AsQuaternion();
                    break;
                default:
                    transform.Scale = value.AsVector3();
                    break;
            }
        }

        weight = Math.Clamp(weight, 0, 1);
        for (var i = 0; i < _transforms.Length; i++)
        {
            _transforms[i] = weight < 1 ? GltfTransform.Lerp(_transforms[i], _animated[i], weight) : _animated[i];
        }

        return true;
    }

    public void GetJoints(Span<GpuModelJoint> joints)
    {
        GetMatrices(_model.Nodes, _model.NodeOrder, _transforms, _matrices);
        for (var i = 0; i < _model.Joints.Length; i++)
        {
            joints[i] = new GpuModelJoint(_model.Joints[i].InverseBind * _matrices[_model.Joints[i].Node]);
        }
    }

    private void SetToRest(GltfTransform[] transforms)
    {
        for (var i = 0; i < transforms.Length; i++)
        {
            transforms[i] = _model.Nodes[i].Rest;
        }
    }
}
