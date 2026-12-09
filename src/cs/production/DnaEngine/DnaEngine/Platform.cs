// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum Platform
{
    Unknown = 0,

    Windows,

    // ReSharper disable once InconsistentNaming
    macOS,

    Linux,

    // ReSharper disable once InconsistentNaming
    iOS,

    Android
}
