// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

internal static class MemoryCommandLine
{
    public const string SizeOption = "--memory";

    public static long? GetSize(ReadOnlySpan<string> arguments)
    {
        for (var i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            string? text = null;
            if (argument == SizeOption && i + 1 < arguments.Length)
            {
                text = arguments[i + 1];
            }
            else if (argument.StartsWith(SizeOption + "=", StringComparison.Ordinal))
            {
                text = argument[(SizeOption.Length + 1)..];
            }

            if (text != null && long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var megabytes) && megabytes > 0)
            {
                return megabytes * MemoryOptions.Megabyte;
            }
        }

        return null;
    }
}
