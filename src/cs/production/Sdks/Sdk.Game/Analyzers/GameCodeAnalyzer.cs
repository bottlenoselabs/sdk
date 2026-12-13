// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GameCodeAnalyzer : DiagnosticAnalyzer
{
    private const string ThisType = "This type";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        GameCodeDescriptors.Class,
        GameCodeDescriptors.Object,
        GameCodeDescriptors.String,
        GameCodeDescriptors.Array,
        GameCodeDescriptors.Collection,
        GameCodeDescriptors.Linq,
        GameCodeDescriptors.Delegate,
        GameCodeDescriptors.Boxing,
        GameCodeDescriptors.StateMachine,
        GameCodeDescriptors.Throw,
        GameCodeDescriptors.New
    ];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (!GameCodeOptions.IsEnabled(context.Options))
        {
            return;
        }

        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
        context.RegisterSyntaxNodeAction(
            AnalyzeTypeSyntax,
            SyntaxKind.PredefinedType,
            SyntaxKind.IdentifierName,
            SyntaxKind.GenericName,
            SyntaxKind.QualifiedName,
            SyntaxKind.AliasQualifiedName,
            SyntaxKind.ArrayType);
        context.RegisterOperationAction(AnalyzeLiteral, OperationKind.Literal);
        context.RegisterOperationAction(AnalyzeInterpolatedString, OperationKind.InterpolatedString);
        context.RegisterOperationAction(AnalyzeNameOf, OperationKind.NameOf);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(AnalyzeMemberReference, OperationKind.PropertyReference, OperationKind.FieldReference);
        context.RegisterOperationAction(AnalyzeObjectCreation, OperationKind.ObjectCreation, OperationKind.AnonymousObjectCreation);
        context.RegisterOperationAction(AnalyzeArrayCreation, OperationKind.ArrayCreation);
        context.RegisterOperationAction(AnalyzeCollectionExpression, OperationKind.CollectionExpression);
        context.RegisterOperationAction(AnalyzeArgument, OperationKind.Argument);
        context.RegisterOperationAction(AnalyzeDelegateCreation, OperationKind.DelegateCreation);
        context.RegisterOperationAction(AnalyzeAnonymousFunction, OperationKind.AnonymousFunction);
        context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
        context.RegisterOperationAction(AnalyzeLocalFunction, OperationKind.LocalFunction);
        context.RegisterOperationAction(AnalyzeAwait, OperationKind.Await);
        context.RegisterOperationAction(AnalyzeThrow, OperationKind.Throw);
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || !IsDeclaredByCode(type))
        {
            return;
        }

        if (type.TypeKind == TypeKind.Class && !type.IsStatic && !GameCodeTypes.IsAttribute(type))
        {
            Report(context, type, GameCodeDescriptors.Class, type.Name);
        }
        else if (type.TypeKind == TypeKind.Delegate)
        {
            Report(context, type, GameCodeDescriptors.Delegate, $"'{type.Name}'");
        }
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (GetStateMachine(method) is { } kind)
        {
            Report(context, method, GameCodeDescriptors.StateMachine, $"The {kind} '{method.Name}'");
        }
    }

    private static void AnalyzeLocalFunction(OperationAnalysisContext context)
    {
        var method = ((ILocalFunctionOperation)context.Operation).Symbol;
        if (GetStateMachine(method) is { } kind)
        {
            Report(context, context.Operation.Syntax, GameCodeDescriptors.StateMachine, $"The {kind} '{method.Name}'");
        }
    }

    private static void AnalyzeTypeSyntax(SyntaxNodeAnalysisContext context)
    {
        var node = context.Node;
        if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax ||
            node.Parent is MemberAccessExpressionSyntax access && access.Name == node ||
            IsInUsingDirective(node) ||
            GameCodeTypes.IsInAttribute(node) ||
            node.Parent is NameEqualsSyntax or TypeConstraintSyntax or ArrayCreationExpressionSyntax ||
            GameCodeTypes.IsInObjectOverrideSignature(node) ||
            GameCodeTypes.IsConstantDeclaration(node))
        {
            return;
        }

        var type = node is ArrayTypeSyntax
            ? context.SemanticModel.GetTypeInfo(node, context.CancellationToken).Type
            : context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol as ITypeSymbol;
        if (type == null || GameCodeTypes.GetDescriptor(type) is not { } descriptor)
        {
            return;
        }

        var subject = descriptor == GameCodeDescriptors.Collection || descriptor == GameCodeDescriptors.Object
            ? type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            : ThisType;
        Report(context, node, descriptor, subject);
    }

    private static void AnalyzeLiteral(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type?.SpecialType == SpecialType.System_String && !GameCodeTypes.IsInAttribute(operation.Syntax) &&
            !GameCodeTypes.IsConstantDeclaration(operation.Syntax))
        {
            Report(context, operation.Syntax, GameCodeDescriptors.String, "This literal");
        }
    }

    private static void AnalyzeInterpolatedString(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax))
        {
            Report(context, context.Operation.Syntax, GameCodeDescriptors.String, "This interpolated string");
        }
    }

    private static void AnalyzeNameOf(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax))
        {
            Report(context, context.Operation.Syntax, GameCodeDescriptors.String, "nameof");
        }
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.ContainingNamespace?.ToDisplayString().StartsWith("System.Linq", System.StringComparison.Ordinal) == true)
        {
            Report(context, invocation.Syntax, GameCodeDescriptors.Linq, method.Name);
            return;
        }

        if (!IsFromThisAssembly(context, method) && !method.ReturnsVoid)
        {
            ReportResult(context, invocation.Syntax, method.ReturnType, method.Name);
        }
    }

    private static void AnalyzeMemberReference(OperationAnalysisContext context)
    {
        var operation = (IMemberReferenceOperation)context.Operation;
        if (!IsFromThisAssembly(context, operation.Member) && operation.Type != null && !GameCodeTypes.IsInAttribute(operation.Syntax))
        {
            ReportResult(context, operation.Syntax, operation.Type, operation.Member.Name);
        }
    }

    private static void AnalyzeObjectCreation(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type is { IsReferenceType: true } type && type.TypeKind != TypeKind.Delegate && !GameCodeTypes.IsInAttribute(operation.Syntax))
        {
            Report(context, operation.Syntax, GameCodeDescriptors.New, type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        }
    }

    private static void AnalyzeArrayCreation(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax) && !context.Operation.IsImplicit)
        {
            Report(context, context.Operation.Syntax, GameCodeDescriptors.Array, "This");
        }
    }

    private static void AnalyzeCollectionExpression(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type != null && GameCodeTypes.GetDescriptor(operation.Type) is { } descriptor && !GameCodeTypes.IsInAttribute(operation.Syntax))
        {
            Report(context, operation.Syntax, descriptor, descriptor == GameCodeDescriptors.Array ? "This collection expression" : operation.Type.Name);
        }
    }

    private static void AnalyzeArgument(OperationAnalysisContext context)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.ArgumentKind == ArgumentKind.ParamArray && !GameCodeTypes.IsInAttribute(argument.Syntax))
        {
            var name = argument.Parameter?.ContainingSymbol.Name ?? string.Empty;
            Report(context, argument.Syntax, GameCodeDescriptors.Array, $"The params argument of '{name}'");
        }
    }

    private static void AnalyzeDelegateCreation(OperationAnalysisContext context)
    {
        var target = ((IDelegateCreationOperation)context.Operation).Target;
        var subject = target is IMethodReferenceOperation reference ? $"'{reference.Method.Name}' as a delegate" : "This lambda";
        Report(context, context.Operation.Syntax, GameCodeDescriptors.Delegate, subject);
    }

    private static void AnalyzeAnonymousFunction(OperationAnalysisContext context)
    {
        if (context.Operation.Parent is not IDelegateCreationOperation)
        {
            Report(context, context.Operation.Syntax, GameCodeDescriptors.Delegate, "This lambda");
        }
    }

    private static void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.GetConversion().IsBoxing && conversion.Operand.Type is { } from && conversion.Type is { } to &&
            !GameCodeTypes.IsInAttribute(conversion.Syntax))
        {
            Report(
                context,
                conversion.Operand.Syntax,
                GameCodeDescriptors.Boxing,
                from.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                to.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        }
    }

    private static void AnalyzeAwait(OperationAnalysisContext context)
    {
        Report(context, context.Operation.Syntax, GameCodeDescriptors.StateMachine, "This await");
    }

    private static void AnalyzeThrow(OperationAnalysisContext context)
    {
        Report(context, context.Operation.Syntax, GameCodeDescriptors.Throw);
    }

    private static void ReportResult(
        OperationAnalysisContext context,
        SyntaxNode node,
        ITypeSymbol type,
        string member)
    {
        if (GameCodeTypes.GetDescriptor(type) is not { } descriptor)
        {
            return;
        }

        var subject = descriptor == GameCodeDescriptors.Collection || descriptor == GameCodeDescriptors.Object
            ? type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            : $"What '{member}' gives";
        Report(context, node, descriptor, subject);
    }

    private static string? GetStateMachine(IMethodSymbol method)
    {
        if (method.IsAsync)
        {
            return "async method";
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (IsIterator(reference.GetSyntax()))
            {
                return "iterator";
            }
        }

        return null;
    }

    private static bool IsIterator(SyntaxNode function)
    {
        foreach (var child in function.ChildNodes())
        {
            foreach (var node in child.DescendantNodesAndSelf(static x => x is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)))
            {
                if (node is YieldStatementSyntax)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsFromThisAssembly(OperationAnalysisContext context, ISymbol symbol)
    {
        return SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, context.Compilation.Assembly);
    }

    private static bool IsDeclaredByCode(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInUsingDirective(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            if (current is UsingDirectiveSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static void Report(
        SymbolAnalysisContext context,
        ISymbol symbol,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        foreach (var location in symbol.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, location, arguments));
            }
        }
    }

    private static void Report(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        context.ReportDiagnostic(Diagnostic.Create(descriptor, node.GetLocation(), arguments));
    }

    private static void Report(
        OperationAnalysisContext context,
        SyntaxNode node,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        context.ReportDiagnostic(Diagnostic.Create(descriptor, node.GetLocation(), arguments));
    }
}
