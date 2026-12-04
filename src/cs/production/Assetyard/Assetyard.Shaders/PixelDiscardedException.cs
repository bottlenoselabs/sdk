// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     What <see cref="Shader.Discard" /> throws on the CPU, for a test to see that the shader draws nothing.
/// </summary>
public sealed class PixelDiscardedException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PixelDiscardedException" /> class.
    /// </summary>
    public PixelDiscardedException()
        : base("The shader discarded the pixel.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PixelDiscardedException" /> class.
    /// </summary>
    /// <param name="message">What happened.</param>
    public PixelDiscardedException(string message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PixelDiscardedException" /> class.
    /// </summary>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">What caused it.</param>
    public PixelDiscardedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
