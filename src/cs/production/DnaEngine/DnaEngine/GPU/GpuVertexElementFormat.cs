// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The format of a <see cref="GpuVertexElement" />. The values are SDL's <see cref="SDL_GPUVertexElementFormat" />.
/// </summary>
[PublicAPI]
public enum GpuVertexElementFormat
{
    /// <summary>
    ///     No format.
    /// </summary>
    Invalid = 0,

    /// <summary>
    ///     One 32-bit signed integer.
    /// </summary>
    Int = 1,

    /// <summary>
    ///     Two 32-bit signed integers.
    /// </summary>
    Int2 = 2,

    /// <summary>
    ///     Three 32-bit signed integers.
    /// </summary>
    Int3 = 3,

    /// <summary>
    ///     Four 32-bit signed integers.
    /// </summary>
    Int4 = 4,

    /// <summary>
    ///     One 32-bit unsigned integer.
    /// </summary>
    UInt = 5,

    /// <summary>
    ///     Two 32-bit unsigned integers.
    /// </summary>
    UInt2 = 6,

    /// <summary>
    ///     Three 32-bit unsigned integers.
    /// </summary>
    UInt3 = 7,

    /// <summary>
    ///     Four 32-bit unsigned integers.
    /// </summary>
    UInt4 = 8,

    /// <summary>
    ///     One 32-bit float.
    /// </summary>
    Float = 9,

    /// <summary>
    ///     Two 32-bit floats.
    /// </summary>
    Float2 = 10,

    /// <summary>
    ///     Three 32-bit floats.
    /// </summary>
    Float3 = 11,

    /// <summary>
    ///     Four 32-bit floats.
    /// </summary>
    Float4 = 12,

    /// <summary>
    ///     Two 8-bit signed integers.
    /// </summary>
    Byte2 = 13,

    /// <summary>
    ///     Four 8-bit signed integers.
    /// </summary>
    Byte4 = 14,

    /// <summary>
    ///     Two 8-bit unsigned integers.
    /// </summary>
    UByte2 = 15,

    /// <summary>
    ///     Four 8-bit unsigned integers.
    /// </summary>
    UByte4 = 16,

    /// <summary>
    ///     Two 8-bit signed integers, normalized: -1 to 1 in the shader.
    /// </summary>
    Byte2Norm = 17,

    /// <summary>
    ///     Four 8-bit signed integers, normalized: -1 to 1 in the shader.
    /// </summary>
    Byte4Norm = 18,

    /// <summary>
    ///     Two 8-bit unsigned integers, normalized: 0 to 1 in the shader.
    /// </summary>
    UByte2Norm = 19,

    /// <summary>
    ///     Four 8-bit unsigned integers, normalized: 0 to 1 in the shader.
    /// </summary>
    UByte4Norm = 20,

    /// <summary>
    ///     Two 16-bit signed integers.
    /// </summary>
    Short2 = 21,

    /// <summary>
    ///     Four 16-bit signed integers.
    /// </summary>
    Short4 = 22,

    /// <summary>
    ///     Two 16-bit unsigned integers.
    /// </summary>
    UShort2 = 23,

    /// <summary>
    ///     Four 16-bit unsigned integers.
    /// </summary>
    UShort4 = 24,

    /// <summary>
    ///     Two 16-bit signed integers, normalized: -1 to 1 in the shader.
    /// </summary>
    Short2Norm = 25,

    /// <summary>
    ///     Four 16-bit signed integers, normalized: -1 to 1 in the shader.
    /// </summary>
    Short4Norm = 26,

    /// <summary>
    ///     Two 16-bit unsigned integers, normalized: 0 to 1 in the shader.
    /// </summary>
    UShort2Norm = 27,

    /// <summary>
    ///     Four 16-bit unsigned integers, normalized: 0 to 1 in the shader.
    /// </summary>
    UShort4Norm = 28,

    /// <summary>
    ///     Two 16-bit floats.
    /// </summary>
    Half2 = 29,

    /// <summary>
    ///     Four 16-bit floats.
    /// </summary>
    Half4 = 30
}
