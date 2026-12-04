// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.SDL;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Translates a shader in C# to HLSL: its uniforms, the structs and functions that its stages use, and the stages. This part is for
///     what's declared; the other part is for the code in functions.
/// </summary>
internal sealed partial class ShaderTranslator
{
    private const string LibraryNamespace = "bottlenoselabs.Assetyard.Shaders";
    private const int RegisterSize = 16;

    private readonly CSharpCompilation _compilation;
    private readonly INamedTypeSymbol _shader;

    // Each part of the HLSL, in the order it's needed
    private readonly StringBuilder _uniforms = new();
    private readonly StringBuilder _structs = new();
    private readonly StringBuilder _constants = new();
    private readonly StringBuilder _prototypes = new();
    private readonly StringBuilder _functions = new();

    private readonly Dictionary<ISymbol, string> _globalNames = new(SymbolEqualityComparer.Default);
    private readonly HashSet<string> _usedGlobalNames = new(StringComparer.Ordinal);
    private readonly Dictionary<ISymbol, ShaderFileStage> _uniformStages = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _structsWithSemantics = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _structsInProgress = new(SymbolEqualityComparer.Default);
    private readonly Queue<IMethodSymbol> _pendingMethods = new();

    // What each function uses, with where
    private readonly Dictionary<IMethodSymbol, List<(ISymbol Symbol, Location Location)>> _uses = new(SymbolEqualityComparer.Default);

    private ShaderTranslator(CSharpCompilation compilation, INamedTypeSymbol shader)
    {
        _compilation = compilation;
        _shader = shader;
    }

    /// <summary>
    ///     Translates a shader, and returns the HLSL. Throws <see cref="InvalidDataException" /> with what's wrong in it.
    /// </summary>
    public static string Translate(string path)
    {
        var compilation = ShaderSource.Compile(path);
        var shaders = compilation.GetSymbolsWithName(_ => true, SymbolFilter.Type)
            .OfType<INamedTypeSymbol>()
            .Where(type => IsLibraryType(type.BaseType, nameof(Shader)) && type.Locations[0].SourceTree?.FilePath == path)
            .ToList();
        if (shaders.Count != 1)
        {
            throw new InvalidDataException($"  {path}: it has {shaders.Count} classes that inherit from {nameof(Shader)}, and needs one");
        }

        return new ShaderTranslator(compilation, shaders[0]).TranslateShader(Path.GetFileName(path));
    }

    private static bool IsLibraryType(ITypeSymbol? type, string name)
    {
        return type?.Name == name && type.ContainingNamespace.ToDisplayString() == LibraryNamespace;
    }

    private static bool HasAttribute(ISymbol symbol, string name)
    {
        return symbol.GetAttributes().Any(attribute => IsLibraryType(attribute.AttributeClass, name));
    }

    private static InvalidDataException Error(ISymbol symbol, string message)
    {
        return ShaderSource.CreateError(symbol.Locations.FirstOrDefault(location => location.IsInSource) ?? symbol.Locations[0], message);
    }

    private string TranslateShader(string fileName)
    {
        var entryPoints = new List<(ShaderFileStage Stage, IMethodSymbol Method)>();
        foreach (var stage in Enum.GetValues<ShaderFileStage>())
        {
            var methods = _shader.GetMembers($"{stage}Main").OfType<IMethodSymbol>().ToList();
            if (methods.Count > 1)
            {
                throw Error(methods[1], $"there's more than one {stage}Main");
            }

            if (methods.Count == 1)
            {
                entryPoints.Add((stage, methods[0]));
                _globalNames.Add(methods[0], methods[0].Name);
            }
        }

        if (entryPoints.Count == 0)
        {
            throw Error(_shader, $"{_shader.Name} has no VertexMain or FragmentMain");
        }

        // They have their names in HLSL, whatever else there is
        foreach (var (stage, _) in entryPoints)
        {
            _usedGlobalNames.Add($"{stage}Main");
        }

        AddUniforms();
        var varyings = entryPoints.FirstOrDefault(entryPoint => entryPoint.Stage == ShaderFileStage.Vertex).Method?.ReturnType;
        foreach (var (stage, method) in entryPoints)
        {
            AddEntryPoint(stage, method, varyings);
        }

        while (_pendingMethods.TryDequeue(out var method))
        {
            AddFunction(method);
        }

        foreach (var (stage, method) in entryPoints)
        {
            CheckUses(stage, method, []);
        }

        var hlsl = new StringBuilder($"// From {fileName}, by Assetyard\n");
        foreach (var part in new[] { _uniforms, _structs, _constants, _prototypes, _functions })
        {
            if (part.Length > 0)
            {
                hlsl.Append('\n').Append(part.ToString().TrimEnd('\n')).Append('\n');
            }
        }

        return hlsl.ToString();
    }

    // Each is a cbuffer with the same layout as the C# struct, whatever that is: packoffset says where each field is
    private void AddUniforms()
    {
        if (_shader.InstanceConstructors.Length != 1)
        {
            throw Error(_shader, "a shader has one constructor");
        }

        var slots = new Dictionary<ShaderFileStage, int>();
        foreach (var parameter in _shader.InstanceConstructors[0].Parameters)
        {
            var isVertex = HasAttribute(parameter, nameof(VertexUniformsAttribute));
            if (isVertex == HasAttribute(parameter, nameof(FragmentUniformsAttribute)))
            {
                throw Error(parameter, $"{parameter.Name} needs either [VertexUniforms] or [FragmentUniforms]");
            }

            var stage = isVertex ? ShaderFileStage.Vertex : ShaderFileStage.Fragment;
            var slot = slots.GetValueOrDefault(stage);
            slots[stage] = slot + 1;
            _uniformStages.Add(parameter, stage);
            var name = GetGlobalName(parameter, parameter.Name);
            _uniforms.Append(CultureInfo.InvariantCulture, $"cbuffer {stage}Uniforms{slot} : register(b{slot}, space{(isVertex ? 1 : 3)})\n{{\n");
            if (GetBuiltInType(parameter.Type) is { } type)
            {
                AddUniform(parameter, parameter.Type, type, name, 0);
            }
            else
            {
                var offset = 0;
                foreach (var field in GetFields(parameter.Type, parameter))
                {
                    var fieldType = GetBuiltInType(field.Type) ?? throw Error(field.Symbol, "a struct in a struct can't be in uniforms yet");
                    AddUniform(field.Symbol, field.Type, fieldType, $"{name}_{field.Symbol.Name}", offset);
                    offset += GetSize(field.Type);
                }
            }

            _uniforms.Append("};\n\n");
        }
    }

    private void AddUniform(ISymbol symbol, ITypeSymbol type, string hlslType, string name, int offset)
    {
        if (type.SpecialType == SpecialType.System_Boolean)
        {
            throw Error(symbol, "a bool can't be in uniforms: use a uint");
        }

        var start = offset % RegisterSize;
        if (start + GetSize(type) > RegisterSize)
        {
            throw Error(
                symbol,
                $"{symbol.Name} is at byte {offset} and goes across a multiple of {RegisterSize} bytes, which GPUs can't read: move it, or put a float before it");
        }

        _uniforms.Append(CultureInfo.InvariantCulture, $"    {hlslType} {name} : packoffset(c{offset / RegisterSize}.{"xyzw"[start / 4]});\n");
    }

    private void AddEntryPoint(ShaderFileStage stage, IMethodSymbol method, ITypeSymbol? varyings)
    {
        var parameters = new List<string>();
        string returnSemantic;
        if (stage == ShaderFileStage.Vertex)
        {
            foreach (var parameter in method.Parameters)
            {
                var name = GetLocalName(parameter);
                if (HasAttribute(parameter, nameof(VertexIdAttribute)))
                {
                    if (parameter.Type.SpecialType != SpecialType.System_UInt32)
                    {
                        throw Error(parameter, "[VertexId] is a uint");
                    }

                    parameters.Add($"uint {name} : SV_VertexID");
                }
                else if (IsStruct(parameter.Type))
                {
                    parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {name}");
                }
                else
                {
                    throw Error(parameter, "VertexMain takes [VertexId], or a struct with the fields of a vertex");
                }
            }

            if (parameters.Count(parameter => !parameter.EndsWith("SV_VertexID", StringComparison.Ordinal)) > 1)
            {
                throw Error(method, "VertexMain takes one struct with the fields of a vertex");
            }

            returnSemantic = GetVertexReturnSemantic(method);
        }
        else if (stage == ShaderFileStage.Fragment)
        {
            if (method.Parameters.Length > 1 ||
                (method.Parameters.Length == 1 && (!IsStruct(method.Parameters[0].Type) ||
                                                   (varyings != null && !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, varyings)))))
            {
                throw Error(method, "FragmentMain takes the struct that VertexMain returns, or nothing");
            }

            foreach (var parameter in method.Parameters)
            {
                parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {GetLocalName(parameter)}");
            }

            if (GetBuiltInType(method.ReturnType) != "float4")
            {
                throw Error(method, "FragmentMain returns the color: a Vector4");
            }

            returnSemantic = " : SV_Target0";
        }
        else
        {
            throw Error(method, "compute shaders can't be in C# yet: write this one in HLSL");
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
            GetFields(method.ReturnType, method).Count(field => HasAttribute(field.Symbol, nameof(PositionAttribute))) != 1)
        {
            throw Error(method, "VertexMain returns a struct with one field that has [Position], or a Vector4 with only the position");
        }

        GetStructWithSemantics(method.ReturnType, method);
        return string.Empty;
    }

    private void AddFunction(IMethodSymbol method)
    {
        var parameters = method.Parameters.Select(parameter =>
        {
            var modifier = parameter.RefKind switch
            {
                RefKind.Ref => "inout ",
                RefKind.Out => "out ",
                _ => string.Empty
            };
            return $"{modifier}{GetTypeName(parameter.Type, parameter)} {GetLocalName(parameter)}";
        });
        var signature = $"{GetTypeName(method.ReturnType, method)} {_globalNames[method]}({string.Join(", ", parameters)})";
        // HLSL needs a function before what calls it
        _prototypes.Append(signature).Append(";\n");
        AddFunctionBody(method, signature);
    }

    // Goes through everything a stage calls: for uniforms of the other stage, and for functions that call themselves
    private void CheckUses(ShaderFileStage stage, IMethodSymbol method, HashSet<ISymbol> callers)
    {
        callers.Add(method);
        foreach (var (symbol, location) in _uses[method])
        {
            if (_uniformStages.TryGetValue(symbol, out var uniformStage) && uniformStage != stage)
            {
                throw ShaderSource.CreateError(location, $"{symbol.Name} has the uniforms of the {uniformStage} stage, and this is used in the {stage} stage");
            }

            if (symbol is IMethodSymbol calledMethod)
            {
                if (callers.Contains(calledMethod))
                {
                    throw ShaderSource.CreateError(location, $"{calledMethod.Name} calls itself, which GPUs can't do");
                }

                CheckUses(stage, calledMethod, callers);
            }
        }

        callers.Remove(method);
    }

    // In the order they're in memory. The fields of properties and of a record struct's parameters have those as their symbol
    private static List<(ISymbol Symbol, ITypeSymbol Type)> GetFields(ITypeSymbol type, ISymbol usedBy)
    {
        if (!IsStruct(type))
        {
            throw Error(usedBy, $"a shader can't use {type.ToDisplayString()}");
        }

        if (type.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "StructLayoutAttribute" &&
                                                  (attribute.ConstructorArguments.FirstOrDefault().Value is not 0 || attribute.NamedArguments.Length > 0)))
        {
            throw Error(type, "a struct in a shader can't have a layout of its own");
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
                    _ => null
                }
                : null
        };
    }

    private static bool IsNumericsType(ITypeSymbol? type)
    {
        return type?.ContainingNamespace?.ToDisplayString() == "System.Numerics";
    }

    private string GetTypeName(ITypeSymbol type, ISymbol usedBy)
    {
        return TryGetTypeName(type) ?? throw Error(usedBy, GetTypeError(type));
    }

    private static string GetTypeError(ITypeSymbol type)
    {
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
            throw Error(usedBy, $"{type.Name} is also in another struct of a stage");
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
            throw Error(type, $"{type.Name} has itself in it");
        }

        var hasSemantics = _structsWithSemantics.Contains(type);
        var fields = GetFields(type, type);
        if (fields.Count == 0)
        {
            throw Error(type, "a struct in a shader needs fields");
        }

        // First the structs in it, which HLSL needs before this one
        var fieldTypes = fields.Select(field => GetTypeName(field.Type, field.Symbol)).ToList();
        name = GetGlobalName(type, type.Name);
        _structs.Append(CultureInfo.InvariantCulture, $"struct {name}\n{{\n");
        var texCoord = 0;
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var semantic = string.Empty;
            var interpolation = string.Empty;
            if (hasSemantics)
            {
                var isPosition = HasAttribute(field.Symbol, nameof(PositionAttribute));
                if (GetBuiltInType(field.Type) is null or "bool" || (isPosition && fieldTypes[i] != "float4"))
                {
                    throw Error(field.Symbol, isPosition ? "[Position] is a Vector4" : "what a stage takes or returns has numbers and vectors in it");
                }

                semantic = isPosition ? " : SV_Position" : string.Create(CultureInfo.InvariantCulture, $" : TEXCOORD{texCoord++}");
                // Whole numbers can't be mixed between the corners of a triangle
                interpolation = fieldTypes[i] is "int" or "uint" ? "nointerpolation " : string.Empty;
            }

            _structs.Append(CultureInfo.InvariantCulture, $"    {interpolation}{fieldTypes[i]} {GetFieldName(field.Symbol)}{semantic};\n");
        }

        _structs.Append("};\n\n");
        // HLSL has no expression that makes a struct, so there's a function that does
        _structs.Append(CultureInfo.InvariantCulture, $"{name} {GetCreatorName(name)}({string.Join(", ", fields.Select((field, i) => $"{fieldTypes[i]} {GetFieldName(field.Symbol)}"))})\n{{\n");
        _structs.Append(CultureInfo.InvariantCulture, $"    {name} result;\n");
        foreach (var field in fields)
        {
            _structs.Append(CultureInfo.InvariantCulture, $"    result.{GetFieldName(field.Symbol)} = {GetFieldName(field.Symbol)};\n");
        }

        _structs.Append("    return result;\n}\n\n");
        return name;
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
            globalName = string.Create(CultureInfo.InvariantCulture, $"{name}_{i}");
        }

        _globalNames.Add(symbol, globalName);
        return globalName;
    }
}
