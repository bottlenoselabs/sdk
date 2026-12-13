// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public interface IComponentInspector
{
    bool Edit(
        ReadOnlySpan<char> name,
        ref bool value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref int value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref long value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref float value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref double value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Vector2 value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Vector3 value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Vector4 value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Quaternion value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Matrix3x2 value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Matrix4x4 value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref TimeSpan value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Entity value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref StringName value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Rgba32F value,
        bool isReadOnly);

    bool Edit(
        ReadOnlySpan<char> name,
        ref Rgba8U value,
        bool isReadOnly);

    bool EditEnum(
        ReadOnlySpan<char> name,
        ref long value,
        ReadOnlySpan<string> names,
        ReadOnlySpan<long> values,
        bool isReadOnly);

    void ShowUnknown(ReadOnlySpan<char> name, ReadOnlySpan<char> typeName);
}
