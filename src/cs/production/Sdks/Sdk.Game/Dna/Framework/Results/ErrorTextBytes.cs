// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[InlineArray(Length)]
internal struct ErrorTextBytes
{
    public const int Length = 500;

    private byte _element;
}
