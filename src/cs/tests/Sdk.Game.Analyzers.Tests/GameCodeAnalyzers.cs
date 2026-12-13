// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0001;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0002;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0003;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0004;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0005;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0006;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0007;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0008;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0009;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0010;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0011;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0012;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Analyzers.Tests;

internal static class GameCodeAnalyzers
{
    public static ImmutableArray<DiagnosticAnalyzer> All =>
    [
        new ClassAnalyzer(),
        new ObjectAnalyzer(),
        new StringAnalyzer(),
        new ArrayAnalyzer(),
        new CollectionAnalyzer(),
        new LinqAnalyzer(),
        new DelegateAnalyzer(),
        new BoxingAnalyzer(),
        new StateMachineAnalyzer(),
        new ThrowAnalyzer(),
        new NewAnalyzer(),
        new LargeCopyAnalyzer()
    ];
}
