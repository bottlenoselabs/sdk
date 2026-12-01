; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLSDL0001 | bottlenoselabs.SDL | Error | GpuVertexGenerator: a vertex type, and any type it's nested in, must be partial
BLSDL0002 | bottlenoselabs.SDL | Error | GpuVertexGenerator: unsupported vertex field type
BLSDL0003 | bottlenoselabs.SDL | Error | GpuVertexGenerator: vertex data in an auto-property instead of a field
BLSDL0004 | bottlenoselabs.SDL | Error | GpuVertexGenerator: vertex type has no fields
BLSDL0005 | bottlenoselabs.SDL | Error | GpuVertexGenerator: generic vertex type
