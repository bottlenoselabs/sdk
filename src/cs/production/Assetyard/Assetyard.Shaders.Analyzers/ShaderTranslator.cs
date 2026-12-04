// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     Translates a shader in C# to HLSL: its uniforms, the structs and functions that its stages use, and the stages. This part is for
///     what's declared; the other part is for the code in functions.
/// </summary>
internal sealed partial class ShaderTranslator
{
    private const string LibraryNamespace = "bottlenoselabs.Assetyard.Shaders";
    private const string ShaderClass = "Shader";
    private const string TextureClass = "Texture2D";
    private const int RegisterSize = 16;

    private readonly CSharpCompilation _compilation;
    private readonly INamedTypeSymbol _shader;

    // Each part of the HLSL, in the order it's needed
    private readonly StringBuilder _uniforms = new();
    private readonly StringBuilder _textures = new();
    private readonly StringBuilder _structs = new();
    private readonly StringBuilder _constants = new();
    private readonly StringBuilder _prototypes = new();
    private readonly StringBuilder _functions = new();

    private readonly Dictionary<ISymbol, string> _globalNames = new(SymbolEqualityComparer.Default);
    private readonly HashSet<string> _usedGlobalNames = new(StringComparer.Ordinal);
    private readonly Dictionary<ISymbol, ShaderStage> _uniformStages = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _textureParameters = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _structsWithSemantics = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _structsInProgress = new(SymbolEqualityComparer.Default);
    private readonly Queue<IMethodSymbol> _pendingMethods = new();

    private readonly List<(DiagnosticDescriptor Descriptor, Location Location, string Message)> _errors = [];
    private readonly List<IOperation> _bodies = [];

    // What each function uses, with where
    private readonly Dictionary<IMethodSymbol, List<(ISymbol Symbol, Location Location)>> _uses = new(SymbolEqualityComparer.Default);

    private ShaderTranslator(CSharpCompilation compilation, INamedTypeSymbol shader)
    {
        _compilation = compilation;
        _shader = shader;
    }

    /// <summary>
    ///     Gets the classes in a file that are shaders.
    /// </summary>
    public static IReadOnlyList<INamedTypeSymbol> FindShaders(SemanticModel model, CancellationToken cancellationToken)
    {
        return model.SyntaxTree.GetRoot(cancellationToken)
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Select(declaration => model.GetDeclaredSymbol(declaration, cancellationToken))
            .OfType<INamedTypeSymbol>()
            .Where(type => IsLibraryType(type.BaseType, ShaderClass))
            .ToList();
    }

    /// <summary>
    ///     Translates a shader, as far as that's possible: the result says what isn't.
    /// </summary>
    public static ShaderTranslation Translate(
        CSharpCompilation compilation,
        INamedTypeSymbol shader,
        string fileName)
    {
        return new ShaderTranslator(compilation, shader).TranslateShader(fileName);
    }

    private static bool IsLibraryType(ITypeSymbol? type, string name)
    {
        return type?.Name == name && type.ContainingNamespace.ToDisplayString() == LibraryNamespace;
    }

    private static bool HasAttribute(ISymbol symbol, string name)
    {
        return symbol.GetAttributes().Any(attribute => IsLibraryType(attribute.AttributeClass, name));
    }

    private static ShaderException Error(
        DiagnosticDescriptor descriptor,
        ISymbol symbol,
        string message)
    {
        return new ShaderException(descriptor, symbol.Locations.FirstOrDefault(location => location.IsInSource) ?? symbol.Locations[0], message);
    }

    // Goes on after an error, to find those of other functions too
    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (ShaderException exception)
        {
            // Two functions can use the same struct that has something wrong in it
            var error = (exception.Descriptor, exception.Location, exception.Message);
            if (!_errors.Contains(error))
            {
                _errors.Add(error);
            }
        }
    }

    private ShaderTranslation TranslateShader(string fileName)
    {
        var entryPoints = new List<(ShaderStage Stage, IMethodSymbol Method)>();
        foreach (var stage in new[] { ShaderStage.Vertex, ShaderStage.Fragment, ShaderStage.Compute })
        {
            var methods = _shader.GetMembers($"{stage}Main").OfType<IMethodSymbol>().ToList();
            if (methods.Count > 1)
            {
                Try(() => throw Error(Diagnostics.DuplicateMainFunction, methods[1], $"there's more than one {stage}Main"));
            }

            if (methods.Count > 0)
            {
                entryPoints.Add((stage, methods[0]));
                _globalNames.Add(methods[0], methods[0].Name);
            }
        }

        if (entryPoints.Count == 0)
        {
            Try(() => throw Error(Diagnostics.NoMainFunction, _shader, $"{_shader.Name} has no VertexMain or FragmentMain"));
        }

        // They have their names in HLSL, whatever else there is
        foreach (var (stage, _) in entryPoints)
        {
            _usedGlobalNames.Add($"{stage}Main");
        }

        Try(AddResources);
        var varyings = entryPoints.FirstOrDefault(entryPoint => entryPoint.Stage == ShaderStage.Vertex).Method?.ReturnType;
        foreach (var (stage, method) in entryPoints)
        {
            Try(() => AddEntryPoint(stage, method, varyings));
        }

        while (_pendingMethods.Count > 0)
        {
            var method = _pendingMethods.Dequeue();
            Try(() => AddFunction(method));
        }

        foreach (var (stage, method) in entryPoints)
        {
            Try(() => CheckUses(stage, method, [], []));
        }

        var hlsl = new StringBuilder($"// From {fileName}, by Assetyard\n");
        foreach (var part in new[] { _uniforms, _textures, _structs, _constants, _prototypes, _functions })
        {
            if (part.Length > 0)
            {
                hlsl.Append('\n').Append(part.ToString().TrimEnd('\n')).Append('\n');
            }
        }

        return new ShaderTranslation(hlsl.ToString(), _errors, [.. entryPoints.Select(entryPoint => entryPoint.Method)], _bodies);
    }

    // What the game gives to the shader: the parameters of its constructor
    private void AddResources()
    {
        if (_shader.InstanceConstructors.Length != 1)
        {
            throw Error(Diagnostics.UniformParameter, _shader, "a shader has one constructor");
        }

        var slots = new Dictionary<ShaderStage, int>();
        foreach (var parameter in _shader.InstanceConstructors[0].Parameters)
        {
            var isVertex = HasAttribute(parameter, "VertexUniformsAttribute");
            var isFragment = HasAttribute(parameter, "FragmentUniformsAttribute");
            if (IsTexture(parameter.Type))
            {
                if (isVertex || isFragment)
                {
                    throw Error(Diagnostics.UniformParameter, parameter, $"{parameter.Name} is a texture, and not uniforms: it has no attribute");
                }

                AddTexture(parameter);
                continue;
            }

            if (isVertex == isFragment)
            {
                throw Error(Diagnostics.UniformParameter, parameter, $"{parameter.Name} needs either [VertexUniforms] or [FragmentUniforms]");
            }

            var stage = isVertex ? ShaderStage.Vertex : ShaderStage.Fragment;
            slots.TryGetValue(stage, out var slot);
            slots[stage] = slot + 1;
            _uniformStages.Add(parameter, stage);
            AddUniforms(parameter, stage, slot);
        }
    }

    // SDL has the fragment stage's textures in space2, each with the sampler that has the same number
    private void AddTexture(IParameterSymbol parameter)
    {
        var slot = _textureParameters.Count;
        _textureParameters.Add(parameter);
        var name = GetGlobalName(parameter, parameter.Name);
        _usedGlobalNames.Add(GetSamplerName(name));
        _textures.Append($"Texture2D<float4> {name} : register(t{slot}, space2);\n");
        _textures.Append($"SamplerState {GetSamplerName(name)} : register(s{slot}, space2);\n");
    }

    // A cbuffer with the same layout as the C# struct, whatever that is: packoffset says where each field is
    private void AddUniforms(
        IParameterSymbol parameter,
        ShaderStage stage,
        int slot)
    {
        var name = GetGlobalName(parameter, parameter.Name);
        _uniforms.Append($"cbuffer {stage}Uniforms{slot} : register(b{slot}, space{(stage == ShaderStage.Vertex ? 1 : 3)})\n{{\n");
        if (GetBuiltInType(parameter.Type) is { } type)
        {
            AddUniform(parameter, parameter.Type, type, name, 0);
        }
        else
        {
            var offset = 0;
            foreach (var field in GetFields(parameter.Type, parameter))
            {
                var fieldType = GetBuiltInType(field.Type) ?? throw Error(Diagnostics.UniformType, field.Symbol, "a struct in a struct can't be in uniforms yet");
                AddUniform(field.Symbol, field.Type, fieldType, $"{name}_{field.Symbol.Name}", offset);
                offset += GetSize(field.Type);
            }
        }

        _uniforms.Append("};\n\n");
    }

    private void AddUniform(
        ISymbol symbol,
        ITypeSymbol type,
        string hlslType,
        string name,
        int offset)
    {
        if (type.SpecialType == SpecialType.System_Boolean)
        {
            throw Error(Diagnostics.UniformType, symbol, "a bool can't be in uniforms: use a uint");
        }

        var start = offset % RegisterSize;
        if (IsMatrix(type))
        {
            if (start != 0)
            {
                throw Error(
                    Diagnostics.UniformLayout,
                    symbol,
                    $"{symbol.Name} is a matrix at byte {offset}, and GPUs need those at a multiple of {RegisterSize} bytes: put matrices first");
            }

            // .NET has a matrix's rows one after the other in memory
            _uniforms.Append($"    row_major {hlslType} {name} : packoffset(c{offset / RegisterSize});\n");
            return;
        }

        if (start + GetSize(type) > RegisterSize)
        {
            throw Error(
                Diagnostics.UniformLayout,
                symbol,
                $"{symbol.Name} is at byte {offset} and goes across a multiple of {RegisterSize} bytes, which GPUs can't read: move it, or put a float before it");
        }

        _uniforms.Append($"    {hlslType} {name} : packoffset(c{offset / RegisterSize}.{"xyzw"[start / 4]});\n");
    }

    private void AddEntryPoint(
        ShaderStage stage,
        IMethodSymbol method,
        ITypeSymbol? varyings)
    {
        var parameters = new List<string>();
        string returnSemantic;
        if (stage == ShaderStage.Vertex)
        {
            foreach (var parameter in method.Parameters)
            {
                var name = GetLocalName(parameter);
                if (HasAttribute(parameter, "VertexIdAttribute"))
                {
                    if (parameter.Type.SpecialType != SpecialType.System_UInt32)
                    {
                        throw Error(Diagnostics.MainFunctionParameters, parameter, "[VertexId] is a uint");
                    }

                    parameters.Add($"uint {name} : SV_VertexID");
                }
                else if (IsStruct(parameter.Type))
                {
                    parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {name}");
                }
                else
                {
                    throw Error(Diagnostics.MainFunctionParameters, parameter, "VertexMain takes [VertexId], or a struct with the fields of a vertex");
                }
            }

            if (parameters.Count(parameter => !parameter.EndsWith("SV_VertexID", StringComparison.Ordinal)) > 1)
            {
                throw Error(Diagnostics.MainFunctionParameters, method, "VertexMain takes one struct with the fields of a vertex");
            }

            returnSemantic = GetVertexReturnSemantic(method);
        }
        else if (stage == ShaderStage.Fragment)
        {
            if (method.Parameters.Length > 1 ||
                (method.Parameters.Length == 1 && (!IsStruct(method.Parameters[0].Type) ||
                                                   (varyings != null && !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, varyings)))))
            {
                throw Error(Diagnostics.MainFunctionParameters, method, "FragmentMain takes the struct that VertexMain returns, or nothing");
            }

            foreach (var parameter in method.Parameters)
            {
                parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {GetLocalName(parameter)}");
            }

            if (GetBuiltInType(method.ReturnType) != "float4")
            {
                throw Error(Diagnostics.MainFunctionReturnType, method, "FragmentMain returns the color: a Vector4");
            }

            returnSemantic = " : SV_Target0";
        }
        else
        {
            throw Error(Diagnostics.ComputeShader, method, "compute shaders can't be in C# yet: write this one in HLSL");
        }

        AddFunctionBody(method, $"{GetTypeName(method.ReturnType, method)} {method.Name}({string.Join(", ", parameters)}){returnSemantic}");
    }

    private string GetVertexReturnSemantic(IMethodSymbol method)
    {
        if (GetBuiltInType(method.ReturnType) == "float4")
        {
            return " : SV_Position";
        }

        if (!IsStruct(method.ReturnType) ||
            GetFields(method.ReturnType, method).Count(field => HasAttribute(field.Symbol, "PositionAttribute")) != 1)
        {
            throw Error(Diagnostics.MainFunctionReturnType, method, "VertexMain returns a struct with one field that has [Position], or a Vector4 with only the position");
        }

        GetStructWithSemantics(method.ReturnType, method);
        return string.Empty;
    }

    private void AddFunction(IMethodSymbol method)
    {
        var parameters = method.Parameters.Select(parameter =>
        {
            if (IsTexture(parameter.Type))
            {
                var name = GetLocalName(parameter);
                return $"Texture2D<float4> {name}, SamplerState {GetSamplerName(name)}";
            }

            var modifier = parameter.RefKind switch
            {
                RefKind.Ref => "inout ",
                RefKind.Out => "out ",
                _ => string.Empty
            };
            return $"{modifier}{GetTypeName(parameter.Type, parameter)} {GetLocalName(parameter)}";
        });
        if (!method.IsStatic && IsStruct(method.ContainingType))
        {
            parameters = parameters.Prepend($"{GetTypeName(method.ContainingType, method)} {Self}");
        }

        var signature = $"{GetTypeName(method.ReturnType, method)} {_globalNames[method]}({string.Join(", ", parameters)})";
        // HLSL needs a function before what calls it
        _prototypes.Append(signature).Append(";\n");
        AddFunctionBody(method, signature);
    }

    // Goes through everything a stage calls: for uniforms of the other stage, and for functions that call themselves
    private void CheckUses(
        ShaderStage stage,
        IMethodSymbol method,
        HashSet<ISymbol> callers,
        HashSet<ISymbol> checkedMethods)
    {
        // A function with an error may not have been read
        if (!_uses.TryGetValue(method, out var uses) || !checkedMethods.Add(method))
        {
            return;
        }

        callers.Add(method);
        foreach (var (symbol, location) in uses)
        {
            if (_uniformStages.TryGetValue(symbol, out var uniformStage) && uniformStage != stage)
            {
                throw new ShaderException(Diagnostics.UniformOfOtherStage, location, $"{symbol.Name} has the uniforms of the {uniformStage} stage, and this is used in the {stage} stage");
            }

            if (_textureParameters.Contains(symbol) && stage != ShaderStage.Fragment)
            {
                throw new ShaderException(Diagnostics.TextureInVertexStage, location, $"{symbol.Name} is a texture, which only the fragment stage can use, and this is used in the {stage} stage");
            }

            if (symbol is IMethodSymbol calledMethod)
            {
                if (callers.Contains(calledMethod))
                {
                    throw new ShaderException(Diagnostics.Recursion, location, $"{GetDisplayName(calledMethod)} calls itself, which GPUs can't do");
                }

                CheckUses(stage, calledMethod, callers, checkedMethods);
            }
        }

        callers.Remove(method);
    }

    // In the order they're in memory. The fields of properties and of a record struct's parameters have those as their symbol
    private static List<(ISymbol Symbol, ITypeSymbol Type)> GetFields(ITypeSymbol type, ISymbol usedBy)
    {
        if (!IsStruct(type))
        {
            throw Error(Diagnostics.UnsupportedType, usedBy, $"a shader can't use {type.ToDisplayString()}");
        }

        if (type.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "StructLayoutAttribute" &&
                                                  (attribute.ConstructorArguments.FirstOrDefault().Value is not 0 || attribute.NamedArguments.Length > 0)))
        {
            throw Error(Diagnostics.UnsupportedStruct, type, "a struct in a shader can't have a layout of its own");
        }

        return type.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => !field.IsStatic)
            .Select(field => (field.AssociatedSymbol ?? field, field.Type))
            .ToList();
    }

    private static bool IsStruct(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { TypeKind: TypeKind.Struct, IsGenericType: false } && type.Locations.Any(location => location.IsInSource);
    }

    private static int GetSize(ITypeSymbol type)
    {
        return type.Name switch
        {
            "Vector2" => 8,
            "Vector3" => 12,
            "Vector4" => 16,
            "Matrix4x4" => 64,
            _ => 4
        };
    }

    private static string? GetBuiltInType(ITypeSymbol type)
    {
        return type.SpecialType switch
        {
            SpecialType.System_Single => "float",
            SpecialType.System_Int32 => "int",
            SpecialType.System_UInt32 => "uint",
            SpecialType.System_Boolean => "bool",
            _ => IsNumericsType(type)
                ? type.Name switch
                {
                    "Vector2" => "float2",
                    "Vector3" => "float3",
                    "Vector4" => "float4",
                    "Matrix4x4" => "float4x4",
                    _ => null
                }
                : null
        };
    }

    private static bool IsTexture(ITypeSymbol? type)
    {
        return IsLibraryType(type, TextureClass);
    }

    private static bool IsMatrix(ITypeSymbol? type)
    {
        return IsNumericsType(type) && type!.Name == "Matrix4x4";
    }

    private static bool IsNumericsType(ITypeSymbol? type)
    {
        return type?.ContainingNamespace?.ToDisplayString() == "System.Numerics";
    }

    private string GetTypeName(ITypeSymbol type, ISymbol usedBy)
    {
        return TryGetTypeName(type) ?? throw Error(GetTypeErrorKind(type), usedBy, GetTypeError(type));
    }

    private static DiagnosticDescriptor GetTypeErrorKind(ITypeSymbol type)
    {
        return IsTexture(type) ? Diagnostics.TextureAsValue : Diagnostics.UnsupportedType;
    }

    private static string GetTypeError(ITypeSymbol type)
    {
        if (IsTexture(type))
        {
            return "a texture can't be a value: a shader can only sample it, or give it to a function";
        }

        return $"a shader can't use {type.ToDisplayString()}" + type.SpecialType switch
        {
            SpecialType.System_Double => ": use float",
            SpecialType.System_Int64 or SpecialType.System_Byte or SpecialType.System_Int16 => ": use int",
            _ => string.Empty
        };
    }

    private string? TryGetTypeName(ITypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_Void ? "void" : GetBuiltInType(type) ?? (IsStruct(type) ? GetStruct(type) : null);
    }

    private string GetStructWithSemantics(ITypeSymbol type, ISymbol usedBy)
    {
        // Stages come before functions, so a struct isn't written yet when it's the first time that it needs them
        if (_structsWithSemantics.Add(type) && _globalNames.ContainsKey(type))
        {
            throw Error(Diagnostics.StageField, usedBy, $"{type.Name} is also in another struct of a stage");
        }

        return GetStruct(type);
    }

    private string GetStruct(ITypeSymbol type)
    {
        if (_globalNames.TryGetValue(type, out var name))
        {
            return name;
        }

        if (!_structsInProgress.Add(type))
        {
            throw Error(Diagnostics.UnsupportedStruct, type, $"{type.Name} has itself in it");
        }

        try
        {
            return AddStruct(type);
        }
        finally
        {
            _structsInProgress.Remove(type);
        }
    }

    private string AddStruct(ITypeSymbol type)
    {
        var hasSemantics = _structsWithSemantics.Contains(type);
        var fields = GetFields(type, type);
        if (fields.Count == 0)
        {
            throw Error(Diagnostics.UnsupportedStruct, type, "a struct in a shader needs fields");
        }

        // First the structs in it, which HLSL needs before this one
        var fieldTypes = fields.Select(field => GetTypeName(field.Type, field.Symbol)).ToList();
        var name = GetGlobalName(type, type.Name);
        _structs.Append($"struct {name}\n{{\n");
        var texCoord = 0;
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var semantic = string.Empty;
            var interpolation = string.Empty;
            if (hasSemantics)
            {
                var isPosition = HasAttribute(field.Symbol, "PositionAttribute");
                if (GetBuiltInType(field.Type) is null or "bool" or "float4x4" || (isPosition && fieldTypes[i] != "float4"))
                {
                    throw Error(Diagnostics.StageField, field.Symbol, isPosition ? "[Position] is a Vector4" : "what a stage takes or returns has numbers and vectors in it");
                }

                semantic = isPosition ? " : SV_Position" : $" : TEXCOORD{texCoord++}";
                // Whole numbers can't be mixed between the corners of a triangle
                interpolation = fieldTypes[i] is "int" or "uint" ? "nointerpolation " : string.Empty;
            }

            _structs.Append($"    {interpolation}{fieldTypes[i]} {GetFieldName(field.Symbol)}{semantic};\n");
        }

        _structs.Append("};\n\n");
        // HLSL has no expression that makes a struct, so there's a function that does
        _structs.Append($"{name} {GetCreatorName(name)}({string.Join(", ", fields.Select((field, i) => $"{fieldTypes[i]} {GetFieldName(field.Symbol)}"))})\n{{\n");
        _structs.Append($"    {name} result;\n");
        foreach (var field in fields)
        {
            _structs.Append($"    result.{GetFieldName(field.Symbol)} = {GetFieldName(field.Symbol)};\n");
        }

        _structs.Append("    return result;\n}\n\n");
        return name;
    }

    private static string GetSamplerName(string textureName)
    {
        return $"{textureName}_Sampler";
    }

    private static string GetCreatorName(string structName)
    {
        return $"Create_{structName}";
    }

    // Two classes can have functions with the same name, and HLSL has no classes to keep them apart
    private string GetGlobalName(ISymbol symbol, string name)
    {
        if (_globalNames.TryGetValue(symbol, out var globalName))
        {
            return globalName;
        }

        globalName = EscapeName(name);
        for (var i = 2; !_usedGlobalNames.Add(globalName); i++)
        {
            globalName = $"{name}_{i}";
        }

        _globalNames.Add(symbol, globalName);
        return globalName;
    }
}
