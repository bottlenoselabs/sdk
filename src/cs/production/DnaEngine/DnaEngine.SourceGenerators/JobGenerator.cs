// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[Generator(LanguageNames.CSharp)]
public sealed class JobGenerator : IIncrementalGenerator
{
    private const string JobInterfaceName = "bottlenoselabs.DnaEngine.IJob";
    private const string JobWithResultInterfaceName = "bottlenoselabs.DnaEngine.IJob`1";
    private const string JobForEachInterfaceName = "bottlenoselabs.DnaEngine.IJobForEach";
    private const string JobDataName = "bottlenoselabs.DnaEngine.JobData`1";
    private const string ReadOnlyJobDataName = "bottlenoselabs.DnaEngine.ReadOnlyJobData`1";
    private const string MethodName = "ListJobData";

    private const string List = "__list";

    private static readonly SymbolDisplayFormat InterfaceFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var jobs = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is StructDeclarationSyntax { BaseList: not null } or
                    RecordDeclarationSyntax { BaseList: not null } and { ClassOrStructKeyword.RawKind: (int)SyntaxKind.StructKeyword },
                static (syntaxContext, cancellationToken) => CreateModel(syntaxContext, cancellationToken))
            .Where(static model => model != null);

        context.RegisterSourceOutput(jobs, static (sourceContext, model) => Emit(sourceContext, model!));
    }

    private static JobModel? CreateModel(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var typeSyntax = (TypeDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(typeSyntax, cancellationToken) is not { } type)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var jobInterface = compilation.GetTypeByMetadataName(JobInterfaceName);
        var jobWithResultInterface = compilation.GetTypeByMetadataName(JobWithResultInterfaceName);
        var jobForEachInterface = compilation.GetTypeByMetadataName(JobForEachInterfaceName);
        var interfaces = type.AllInterfaces
            .Where(x => SymbolEqualityComparer.Default.Equals(x, jobInterface) ||
                        SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, jobWithResultInterface) ||
                        SymbolEqualityComparer.Default.Equals(x, jobForEachInterface))
            .Select(static x => x.ToDisplayString(InterfaceFormat))
            .ToImmutableArray();

        if (interfaces.IsEmpty || !IsFirstDeclarationWithBaseList(type, typeSyntax, cancellationToken) || HasListJobData(type))
        {
            return null;
        }

        var typeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
        if (TypeDeclarations.FindNotPartial(type, cancellationToken) is { } notPartial)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.JobTypeNotPartial, notPartial.Identifier.GetLocation(), typeName));
        }

        for (var containingType = type.ContainingType; containingType != null; containingType = containingType.ContainingType)
        {
            if (TypeDeclarations.FindNotPartial(containingType, cancellationToken) is { } containingNotPartial)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.JobTypeNotPartial,
                    containingNotPartial.Identifier.GetLocation(),
                    containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            }
        }

        var jobData = compilation.GetTypeByMetadataName(JobDataName);
        var readOnlyJobData = compilation.GetTypeByMetadataName(ReadOnlyJobDataName);
        var fields = ImmutableArray.CreateBuilder<JobDataFieldModel>();
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || field.Type is not INamedTypeSymbol fieldType)
            {
                continue;
            }

            var definition = fieldType.OriginalDefinition;
            var isWrite = SymbolEqualityComparer.Default.Equals(definition, jobData);
            if (!isWrite && !SymbolEqualityComparer.Default.Equals(definition, readOnlyJobData))
            {
                continue;
            }

            var name = field.AssociatedSymbol is IPropertySymbol property ? property.Name : field.Name;
            fields.Add(new JobDataFieldModel(TypeDeclarations.EscapeIdentifier(name), isWrite));
        }

        var readOnlyModifier = type.IsReadOnly ? "readonly " : string.Empty;
        return new JobModel(
            TypeDeclarations.HintName(type, "Job"),
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            TypeDeclarations.ContainingTypeDeclarations(type),
            $"{readOnlyModifier}partial {TypeDeclarations.Keyword(type)} {typeName}",
            new EquatableArray<string>(interfaces),
            new EquatableArray<JobDataFieldModel>(fields.ToImmutable()),
            new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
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

    private static bool HasListJobData(INamedTypeSymbol type)
    {
        return type.GetMembers()
            .OfType<IMethodSymbol>()
            .Any(static method => method.Name == MethodName || method.Name.EndsWith("." + MethodName, StringComparison.Ordinal));
    }

    private static void Emit(SourceProductionContext context, JobModel model)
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
        for (var i = 0; i < model.Interfaces.Count; i++)
        {
            if (i > 0)
            {
                source.AppendLine();
            }

            source.AppendLine($"    void {model.Interfaces.Items[i]}.{MethodName}(ref global::bottlenoselabs.DnaEngine.JobDataList {List})");
            source.AppendLine("    {");
            foreach (var field in model.Fields)
            {
                source.AppendLine($"        {List}.{(field.IsWrite ? "Write" : "Read")}(this.{field.Name});");
            }

            source.AppendLine("    }");
        }

        source.AppendLine("}");
        foreach (var unused in model.ContainingTypeDeclarations)
        {
            source.AppendLine("}");
        }

        context.AddSource(model.HintName, source.ToString());
    }
}
