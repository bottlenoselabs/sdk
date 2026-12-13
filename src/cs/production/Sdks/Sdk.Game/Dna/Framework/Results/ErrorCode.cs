// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[PublicAPI]
public enum ErrorCode
{
    None,
    NativeFunctionFailed,
    NativeLibraryMissing,
    NotSupported,
    FileMissing,
    FileUnreadable,
    FileUnwritable,
    FileDamaged,
    WrongVersion,
    NotParsed,
    OutOfRange,
    Disposed,
    NotFound,
    OutOfMemory
}
