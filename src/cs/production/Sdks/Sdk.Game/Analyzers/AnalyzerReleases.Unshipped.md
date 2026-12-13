; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md


### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLGAME0001 | bottlenoselabs.Sdk.Game | Warning | ClassAnalyzer: a class that isn't static
BLGAME0002 | bottlenoselabs.Sdk.Game | Warning | ObjectAnalyzer: object or dynamic
BLGAME0003 | bottlenoselabs.Sdk.Game | Warning | StringAnalyzer: a C# string
BLGAME0004 | bottlenoselabs.Sdk.Game | Warning | ArrayAnalyzer: an array
BLGAME0005 | bottlenoselabs.Sdk.Game | Warning | CollectionAnalyzer: a collection on the garbage collector's heap
BLGAME0006 | bottlenoselabs.Sdk.Game | Warning | LinqAnalyzer: LINQ
BLGAME0007 | bottlenoselabs.Sdk.Game | Warning | DelegateAnalyzer: a delegate or a lambda
BLGAME0008 | bottlenoselabs.Sdk.Game | Warning | BoxingAnalyzer: boxing
BLGAME0009 | bottlenoselabs.Sdk.Game | Warning | StateMachineAnalyzer: async, await, an iterator or a task
BLGAME0010 | bottlenoselabs.Sdk.Game | Warning | ThrowAnalyzer: throw
BLGAME0011 | bottlenoselabs.Sdk.Game | Warning | NewAnalyzer: new of a reference type
BLGAME0012 | bottlenoselabs.Sdk.Game | Warning | LargeCopyAnalyzer: a copy of a struct too large for registers
