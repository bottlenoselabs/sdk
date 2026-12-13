// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

[PublicAPI]
public record struct MemoryOptions
{
    public const long Megabyte = 1024 * 1024;

    private const string SizeOption = "--memory";

    public MemoryOptions()
    {
    }

    public long? Size { get; set; } = GetSize(Environment.GetCommandLineArgs());

    public long MinimumSize { get; set; } = 64 * Megabyte;

    public long EngineBudget { get; set; } = 64 * Megabyte;

    public long EntitiesBudget { get; set; } = 256 * Megabyte;

    public long JobsBudget { get; set; } = 64 * Megabyte;

    public long FramesBudget { get; set; } = 64 * Megabyte;

    public long GpuBudget { get; set; } = 1024 * Megabyte;

    public ImmutableArray<MemoryBudgetOptions> Budgets { get; set; } = [];

    public int EventsPerThread { get; set; } = 4096;

    public bool? IsRecordingEvents { get; set; }

    internal static long? GetSize(ReadOnlySpan<string> arguments)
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
                return megabytes * Megabyte;
            }
        }

        return null;
    }
}
