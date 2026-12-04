// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     The code in a shader's functions, from Roslyn's operations: the statements and expressions after the compiler worked out what they
///     mean, with each conversion that C# does by itself.
/// </summary>
internal sealed partial class ShaderTranslator
{
    // HLSL's keywords and functions that a C# variable could be called, as a whole line of HLSL could mean something else then
    private static readonly HashSet<string> ReservedNames = new(
        """
        abs all any asfloat asint asm asuint atan bool buffer cbuffer centroid clamp clip column_major compile cos cross ddx ddy degrees
        determinant discard distance dot double exp export exp2 extern floor fmod frac fwidth globallycoupled groupshared half inline inout
        length lerp line lineadj linear log log2 matrix max min mul nointerpolation noperspective normalize numthreads out packoffset pass
        pixelfragment point pow precise radians register reflect refract row_major rsqrt sample sampler saturate self shared sign sin sincos
        smoothstep snorm sqrt static step string tan tbuffer technique texture transpose triangle triangleadj trunc uniform unorm unsigned
        vector vertexfragment volatile SamplerState Texture2D Texture2DArray TextureCube ByteAddressBuffer RWByteAddressBuffer RWTexture2D
        storage_address
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries),
        StringComparer.Ordinal);

    // The functions of .NET that are one function in HLSL. Those of Shader have [Hlsl]
    private static readonly Dictionary<string, string> MathFunctions = new(StringComparer.Ordinal)
    {
        ["Abs"] = "abs",
        ["Acos"] = "acos",
        ["Asin"] = "asin",
        ["Atan"] = "atan",
        ["Atan2"] = "atan2",
        ["Ceiling"] = "ceil",
        ["Cos"] = "cos",
        ["Exp"] = "exp",
        ["Floor"] = "floor",
        ["Log2"] = "log2",
        ["Max"] = "max",
        ["Min"] = "min",
        ["Pow"] = "pow",
        ["Sin"] = "sin",
        ["Sqrt"] = "sqrt",
        ["Tan"] = "tan",
        ["Truncate"] = "trunc"
    };

    private static readonly Dictionary<string, string> VectorFunctions = new(StringComparer.Ordinal)
    {
        ["Abs"] = "abs",
        ["Clamp"] = "clamp",
        ["Cos"] = "cos",
        ["Cross"] = "cross",
        ["Distance"] = "distance",
        ["Dot"] = "dot",
        ["Exp"] = "exp",
        ["Length"] = "length",
        ["Lerp"] = "lerp",
        ["Log2"] = "log2",
        ["Max"] = "max",
        ["Min"] = "min",
        ["Normalize"] = "normalize",
        ["Reflect"] = "reflect",
        ["Sin"] = "sin",
        ["SquareRoot"] = "sqrt",
        ["Truncate"] = "trunc"
    };

    // What a method of a struct calls the struct. It's in ReservedNames, so nothing else has this name
    private const string Self = "self";

    // Where in a storage buffer a statement writes. It's in ReservedNames too
    private const string StorageAddress = "storage_address";

    private const string Discard = "Discard";

    private const string IdentityMatrix =
        "float4x4(1.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f)";

    private IMethodSymbol _method = null!;
    private int _indentation;

    private static string EscapeName(string name)
    {
        return ReservedNames.Contains(name) ? name + "_" : name;
    }

    private static string GetFieldName(ISymbol symbol)
    {
        return EscapeName(symbol.Name);
    }

    // xyz for XYZ
    private static string GetSwizzle(string name)
    {
        return string.Concat(name.Select(char.ToLowerInvariant));
    }

    private static string GetLocalName(ISymbol symbol)
    {
        return EscapeName(symbol.Name);
    }

    private static ShaderException Error(
        DiagnosticDescriptor descriptor,
        IOperation operation,
        string message)
    {
        return new ShaderException(descriptor, operation.Syntax.GetLocation(), message);
    }

    private static ShaderException Unsupported(IOperation operation)
    {
        var code = operation.Syntax.ToString();
        var line = code.Split('\n')[0].Trim();
        return Error(Diagnostics.UnsupportedCode, operation, $"a shader can't use this C#: {line}");
    }

    private static string GetOperator(BinaryOperatorKind kind, IOperation operation)
    {
        return kind switch
        {
            BinaryOperatorKind.Add => "+",
            BinaryOperatorKind.Subtract => "-",
            BinaryOperatorKind.Multiply => "*",
            BinaryOperatorKind.Divide => "/",
            BinaryOperatorKind.Remainder => "%",
            BinaryOperatorKind.LeftShift => "<<",
            BinaryOperatorKind.RightShift => ">>",
            BinaryOperatorKind.And => "&",
            BinaryOperatorKind.Or => "|",
            BinaryOperatorKind.ExclusiveOr => "^",
            BinaryOperatorKind.ConditionalAnd => "&&",
            BinaryOperatorKind.ConditionalOr => "||",
            BinaryOperatorKind.Equals => "==",
            BinaryOperatorKind.NotEquals => "!=",
            BinaryOperatorKind.LessThan => "<",
            BinaryOperatorKind.LessThanOrEqual => "<=",
            BinaryOperatorKind.GreaterThan => ">",
            BinaryOperatorKind.GreaterThanOrEqual => ">=",
            _ => throw Unsupported(operation)
        };
    }

    private static string GetLiteral(object? value, IOperation operation)
    {
        switch (value)
        {
            case bool boolean:
                return boolean ? "true" : "false";

            // The smallest one isn't a literal in HLSL: the minus isn't part of the number
            case int.MinValue:
                return "(-2147483647 - 1)";

            case int number:
                return number < 0 ? $"({number.ToString(CultureInfo.InvariantCulture)})" : number.ToString(CultureInfo.InvariantCulture);

            case uint number:
                return number.ToString(CultureInfo.InvariantCulture) + "u";

            case float number when float.IsNaN(number) || float.IsInfinity(number):
                return $"asfloat({BitConverter.ToUInt32(BitConverter.GetBytes(number), 0).ToString(CultureInfo.InvariantCulture)}u)";

            case float number:
                var text = number.ToString("R", CultureInfo.InvariantCulture);
                text = text.IndexOfAny(['.', 'E']) >= 0 ? text + "f" : text + ".0f";
                return text[0] == '-' ? $"({text})" : text;

            default:
                throw Error(Diagnostics.UnsupportedType, operation, operation.Type == null ? "a shader can't use this value" : GetTypeError(operation.Type));
        }
    }

    private void AddFunctionBody(IMethodSymbol method, string signature)
    {
        _method = method;
        _uses.Add(method, []);
        var syntax = method.DeclaringSyntaxReferences[0].GetSyntax();
        var operation = _compilation.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax);
        // A property like `float Area => ...` only has a block
        var block = operation is IMethodBodyOperation body ? body.BlockBody ?? body.ExpressionBody : operation as IBlockOperation;
        if (operation == null || block == null)
        {
            throw Error(Diagnostics.UnsupportedCode, method, $"{GetDisplayName(method)} has no code");
        }

        _bodies.Add(operation);
        _functions.Append(signature).Append("\n{\n");
        _indentation = 1;
        AddStatements(block.Operations);
        _functions.Append("}\n\n");
    }

    private void AddStatements(IEnumerable<IOperation> operations)
    {
        foreach (var operation in operations)
        {
            AddStatement(operation);
        }
    }

    // The HLSL compiler's errors are for lines of the C# with this
    private void AddLine(IOperation operation, string line)
    {
        var position = operation.Syntax.GetLocation().GetLineSpan();
        _functions.Append($"#line {position.StartLinePosition.Line + 1} \"{position.Path.Replace('\\', '/')}\"\n");
        AddLine(line);
    }

    private void AddLine(string line)
    {
        _functions.Append(' ', _indentation * 4).Append(line).Append('\n');
    }

    private void AddBlock(IOperation operation)
    {
        AddLine("{");
        _indentation++;
        AddStatement(operation);
        _indentation--;
        AddLine("}");
    }

    private void AddStatement(IOperation operation)
    {
        switch (operation)
        {
            // Braces, because C# can have the same name in two blocks that follow each other
            case IBlockOperation block when block.Syntax.Parent is { } parent && parent.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.Block):
                AddLine("{");
                _indentation++;
                AddStatements(block.Operations);
                _indentation--;
                AddLine("}");
                break;

            case IBlockOperation block:
                AddStatements(block.Operations);
                break;

            case IVariableDeclarationGroupOperation or IVariableDeclarationOperation:
                foreach (var declaration in GetDeclarations(operation))
                {
                    AddLine(operation, declaration + ";");
                }

                break;

            case IExpressionStatementOperation { Operation: IAssignmentOperation { Target: IPropertyReferenceOperation target } assignment } when IsStorageItem(target):
                AddStorageAssignment(assignment, target, GetNewItem(assignment, target));
                break;

            case IExpressionStatementOperation { Operation: IIncrementOrDecrementOperation { IsLifted: false, OperatorMethod: null, Target: IPropertyReferenceOperation target } increment }
                when IsStorageItem(target):
                AddStorageAssignment(increment, target, $"{GetStorageItem(target, StorageAddress)} {(increment.Kind == OperationKind.Increment ? "+" : "-")} 1");
                break;

            case IExpressionStatementOperation statement:
                AddLine(statement, GetExpression(statement.Operation) + ";");
                break;

            case IConditionalOperation condition:
                AddLine(condition, $"if ({GetExpression(condition.Condition)})");
                AddBlock(condition.WhenTrue);
                if (condition.WhenFalse != null)
                {
                    AddLine("else");
                    AddBlock(condition.WhenFalse);
                }

                break;

            case IForLoopOperation loop:
                AddLine("{");
                _indentation++;
                AddStatements(loop.Before);
                var bottom = loop.AtLoopBottom.Select(item => GetExpression(item is IExpressionStatementOperation expression ? expression.Operation : item));
                AddLine(loop, $"for (; {(loop.Condition == null ? "true" : GetExpression(loop.Condition))}; {string.Join(", ", bottom)})");
                AddBlock(loop.Body);
                _indentation--;
                AddLine("}");
                break;

            case IWhileLoopOperation { Condition: not null, ConditionIsUntil: false } loop:
                var loopCondition = GetExpression(loop.Condition);
                if (loop.ConditionIsTop)
                {
                    AddLine(loop, $"while ({loopCondition})");
                    AddBlock(loop.Body);
                }
                else
                {
                    AddLine(loop, "do");
                    AddBlock(loop.Body);
                    AddLine($"while ({loopCondition});");
                }

                break;

            case IBranchOperation { BranchKind: BranchKind.Break }:
                AddLine(operation, "break;");
                break;

            case IBranchOperation { BranchKind: BranchKind.Continue }:
                AddLine(operation, "continue;");
                break;

            // C# adds the last one at the end of a function that returns nothing
            case IReturnOperation { ReturnedValue: null }:
                AddLine("return;");
                break;

            case IReturnOperation { ReturnedValue: { } value }:
                AddLine(operation, $"return {GetExpression(value)};");
                break;

            case IEmptyOperation:
                break;

            default:
                throw Unsupported(operation);
        }
    }

    private IEnumerable<string> GetDeclarations(IOperation operation)
    {
        var declarations = operation is IVariableDeclarationGroupOperation group ? group.Declarations : [(IVariableDeclarationOperation)operation];
        foreach (var declarator in declarations.SelectMany(declaration => declaration.Declarators))
        {
            var local = declarator.Symbol;
            if (local.IsConst)
            {
                // Where it's used, it's its value
                continue;
            }

            if (local.RefKind != RefKind.None)
            {
                throw Unsupported(operation);
            }

            var type = GetTypeName(local.Type, declarator);
            var initializer = declarator.GetVariableInitializer();
            yield return initializer == null ? $"{type} {GetLocalName(local)}" : $"{type} {GetLocalName(local)} = {GetExpression(initializer.Value)}";
        }
    }

    private string GetTypeName(ITypeSymbol? type, IOperation operation)
    {
        return type == null
            ? throw Unsupported(operation)
            : TryGetTypeName(type) ?? throw Error(GetTypeErrorKind(type), operation, GetTypeError(type));
    }

    // In parentheses when it has operators, so the order is always that of C#
    private string GetExpression(IOperation operation)
    {
        if (operation.ConstantValue is { HasValue: true } constant)
        {
            return GetLiteral(constant.Value, operation);
        }

        switch (operation)
        {
            case IParenthesizedOperation parenthesized:
                return GetExpression(parenthesized.Operand);

            case IConversionOperation { OperatorMethod: null } conversion:
                var operand = GetExpression(conversion.Operand);
                return SymbolEqualityComparer.Default.Equals(conversion.Type, conversion.Operand.Type)
                    ? operand
                    : $"(({GetTypeName(conversion.Type, conversion)})({operand}))";

            case ILocalReferenceOperation local:
                return GetLocalName(local.Local);

            // GetResource is for where one can be
            case IParameterReferenceOperation parameter when IsResource(parameter.Parameter.Type):
                throw Error(Diagnostics.ResourceAsValue, parameter, GetTypeError(parameter.Parameter.Type));

            case IParameterReferenceOperation parameter when _uniformStages.ContainsKey(parameter.Parameter):
                _uses[_method].Add((parameter.Parameter, parameter.Syntax.GetLocation()));
                return GetBuiltInType(parameter.Parameter.Type) != null
                    ? _globalNames[parameter.Parameter]
                    : GetUniforms(parameter.Parameter);

            case IParameterReferenceOperation parameter:
                return GetLocalName(parameter.Parameter);

            case IInstanceReferenceOperation when IsInStruct():
                return Self;

            case IFieldReferenceOperation field:
                return GetField(field);

            case IPropertyReferenceOperation property:
                return GetProperty(property);

            case IInvocationOperation invocation:
                return GetInvocation(invocation);

            case IObjectCreationOperation creation:
                return GetCreation(creation);

            case IDefaultValueOperation:
                return $"(({GetTypeName(operation.Type, operation)})0)";

            case IBinaryOperation binary when IsOperatorSupported(binary.OperatorMethod) && !binary.IsLifted:
                return GetBinary(binary);

            case IUnaryOperation unary when IsOperatorSupported(unary.OperatorMethod) && !unary.IsLifted:
                var unaryOperator = unary.OperatorKind switch
                {
                    UnaryOperatorKind.Minus => "-",
                    UnaryOperatorKind.Plus => "+",
                    UnaryOperatorKind.Not => "!",
                    UnaryOperatorKind.BitwiseNegation => "~",
                    _ => throw Unsupported(unary)
                };
                return $"({unaryOperator}{GetExpression(unary.Operand)})";

            case IConditionalOperation { WhenFalse: not null } condition:
                GetTypeName(condition.Type, condition);
                return $"({GetExpression(condition.Condition)} ? {GetExpression(condition.WhenTrue)} : {GetExpression(condition.WhenFalse)})";

            // HLSL would give a value to both sides in another order than C#, so only as a statement
            case ISimpleAssignmentOperation { IsRef: false, Parent: IExpressionStatementOperation or IForLoopOperation } assignment:
                return $"{GetTarget(assignment.Target)} = {GetExpression(assignment.Value)}";

            // In HLSL, * multiplies each of the values on its own
            case ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Multiply, Parent: IExpressionStatementOperation or IForLoopOperation } assignment
                when IsMatrix(assignment.Target.Type) && IsMatrix(assignment.Value.Type):
                var matrix = GetTarget(assignment.Target);
                return $"{matrix} = mul({matrix}, {GetExpression(assignment.Value)})";

            case ICompoundAssignmentOperation { IsLifted: false, Parent: IExpressionStatementOperation or IForLoopOperation } assignment
                when IsOperatorSupported(assignment.OperatorMethod):
                return $"{GetTarget(assignment.Target)} {GetOperator(assignment.OperatorKind, assignment)}= {GetExpression(assignment.Value)}";

            case IIncrementOrDecrementOperation { IsLifted: false, OperatorMethod: null, Parent: IExpressionStatementOperation or IForLoopOperation } increment:
                return GetTarget(increment.Target) + (increment.Kind == OperationKind.Increment ? "++" : "--");

            default:
                throw Unsupported(operation);
        }
    }

    // What gets a value. A method of a struct has a copy of it in HLSL, so changing that wouldn't change the struct
    private string GetTarget(IOperation target)
    {
        var root = target;
        while (root is IFieldReferenceOperation { Instance: not null } or IPropertyReferenceOperation { Instance: not null })
        {
            root = root is IFieldReferenceOperation field ? field.Instance! : ((IPropertyReferenceOperation)root).Instance!;
        }

        if (root is IInstanceReferenceOperation && IsInStruct())
        {
            throw Error(Diagnostics.ChangingStruct, target, $"{GetDisplayName(_method)} changes the struct that it's in: change a copy, and return that");
        }

        return target is IPropertyReferenceOperation { Property: var property } && !IsVectorOrMatrix(property.ContainingType) && !IsSwizzle(property) && !IsAutoProperty(property)
            ? throw Unsupported(target)
            : GetExpression(target);
    }

    // The uniforms are separate values in HLSL, so this puts them in their struct
    private string GetUniforms(IParameterSymbol parameter)
    {
        var name = GetStruct(parameter.Type);
        var fields = GetFields(parameter.Type, parameter).Select(field => $"{_globalNames[parameter]}_{field.Symbol.Name}");
        return $"{GetCreatorName(name)}({string.Join(", ", fields)})";
    }

    // Whether the function is a method of a struct, and not of the shader or a static one
    private bool IsInStruct()
    {
        return _method is { IsStatic: false, ContainingType.TypeKind: TypeKind.Struct };
    }

    // A property's code is a method called get_Area
    private static string GetDisplayName(IMethodSymbol method)
    {
        return (method.AssociatedSymbol ?? method).Name;
    }

    private static bool IsOperatorSupported(IMethodSymbol? method)
    {
        return method == null || IsVectorOrMatrix(method.ContainingType);
    }

    private string GetBinary(IBinaryOperation binary)
    {
        // Only between what HLSL has, so not two strings
        GetTypeName(binary.LeftOperand.Type, binary);
        GetTypeName(binary.Type, binary);
        var left = GetExpression(binary.LeftOperand);
        var right = GetExpression(binary.RightOperand);
        // HLSL compares each of a vector's values
        if (binary.OperatorMethod != null && binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals && IsVectorOrMatrix(binary.LeftOperand.Type))
        {
            return binary.OperatorKind == BinaryOperatorKind.Equals ? $"all({left} == {right})" : $"any({left} != {right})";
        }

        // In HLSL, * multiplies each of the values on its own
        return binary.OperatorKind == BinaryOperatorKind.Multiply && IsMatrix(binary.LeftOperand.Type) && IsMatrix(binary.RightOperand.Type)
            ? $"mul({left}, {right})"
            : $"({left} {GetOperator(binary.OperatorKind, binary)} {right})";
    }

    private string GetField(IFieldReferenceOperation field)
    {
        if (field.Field.IsStatic)
        {
            return GetConstant(field);
        }

        return GetMember(field.Instance, field.Field, field);
    }

    private string GetProperty(IPropertyReferenceOperation property)
    {
        var symbol = property.Property;
        if (IsTexture(symbol.ContainingType))
        {
            throw Error(Diagnostics.ResourceAsValue, property, $"a shader can't use a texture's {symbol.Name}: it's for running the shader on the CPU");
        }

        if (IsStorageBuffer(symbol.ContainingType))
        {
            return GetStorageItem(property);
        }

        if (IsMatrix(symbol.ContainingType))
        {
            return GetMatrixProperty(property);
        }

        if (IsVectorOrMatrix(symbol.ContainingType))
        {
            var type = GetTypeName(property.Type, property);
            return (symbol.IsStatic, symbol.IsIndexer, symbol.Name) switch
            {
                (false, true, _) => $"{GetExpression(property.Instance!)}[{GetExpression(property.Arguments[0].Value)}]",
                (false, _, "X" or "Y" or "Z" or "W") => $"{GetExpression(property.Instance!)}.{GetSwizzle(symbol.Name)}",
                (true, _, "Zero") => $"(({type})0)",
                (true, _, "One") => $"(({type})1)",
                (true, _, "UnitX" or "UnitY" or "UnitZ" or "UnitW") => GetUnit(type, symbol.Name[symbol.Name.Length - 1]),
                _ => throw Unsupported(property)
            };
        }

        if (IsSwizzle(symbol))
        {
            return $"{GetExpression(property.Instance!)}.{GetSwizzle(symbol.Name)}";
        }

        if (!symbol.IsStatic && IsAutoProperty(symbol))
        {
            return GetMember(property.Instance, symbol, property);
        }

        // One with code
        return GetBackingField(symbol) == null && !symbol.IsIndexer && symbol.GetMethod is { } getter
            ? GetCall(getter, property.Instance, [], property)
            : throw Unsupported(property);
    }

    private static bool IsStorageItem(IPropertyReferenceOperation property)
    {
        return IsStorageBuffer(property.Property.ContainingType) && property is { Property.IsIndexer: true, Instance: not null };
    }

    private string GetStorageItem(IPropertyReferenceOperation property, string? address = null)
    {
        if (!IsStorageItem(property))
        {
            throw Unsupported(property);
        }

        var bufferType = property.Property.ContainingType;
        var buffer = GetResource(property.Instance!, out var parameter);
        address ??= GetStorageAddress(property, parameter);
        return $"{GetLoader(bufferType.TypeArguments[0], parameter, GetBufferType(bufferType))}({buffer}, {address})";
    }

    private string GetStorageAddress(IPropertyReferenceOperation property, IParameterSymbol parameter)
    {
        var index = GetExpression(property.Arguments[0].Value);
        var size = GetStorageSize(property.Property.ContainingType.TypeArguments[0], parameter);
        return $"((uint)({index})) * {size}u";
    }

    // What an assignment to an item of a storage buffer writes
    private string GetNewItem(IAssignmentOperation assignment, IPropertyReferenceOperation target)
    {
        var value = GetExpression(assignment.Value);
        switch (assignment)
        {
            case ISimpleAssignmentOperation { IsRef: false }:
                return value;

            // In HLSL, * multiplies each of the values on its own
            case ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Multiply } when IsMatrix(target.Type) && IsMatrix(assignment.Value.Type):
                return $"mul({GetStorageItem(target, StorageAddress)}, {value})";

            case ICompoundAssignmentOperation { IsLifted: false } compound when IsOperatorSupported(compound.OperatorMethod):
                return $"{GetStorageItem(target, StorageAddress)} {GetOperator(compound.OperatorKind, compound)} {value}";

            default:
                throw Unsupported(assignment);
        }
    }

    // The address first and only once, as C# has it: the index can be a function that writes too
    private void AddStorageAssignment(
        IOperation assignment,
        IPropertyReferenceOperation target,
        string value)
    {
        var type = target.Property.ContainingType.TypeArguments[0];
        var buffer = GetResource(target.Instance!, out var parameter);
        AddLine("{");
        _indentation++;
        AddLine(assignment, $"uint {StorageAddress} = {GetStorageAddress(target, parameter)};");
        AddLine(assignment, $"{GetStorer(type, parameter)}({buffer}, {StorageAddress}, {value});");
        _indentation--;
        AddLine("}");
    }

    // Rows are the same in HLSL: matrix[0] is the first one
    private string GetMatrixProperty(IPropertyReferenceOperation property)
    {
        var symbol = property.Property;
        if (symbol.Name == "Identity")
        {
            return IdentityMatrix;
        }

        var matrix = GetExpression(property.Instance!);
        return symbol.Name switch
        {
            _ when symbol.IsIndexer => matrix + string.Concat(property.Arguments.Select(argument => $"[{GetExpression(argument.Value)}]")),
            "X" or "Y" or "Z" or "W" => $"{matrix}[{"XYZW".IndexOf(symbol.Name, StringComparison.Ordinal)}]",
            "Translation" => $"{matrix}[3].xyz",
            _ => throw Unsupported(property)
        };
    }

    // An extension's properties are in a type of their own, in the class
    private static bool IsSwizzle(IPropertySymbol property)
    {
        return property.ContainingAssembly.Name == "Assetyard.Shaders" && IsSwizzles(property.ContainingType);

        static bool IsSwizzles(INamedTypeSymbol? type)
        {
            return type != null && (type.Name == "Swizzles" || IsSwizzles(type.ContainingType));
        }
    }

    private static string GetUnit(string type, char axis)
    {
        var values = "XYZW".Take(type[type.Length - 1] - '0').Select(item => item == axis ? "1.0f" : "0.0f");
        return $"{type}({string.Join(", ", values)})";
    }

    // Only a field, so not `get => field * 2`
    private static bool IsAutoProperty(IPropertySymbol property)
    {
        return GetBackingField(property) != null && new[] { property.GetMethod, property.SetMethod }.All(accessor =>
            accessor?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is
                not (Microsoft.CodeAnalysis.CSharp.Syntax.ArrowExpressionClauseSyntax or
                Microsoft.CodeAnalysis.CSharp.Syntax.AccessorDeclarationSyntax { Body: not null } or
                Microsoft.CodeAnalysis.CSharp.Syntax.AccessorDeclarationSyntax { ExpressionBody: not null }));
    }

    private static IFieldSymbol? GetBackingField(IPropertySymbol property)
    {
        return property.ContainingType.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property));
    }

    private string GetMember(
        IOperation? instance,
        ISymbol member,
        IOperation operation)
    {
        if (instance is IParameterReferenceOperation parameter && _uniformStages.ContainsKey(parameter.Parameter) && GetBuiltInType(parameter.Parameter.Type) == null)
        {
            _uses[_method].Add((parameter.Parameter, operation.Syntax.GetLocation()));
            return $"{_globalNames[parameter.Parameter]}_{member.Name}";
        }

        if (instance is null || (instance is IInstanceReferenceOperation && !IsInStruct()))
        {
            throw Error(Diagnostics.ChangingField, operation, $"a shader has no fields of its own: make {member.Name} a constant, or a parameter of its constructor for uniforms");
        }

        // M11 is in the first row and column, as _11 in HLSL
        if (IsMatrix(member.ContainingType))
        {
            return $"{GetExpression(instance)}._{member.Name.Substring(1)}";
        }

        // A vector's X, Y, Z and W
        return IsVectorOrMatrix(member.ContainingType)
            ? $"{GetExpression(instance)}.{GetSwizzle(member.Name)}"
            : $"{GetExpression(instance)}.{GetFieldName(member)}";
    }

    // static readonly, with a value that doesn't change
    private string GetConstant(IFieldReferenceOperation reference)
    {
        var field = reference.Field;
        if (_globalNames.TryGetValue(field, out var name))
        {
            return name;
        }

        if (!field.IsReadOnly || field.DeclaringSyntaxReferences.Length == 0 ||
            field.DeclaringSyntaxReferences[0].GetSyntax() is not Microsoft.CodeAnalysis.CSharp.Syntax.VariableDeclaratorSyntax { Initializer: { } initializer })
        {
            throw Error(Diagnostics.ChangingField, reference, $"a shader can only use static fields that are readonly and have their value where they're declared: {field.Name}");
        }

        var value = _compilation.GetSemanticModel(initializer.SyntaxTree).GetOperation(initializer.Value) ?? throw Unsupported(reference);
        // Any constants in it are added before this one
        var expression = GetExpression(value);
        if (!SymbolEqualityComparer.Default.Equals(value.Type, field.Type))
        {
            expression = $"(({GetTypeName(field.Type, reference)})({expression}))";
        }

        name = GetGlobalName(field, field.Name);
        _constants.Append($"static const {GetTypeName(field.Type, reference)} {name} = {expression};\n");
        return name;
    }

    private string GetInvocation(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        // Named arguments can be in another order
        if (invocation.Arguments.Any(argument => argument.Value is IDeclarationExpressionOperation))
        {
            throw Unsupported(invocation);
        }

        var arguments = invocation.Arguments
            .OrderBy(argument => argument.Parameter!.Ordinal)
            .Select(GetArgument)
            .ToList();
        if (IsTexture(method.ContainingType))
        {
            var texture = invocation.Instance == null ? throw Unsupported(invocation) : GetResource(invocation.Instance);
            _uses[_method].Add((method, invocation.Syntax.GetLocation()));
            if (IsTextureArray(method.ContainingType))
            {
                // HLSL has the position and the layer in one vector
                arguments = [$"float3({arguments[0]}, (float)({arguments[1]}))", .. arguments.Skip(2)];
            }

            return $"{texture}.{GetHlslName(method, invocation)}({string.Join(", ", arguments.Prepend(GetSamplerName(texture)))})";
        }

        if (IsStorageTexture(method.ContainingType))
        {
            return method.Name == "Read" && invocation.Instance != null ? $"{GetResource(invocation.Instance)}[{arguments[0]}]" : throw Unsupported(invocation);
        }

        if (IsWritableTexture(method.ContainingType))
        {
            if (method.Name != "Write" || invocation.Instance == null)
            {
                throw Error(Diagnostics.ResourceAsValue, invocation, $"a shader can't use {method.Name} of a texture that it writes: it's for running the shader on the CPU");
            }

            return $"{GetTextureWriter()}({string.Join(", ", arguments.Prepend(GetResource(invocation.Instance)))})";
        }

        if (IsLibraryType(method.ContainingType, ShaderClass))
        {
            _uses[_method].Add((method, invocation.Syntax.GetLocation()));
            if (method.Name == Discard)
            {
                // The same as HLSL's discard, which is a statement and not a function
                return "clip(-1.0f)";
            }

            return $"{GetHlslName(method, invocation)}({string.Join(", ", arguments)})";
        }

        if (method.ContainingType.ToDisplayString() is "System.MathF" or "System.Math")
        {
            GetTypeName(invocation.Type, invocation);
            return MathFunctions.TryGetValue(method.Name, out var name) ? $"{name}({string.Join(", ", arguments)})" : throw Unsupported(invocation);
        }

        if (IsVectorOrMatrix(method.ContainingType))
        {
            GetTypeName(invocation.Type, invocation);
            if (!method.IsStatic)
            {
                arguments.Insert(0, GetExpression(invocation.Instance!));
            }

            if (IsMatrix(method.ContainingType))
            {
                return GetMatrixFunction(method, arguments) ?? throw Unsupported(invocation);
            }

            return (method.Name, arguments.Count) switch
            {
                ("Transform" or "TransformNormal", 2) when IsMatrix(method.Parameters[1].Type) => GetTransform(method, arguments[0], arguments[1]),
                ("LengthSquared", 1) => $"dot({arguments[0]}, {arguments[0]})",
                // Vector2's, which HLSL doesn't have
                ("Cross", 2) when method.ContainingType.Name != "Vector3" => throw Unsupported(invocation),
                _ when VectorFunctions.TryGetValue(method.Name, out var name) => $"{name}({string.Join(", ", arguments)})",
                _ => throw Unsupported(invocation)
            };
        }

        return GetCall(method, invocation.Instance, arguments, invocation);
    }

    private string GetArgument(IArgumentOperation argument)
    {
        if (IsTexture(argument.Parameter!.Type))
        {
            var texture = GetResource(argument.Value);
            return $"{texture}, {GetSamplerName(texture)}";
        }

        if (IsStorageTexture(argument.Parameter.Type) || IsWritableTexture(argument.Parameter.Type) || IsStorageBuffer(argument.Parameter.Type))
        {
            return GetResource(argument.Value);
        }

        return argument.Parameter.RefKind is RefKind.Ref or RefKind.Out ? GetTarget(argument.Value) : GetExpression(argument.Value);
    }

    // The name of a parameter: GPUs can't choose a texture or buffer while the shader runs
    private string GetResource(IOperation operation)
    {
        return GetResource(operation, out _);
    }

    private string GetResource(IOperation operation, out IParameterSymbol parameter)
    {
        while (operation is IParenthesizedOperation parenthesized)
        {
            operation = parenthesized.Operand;
        }

        if (operation is not IParameterReferenceOperation reference)
        {
            throw Error(Diagnostics.ResourceAsValue, operation, "a texture or storage buffer can only be a parameter of the shader's constructor, or of a function");
        }

        parameter = reference.Parameter;
        if (!_resourceStages.ContainsKey(parameter))
        {
            return GetLocalName(parameter);
        }

        _uses[_method].Add((parameter, operation.Syntax.GetLocation()));
        return _globalNames[parameter];
    }

    // What [Hlsl] says
    private static string GetHlslName(IMethodSymbol method, IOperation operation)
    {
        var attribute = method.GetAttributes().FirstOrDefault(attribute => IsLibraryType(attribute.AttributeClass, "HlslAttribute"));
        return attribute?.ConstructorArguments[0].Value as string ?? throw Unsupported(operation);
    }

    // .NET's vectors are rows: they're on the left of the matrix
    private static string GetTransform(
        IMethodSymbol method,
        string vector,
        string matrix)
    {
        // A position is moved by the matrix, and a direction isn't
        var w = method.Name == "Transform" ? "1.0f" : "0.0f";
        var row = method.Parameters[0].Type.Name switch
        {
            "Vector2" => $"float4({vector}, 0.0f, {w})",
            "Vector3" => $"float4({vector}, {w})",
            _ => vector
        };
        var result = $"mul({row}, {matrix})";
        return method.ReturnType.Name switch
        {
            "Vector2" => result + ".xy",
            "Vector3" => result + ".xyz",
            _ => result
        };
    }

    private static string? GetMatrixFunction(IMethodSymbol method, List<string> arguments)
    {
        return method.Name switch
        {
            "Multiply" when IsMatrix(method.Parameters[1].Type) => $"mul({arguments[0]}, {arguments[1]})",
            "Multiply" => $"({arguments[0]} * {arguments[1]})",
            "Transpose" => $"transpose({arguments[0]})",
            "GetDeterminant" => $"determinant({arguments[0]})",
            "GetRow" => $"{arguments[0]}[{arguments[1]}]",
            "GetElement" => $"{arguments[0]}[{arguments[1]}][{arguments[2]}]",
            _ => null
        };
    }

    // Of a function in the shader's own code
    private string GetCall(
        IMethodSymbol method,
        IOperation? instance,
        List<string> arguments,
        IOperation operation)
    {
        var isOfStruct = !method.IsStatic && IsStruct(method.ContainingType);
        if (method is not { MethodKind: MethodKind.Ordinary or MethodKind.PropertyGet, IsGenericMethod: false, IsImplicitlyDeclared: false } ||
            method.DeclaringSyntaxReferences.Length == 0 ||
            (!method.IsStatic && !isOfStruct && instance is not IInstanceReferenceOperation))
        {
            throw Unsupported(operation);
        }

        if (isOfStruct)
        {
            arguments.Insert(0, GetExpression(instance!));
        }

        if (!_globalNames.ContainsKey(method))
        {
            var name = GetDisplayName(method);
            GetGlobalName(method, isOfStruct ? $"{method.ContainingType.Name}_{name}" : name);
            _pendingMethods.Enqueue(method);
        }

        _uses[_method].Add((method, operation.Syntax.GetLocation()));
        return $"{_globalNames[method]}({string.Join(", ", arguments)})";
    }

    private string GetCreation(IObjectCreationOperation creation)
    {
        var type = GetTypeName(creation.Type, creation);
        var arguments = creation.Arguments.OrderBy(argument => argument.Parameter!.Ordinal).ToList();
        if (GetBuiltInType(creation.Type!) != null)
        {
            if (creation.Initializer != null || arguments.Any(argument => GetBuiltInType(argument.Parameter!.Type) == null))
            {
                throw Unsupported(creation);
            }

            return arguments.Count switch
            {
                0 => $"(({type})0)",
                // The same value for each, which isn't a constructor in HLSL
                1 => $"(({type})({GetExpression(arguments[0].Value)}))",
                _ => $"{type}({string.Join(", ", arguments.Select(argument => GetExpression(argument.Value)))})"
            };
        }

        // The parameters of a struct are its fields then, with the same names
        var fields = GetFields(creation.Type!, _method);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var argument in arguments)
        {
            if (creation.Constructor!.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not Microsoft.CodeAnalysis.CSharp.Syntax.RecordDeclarationSyntax ||
                fields.All(field => field.Symbol.Name != argument.Parameter!.Name))
            {
                throw Error(Diagnostics.UnsupportedStruct, creation, "a shader can only use the constructor of a record struct: set the fields of others in braces");
            }

            values[argument.Parameter!.Name] = GetExpression(argument.Value);
        }

        foreach (var initializer in creation.Initializer?.Initializers ?? [])
        {
            var target = (initializer as ISimpleAssignmentOperation)?.Target;
            var member = target switch
            {
                IFieldReferenceOperation { Instance: IInstanceReferenceOperation } field => field.Field,
                IPropertyReferenceOperation { Instance: IInstanceReferenceOperation } property => (ISymbol)property.Property,
                _ => throw Unsupported(initializer)
            };
            values[member.Name] = GetExpression(((ISimpleAssignmentOperation)initializer).Value);
        }

        var fieldValues = fields.Select(field => values.TryGetValue(field.Symbol.Name, out var value) ? value : $"(({GetTypeName(field.Type, creation)})0)");
        return $"{GetCreatorName(type)}({string.Join(", ", fieldValues)})";
    }
}
