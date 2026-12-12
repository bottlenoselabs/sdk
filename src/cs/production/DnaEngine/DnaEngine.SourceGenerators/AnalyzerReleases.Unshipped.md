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
BLDNA0006 | bottlenoselabs.DnaEngine | Error | CommandGenerator: a type with commands, and any type it's nested in, must be partial
BLDNA0007 | bottlenoselabs.DnaEngine | Error | CommandGenerator: commands in a type that isn't a class, or in a static class
BLDNA0008 | bottlenoselabs.DnaEngine | Error | CommandGenerator: a member that can't be a command, such as a generic method
BLDNA0009 | bottlenoselabs.DnaEngine | Error | CommandGenerator: unsupported command parameter type
BLDNA0010 | bottlenoselabs.DnaEngine | Error | CommandGenerator: a property that can be set, of a type that can't be read from text
BLDNA0011 | bottlenoselabs.DnaEngine | Error | CommandGenerator: invalid command name, such as one with a space, or help
BLDNA0012 | bottlenoselabs.DnaEngine | Error | CommandGenerator: two commands with the same name in one type
BLDNA0013 | bottlenoselabs.DnaEngine | Error | CommandGenerator: a member with both [DeveloperCommand] and [GameCommand]
BLDNA0014 | bottlenoselabs.DnaEngine | Error | JobGenerator: a job type, and any type it's nested in, must be partial
BLDNA0015 | bottlenoselabs.DnaEngine | Warning | ResultAnalyzer: a returned Result, Result<T> or CommandResult that isn't read
BLDNA0016 | bottlenoselabs.DnaEngine | Error | SystemGenerator: a system type, and any type it's nested in, must be partial
BLDNA0017 | bottlenoselabs.DnaEngine | Error | SystemGenerator: a system without one Execute method that returns nothing
BLDNA0018 | bottlenoselabs.DnaEngine | Error | SystemGenerator: unsupported parameter of a system's Execute
BLDNA0019 | bottlenoselabs.DnaEngine | Error | TextsGenerator: a texts file, or Texts/settings.json, that isn't JSON of texts
BLDNA0020 | bottlenoselabs.DnaEngine | Error | TextsGenerator: texts in more than one language, and no first language in Texts/settings.json
BLDNA0021 | bottlenoselabs.DnaEngine | Error | TextsGenerator: a text in the first language that can't be read, such as one with a '{' too many
BLDNA0022 | bottlenoselabs.DnaEngine | Error | TextsGenerator: a name of a text that can't be a name in code
BLDNA0023 | bottlenoselabs.DnaEngine | Error | TextsGenerator: two texts that need the same name in code, such as start_game and start-game
BLDNA0024 | bottlenoselabs.DnaEngine | Error | SystemGenerator: [Changed<T>] with a singleton, a relationship or a [DontFragment] component
BLDNA0025 | bottlenoselabs.DnaEngine | Warning | ReadOnlyReferenceAnalyzer: a method that can change a struct is called on a read-only reference, so it changes a copy
