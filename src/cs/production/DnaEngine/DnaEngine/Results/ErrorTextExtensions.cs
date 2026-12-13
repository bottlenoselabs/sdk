// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public static class ErrorTextExtensions
{
    extension(Error error)
    {
        public string Message => Utf8Strings.ToString(error);
    }
}
