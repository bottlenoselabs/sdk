// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ShaderAnalyzer : DiagnosticAnalyzer
{
    private const string FileExtension = ".shader.cs";
    private const string MaximumCalculationsOption = "assetyard_shader_max_calculations";
    private const int DefaultMaximumCalculations = 3;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Diagnostics.All;

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSemanticModelAction(Analyze);
    }

    private static void Analyze(SemanticModelAnalysisContext context)
    {
        var model = context.SemanticModel;
        var path = model.SyntaxTree.FilePath;
        if (!path.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var shaders = ShaderTranslator.FindShaders(model, context.CancellationToken);
        if (shaders.Count != 1)
        {
            var location = shaders.Count == 0 ? Location.Create(model.SyntaxTree, new TextSpan(0, 0)) : shaders[1].Locations[0];
            ReportError(context, Diagnostics.ShaderClass, location, $"the file has {shaders.Count} classes that inherit from Shader, and needs one");
            return;
        }

        var translation = ShaderTranslator.Translate((CSharpCompilation)model.Compilation, shaders[0], Path.GetFileName(path));
        foreach (var (descriptor, location, message) in translation.Errors)
        {
            ReportError(context, descriptor, location, message);
        }

        foreach (var method in translation.MainFunctions.Where(method => method.DeclaredAccessibility != Accessibility.Public))
        {
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.MainFunctionNotPublic, method.Locations[0], method.Name));
        }

        foreach (var body in translation.Bodies)
        {
            var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(body.Syntax.SyntaxTree);
            foreach (var diagnostic in ShaderReadability.Check(body, GetMaximumCalculations(options)))
            {
                context.ReportDiagnostic(diagnostic);
            }
        }
    }

    private static int GetMaximumCalculations(AnalyzerConfigOptions options)
    {
        return options.TryGetValue(MaximumCalculationsOption, out var value) &&
               int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var maximum)
            ? maximum
            : DefaultMaximumCalculations;
    }

    private static void ReportError(
        SemanticModelAnalysisContext context,
        DiagnosticDescriptor descriptor,
        Location location,
        string message)
    {
        var model = location.SourceTree == context.SemanticModel.SyntaxTree || location.SourceTree == null
            ? context.SemanticModel
#pragma warning disable RS1030
            : context.SemanticModel.Compilation.GetSemanticModel(location.SourceTree);
#pragma warning restore RS1030
        if (model.GetDiagnostics(cancellationToken: context.CancellationToken).All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error))
        {
            context.ReportDiagnostic(Diagnostic.Create(descriptor, location, message));
        }
    }
}
