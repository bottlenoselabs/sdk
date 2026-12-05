// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     Implements <c>IGpuVertex</c> for each <c>partial</c> struct with <c>[GpuVertex]</c>: one vertex element per instance field,
///     in declaration order, with its location (the field's index), its format (from the field's type) and its offset. Offsets
///     are measured from the struct itself, once, when it's first used, so any layout works.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class GpuVertexGenerator : IIncrementalGenerator
{
    private const string AttributeMetadataName = "bottlenoselabs.DnaEngine.GpuVertexAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var vertexTypes = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeMetadataName,
            static (node, _) => node is StructDeclarationSyntax or RecordDeclarationSyntax,
            static (attributeContext, cancellationToken) => CreateModel(attributeContext, cancellationToken));

        context.RegisterSourceOutput(vertexTypes, static (sourceContext, model) => Emit(sourceContext, model));
    }

    private static GpuVertexModel CreateModel(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var typeSyntax = (TypeDeclarationSyntax)context.TargetNode;
        var typeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();

        if (!typeSyntax.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.VertexTypeNotPartial, typeSyntax.Identifier.GetLocation(), typeName));
        }

        if (type.TypeParameters.Length > 0)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.GenericVertexType, typeSyntax.Identifier.GetLocation(), typeName));
        }

        var containingTypeDeclarations = ImmutableArray.CreateBuilder<string>();
        for (var containingType = type.ContainingType; containingType != null; containingType = containingType.ContainingType)
        {
            var isPartial = containingType.DeclaringSyntaxReferences
                .Select(x => x.GetSyntax(cancellationToken))
                .OfType<TypeDeclarationSyntax>()
                .All(x => x.Modifiers.Any(SyntaxKind.PartialKeyword));
            if (!isPartial)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.VertexTypeNotPartial,
                    containingType.Locations.FirstOrDefault(),
                    containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            }

            containingTypeDeclarations.Insert(0, $"partial {TypeKeyword(containingType)} {containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}");
        }

        var fields = ImmutableArray.CreateBuilder<GpuVertexFieldModel>();
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst)
            {
                continue;
            }

            if (field.AssociatedSymbol is IPropertySymbol property)
            {
                diagnostics.Add(DiagnosticModel.Create(Diagnostics.AutoProperty, property.Locations.FirstOrDefault(), typeName, property.Name));
                continue;
            }

            var name = field.AssociatedSymbol?.Name ?? field.Name;
            var fieldType = field.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var format = Format(field.Type);
            if (format == null || field.AssociatedSymbol != null)
            {
                var location = (field.AssociatedSymbol ?? field).Locations.FirstOrDefault();
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.UnsupportedFieldType,
                    location,
                    name,
                    field.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                continue;
            }

            fields.Add(new GpuVertexFieldModel(EscapeIdentifier(field.Name), fieldType, format));
        }

        if (fields.Count == 0 && diagnostics.Count == 0)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.NoFields, typeSyntax.Identifier.GetLocation(), typeName));
        }

        var fullyQualifiedTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var hintName = new StringBuilder(fullyQualifiedTypeName.Replace("global::", string.Empty));
        foreach (var character in new[] { '<', '>', ',', ' ' })
        {
            hintName.Replace(character, '_');
        }

        return new GpuVertexModel(
            hintName + ".GpuVertex.g.cs",
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            new EquatableArray<string>(containingTypeDeclarations.ToImmutable()),
            $"partial {TypeKeyword(type)} {EscapeIdentifier(type.Name)}",
            fullyQualifiedTypeName,
            new EquatableArray<GpuVertexFieldModel>(fields.ToImmutable()),
            new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
    }

    private static string? Format(ITypeSymbol type)
    {
        switch (type.SpecialType)
        {
            case SpecialType.System_Single:
                return "Float";
            case SpecialType.System_Int32:
                return "Int";
            case SpecialType.System_UInt32:
                return "UInt";
            default:
                break;
        }

        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) switch
        {
            "global::System.Numerics.Vector2" => "Float2",
            "global::System.Numerics.Vector3" => "Float3",
            "global::System.Numerics.Vector4" => "Float4",
            "global::bottlenoselabs.DnaEngine.Rgba8U" => "UByte4Norm",
            "global::bottlenoselabs.DnaEngine.Rgba32F" => "Float4",
            _ => null
        };
    }

    private static string TypeKeyword(INamedTypeSymbol type)
    {
        return (type.TypeKind, type.IsRecord) switch
        {
            (TypeKind.Struct, true) => "record struct",
            (TypeKind.Struct, false) => "struct",
            (TypeKind.Interface, _) => "interface",
            (_, true) => "record",
            _ => "class"
        };
    }

    private static string EscapeIdentifier(string name)
    {
        return SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(name)) ? "@" + name : name;
    }

    private static void Emit(SourceProductionContext context, GpuVertexModel model)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        // With errors, the generated code would only add more of them
        if (model.Diagnostics.Count > 0)
        {
            return;
        }

        const string unsafeType = "global::System.Runtime.CompilerServices.Unsafe";
        const string elementType = "global::bottlenoselabs.DnaEngine.GpuVertexElement";
        const string formatType = "global::bottlenoselabs.DnaEngine.GpuVertexElementFormat";
        var vertexType = model.FullyQualifiedTypeName;

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated>");
        source.AppendLine("//     Generated by DNA Engine's GpuVertexGenerator, for [GpuVertex].");
        source.AppendLine("// </auto-generated>");
        source.AppendLine();
        source.AppendLine("#nullable enable");
        source.AppendLine();
        if (model.Namespace != null)
        {
            source.AppendLine($"namespace {model.Namespace};");
            source.AppendLine();
        }

        foreach (var containingTypeDeclaration in model.ContainingTypeDeclarations)
        {
            source.AppendLine(containingTypeDeclaration);
            source.AppendLine("{");
        }

        source.AppendLine($"{model.TypeDeclaration} : global::bottlenoselabs.DnaEngine.IGpuVertex");
        source.AppendLine("{");
        source.AppendLine($"    private static readonly {elementType}[] __GpuVertexElements = __CreateGpuVertexElements();");
        source.AppendLine();
        source.AppendLine($"    static global::System.ReadOnlySpan<{elementType}> global::bottlenoselabs.DnaEngine.IGpuVertex.VertexElements => __GpuVertexElements;");
        source.AppendLine();
        source.AppendLine($"    private static {elementType}[] __CreateGpuVertexElements()");
        source.AppendLine("    {");
        source.AppendLine("        // Offsets measured from the struct itself, so they're right for any layout");
        source.AppendLine($"        var vertex = default({vertexType});");
        source.AppendLine($"        ref var start = ref {unsafeType}.As<{vertexType}, byte>(ref vertex);");
        source.AppendLine("        return");
        source.AppendLine("        [");
        for (var i = 0; i < model.Fields.Count; i++)
        {
            var field = model.Fields.Items[i];
            var fieldReference = $"{unsafeType}.As<{field.FullyQualifiedTypeName}, byte>(ref {unsafeType}.AsRef(in vertex.{field.Name}))";
            source.AppendLine($"            new {elementType}({i}, {formatType}.{field.Format}, (int){unsafeType}.ByteOffset(ref start, ref {fieldReference})),");
        }

        source.AppendLine("        ];");
        source.AppendLine("    }");
        source.AppendLine("}");

        foreach (var unused in model.ContainingTypeDeclarations)
        {
            source.AppendLine("}");
        }

        context.AddSource(model.HintName, source.ToString());
    }
}
