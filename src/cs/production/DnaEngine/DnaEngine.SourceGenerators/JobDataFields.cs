// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal static class JobDataFields
{
    private static readonly string[] WriteTypeNames =
    [
        "bottlenoselabs.DnaEngine.JobData`1",
        "bottlenoselabs.DnaEngine.JobList`1",
        "bottlenoselabs.DnaEngine.Components`1"
    ];

    private static readonly string[] ReadTypeNames =
    [
        "bottlenoselabs.DnaEngine.ReadOnlyJobData`1",
        "bottlenoselabs.DnaEngine.ReadOnlyComponents`1",
        "bottlenoselabs.DnaEngine.ReadOnlyRelationships`1",
        "bottlenoselabs.DnaEngine.ReadOnlyHierarchy"
    ];

    public static EquatableArray<JobDataFieldModel> Find(INamedTypeSymbol type, Compilation compilation)
    {
        var writeTypes = WriteTypeNames.Select(compilation.GetTypeByMetadataName).Where(static x => x != null).ToArray();
        var readTypes = ReadTypeNames.Select(compilation.GetTypeByMetadataName).Where(static x => x != null).ToArray();
        var fields = ImmutableArray.CreateBuilder<JobDataFieldModel>();
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || field.Type is not INamedTypeSymbol fieldType)
            {
                continue;
            }

            var definition = fieldType.OriginalDefinition;
            var isWrite = writeTypes.Any(x => SymbolEqualityComparer.Default.Equals(definition, x));
            if (!isWrite && !readTypes.Any(x => SymbolEqualityComparer.Default.Equals(definition, x)))
            {
                continue;
            }

            var name = field.AssociatedSymbol is IPropertySymbol property ? property.Name : field.Name;
            fields.Add(new JobDataFieldModel(TypeDeclarations.EscapeIdentifier(name), isWrite));
        }

        return new EquatableArray<JobDataFieldModel>(fields.ToImmutable());
    }
}
