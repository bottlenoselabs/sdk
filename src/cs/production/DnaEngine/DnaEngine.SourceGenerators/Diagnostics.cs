// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal static class Diagnostics
{
    private const string Category = "bottlenoselabs.DnaEngine";

    public static readonly DiagnosticDescriptor VertexTypeNotPartial = new(
        "BLDNA0001",
        "Vertex type must be partial",
        "'{0}' must be partial: [GpuVertex] adds its vertex layout to it at compile time",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedFieldType = new(
        "BLDNA0002",
        "Unsupported vertex field type",
        "Vertex field '{0}' has type '{1}', which has no vertex format: use float, int, uint, Vector2, Vector3, Vector4, Rgba8U or Rgba32F",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AutoProperty = new(
        "BLDNA0003",
        "Vertex data in an auto-property",
        "Vertex type '{0}' keeps '{1}' in an auto-property: use a field instead",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoFields = new(
        "BLDNA0004",
        "Vertex type has no fields",
        "Vertex type '{0}' has no instance fields: add one per vertex element, such as a position",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor GenericVertexType = new(
        "BLDNA0005",
        "Generic vertex type",
        "Vertex type '{0}' is generic, which [GpuVertex] doesn't support",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CommandTypeNotPartial = new(
        "BLDNA0006",
        "Type with commands must be partial",
        "'{0}' must be partial: [DeveloperCommand] and [GameCommand] add its commands to it at compile time",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CommandTypeNotClass = new(
        "BLDNA0007",
        "Commands in a type that isn't a class",
        "'{0}' can't have commands: only a class that isn't static can, as an object with commands is added to Commands",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedCommandMember = new(
        "BLDNA0008",
        "Member can't be a command",
        "'{0}' can't be a command: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedCommandParameterType = new(
        "BLDNA0009",
        "Unsupported command parameter type",
        "Parameter '{0}' has type '{1}', which a command can't read: use string, bool, an enum, or a type that can parse itself (ISpanParsable), such as a number",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedCommandPropertyType = new(
        "BLDNA0010",
        "Command property can be set, but not read from text",
        "Property '{0}' can be set, but a command can't read a '{1}': give it no setter, so it can only be read, or set it with a method instead",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidCommandName = new(
        "BLDNA0011",
        "Invalid command name",
        "'{0}' can't be the name of a command: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateCommandName = new(
        "BLDNA0012",
        "Duplicate command name",
        "'{1}' has more than one command named '{0}': give one another name with Name",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor BothCommandAttributes = new(
        "BLDNA0013",
        "Both developer and game command",
        "'{0}' has both [DeveloperCommand] and [GameCommand]: choose one",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor JobTypeNotPartial = new(
        "BLDNA0014",
        "Job type must be partial",
        "'{0}' must be partial: DNA Engine adds the JobData that the job reads and writes to it at compile time, or give it a ListJobData of its own",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ResultIgnored = new(
        "BLDNA0015",
        "Result ignored",
        "'{0}' returns a result that isn't read: check IsError, or write _ = to ignore it",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SystemTypeNotPartial = new(
        "BLDNA0016",
        "System type must be partial",
        "'{0}' must be partial: DNA Engine adds the system's query, and the loop that calls its Execute, to it at compile time",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SystemExecuteMissing = new(
        "BLDNA0017",
        "System needs one Execute method",
        "'{0}' needs one Execute method that returns nothing, with the components that the system reads and writes as its parameters",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedSystemParameter = new(
        "BLDNA0018",
        "Unsupported system parameter",
        "'{0}' can't be a parameter of a system's Execute: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor TextsFileUnreadable = new(
        "BLDNA0019",
        "Texts file can't be read",
        "{0}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor TextsFirstLanguageUnknown = new(
        "BLDNA0020",
        "First language of the texts unknown",
        "{0}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidText = new(
        "BLDNA0021",
        "Text can't be read",
        "The text '{0}' can't be read: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidTextName = new(
        "BLDNA0022",
        "Invalid name of a text",
        "'{0}' can't be the name of a text: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateTextName = new(
        "BLDNA0023",
        "Two texts with one name in code",
        "The texts '{0}' and '{1}' both need Texts.{2} in code: give one of them another name",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedChangedComponent = new(
        "BLDNA0024",
        "Changes of this component aren't followed",
        "[Changed<{0}>] can't be on a system: the world follows the changes of the components that entities have in tables, and '{0}' is a singleton, a relationship, or has [DontFragment]",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ChangesACopy = new(
        "BLDNA0025",
        "A method that can change a struct is called on a read-only reference",
        "'{0}' can change the '{1}' that it's called on, which is read-only here, so it changes a copy: take the '{1}' by ref, such as with World.GetRef or a ref parameter, or make '{0}' readonly if it changes nothing",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly ImmutableArray<DiagnosticDescriptor> All =
    [
        VertexTypeNotPartial,
        UnsupportedFieldType,
        AutoProperty,
        NoFields,
        GenericVertexType,
        CommandTypeNotPartial,
        CommandTypeNotClass,
        UnsupportedCommandMember,
        UnsupportedCommandParameterType,
        UnsupportedCommandPropertyType,
        InvalidCommandName,
        DuplicateCommandName,
        BothCommandAttributes,
        JobTypeNotPartial,
        ResultIgnored,
        SystemTypeNotPartial,
        SystemExecuteMissing,
        UnsupportedSystemParameter,
        TextsFileUnreadable,
        TextsFirstLanguageUnknown,
        InvalidText,
        InvalidTextName,
        DuplicateTextName,
        UnsupportedChangedComponent,
        ChangesACopy
    ];
}
