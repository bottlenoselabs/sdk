; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLSHADER0001 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: the file doesn't have one shader
BLSHADER0002 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: the shader has no main function
BLSHADER0003 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: the shader has a main function twice
BLSHADER0004 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a main function has the wrong parameters
BLSHADER0005 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a main function returns the wrong type
BLSHADER0006 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a field can't go from one stage to the next
BLSHADER0007 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a compute shader has other stages
BLSHADER0008 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: ComputeMain doesn't say how many threads are in a group
BLSHADER0011 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a parameter doesn't say whose uniforms it has
BLSHADER0012 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a type can't be in uniforms
BLSHADER0013 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a uniform goes across 16 bytes
BLSHADER0014 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a stage uses the uniforms of another one
BLSHADER0021 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a shader can't use this type
BLSHADER0022 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a shader can't use this C#
BLSHADER0023 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a function calls itself
BLSHADER0024 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a shader uses a field that can change
BLSHADER0025 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a shader can't use this struct
BLSHADER0026 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a method of a struct changes it
BLSHADER0027 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a stage uses a function that only the fragment stage has
BLSHADER0031 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a stage uses a texture or storage buffer that it can't have
BLSHADER0032 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a texture or storage buffer is used as a value
BLSHADER0033 | bottlenoselabs.Assetyard.Shaders | Error | ShaderAnalyzer: a type can't be in a storage buffer
BLSHADER0101 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: too many calculations in one statement
BLSHADER0102 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: a calculation in a result of ? :
BLSHADER0103 | bottlenoselabs.Assetyard.Shaders | Warning | ShaderAnalyzer: a main function that isn't public
