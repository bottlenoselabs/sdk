; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md


### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLGAME0001 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: a class that isn't static
BLGAME0002 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: object or dynamic
BLGAME0003 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: a C# string
BLGAME0004 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: an array
BLGAME0005 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: a collection on the garbage collector's heap
BLGAME0006 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: LINQ
BLGAME0007 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: a delegate or a lambda
BLGAME0008 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: boxing
BLGAME0009 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: async, await, an iterator or a task
BLGAME0010 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: throw
BLGAME0011 | bottlenoselabs.Sdk.Game | Warning | GameCodeAnalyzer: new of a reference type
BLGAME0012 | bottlenoselabs.Sdk.Game | Warning | LargeCopyAnalyzer: a copy of a struct too large for registers
