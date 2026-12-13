// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.Sdk.Game.Dna.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class MemoryCallSiteGenerator : IIncrementalGenerator
{
    public const string GeneratedNamespace = "bottlenoselabs.Sdk.Game.Generated";

    private const string CallSiteMetadataName = "bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics.MemoryCallSite";
    private const string CallSiteTypeName = "global::" + CallSiteMetadataName;
    private const string IsEnabledProperty = "build_property.IsEnabledChecks";
    private const string ProjectDirectoryProperty = "build_property.ProjectDir";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var options = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) =>
        {
            var isEnabled = provider.GlobalOptions.TryGetValue(IsEnabledProperty, out var value) && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            var hasProjectDirectory = provider.GlobalOptions.TryGetValue(ProjectDirectoryProperty, out var projectDirectory);
            return (IsEnabled: isEnabled, ProjectDirectory: hasProjectDirectory ? projectDirectory! : string.Empty);
        });

        var callSites = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax,
            static (syntaxContext, cancellationToken) => CreateModel(syntaxContext, cancellationToken))
            .Where(static model => model != null)
            .Collect();

        context.RegisterSourceOutput(callSites.Combine(options), static (sourceContext, pair) =>
        {
            if (pair.Right.IsEnabled && pair.Left.Length > 0)
            {
                sourceContext.AddSource("MemoryCallSites.g.cs", Emit(pair.Left!, pair.Right.ProjectDirectory));
            }
        });
    }

    private static MemoryCallSiteModel? CreateModel(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol called)
        {
            return null;
        }

        var method = called.OriginalDefinition;
        if (!TakesCallSite(method)
            || IsCallSiteGiven(invocation, method)
            || method.ReturnsByRef
            || method.ReturnsByRefReadonly
            || method.MethodKind != MethodKind.Ordinary
            || method.ContainingType.IsGenericType
            || method.IsExtensionMethod)
        {
            return null;
        }

#pragma warning disable RSEXPERIMENTAL002
        var location = context.SemanticModel.GetInterceptableLocation(invocation, cancellationToken);
#pragma warning restore RSEXPERIMENTAL002
        if (location == null)
        {
            return null;
        }

        var containingType = method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var parameters = new List<string>();
        var arguments = new List<string>();
        if (!method.IsStatic)
        {
            var receiverKind = method.ContainingType.IsReferenceType ? string.Empty : method.ContainingType.IsReadOnly ? "in " : "ref ";
            parameters.Add($"this {receiverKind}{containingType} self");
        }

        foreach (var parameter in method.Parameters.Take(method.Parameters.Length - 1))
        {
            var refKind = GetRefKind(parameter.RefKind);
            var name = "@" + parameter.Name;
            parameters.Add($"{refKind}{parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)} {name}");
            arguments.Add($"{refKind}{name}");
        }

        parameters.Add($"{CallSiteTypeName} callSite");
        var typeArguments = method.TypeParameters.Length == 0 ? string.Empty : "<" + string.Join(", ", method.TypeParameters.Select(static type => type.Name)) + ">";
        var target = method.IsStatic ? containingType : "self";
        var call = $"{target}.{method.Name}{typeArguments}({string.Join(", ", arguments.Concat(["{0}"]))})";
        var lineSpan = invocation.GetLocation().GetLineSpan();
        return new MemoryCallSiteModel(
            location.GetInterceptsLocationAttributeSyntax(),
            lineSpan.Path ?? string.Empty,
            lineSpan.StartLinePosition.Line + 1,
            method.ReturnsVoid ? "void" : method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            typeArguments,
            string.Join(", ", parameters),
            string.Concat(method.TypeParameters.Select(GetConstraints)),
            (method.ReturnsVoid ? string.Empty : "return ") + call);
    }

    private static bool TakesCallSite(IMethodSymbol method)
    {
        if (method.Parameters.Length == 0)
        {
            return false;
        }

        var last = method.Parameters[method.Parameters.Length - 1];
        return last.IsOptional
            && last.RefKind == RefKind.None
            && last.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == CallSiteTypeName;
    }

    private static bool IsCallSiteGiven(InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        var arguments = invocation.ArgumentList.Arguments;
        var callSiteName = method.Parameters[method.Parameters.Length - 1].Name;
        return arguments.Count >= method.Parameters.Length
            || arguments.Any(argument => argument.NameColon?.Name.Identifier.ValueText == callSiteName);
    }

    private static string GetRefKind(RefKind refKind)
    {
        return refKind switch
        {
            RefKind.Ref => "ref ",
            RefKind.Out => "out ",
            RefKind.In => "in ",
            RefKind.RefReadOnlyParameter => "ref readonly ",
            _ => string.Empty
        };
    }

    private static string GetConstraints(ITypeParameterSymbol type)
    {
        var constraints = new List<string>();
        if (type.HasUnmanagedTypeConstraint)
        {
            constraints.Add("unmanaged");
        }
        else if (type.HasValueTypeConstraint)
        {
            constraints.Add("struct");
        }
        else if (type.HasReferenceTypeConstraint)
        {
            constraints.Add("class");
        }
        else if (type.HasNotNullConstraint)
        {
            constraints.Add("notnull");
        }

        constraints.AddRange(type.ConstraintTypes.Select(static constraint => constraint.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
        if (type.HasConstructorConstraint)
        {
            constraints.Add("new()");
        }

        return constraints.Count == 0 ? string.Empty : $"\n        where {type.Name} : {string.Join(", ", constraints)}";
    }

    private static string Emit(ImmutableArray<MemoryCallSiteModel?> callSites, string projectDirectory)
    {
        var source = new StringBuilder();
        _ = source.Append("// <auto-generated/>\n#nullable enable\n\nnamespace ").Append(GeneratedNamespace).Append("\n{\n");
        _ = source.Append("    file static class MemoryCallSites\n    {\n");
        for (var i = 0; i < callSites.Length; i++)
        {
            _ = source.Append("        private static int _callSite").Append(i.ToString(CultureInfo.InvariantCulture)).Append(";\n");
        }

        for (var i = 0; i < callSites.Length; i++)
        {
            var callSite = callSites[i]!;
            var path = GetRelativePath(callSite.FilePath, projectDirectory).Replace("\\", "\\\\").Replace("\"", "\\\"");
            var get = CallSiteTypeName + ".Get(ref _callSite" + i.ToString(CultureInfo.InvariantCulture) + ", \"" + path + "\"u8, " + callSite.Line.ToString(CultureInfo.InvariantCulture) + ")";
            _ = source.Append('\n')
                .Append("        ").Append(callSite.InterceptsLocation).Append('\n')
                .Append("        public static ").Append(callSite.ReturnType).Append(" Intercept").Append(i.ToString(CultureInfo.InvariantCulture))
                .Append(callSite.TypeParameters).Append('(').Append(callSite.Parameters).Append(')').Append(callSite.Constraints).Append('\n')
                .Append("        {\n")
                .Append("            ").Append(string.Format(CultureInfo.InvariantCulture, callSite.Call, get)).Append(";\n")
                .Append("        }\n");
        }

        _ = source.Append("    }\n}\n\n");
        _ = source.Append("namespace System.Runtime.CompilerServices\n{\n");
        _ = source.Append("    [global::System.AttributeUsage(global::System.AttributeTargets.Method, AllowMultiple = true)]\n");
        _ = source.Append("    file sealed class InterceptsLocationAttribute : global::System.Attribute\n    {\n");
        _ = source.Append("        public InterceptsLocationAttribute(int version, string data)\n        {\n        }\n    }\n}\n");
        return source.ToString();
    }

    private static string GetRelativePath(string path, string projectDirectory)
    {
        var normalizedPath = path.Replace('\\', '/');
        var normalizedDirectory = projectDirectory.Replace('\\', '/');
        if (normalizedDirectory.Length > 0 && !normalizedDirectory.EndsWith("/", StringComparison.Ordinal))
        {
            normalizedDirectory += "/";
        }

        if (normalizedDirectory.Length > 0 && normalizedPath.StartsWith(normalizedDirectory, StringComparison.OrdinalIgnoreCase))
        {
            return normalizedPath.Substring(normalizedDirectory.Length);
        }

        var slash = normalizedPath.LastIndexOf('/');
        return slash < 0 ? normalizedPath : normalizedPath.Substring(slash + 1);
    }
}
