// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     Finds code that works but is hard to read: calculations that should be several steps with names.
/// </summary>
internal static class ShaderReadability
{
    /// <summary>
    ///     Finds them in the code of a function.
    /// </summary>
    public static IEnumerable<Diagnostic> Check(IMethodBodyOperation body, int maximumCalculations)
    {
        foreach (var operation in body.Descendants())
        {
            if (IsStep(operation))
            {
                var count = CountCalculations(operation);
                if (count > maximumCalculations)
                {
                    yield return Diagnostic.Create(Diagnostics.TooManyCalculations, operation.Syntax.GetLocation(), count, maximumCalculations);
                }
            }

            if (operation is IConditionalOperation { Type: not null, WhenFalse: { } whenFalse } conditional &&
                (CountCalculations(conditional.WhenTrue) > 0 || CountCalculations(whenFalse) > 0))
            {
                yield return Diagnostic.Create(Diagnostics.CalculationInConditional, operation.Syntax.GetLocation());
            }
        }
    }

    // The parts of the code that are read as one thing: what a variable is, what's returned, a condition, ...
    private static bool IsStep(IOperation operation)
    {
        return operation.Parent switch
        {
            IExpressionStatementOperation or IReturnOperation or IVariableInitializerOperation => true,
            IConditionalOperation { Type: null } statement => operation == statement.Condition,
            IForLoopOperation loop => operation == loop.Condition,
            IWhileLoopOperation loop => operation == loop.Condition,
            _ => IsFieldValue(operation)
        };
    }

    // The field's name says what the value is, so `new Varyings { TexCoord = ..., Position = ... }` is a step for each of them
    private static bool IsFieldValue(IOperation operation)
    {
        return operation.Parent is ISimpleAssignmentOperation { Parent: IObjectOrCollectionInitializerOperation } assignment && operation == assignment.Value;
    }

    private static int CountCalculations(IOperation operation)
    {
        if (IsConstant(operation))
        {
            return 0;
        }

        var inside = operation.ChildOperations.Where(child => !IsFieldValue(child)).Sum(CountCalculations);
        return IsCalculation(operation) ? inside + 1 : inside;
    }

    private static bool IsCalculation(IOperation operation)
    {
        return operation is IBinaryOperation or IInvocationOperation or IConditionalOperation ||
               operation is IObjectCreationOperation { Arguments.Length: > 0 };
    }

    // `new Vector2(1, 2)` is a value, as `1` is
    private static bool IsConstant(IOperation operation)
    {
        return operation.ConstantValue.HasValue || operation switch
        {
            IObjectCreationOperation { Initializer: null } creation => creation.Arguments.All(argument => IsConstant(argument.Value)),
            IConversionOperation conversion => IsConstant(conversion.Operand),
            IParenthesizedOperation parenthesized => IsConstant(parenthesized.Operand),
            IUnaryOperation unary => IsConstant(unary.Operand),
            _ => false
        };
    }
}
