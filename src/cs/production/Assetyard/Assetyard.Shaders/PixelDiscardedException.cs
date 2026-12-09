// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class PixelDiscardedException : Exception
{
    public PixelDiscardedException()
        : base("The shader discarded the pixel.")
    {
    }

    public PixelDiscardedException(string message)
        : base(message)
    {
    }

    public PixelDiscardedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
