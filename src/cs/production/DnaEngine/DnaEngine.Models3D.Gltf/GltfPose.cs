// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Where a model's nodes are at a moment: the part of <see cref="GpuModelPose" /> that doesn't need a GPU.
/// </summary>
internal sealed class GltfPose
{
    private readonly GltfModel _model;
    private readonly GltfTransform[] _transforms;
    private readonly GltfTransform[] _animated;
    private readonly Matrix4x4[] _matrices;
    private readonly float[][] _weights;
    private readonly float[][] _animatedWeights;

    public GltfPose(GltfModel model)
    {
        _model = model;
        _transforms = new GltfTransform[model.Nodes.Length];
        _animated = new GltfTransform[model.Nodes.Length];
        _matrices = new Matrix4x4[model.Nodes.Length];
        _weights = [.. model.Nodes.Select(node => node.MorphWeights.ToArray())];
        _animatedWeights = [.. model.Nodes.Select(node => node.MorphWeights.ToArray())];
        Reset();
    }

    /// <summary>
    ///     Gets the matrix of each node in the model, from where each is relative to its parent.
    /// </summary>
    public static void GetMatrices(
        GltfNode[] nodes,
        int[] order,
        ReadOnlySpan<GltfTransform> transforms,
        Span<Matrix4x4> matrices)
    {
        foreach (var i in order)
        {
            var matrix = nodes[i].Matrix ?? transforms[i].ToMatrix();
            matrices[i] = nodes[i].Parent >= 0 ? matrix * matrices[nodes[i].Parent] : matrix;
        }
    }

    public void Reset()
    {
        SetToRest(_transforms, _weights);
    }

    public bool TryBlend(
        string name,
        TimeSpan time,
        float weight,
        bool isLooping)
    {
        var animation = FindAnimation(name);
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
        SetToRest(_animated, _animatedWeights);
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
                case GltfProperty.MorphWeight:
                    _animatedWeights[channel.Node][channel.MorphTarget] = value.X;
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
            for (var j = 0; j < _weights[i].Length; j++)
            {
                _weights[i][j] = float.Lerp(_weights[i][j], _animatedWeights[i][j], weight);
            }
        }

        return true;
    }

    // A loop, because a lambda with the name would be garbage in every frame
    private GpuModelAnimation? FindAnimation(string name)
    {
        foreach (var animation in _model.Animations)
        {
            if (animation.Name == name)
            {
                return animation;
            }
        }

        return null;
    }

    /// <summary>
    ///     Sets the weight of the morph targets that have a name, of all nodes.
    /// </summary>
    public bool TrySetMorphTarget(string name, float weight)
    {
        var isFound = false;
        for (var i = 0; i < _weights.Length; i++)
        {
            var names = _model.Nodes[i].MorphNames;
            for (var j = 0; j < names.Length; j++)
            {
                if (names[j] == name)
                {
                    _weights[i][j] = weight;
                    isFound = true;
                }
            }
        }

        return isFound;
    }

    /// <summary>
    ///     Gets how far the morph targets move each vertex that has them: <see cref="GltfModel.MorphOffsetCount" />.
    /// </summary>
    public void GetMorphOffsets(Span<GpuModelMorphOffset> offsets)
    {
        offsets.Clear();
        foreach (var morph in _model.Morphs)
        {
            var part = offsets.Slice(morph.FirstVertex, morph.VertexCount);
            var weights = _weights[morph.Node];
            for (var i = 0; i < morph.Targets.Length; i++)
            {
                // Most are 0 at any moment, such as of a face's many expressions
                if (weights[i] == 0)
                {
                    continue;
                }

                var target = morph.Targets[i];
                for (var j = 0; j < part.Length; j++)
                {
                    part[j].Position += target[j].Position * weights[i];
                    part[j].Normal += target[j].Normal * weights[i];
                }
            }
        }
    }

    public void GetJoints(Span<GpuModelJoint> joints)
    {
        GetMatrices(_model.Nodes, _model.NodeOrder, _transforms, _matrices);
        for (var i = 0; i < _model.Joints.Length; i++)
        {
            joints[i] = new GpuModelJoint(_model.Joints[i].InverseBind * _matrices[_model.Joints[i].Node]);
        }
    }

    private void SetToRest(GltfTransform[] transforms, float[][] weights)
    {
        for (var i = 0; i < transforms.Length; i++)
        {
            transforms[i] = _model.Nodes[i].Rest;
            _model.Nodes[i].MorphWeights.CopyTo(weights[i]);
        }
    }
}
