; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BLDNA0001 | bottlenoselabs.DnaEngine | Error | GpuVertexGenerator: a vertex type, and any type it's nested in, must be partial
BLDNA0002 | bottlenoselabs.DnaEngine | Error | GpuVertexGenerator: unsupported vertex field type
BLDNA0003 | bottlenoselabs.DnaEngine | Error | GpuVertexGenerator: vertex data in an auto-property instead of a field
BLDNA0004 | bottlenoselabs.DnaEngine | Error | GpuVertexGenerator: vertex type has no fields
BLDNA0005 | bottlenoselabs.DnaEngine | Error | GpuVertexGenerator: generic vertex type
