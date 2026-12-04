// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     The stages of a shader. Their names are in those of the main functions: <c>VertexMain</c>.
/// </summary>
internal enum ShaderStage
{
    Vertex,
    Fragment,
    Compute
}
