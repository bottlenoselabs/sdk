// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[Generator(LanguageNames.CSharp)]
public sealed class ComponentInspectionGenerator : IIncrementalGenerator
{
    private const string Engine = "bottlenoselabs.DnaEngine.";
    private const string Global = "global::bottlenoselabs.DnaEngine.";
    private const string InspectionTypeName = Engine + "ComponentInspection`1";
    private const string SystemInterfaceName = Engine + "ISystem";
    private const string ExecuteName = "Execute";

    private static readonly string[] WorldTypeNames = [Engine + "World", Engine + "WorldChanges"];

    private static readonly string[] LookupTypeNames =
    [
        Engine + "Components`1",
        Engine + "ReadOnlyComponents`1",
        Engine + "ReadOnlyRelationships`1"
    ];

    private static readonly string[] FilterAttributeNames = [Engine + "WithAttribute`1", Engine + "WithoutAttribute`1"];

    private static readonly string[] SkippedTypeNames = [Engine + "Entity", Engine + "Parent", "bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings.Name"];

    private static readonly (string Component, string Companion)[] Companions =
    [
        (Engine + "Transform3D", Engine + "WorldTransform3D"),
        (Engine + "Transform2D", Engine + "WorldTransform2D")
    ];

    private static readonly HashSet<string> WorldMethodNames =
    [
        "Create", "Set", "Add", "Get", "TryGet", "Has", "Remove", "GetComponents", "GetReadOnlyComponents",
        "SetSingleton", "GetSingleton", "HasSingleton", "GetRelationships", "GetTargets", "GetSources"
    ];

    private static readonly string[] EditedTypeNames =
    [
        "System.Numerics.Vector2", "System.Numerics.Vector3", "System.Numerics.Vector4", "System.Numerics.Quaternion",
        "System.Numerics.Matrix3x2", "System.Numerics.Matrix4x4", "System.TimeSpan", Engine + "Entity", "bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings.Name",
        Engine + "Rgba32F", Engine + "Rgba8U"
    ];

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var fromCalls = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => IsWorldCall(node),
                static (syntaxContext, cancellationToken) => FindInCall(syntaxContext, cancellationToken))
            .Where(static models => models.Count > 0);
        var fromSystems = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is StructDeclarationSyntax { BaseList: not null } or
                    RecordDeclarationSyntax { BaseList: not null } and { ClassOrStructKeyword.RawKind: (int)SyntaxKind.StructKeyword },
                static (syntaxContext, cancellationToken) => FindInSystem(syntaxContext, cancellationToken))
            .Where(static models => models.Count > 0);
        var all = fromCalls.Collect().Combine(fromSystems.Collect());
        context.RegisterSourceOutput(all, static (sourceContext, models) => Emit(sourceContext, models.Left, models.Right));
    }

    private static bool IsWorldCall(SyntaxNode node)
    {
        if (node is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess })
        {
            return false;
        }

        var name = memberAccess.Name switch
        {
            GenericNameSyntax generic => generic.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null
        };
        return name != null && WorldMethodNames.Contains(name);
    }

    private static EquatableArray<ComponentInspectionModel> FindInCall(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var compilation = context.SemanticModel.Compilation;
        if (compilation.GetTypeByMetadataName(InspectionTypeName) == null ||
            context.SemanticModel.GetSymbolInfo(context.Node, cancellationToken).Symbol is not IMethodSymbol method ||
            !IsAnyOf(method.ContainingType?.OriginalDefinition, WorldTypeNames, compilation))
        {
            return default;
        }

        var types = new List<ITypeSymbol>();
        for (var i = 0; i < method.TypeArguments.Length; i++)
        {
            if (method.TypeParameters[i].HasUnmanagedTypeConstraint)
            {
                types.Add(method.TypeArguments[i]);
            }
        }

        return CreateModels(types, compilation);
    }

    private static EquatableArray<ComponentInspectionModel> FindInSystem(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var compilation = context.SemanticModel.Compilation;
        var systemInterface = compilation.GetTypeByMetadataName(SystemInterfaceName);
        if (compilation.GetTypeByMetadataName(InspectionTypeName) == null || systemInterface == null ||
            context.SemanticModel.GetDeclaredSymbol((TypeDeclarationSyntax)context.Node, cancellationToken) is not { } type ||
            !type.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x, systemInterface)))
        {
            return default;
        }

        var types = new List<ITypeSymbol>();
        foreach (var execute in type.GetMembers(ExecuteName).OfType<IMethodSymbol>())
        {
            types.AddRange(execute.Parameters.Select(static x => x.Type));
        }

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.Type is INamedTypeSymbol { IsGenericType: true } fieldType && IsAnyOf(fieldType.OriginalDefinition, LookupTypeNames, compilation))
            {
                types.Add(fieldType.TypeArguments[0]);
            }
        }

        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass is { IsGenericType: true } attributeClass &&
                IsAnyOf(attributeClass.OriginalDefinition, FilterAttributeNames, compilation))
            {
                types.Add(attributeClass.TypeArguments[0]);
            }
        }

        return CreateModels(types, compilation);
    }

    private static EquatableArray<ComponentInspectionModel> CreateModels(List<ITypeSymbol> types, Compilation compilation)
    {
        foreach (var (component, companion) in Companions)
        {
            var componentType = compilation.GetTypeByMetadataName(component);
            if (componentType != null && types.Any(x => SymbolEqualityComparer.Default.Equals(x, componentType)) &&
                compilation.GetTypeByMetadataName(companion) is { } companionType)
            {
                types.Add(companionType);
            }
        }

        var models = ImmutableArray.CreateBuilder<ComponentInspectionModel>();
        foreach (var type in types.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default))
        {
            if (CreateModel(type, compilation) is { } model)
            {
                models.Add(model);
            }
        }

        return new EquatableArray<ComponentInspectionModel>(models.ToImmutable());
    }

    private static ComponentInspectionModel? CreateModel(ITypeSymbol type, Compilation compilation)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Struct, IsUnmanagedType: true } namedType ||
            IsAnyOf(namedType.OriginalDefinition, SkippedTypeNames, compilation) ||
            !compilation.IsSymbolAccessibleWithin(namedType, compilation.Assembly) ||
            namedType.TypeArguments.Any(static x => x is ITypeParameterSymbol))
        {
            return null;
        }

        var members = ImmutableArray.CreateBuilder<ComponentMemberModel>();
        foreach (var member in namedType.GetMembers())
        {
            if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public || (member.IsImplicitlyDeclared && member is IFieldSymbol))
            {
                continue;
            }

            if (member is IFieldSymbol { IsConst: false } field)
            {
                members.Add(CreateMember(field.Name, field.Type, !field.IsReadOnly, compilation));
            }
            else if (member is IPropertySymbol { IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public } property &&
                     IsAutoProperty(namedType, property))
            {
                var isWritable = property.SetMethod is { DeclaredAccessibility: Accessibility.Public };
                members.Add(CreateMember(property.Name, property.Type, isWritable, compilation));
            }
        }

        if (members.Count == 0)
        {
            return null;
        }

        return new ComponentInspectionModel(
            namedType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            new EquatableArray<ComponentMemberModel>(members.ToImmutable()));
    }

    private static bool IsAutoProperty(INamedTypeSymbol type, IPropertySymbol property)
    {
        var hasBackingField = type.GetMembers()
            .OfType<IFieldSymbol>()
            .Any(x => SymbolEqualityComparer.Default.Equals(x.AssociatedSymbol, property));
        return hasBackingField || property.GetMethod!.GetAttributes()
            .Any(static x => x.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.CompilerGeneratedAttribute");
    }

    private static ComponentMemberModel CreateMember(
        string name,
        ITypeSymbol type,
        bool isWritable,
        Compilation compilation)
    {
        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
            case SpecialType.System_Int32:
            case SpecialType.System_Int64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
                return new ComponentMemberModel(name, typeName, ComponentMemberKind.Edited, typeName, isWritable, default, default);
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
                return new ComponentMemberModel(name, typeName, ComponentMemberKind.Narrowed, "int", isWritable, default, default);
            case SpecialType.System_UInt32:
            case SpecialType.System_UInt64:
                return new ComponentMemberModel(name, typeName, ComponentMemberKind.Narrowed, "long", isWritable, default, default);
            default:
                break;
        }

        if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            var fields = enumType.GetMembers().OfType<IFieldSymbol>().Where(static x => x.IsConst).ToArray();
            return new ComponentMemberModel(
                name,
                typeName,
                ComponentMemberKind.Enum,
                "long",
                isWritable,
                new EquatableArray<string>([.. fields.Select(static x => x.Name)]),
                new EquatableArray<string>([.. fields.Select(static x => ToInt64(x.ConstantValue).ToString(CultureInfo.InvariantCulture))]));
        }

        if (IsAnyOf(type, EditedTypeNames, compilation))
        {
            return new ComponentMemberModel(name, typeName, ComponentMemberKind.Edited, typeName, isWritable, default, default);
        }

        var shownTypeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        return new ComponentMemberModel(name, shownTypeName, ComponentMemberKind.Unknown, string.Empty, false, default, default);
    }

    private static long ToInt64(object? value)
    {
        return value is ulong unsignedValue ? unchecked((long)unsignedValue) : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static bool IsAnyOf(
        ITypeSymbol? type,
        string[] metadataNames,
        Compilation compilation)
    {
        return type != null && metadataNames.Any(x => SymbolEqualityComparer.Default.Equals(type, compilation.GetTypeByMetadataName(x)));
    }

    private static void Emit(
        SourceProductionContext context,
        ImmutableArray<EquatableArray<ComponentInspectionModel>> fromCalls,
        ImmutableArray<EquatableArray<ComponentInspectionModel>> fromSystems)
    {
        var models = fromCalls.Concat(fromSystems)
            .SelectMany(static x => x)
            .GroupBy(static x => x.TypeName, StringComparer.Ordinal)
            .Select(static x => x.First())
            .OrderBy(static x => x.TypeName, StringComparer.Ordinal)
            .ToArray();
        if (models.Length == 0)
        {
            return;
        }

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine();
        source.AppendLine("#nullable enable");
        source.AppendLine();
        for (var i = 0; i < models.Length; i++)
        {
            EmitInspection(source, models[i], i);
            source.AppendLine();
        }

        source.AppendLine("file static class ComponentInspectionRegistration");
        source.AppendLine("{");
        source.AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]");
        source.AppendLine("    internal static void Register()");
        source.AppendLine("    {");
        source.AppendLine($"        if (!{Global}ComponentInspections.IsEnabled)");
        source.AppendLine("        {");
        source.AppendLine("            return;");
        source.AppendLine("        }");
        source.AppendLine();
        for (var i = 0; i < models.Length; i++)
        {
            source.AppendLine($"        {Global}ComponentInspections.Add(new ComponentInspection{i}());");
        }

        source.AppendLine("    }");
        source.AppendLine("}");
        context.AddSource("ComponentInspections.g.cs", source.ToString());
    }

    private static void EmitInspection(
        StringBuilder source,
        ComponentInspectionModel model,
        int index)
    {
        source.AppendLine($"file sealed class ComponentInspection{index} : {Global}ComponentInspection<{model.TypeName}>");
        source.AppendLine("{");
        for (var i = 0; i < model.Members.Count; i++)
        {
            var member = model.Members.Items[i];
            if (member.Kind == ComponentMemberKind.Enum)
            {
                var names = string.Join(", ", member.EnumNames.Select(static x => $"\"{x}\""));
                var values = string.Join(", ", member.EnumValues.Select(static x => x + "L"));
                source.AppendLine($"    private static readonly string[] Names{i} = [{names}];");
                source.AppendLine($"    private static readonly long[] Values{i} = [{values}];");
                source.AppendLine();
            }
        }

        source.AppendLine($"    public override void Inspect(ref {model.TypeName} component, {Global}IComponentInspector inspector)");
        source.AppendLine("    {");
        for (var i = 0; i < model.Members.Count; i++)
        {
            if (i > 0)
            {
                source.AppendLine();
            }

            EmitMember(source, model.Members.Items[i], i);
        }

        source.AppendLine("    }");
        source.AppendLine("}");
    }

    private static void EmitMember(
        StringBuilder source,
        ComponentMemberModel member,
        int index)
    {
        var memberName = TypeDeclarations.EscapeIdentifier(member.Name);
        if (member.Kind == ComponentMemberKind.Unknown)
        {
            source.AppendLine($"        inspector.ShowUnknown(\"{member.Name}\", \"{member.TypeName}\");");
            return;
        }

        var value = $"value{index}";
        var read = member.Kind switch
        {
            ComponentMemberKind.Narrowed when member.TypeName == "ulong" => $"(long)global::System.Math.Min(component.{memberName}, (ulong)long.MaxValue)",
            ComponentMemberKind.Narrowed or ComponentMemberKind.Enum => $"({member.EditedTypeName})component.{memberName}",
            _ => $"component.{memberName}"
        };
        var written = member.Kind switch
        {
            ComponentMemberKind.Narrowed when member.TypeName == "ulong" => $"(ulong)global::System.Math.Max({value}, 0L)",
            ComponentMemberKind.Narrowed => $"({member.TypeName})global::System.Math.Clamp({value}, {member.TypeName}.MinValue, {member.TypeName}.MaxValue)",
            ComponentMemberKind.Enum => $"({member.TypeName}){value}",
            _ => value
        };
        var call = member.Kind == ComponentMemberKind.Enum
            ? $"inspector.EditEnum(\"{member.Name}\", ref {value}, Names{index}, Values{index}, {(member.IsWritable ? "false" : "true")})"
            : $"inspector.Edit(\"{member.Name}\", ref {value}, {(member.IsWritable ? "false" : "true")})";
        source.AppendLine($"        var {value} = {read};");
        if (!member.IsWritable)
        {
            source.AppendLine($"        _ = {call};");
            return;
        }

        source.AppendLine($"        if ({call})");
        source.AppendLine("        {");
        source.AppendLine($"            component = component with {{ {memberName} = {written} }};");
        source.AppendLine("        }");
    }
}
