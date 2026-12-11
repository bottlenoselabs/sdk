// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly record struct GltfRigNode(
    int Parent,
    GltfTransform Rest,
    Matrix4x4? Matrix,
    int FirstMorphWeight,
    int MorphWeightCount);
