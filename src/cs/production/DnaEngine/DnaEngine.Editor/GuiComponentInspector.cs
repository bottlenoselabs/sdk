// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class GuiComponentInspector(World world) : IComponentInspector
{
    private const float DegreesPerRadian = 180 / MathF.PI;
    private const float AngleSpeed = 0.5f;

    private readonly Dictionary<uint, KeptAngles<Matrix4x4>> _matrixAngles = [];
    private readonly Dictionary<uint, KeptAngles<Quaternion>> _rotationAngles = [];

    public bool IsReadOnly { get; set; }

    public Entity ClickedEntity { get; set; }

    public void ForgetAngles()
    {
        _matrixAngles.Clear();
        _rotationAngles.Clear();
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref bool value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Checkbox(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref int value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref long value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref float value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref double value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Vector2 value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Vector3 value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Vector4 value,
        bool isReadOnly)
    {
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref value);
        Gui.EndDisabled();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Quaternion value,
        bool isReadOnly)
    {
        var id = Gui.GetId(name);
        var degrees = _rotationAngles.TryGetValue(id, out var kept) && kept.Written == value
            ? kept.Degrees
            : ToDegrees(TransformParts.ToAngles(value));
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref degrees, AngleSpeed);
        Gui.EndDisabled();
        if (isChanged)
        {
            value = TransformParts.FromAngles(degrees / DegreesPerRadian);
            _rotationAngles[id] = new KeptAngles<Quaternion>(value, degrees);
        }

        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Matrix4x4 value,
        bool isReadOnly)
    {
        Gui.TextDisabled(name);
        Gui.PushId(name);
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Matrix4x4.Decompose(value, out var scale, out var rotation, out var position)
            ? EditParts(ref value, position, rotation, scale)
            : EditRows(ref value);
        Gui.EndDisabled();
        Gui.PopId();
        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Matrix3x2 value,
        bool isReadOnly)
    {
        TransformParts.Decompose(value, out var position, out var angle, out var scale);
        var degrees = (angle * DegreesPerRadian) + 0f;
        Gui.TextDisabled(name);
        Gui.PushId(name);
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag("Position", ref position);
        isChanged |= Gui.Drag("Angle", ref degrees, AngleSpeed);
        isChanged |= Gui.Drag("Scale", ref scale);
        Gui.EndDisabled();
        Gui.PopId();
        if (isChanged)
        {
            value = TransformParts.Compose(position, degrees / DegreesPerRadian, scale);
        }

        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref TimeSpan value,
        bool isReadOnly)
    {
        var seconds = value.TotalSeconds;
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.Drag(name, ref seconds);
        Gui.EndDisabled();
        if (isChanged)
        {
            value = TimeSpan.FromSeconds(seconds);
        }

        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Entity value,
        bool isReadOnly)
    {
        ShowLink(name, value);
        return false;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref StringName value,
        bool isReadOnly)
    {
        Span<byte> text = stackalloc byte[StringName.MaximumLength + 1];
        text.Clear();
        value.AsUtf8().CopyTo(text);
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.InputText(name, text);
        Gui.EndDisabled();
        if (isChanged)
        {
            var length = text.IndexOf((byte)0);
            value = new StringName(text[..(length < 0 ? text.Length : length)]);
        }

        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Rgba32F value,
        bool isReadOnly)
    {
        var color = new Vector4(value.R, value.G, value.B, value.A);
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.ColorEdit(name, ref color);
        Gui.EndDisabled();
        if (isChanged)
        {
            value = new Rgba32F(color);
        }

        return isChanged;
    }

    public bool Edit(
        ReadOnlySpan<char> name,
        ref Rgba8U value,
        bool isReadOnly)
    {
        var color = new Vector4(value.R, value.G, value.B, value.A) / byte.MaxValue;
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        var isChanged = Gui.ColorEdit(name, ref color);
        Gui.EndDisabled();
        if (isChanged)
        {
            var bytes = Vector4.Round(Vector4.Clamp(color, Vector4.Zero, Vector4.One) * byte.MaxValue);
            value = new Rgba8U((byte)bytes.X, (byte)bytes.Y, (byte)bytes.Z, (byte)bytes.W);
        }

        return isChanged;
    }

    public bool EditEnum(
        ReadOnlySpan<char> name,
        ref long value,
        ReadOnlySpan<string> names,
        ReadOnlySpan<long> values,
        bool isReadOnly)
    {
        var index = values.IndexOf(value);
        Gui.BeginDisabled(IsReadOnly || isReadOnly);
        bool isChanged;
        if (index < 0)
        {
            isChanged = Gui.Drag(name, ref value);
        }
        else
        {
            isChanged = Gui.Combo(name, ref index, names);
            value = values[index];
        }

        Gui.EndDisabled();
        return isChanged;
    }

    public void ShowUnknown(ReadOnlySpan<char> name, ReadOnlySpan<char> typeName)
    {
        Gui.TextDisabled($"{name}: {typeName}");
    }

    public void ShowLink(ReadOnlySpan<char> name, Entity entity)
    {
        Span<char> label = stackalloc char[EntityList.LabelSize];
        var isAlive = world.IsAlive(entity);
        var labelLength = !entity.IsValid ? CopyTo(label, "None")
            : isAlive ? EntityList.FormatLabel(world, entity, label)
            : CopyTo(label, "Destroyed");
        Gui.PushId(name);
        Gui.BeginDisabled(!isAlive);
        if (Gui.SmallButton(label[..labelLength]))
        {
            ClickedEntity = entity;
        }

        Gui.EndDisabled();
        Gui.SameLine();
        Gui.Text(name);
        Gui.PopId();
    }

    private static Vector3 ToDegrees(Vector3 radians)
    {
        return (radians * DegreesPerRadian) + Vector3.Zero;
    }

    private static int CopyTo(Span<char> destination, ReadOnlySpan<char> text)
    {
        text.CopyTo(destination);
        return text.Length;
    }

    private bool EditParts(
        ref Matrix4x4 value,
        Vector3 position,
        Quaternion rotation,
        Vector3 scale)
    {
        var id = Gui.GetId("Rotation");
        var degrees = _matrixAngles.TryGetValue(id, out var kept) && kept.Written == value
            ? kept.Degrees
            : ToDegrees(TransformParts.ToAngles(rotation));
        var isChanged = Gui.Drag("Position", ref position);
        var isRotated = Gui.Drag("Rotation", ref degrees, AngleSpeed);
        isChanged |= Gui.Drag("Scale", ref scale);
        if (!isChanged && !isRotated)
        {
            return false;
        }

        if (isRotated)
        {
            rotation = TransformParts.FromAngles(degrees / DegreesPerRadian);
        }

        value = TransformParts.Compose(position, rotation, scale);
        _matrixAngles[id] = new KeptAngles<Matrix4x4>(value, degrees);
        return true;
    }

    private static bool EditRows(ref Matrix4x4 value)
    {
        var row1 = new Vector4(value.M11, value.M12, value.M13, value.M14);
        var row2 = new Vector4(value.M21, value.M22, value.M23, value.M24);
        var row3 = new Vector4(value.M31, value.M32, value.M33, value.M34);
        var row4 = new Vector4(value.M41, value.M42, value.M43, value.M44);
        var isChanged = Gui.Drag("Row 1", ref row1);
        isChanged |= Gui.Drag("Row 2", ref row2);
        isChanged |= Gui.Drag("Row 3", ref row3);
        isChanged |= Gui.Drag("Row 4", ref row4);
        if (isChanged)
        {
            value = new Matrix4x4(
                row1.X, row1.Y, row1.Z, row1.W,
                row2.X, row2.Y, row2.Z, row2.W,
                row3.X, row3.Y, row3.Z, row3.W,
                row4.X, row4.Y, row4.Z, row4.W);
        }

        return isChanged;
    }

    private readonly record struct KeptAngles<T>(T Written, Vector3 Degrees);
}
