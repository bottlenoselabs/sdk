// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal record struct StorageItem(
    float Scale,
    Vector3 Color,
    StorageItemDetails Details,
    Matrix4x4 Transform,
    Vector4 Vector);

internal record struct StorageItemDetails(
    Vector2 Offset,
    uint Index,
    int Signed,
    Vector3 Tint);
