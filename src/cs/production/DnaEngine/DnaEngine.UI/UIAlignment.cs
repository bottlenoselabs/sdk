// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     Where what's in a column, a box or a button is across it, or what's in a row is up and down it, when it's smaller.
/// </summary>
[PublicAPI]
public enum UIAlignment
{
    /// <summary>
    ///     At the left of a column, or the top of a row.
    /// </summary>
    Start,

    /// <summary>
    ///     In the middle.
    /// </summary>
    Center,

    /// <summary>
    ///     At the right of a column, or the bottom of a row.
    /// </summary>
    End
}
