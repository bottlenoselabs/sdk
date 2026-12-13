// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Generators.Tests;

internal sealed class TestOptionsProvider(Dictionary<string, string> values) : AnalyzerConfigOptionsProvider
{
    public override AnalyzerConfigOptions GlobalOptions { get; } = new TestOptions(values);

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
    {
        return new TestOptions([]);
    }

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
    {
        return new TestOptions([]);
    }
}
