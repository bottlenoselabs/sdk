// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[Generator(LanguageNames.CSharp)]
public sealed class SystemGenerator : IIncrementalGenerator
{
    private const string Engine = "bottlenoselabs.DnaEngine.";
    private const string SystemInterfaceName = Engine + "ISystem";
    private const string EntityName = Engine + "Entity";
    private const string WorldChangesName = Engine + "WorldChanges";
    private const string ParentName = Engine + "Parent";
    private const string SingletonAttributeName = Engine + "SingletonAttribute";
    private const string DontFragmentAttributeName = Engine + "DontFragmentAttribute";
    private const string NameTypeName = "bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings.Name";
    private const string RelationshipAttributeName = Engine + "RelationshipAttribute";
    private const string WithAttributeName = Engine + "WithAttribute`1";
    private const string WithoutAttributeName = Engine + "WithoutAttribute`1";
    private const string ChangedAttributeName = Engine + "ChangedAttribute`1";
    private const string ExecuteName = "Execute";
    private const string ExecuteChunkName = "ExecuteChunk";

    private const string Global = "global::bottlenoselabs.DnaEngine.";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var systems = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is StructDeclarationSyntax { BaseList: not null } or
                    RecordDeclarationSyntax { BaseList: not null } and { ClassOrStructKeyword.RawKind: (int)SyntaxKind.StructKeyword },
                static (syntaxContext, cancellationToken) => CreateModel(syntaxContext, cancellationToken))
            .Where(static model => model != null);

        context.RegisterSourceOutput(systems, static (sourceContext, model) => Emit(sourceContext, model!));
    }

    private static SystemModel? CreateModel(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var typeSyntax = (TypeDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(typeSyntax, cancellationToken) is not { } type)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var systemInterface = compilation.GetTypeByMetadataName(SystemInterfaceName);
        if (systemInterface == null || !type.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x, systemInterface)) ||
            !IsFirstDeclarationWithBaseList(type, typeSyntax, cancellationToken) || HasExecuteChunk(type))
        {
            return null;
        }

        var typeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
        if (TypeDeclarations.FindNotPartial(type, cancellationToken) is { } notPartial)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.SystemTypeNotPartial, notPartial.Identifier.GetLocation(), typeName));
        }

        for (var containingType = type.ContainingType; containingType != null; containingType = containingType.ContainingType)
        {
            if (TypeDeclarations.FindNotPartial(containingType, cancellationToken) is { } containingNotPartial)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.SystemTypeNotPartial,
                    containingNotPartial.Identifier.GetLocation(),
                    containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            }
        }

        var symbols = new Symbols(compilation);
        var executes = type.GetMembers(ExecuteName).OfType<IMethodSymbol>().Where(static x => !x.IsStatic).ToArray();
        var parameters = ImmutableArray.CreateBuilder<SystemParameterModel>();
        if (executes.Length != 1 || !executes[0].ReturnsVoid || executes[0].IsGenericMethod)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.SystemExecuteMissing, typeSyntax.Identifier.GetLocation(), typeName));
        }
        else
        {
            foreach (var parameter in executes[0].Parameters)
            {
                if (CreateParameter(parameter, symbols, out var reason) is { } model)
                {
                    parameters.Add(model);
                    continue;
                }

                var location = parameter.Locations.FirstOrDefault() ?? typeSyntax.Identifier.GetLocation();
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.UnsupportedSystemParameter,
                    location,
                    parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    reason));
            }
        }

        var filters = ImmutableArray.CreateBuilder<SystemFilterModel>();
        foreach (var attribute in type.GetAttributes())
        {
            var definition = attribute.AttributeClass?.OriginalDefinition;
            var isWith = SymbolEqualityComparer.Default.Equals(definition, symbols.WithAttribute);
            var isWithout = SymbolEqualityComparer.Default.Equals(definition, symbols.WithoutAttribute);
            var isChanged = SymbolEqualityComparer.Default.Equals(definition, symbols.ChangedAttribute);
            if ((!isWith && !isWithout && !isChanged) || attribute.AttributeClass!.TypeArguments[0] is not { } filterType)
            {
                continue;
            }

            var isSparse = IsSparse(filterType, symbols);
            if (isChanged && (isSparse || HasAttribute(filterType, symbols.SingletonAttribute) || HasAttribute(filterType, symbols.RelationshipAttribute)))
            {
                var location = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? typeSyntax.Identifier.GetLocation();
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.UnsupportedChangedComponent,
                    location,
                    filterType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                continue;
            }

            filters.Add(new SystemFilterModel(
                filterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                isChanged ? SystemFilterKind.Changed : isWithout ? SystemFilterKind.Without : SystemFilterKind.With,
                isSparse));
        }

        var readOnlyModifier = type.IsReadOnly ? "readonly " : string.Empty;
        return new SystemModel(
            TypeDeclarations.HintName(type, "System"),
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            TypeDeclarations.ContainingTypeDeclarations(type),
            $"{readOnlyModifier}partial {TypeDeclarations.Keyword(type)} {typeName}",
            new EquatableArray<SystemParameterModel>(parameters.ToImmutable()),
            new EquatableArray<SystemFilterModel>(filters.ToImmutable()),
            JobDataFields.Find(type, compilation),
            new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
    }

    private static SystemParameterModel? CreateParameter(
        IParameterSymbol parameter,
        Symbols symbols,
        out string reason)
    {
        reason = string.Empty;
        var parameterType = parameter.Type;
        var typeName = parameterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var isByReference = parameter.RefKind != RefKind.None;
        var isWrite = parameter.RefKind == RefKind.Ref;
        if (parameter.RefKind == RefKind.Out)
        {
            reason = "a system doesn't give values back through out parameters; take a component with ref to change it";
            return null;
        }

        if (SymbolEqualityComparer.Default.Equals(parameterType, symbols.Entity))
        {
            return CheckNotWritten(parameter, "Entity", out reason) ? new SystemParameterModel(SystemParameterKind.Entity, typeName, false, false) : null;
        }

        if (SymbolEqualityComparer.Default.Equals(parameterType, symbols.WorldChanges))
        {
            return CheckNotWritten(parameter, "WorldChanges", out reason) ? new SystemParameterModel(SystemParameterKind.Changes, typeName, false, false) : null;
        }

        if (!parameterType.IsUnmanagedType || parameterType.TypeKind != TypeKind.Struct)
        {
            reason = "a component is a struct that holds no references, such as no strings, arrays or classes";
            return null;
        }

        if (HasAttribute(parameterType, symbols.RelationshipAttribute))
        {
            reason = "it's a relationship, which a system reads through a ReadOnlyRelationships field";
            return null;
        }

        if (isWrite && SymbolEqualityComparer.Default.Equals(parameterType, symbols.Parent))
        {
            reason = "a system changes a parent through WorldChanges.SetParent, so take Parent with in";
            return null;
        }

        var kind = HasAttribute(parameterType, symbols.SingletonAttribute) ? SystemParameterKind.Singleton
            : IsSparse(parameterType, symbols) ? SystemParameterKind.Sparse
            : SystemParameterKind.Column;
        return new SystemParameterModel(kind, typeName, isWrite, isByReference);
    }

    private static bool CheckNotWritten(
        IParameterSymbol parameter,
        string name,
        out string reason)
    {
        reason = parameter.RefKind == RefKind.Ref ? $"take {name} without ref, as the system can't change it" : string.Empty;
        return parameter.RefKind != RefKind.Ref;
    }

    private static bool IsSparse(ITypeSymbol type, Symbols symbols)
    {
        return HasAttribute(type, symbols.DontFragmentAttribute) || SymbolEqualityComparer.Default.Equals(type, symbols.Name);
    }

    private static bool HasAttribute(ITypeSymbol type, INamedTypeSymbol? attribute)
    {
        return attribute != null && type.GetAttributes().Any(x => SymbolEqualityComparer.Default.Equals(x.AttributeClass, attribute));
    }

    private static bool IsFirstDeclarationWithBaseList(
        INamedTypeSymbol type,
        TypeDeclarationSyntax typeSyntax,
        CancellationToken cancellationToken)
    {
        var first = type.DeclaringSyntaxReferences
            .Select(x => x.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(static x => x.BaseList != null);
        return first == typeSyntax;
    }

    private static bool HasExecuteChunk(INamedTypeSymbol type)
    {
        return type.GetMembers()
            .OfType<IMethodSymbol>()
            .Any(static method => method.Name == ExecuteChunkName || method.Name.EndsWith("." + ExecuteChunkName, StringComparison.Ordinal));
    }

    private static void Emit(SourceProductionContext context, SystemModel model)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        if (model.Diagnostics.Count > 0)
        {
            return;
        }

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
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

        source.AppendLine(model.TypeDeclaration);
        source.AppendLine("{");
        EmitDescribeQuery(source, model);
        source.AppendLine();
        EmitExecuteChunk(source, model);
        source.AppendLine();
        EmitListJobData(source, model);
        source.AppendLine("}");
        foreach (var unused in model.ContainingTypeDeclarations)
        {
            source.AppendLine("}");
        }

        context.AddSource(model.HintName, source.ToString());
    }

    private static void EmitDescribeQuery(StringBuilder source, SystemModel model)
    {
        source.AppendLine($"    void {Global}ISystem.DescribeQuery(ref {Global}SystemQueryBuilder __query)");
        source.AppendLine("    {");
        foreach (var parameter in model.Parameters)
        {
            if (parameter.Kind is SystemParameterKind.Column or SystemParameterKind.Singleton or SystemParameterKind.Sparse)
            {
                source.AppendLine($"        __query.{(parameter.IsWrite ? "Write" : "Read")}<{parameter.TypeName}>();");
            }
            else if (parameter.Kind == SystemParameterKind.Changes)
            {
                source.AppendLine("        __query.UseChanges();");
            }
        }

        foreach (var filter in model.Filters)
        {
            source.AppendLine($"        __query.{filter.Kind}<{filter.TypeName}>();");
        }

        source.AppendLine("    }");
    }

    private static void EmitExecuteChunk(StringBuilder source, SystemModel model)
    {
        var isUsingEntity = model.Parameters.Any(static x => x.Kind is SystemParameterKind.Entity or SystemParameterKind.Sparse) ||
                            model.Filters.Any(static x => x.IsSparse);
        source.AppendLine($"    void {Global}ISystem.ExecuteChunk(in {Global}SystemChunk __chunk)");
        source.AppendLine("    {");
        if (isUsingEntity)
        {
            source.AppendLine("        var __entities = __chunk.Entities;");
        }

        var term = 0;
        var arguments = new List<string>();
        var rowLines = new List<string>();
        for (var i = 0; i < model.Parameters.Count; i++)
        {
            var parameter = model.Parameters.Items[i];
            var passing = parameter.IsWrite ? "ref " : parameter.IsByReference ? "in " : string.Empty;
            switch (parameter.Kind)
            {
                case SystemParameterKind.Entity:
                    arguments.Add("__entity");
                    break;
                case SystemParameterKind.Changes:
                    source.AppendLine("        var __changes = __chunk.Changes;");
                    arguments.Add("__changes");
                    break;
                case SystemParameterKind.Column:
                    var getColumn = parameter.IsWrite ? "GetColumn" : "GetReadOnlyColumn";
                    source.AppendLine($"        var __column{i} = __chunk.{getColumn}<{parameter.TypeName}>({term});");
                    arguments.Add($"{passing}__column{i}[__row]");
                    term++;
                    break;
                case SystemParameterKind.Singleton:
                    var singletonReference = parameter.IsWrite ? "ref" : "ref readonly";
                    source.AppendLine($"        {singletonReference} var __singleton{i} = ref __chunk.GetSingleton<{parameter.TypeName}>();");
                    arguments.Add($"{passing}__singleton{i}");
                    term++;
                    break;
                case SystemParameterKind.Sparse:
                    var sparseReference = parameter.IsWrite ? "ref" : "ref readonly";
                    rowLines.Add($"            {sparseReference} var __sparse{i} = ref __chunk.FindSparse<{parameter.TypeName}>(__entity);");
                    rowLines.Add($"            if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in __sparse{i}))");
                    rowLines.Add("            {");
                    rowLines.Add("                continue;");
                    rowLines.Add("            }");
                    rowLines.Add(string.Empty);
                    arguments.Add($"{passing}__sparse{i}");
                    term++;
                    break;
                default:
                    break;
            }
        }

        foreach (var filter in model.Filters)
        {
            if (!filter.IsSparse)
            {
                continue;
            }

            rowLines.Add($"            if ({(filter.Kind == SystemFilterKind.Without ? string.Empty : "!")}__chunk.HasSparse<{filter.TypeName}>(__entity))");
            rowLines.Add("            {");
            rowLines.Add("                continue;");
            rowLines.Add("            }");
            rowLines.Add(string.Empty);
        }

        source.AppendLine("        for (var __row = 0; __row < __chunk.Count; __row++)");
        source.AppendLine("        {");
        if (isUsingEntity)
        {
            source.AppendLine("            var __entity = __entities[__row];");
        }

        foreach (var line in rowLines)
        {
            source.AppendLine(line);
        }

        source.AppendLine($"            {ExecuteName}({string.Join(", ", arguments)});");
        source.AppendLine("        }");
        source.AppendLine("    }");
    }

    private static void EmitListJobData(StringBuilder source, SystemModel model)
    {
        source.AppendLine($"    void {Global}ISystem.ListJobData(ref {Global}JobDataList __list)");
        source.AppendLine("    {");
        foreach (var field in model.Fields)
        {
            source.AppendLine($"        __list.{(field.IsWrite ? "Write" : "Read")}(this.{field.Name});");
        }

        source.AppendLine("    }");
    }

    private sealed class Symbols(Compilation compilation)
    {
        public INamedTypeSymbol? Entity { get; } = compilation.GetTypeByMetadataName(EntityName);

        public INamedTypeSymbol? WorldChanges { get; } = compilation.GetTypeByMetadataName(WorldChangesName);

        public INamedTypeSymbol? Parent { get; } = compilation.GetTypeByMetadataName(ParentName);

        public INamedTypeSymbol? SingletonAttribute { get; } = compilation.GetTypeByMetadataName(SingletonAttributeName);

        public INamedTypeSymbol? DontFragmentAttribute { get; } = compilation.GetTypeByMetadataName(DontFragmentAttributeName);

        public INamedTypeSymbol? Name { get; } = compilation.GetTypeByMetadataName(NameTypeName);

        public INamedTypeSymbol? RelationshipAttribute { get; } = compilation.GetTypeByMetadataName(RelationshipAttributeName);

        public INamedTypeSymbol? WithAttribute { get; } = compilation.GetTypeByMetadataName(WithAttributeName);

        public INamedTypeSymbol? WithoutAttribute { get; } = compilation.GetTypeByMetadataName(WithoutAttributeName);

        public INamedTypeSymbol? ChangedAttribute { get; } = compilation.GetTypeByMetadataName(ChangedAttributeName);
    }
}
