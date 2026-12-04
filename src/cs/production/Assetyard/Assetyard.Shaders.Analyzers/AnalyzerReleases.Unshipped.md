; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLSHADER0001 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: the shader can't be translated to HLSL
BLSHADER0101 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: too many calculations in one statement
BLSHADER0102 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: a calculation in a result of ? :
BLSHADER0103 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: a main function that isn't public
