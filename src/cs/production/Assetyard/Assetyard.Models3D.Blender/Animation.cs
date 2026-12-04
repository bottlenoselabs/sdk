// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     A named animation of a model's objects, bones and shape keys, such as Walk or Open, made of keyframes. What it doesn't have keyframes for
///     stays as it is.
/// </summary>
public sealed class Animation
{
    private readonly Model _model;
    private readonly Dictionary<(ModelObject Object, Bone? Bone, ShapeKey? ShapeKey, string Property), SortedDictionary<float, Vector4>> _tracks = [];

    internal Animation(Model model, string name)
    {
        _model = model;
        Name = name;
    }

    /// <summary>
    ///     Gets the animation's name, unique in its model.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets or sets how the animation moves between its keyframes.
    /// </summary>
    public Interpolation Interpolation { get; set; }

    /// <summary>
    ///     Sets an object's position, relative to its parent, at a time in seconds.
    /// </summary>
    public void SetPosition(
        ModelObject target,
        float time,
        Vector3 position)
    {
        Set(target, null, "location", time, new Vector4(position, 0));
    }

    /// <summary>
    ///     Sets how far a bone is from where it's at rest, at a time in seconds, along the bone's own axes: Y goes from its head to its
    ///     tail.
    /// </summary>
    public void SetPosition(
        Bone target,
        float time,
        Vector3 offset)
    {
        ArgumentNullException.ThrowIfNull(target);
        Set(target.Skeleton, target, "location", time, new Vector4(offset, 0));
    }

    /// <summary>
    ///     Sets an object's rotation, relative to its parent, at a time in seconds.
    /// </summary>
    public void SetRotation(
        ModelObject target,
        float time,
        Quaternion rotation)
    {
        Set(target, null, "rotation_quaternion", time, rotation.AsVector4());
    }

    /// <summary>
    ///     Sets how far a bone is turned from how it's at rest, at a time in seconds, around the bone's own axes: Y goes from its head to
    ///     its tail.
    /// </summary>
    public void SetRotation(
        Bone target,
        float time,
        Quaternion rotation)
    {
        ArgumentNullException.ThrowIfNull(target);
        Set(target.Skeleton, target, "rotation_quaternion", time, rotation.AsVector4());
    }

    /// <summary>
    ///     Sets an object's scale, relative to its parent, at a time in seconds.
    /// </summary>
    public void SetScale(
        ModelObject target,
        float time,
        Vector3 scale)
    {
        Set(target, null, "scale", time, new Vector4(scale, 0));
    }

    /// <summary>
    ///     Sets a bone's scale, at a time in seconds, along the bone's own axes: Y goes from its head to its tail.
    /// </summary>
    public void SetScale(
        Bone target,
        float time,
        Vector3 scale)
    {
        ArgumentNullException.ThrowIfNull(target);
        Set(target.Skeleton, target, "scale", time, new Vector4(scale, 0));
    }

    /// <summary>
    ///     Sets how much of a shape key its object has, from 0 to 1, at a time in seconds.
    /// </summary>
    public void SetShapeKey(
        ShapeKey target,
        float time,
        float value)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (value is not (>= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A shape key's value is from 0 to 1");
        }

        Set(target.Owner, null, "value", time, new Vector4(value, 0, 0, 0), target);
    }

    internal void Write(Utf8JsonWriter json)
    {
        if (_tracks.Count == 0)
        {
            throw new InvalidOperationException($"The animation {Name} has no keyframes");
        }

        json.WriteStartObject();
        json.WriteString("name", Name);
        json.WriteString("interpolation", Interpolation switch
        {
            Interpolation.Linear => "LINEAR",
            Interpolation.Smooth => "BEZIER",
            Interpolation.Step => "CONSTANT",
            _ => throw new InvalidOperationException($"{Name}: no such interpolation: {Interpolation}")
        });
        json.WriteStartArray("tracks");
        foreach (var ((target, bone, shapeKey, property), keyframes) in _tracks)
        {
            json.WriteStartObject();
            json.WriteString("object", target.Name);
            json.WriteString("bone", bone?.Name);
            json.WriteString("shape_key", shapeKey?.Name);
            json.WriteString("property", property);
            json.WriteStartArray("keyframes");
            var previous = Vector4.Zero;
            foreach (var (time, keyframe) in keyframes)
            {
                var value = keyframe;
                json.WriteStartObject();
                json.WriteNumber("time", time);
                json.WritePropertyName("value");
                if (property == "rotation_quaternion")
                {
                    // A quaternion and its negative are the same rotation, but only one of them is the short way from the previous one
                    value = Vector4.Dot(previous, value) < 0 ? -value : value;
                    json.WriteRotation(value.AsQuaternion());
                }
                else if (shapeKey != null)
                {
                    json.WriteNumberValue(value.X);
                }
                else
                {
                    json.WriteVector(value.AsVector3());
                }

                json.WriteEndObject();
                previous = value;
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private void Set(
        ModelObject target,
        Bone? bone,
        string property,
        float time,
        Vector4 value,
        ShapeKey? shapeKey = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Model != _model)
        {
            throw new ArgumentException($"{target.Name} is in another model", nameof(target));
        }

        if (!float.IsFinite(time) || time < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(time), time, "A time is 0 seconds or more");
        }

        var key = (target, bone, shapeKey, property);
        if (!_tracks.TryGetValue(key, out var keyframes))
        {
            keyframes = [];
            _tracks.Add(key, keyframes);
        }

        keyframes[time] = value;
    }
}
